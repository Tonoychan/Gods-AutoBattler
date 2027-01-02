using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The Battle scene: loads the selected level (PlayerProgress.SelectedLevel) and the saved player lineup,
/// spawns both teams on their 4x4 grids (front column nearest the middle), runs the fight and offers
/// Next / Retry / Lineup when it ends. Opened directly, it plays the selected level with the saved
/// (or a starter) lineup.
/// </summary>
public class LevelBattleController : MonoBehaviour, ISceneReady
{
    [SerializeField] BattleManager battle;
    [SerializeField] RectTransform canvasRoot;
    [Tooltip("Objects hidden in this scene (e.g. the test FIGHT button: the fight starts by itself).")]
    [SerializeField] GameObject[] hideOnStart;
    [Tooltip("The sprite behind the fight; replaced by the level's area painting. Empty: finds 'Backdrop'.")]
    [SerializeField] SpriteRenderer backdrop;

    readonly List<HeroCombatant> left = new List<HeroCombatant>();
    readonly List<HeroCombatant> right = new List<HeroCombatant>();
    int myPower;
    readonly List<HeroDefinition> teamHeroes = new List<HeroDefinition>();
    LevelRewards.Result rewards;
    /// <summary>A campaign fight the server fought (Docs/ServerRewards.md step 2): its record plays here, its pay counts.</summary>
    WorldServer.CampaignFightReply server;
    LevelDefinition level;
    int levelIndex;
    CustomBattle.Request custom;
    readonly List<int> enemyStartHp = new List<int>();
    string borrowedNote;
    GameObject resultPanel;
    GameObject logPanel;

    /// <summary>The battle on screen, or null.</summary>
    public static LevelBattleController Current { get; private set; }
    bool Replaying => custom != null && custom.replay != null;
    /// <summary>The fight can jump to its result now (not in the tutorial, not before it starts or after it ends).</summary>
    public bool CanSkip => battle != null && battle.CanSkip && !Tutorial;
    /// <summary>Jumps to the end of the fight: same result as watching it. False when it can't.</summary>
    public bool Skip() => CanSkip && battle.SkipToEnd();

    /// <summary>The loading clouds stay until both teams stand (the server's fight can take a moment), or it gave up.</summary>
    public bool SceneReady => sceneReady;
    bool sceneReady;

    void Start()
    {
        if (battle == null) { sceneReady = true; Debug.LogError("LevelBattleController: assign the BattleManager."); return; }
        Current = this;
        foreach (var go in hideOnStart) if (go != null) go.SetActive(false);
        // the battle log stays hidden during the fight (it still records); the end screen can open it
        logPanel = battle.BattleLog != null ? battle.BattleLog.gameObject : null;
        if (logPanel != null) logPanel.SetActive(false);
        Application.runInBackground = true;

        var db = LevelDatabase.Instance;
        var cat = GameCatalog.Instance;
        if (db == null || db.Count == 0 || cat == null || cat.heroPrefab == null)
        {
            Debug.LogError("LevelBattleController: no levels or no game catalog. Open Tools > Levels > Level Editor to create them.");
            sceneReady = true;
            return;
        }
        custom = CustomBattle.Pending;
        CustomBattle.Pending = null;
        levelIndex = Mathf.Clamp(custom != null ? custom.backdropLevel : PlayerProgress.SelectedLevel, 0, db.Count - 1);
        level = db.Get(levelIndex);
        ApplyBackdrop();

        if (Replaying)
        {
            foreach (var u in custom.replay.left) if (BattleSetup.SpawnRecorded(u, true, TeamParent(true)) is { } c) left.Add(c);
            foreach (var u in custom.replay.right) if (BattleSetup.SpawnRecorded(u, false, TeamParent(false)) is { } c) right.Add(c);
            Begin(custom.replay.leftName);
            return;
        }

        // the campaign is fought on the server; without it there is no campaign level (no rewards to give here)
        if (custom == null && Account.SignedIn && SaveSync.ServerReachable) { StartCoroutine(ServerFight()); return; }

        // Arena brings its own attack team. Anything else still uses the campaign lineup.
        bool arenaTeam = custom != null && custom.playerTeam != null;
        PlayerLineup lineup;
        if (arenaTeam)
        {
            lineup = new PlayerLineup();
            lineup.entries = custom.playerTeam;
        }
        else
        {
            lineup = PlayerLineup.Load();
            if (lineup.entries.Count == 0) lineup = PlayerLineup.Default();
        }

        myPower = Pvp.LineupPower(lineup.entries);
        foreach (var e in lineup.entries)
        {
            if (custom == null && HeroDuties.IsBusy(e.hero)) continue;   // training or on a pilgrimage: sits the campaign out
            var c = BattleSetup.SpawnPlayerHero(e, TeamParent(true));
            if (c == null) continue;
            left.Add(c);
            teamHeroes.Add(c.Hero.Definition);
        }
        if (custom == null) SpawnBorrowed(lineup);

        if (custom != null)
        {
            foreach (var u in custom.enemies)
            {
                var c = BattleSetup.SpawnUnit(u, false, TeamParent(false), out int hp);
                if (c == null) continue;
                right.Add(c);
                enemyStartHp.Add(hp);
            }
        }
        else
            foreach (var u in level.enemies.Where(u => u != null && u.hero != null).Take(FormationGrid.MaxUnits))
            {
                var c = Spawn(u.hero, u.cell, false);
                if (u.customStats) c.Hero.Initialize(u.hero, u.stats, u.maxHealth);
                c.Skills.SetUnique(u.useUnique ? u.hero.skills.unique : null);
                for (int i = 0; i < SkillLoadout.EquipSlotCount; i++) c.Skills.Equip(i, SkillScaler.Scaled(u.GetEquipped(i), u.skillLevel));
                right.Add(c);
            }

        Begin("Your team");
    }

    /// <summary>Asks the server to fight this level with the lineup, then plays its record (both teams and the seed).</summary>
    IEnumerator ServerFight()
    {
        var lineup = PlayerLineup.Load();
        if (lineup.entries.Count == 0) lineup = PlayerLineup.Default();
        myPower = Pvp.LineupPower(lineup.entries);
        Tracking.Event("level_start", ("level_name", level.Id));
        var ask = WorldServer.CampaignFightAsync(levelIndex, SquadLoadoutWrap.Json(lineup.entries));
        while (!ask.IsCompleted) yield return null;
        var (reply, error) = ask.Result;
        if (reply == null)
        {
            Debug.LogWarning($"Campaign: the server didn't fight level {level.Id}: {error}");
            sceneReady = true;
            GoHome();
            yield break;
        }
        server = reply;
        Alliance.Service.TakeBorrowed();   // the server took the borrowed hero; the device's note of it goes too
        // the same rules play the same fight; if this device differs, the server's result still counts (shortcut: it shows anyway)
        if (Replays.Check(reply.fight.record) is { } differs) Debug.LogWarning($"Campaign {level.Id} plays differently here than on the server: {differs}");
        var inv = PlayerInventory.Current;
        foreach (var u in reply.fight.record.left)
            if (BattleSetup.SpawnRecorded(u, true, TeamParent(true)) is { } c)
            {
                left.Add(c);
                if (c.Hero.Definition != null && inv.OwnsHero(c.Hero.Definition.name)) teamHeroes.Add(c.Hero.Definition);
            }
        foreach (var u in reply.fight.record.right) if (BattleSetup.SpawnRecorded(u, false, TeamParent(false)) is { } c) right.Add(c);
        borrowedNote = string.IsNullOrEmpty(reply.fight.borrowed) ? null : reply.fight.borrowed;
        Begin("Your team");
    }

    /// <summary>Both teams stand: names, rules, the HUD, and the fight.</summary>
    void Begin(string leftName)
    {
        sceneReady = true;
        battle.SetTeams(left, right);
        battle.SetTeamNames(leftName, custom != null ? custom.enemyName : level.DisplayName);
        battle.MaxRounds = custom != null ? custom.maxRounds : level.maxRounds;
        battle.DecideByHealth = true;
        battle.Targeting = BattleManager.TargetRule.FrontLine;
        if (custom != null) battle.Seed = custom.seed;
        else if (server != null) battle.Seed = server.fight.record.seed;   // the server's fight, roll for roll
        battle.FightEnded += OnFightEnded;
        battle.FightStarted += damageDealt.Clear;   // a skipped fight is counted from its start again
        Combat.DamageDealt += OnDamageDealt;

        battle.HideBuiltInUi();
        BuildHeader();
        if (canvasRoot != null) SafeAreaLayout.Apply((RectTransform)canvasRoot.GetComponentInParent<Canvas>().rootCanvas.transform);   // header and battle HUD clear of notches
        StartCoroutine(StartFight());
    }

    readonly Dictionary<HeroCombatant, int> damageDealt = new Dictionary<HeroCombatant, int>();
    void OnDamageDealt(HeroCombatant source, int amount)
    {
        if (source == null) return;
        damageDealt.TryGetValue(source, out int d);
        damageDealt[source] = d + amount;
    }

    void OnDestroy()
    {
        if (battle != null) battle.SkillUsed -= OnSkillUsed;
        if (Current == this) Current = null;
        Combat.DamageDealt -= OnDamageDealt;
        if (battle != null) battle.FightEnded -= OnFightEnded;
    }

    /// <summary>Puts the level's area painting behind the battle, scaled to cover the camera view.</summary>
    void ApplyBackdrop()
    {
        var areas = CampaignAreas.Instance;
        var art = areas != null ? areas.BattleArt(levelIndex) : null;
        var sr = backdrop;
        if (sr == null) { var go = GameObject.Find("Backdrop"); if (go != null) sr = go.GetComponent<SpriteRenderer>(); }
        var cam = Camera.main;
        if (art == null || sr == null || cam == null) return;
        sr.sprite = art;
        sr.color = Color.white;
        sr.drawMode = SpriteDrawMode.Simple;
        var t = sr.transform;
        t.rotation = Quaternion.identity;
        float viewH = cam.orthographicSize * 2f, viewW = viewH * cam.aspect;
        var size = art.bounds.size;
        float k = Mathf.Max(viewW / size.x, viewH / size.y);
        var ps = t.parent != null ? t.parent.lossyScale : Vector3.one;
        t.localScale = new Vector3(k / ps.x, k / ps.y, 1f);
        var c = cam.transform.position;
        t.position = new Vector3(c.x, c.y, t.position.z);
    }

    bool Tutorial => custom != null && custom.kind == "tutorial";
    OnboardingOverlay onboarding;
    BattleResultView tutorialResult;
    bool tutorialWon;

    IEnumerator StartFight()
    {
        yield return null;          // after BattleManager.Start, which shows the FIGHT-button hint of the test scenes
        battle.ClearStatus();
        if (Tutorial && canvasRoot != null && LiveGameData.AllowTutorial)
        {
            // Level 0: the fight waits for the tutorial's explanations
            Onboarding.Step = Onboarding.BattleIntro;
            onboarding = new OnboardingOverlay(canvasRoot);
            RunOnboarding();
            while (Onboarding.Step < Onboarding.Fighting) yield return null;
        }
        yield return Countdown();
        battle.Fight();
    }

    /// <summary>3, 2, 1, Fight! in real seconds, whatever speed the battle has: time to see both teams. A tap starts at once.</summary>
    IEnumerator Countdown()
    {
        var h = header;
        float seconds = BlueprintLiveOps.CountdownSeconds;   // admin: Game rules
        if (h == null || h.countdown == null || seconds <= 0f) yield break;
        bool now = false;
        h.countdown.onClick.RemoveAllListeners();
        h.countdown.onClick.AddListener(() => now = true);
        h.countdown.gameObject.SetActive(true);
        h.countdownHint.SetActive(!Tutorial);   // the tutorial takes the taps
        foreach (string text in new[] { "3", "2", "1" })
        {
            h.countdownText.text = text;
            for (float t = 0f; t < seconds && !now; t += battle.Paused ? 0f : Time.unscaledDeltaTime)
            {
                h.countdownText.transform.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, t / 0.2f);
                yield return null;
            }
        }
        h.countdownText.text = "Fight!";
        h.countdownHint.SetActive(false);
        for (float t = 0f; t < 0.5f && !now; t += battle.Paused ? 0f : Time.unscaledDeltaTime) yield return null;
        while (battle.Paused) yield return null;
        h.countdown.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ spawning

    HeroCombatant Spawn(HeroDefinition def, Vector2Int cell, bool leftSide) => BattleSetup.Spawn(def, cell, leftSide, TeamParent(leftSide));

    Transform TeamParent(bool leftSide)
    {
        var parent = transform.Find(leftSide ? "PlayerTeam" : "EnemyTeam");
        if (parent == null) parent = new GameObject(leftSide ? "PlayerTeam" : "EnemyTeam").transform;
        return parent;
    }

    // ------------------------------------------------------------------ UI (prefabs: BattleHeader, BattleResult)

    void BuildHeader()
    {
        if (canvasRoot == null) return;
        var h = Instantiate(UiScreens.Instance.battleHeader, canvasRoot, false);
        h.name = "BattleHud";
        UiKit.Stretch((RectTransform)h.transform);
        header = h;
        battle.SkillUsed += OnSkillUsed;
        h.back.onClick.AddListener(() =>
        {
            battle.Paused = false;
            if (Replaying) { SceneTransition.Load(custom.returnScene); return; }
            if (custom != null && custom.kind == "arena")
            {
                Arena.Forfeit();
                CustomBattle.ReturnToArena = true;
            }
            else if (custom != null && (custom.kind == "unranked" || custom.kind == "ranked"))
            {
                Pvp.Forfeit();
                Pvp.Reopen = custom.kind == "ranked" ? Pvp.Mode.Ranked : Pvp.Mode.Unranked;
            }
            else if (custom != null && !Tutorial) CustomBattle.ReturnToAlliance = true;
            SceneTransition.Load(GameScenes.Town);
        });
        h.title.text = custom != null ? custom.title
                     : $"Stage {level.Id}" + (string.IsNullOrEmpty(level.title) ? "" : " · " + level.title);
        if (h.round != null)
        {
            h.round.text = "Get ready";
            battle.RoundStarted += r => { if (h != null && h.round != null) h.round.text = $"Round {r} / {battle.MaxRounds}"; };
        }
        if (h.speed != null)
        {
            h.speed.gameObject.SetActive(!Tutorial);   // the first battle has no speed button (user: its tutorial is planned later)
            h.speedLabel.text = battle.SpeedText;
            h.speed.onClick.AddListener(() => { battle.CycleSpeed(); h.speedLabel.text = battle.SpeedText; });
        }
        if (Replaying)   // it may be an ally's fight, or a defence with the player on the right
        {
            h.leftLabel.text = custom.replay.leftName;
            h.rightLabel.text = custom.replay.rightName;
        }
        if (h.skip != null) h.skip.onClick.AddListener(() => Skip());
        if (h.pause != null && h.pausePanel != null)
        {
            h.pausePanel.SetActive(false);
            h.pause.onClick.AddListener(() => { battle.Paused = true; h.pausePanel.SetActive(true); });
            h.resume.onClick.AddListener(() => { battle.Paused = false; h.pausePanel.SetActive(false); });
        }
        UpdateTeamHealth();
    }

    BattleHeaderView header;

    void Update()
    {
        UpdateTeamHealth();
        if (header != null && Time.unscaledTime >= nextSides) { nextSides = Time.unscaledTime + 0.25f; UpdateSides(); }
    }

    float nextSides;

    bool Mine(HeroCombatant c) => Replaying && custom.replayMineRight ? right.Contains(c) : left.Contains(c);

    void OnSkillUsed(HeroCombatant caster, SkillDefinition skill)
    {
        if (header == null || caster == null || skill == null) return;
        bool leftSide = left.Contains(caster) || (!right.Contains(caster) && battle.TeamOf(caster).Any(left.Contains));
        var side = leftSide ? header.leftSide : header.rightSide;
        if (side != null) side.AddSkill(skill.icon, $"{caster.Hero.DisplayName} · {skill.DisplayName}");
    }

    /// <summary>Bottom corners: each side's effects, one line per effect (and the skill that gave it), buffs first.</summary>
    void UpdateSides()
    {
        if (header.leftSide != null) header.leftSide.ShowEffects(EffectLines(left));
        if (header.rightSide != null) header.rightSide.ShowEffects(EffectLines(right));
    }

    static List<(Sprite icon, string name, string info, bool buff, string rounds)> EffectLines(List<HeroCombatant> team)
    {
        var groups = new Dictionary<(StatusEffectDefinition, SkillDefinition), (int heroes, int rounds, bool permanent, string who)>();
        foreach (var c in team)
        {
            if (c == null || c.Health.IsDead || c.Effects == null) continue;
            foreach (var e in c.Effects.Active)
            {
                var key = (e.Definition, e.Source);
                groups.TryGetValue(key, out var g);
                groups[key] = (g.heroes + 1, Mathf.Max(g.rounds, e.RoundsLeft), e.Permanent || g.permanent, g.who ?? c.Hero.DisplayName);
            }
        }
        return groups
            .OrderBy(kv => kv.Key.Item1.kind == EffectKind.Buff ? 0 : 1).ThenByDescending(kv => kv.Value.heroes)
            .Select(kv =>
            {
                var (def, src) = kv.Key;
                var g = kv.Value;
                string who = g.heroes > 1 ? $"{g.heroes} heroes" : g.who;
                return (src != null && src.icon != null ? src.icon : def.icon, def.DisplayName, who, def.kind == EffectKind.Buff, g.permanent ? "" : g.rounds.ToString());
            }).ToList();
    }

    /// <summary>Total health still standing on each side, for the bar at the top.</summary>
    void UpdateTeamHealth()
    {
        if (header == null) return;
        int a = 0, b = 0, aMax = 0, bMax = 0;
        foreach (var c in left) if (c != null) { a += Mathf.Max(0, c.Health.Current); aMax += c.Health.Max; }
        foreach (var c in right) if (c != null) { b += Mathf.Max(0, c.Health.Current); bMax += c.Health.Max; }
        header.SetTeamHealth(a, b, aMax, bMax);
        if (header.speedLabel != null && header.speedLabel.text != battle.SpeedText) header.speedLabel.text = battle.SpeedText;
        if (header.skip != null) header.skip.transform.parent.gameObject.SetActive(CanSkip);
    }

    /// <summary>A hero borrowed from an ally joins this campaign battle in the first free cell (no XP for it).</summary>
    void SpawnBorrowed(PlayerLineup lineup)
    {
        var loan = Alliance.Service.TakeBorrowed();
        if (loan == null) return;
        var def = GameCatalog.Instance.Hero(loan.hero);
        if (def == null || left.Count >= FormationGrid.MaxUnits + 1) return;
        Vector2Int? free = null;
        for (int x = 0; x < FormationGrid.Columns && free == null; x++)
            for (int y = 0; y < FormationGrid.Rows && free == null; y++)
            {
                var cell = new Vector2Int(x, y);
                if (lineup.At(cell) == null) free = cell;
            }
        if (free == null) return;
        var c = Spawn(def, free.Value, true);
        c.Hero.Initialize(def, Progression.Stats(def.baseStats, loan.level, (Rarity)loan.rarity),
            Progression.MaxHealth(def.maxHealth, loan.level, (Rarity)loan.rarity), $"{def.displayName} ({loan.memberName})");
        c.Hero.Level = loan.level;
        c.Skills.SetUnique(def.skills.unique);
        left.Add(c);
        borrowedNote = $"{def.displayName} Lv {loan.level}, lent by {loan.memberName}, fought with you.";
    }

    string playerXpLine;

    /// <summary>Who fought, their level, damage dealt and who fell: kept in the mail's battle reports.</summary>
    void FillReport(CustomBattle.Result res)
    {
        var progress = PlayerHeroes.Current;
        var enemyLevels = new List<CustomBattle.Unit>(custom?.enemies ?? new List<CustomBattle.Unit>());
        foreach (var c in left)
        {
            if (c == null || c.IsSummon || c.Hero.Definition == null) continue;
            damageDealt.TryGetValue(c, out int dmg);
            string id = c.Hero.Definition.name;
            res.mine.Add(new ReportHero { hero = id, level = progress.Hero(id).level, damage = dmg, fell = c.Health.IsDead });
        }
        foreach (var c in right)
        {
            if (c == null || c.IsSummon || c.Hero.Definition == null) continue;
            damageDealt.TryGetValue(c, out int dmg);
            string id = c.Hero.Definition.name;
            int k = enemyLevels.FindIndex(u => u != null && u.hero == id);
            int lv = k >= 0 ? enemyLevels[k].level : 0;
            if (k >= 0) enemyLevels.RemoveAt(k);
            res.theirs.Add(new ReportHero { hero = id, level = lv, damage = dmg, fell = c.Health.IsDead });
        }
    }

    /// <summary>Puts a fight that has no mail report in the Profile's Battles tab.</summary>
    void Remember(string mode, string foe, CustomBattle.Result res)
    {
        var face = right.Find(c => c != null && c.Hero.Definition != null);
        BattleHistory.Add(foe, new MailReport
        {
            mode = mode, opponent = foe, opponentHero = face != null ? face.Hero.Definition.name : null, pve = true,
            outcome = res.neutral ? MailReport.Outcome.Draw : res.won ? MailReport.Outcome.Win : MailReport.Outcome.Loss,
            round = res.round, maxRounds = res.maxRounds, replay = Replays.Save(res.record),
            mine = new ReportSide { name = PlayerProfile.Name, power = myPower, heroes = res.mine },
            theirs = new ReportSide { name = foe, power = custom == null ? level.enemies.Where(u => u != null && u.hero != null).Sum(PlayerPower.EnemyPower) : custom.enemies.Sum(Pvp.UnitPower), heroes = res.theirs },
        });
    }

    void OnFightEnded()
    {
        var outcome = battle.LastOutcome;
        bool won = outcome == BattleManager.Outcome.LeftWon;
        if (Replaying)   // only watched: no rewards, quests or records
        {
            bool rightWon = outcome == BattleManager.Outcome.RightWon;
            StartCoroutine(ShowCustomResult(new CustomBattle.Result { won = custom.replayMineRight ? rightWon : won, neutral = !won && !rightWon, lines = custom.resultLine != null ? new List<string> { custom.resultLine } : new List<string>() }));
            return;
        }
        Tracking.Event("fight_end", ("kind", custom != null ? custom.kind ?? "custom" : "campaign"), ("stage", custom == null ? level.Id : ""),
                       ("won", won), ("rounds", battle.Round));   // the stage funnel (RetentionPlan step 1)
        var record = battle.LastRecord;
        record.title = custom != null ? custom.title : $"Stage {level.Id}";
        record.leftName = PlayerProfile.Name;
        record.backdrop = levelIndex;
        Replays.Last = record;
        HeroFights.Count(left.Where(c => c != null && !c.IsSummon && c.Hero.Definition != null).Select(c => c.Hero.Definition.name));
        if (custom != null)
        {
            var res = new CustomBattle.Result { won = won, neutral = !won && outcome != BattleManager.Outcome.RightWon, teamSize = left.Count, survivors = left.Count(c => !c.Health.IsDead) };
            res.stars = CustomBattle.Stars(won, res.survivors, res.teamSize);
            res.round = battle.Round;
            res.maxRounds = battle.MaxRounds;
            res.record = record;
            int enemyAlive = 0;
            for (int i = 0; i < right.Count; i++)
                if (right[i] != null && !right[i].Health.IsDead && !right[i].IsSummon) enemyAlive++;
            res.enemySurvivors = enemyAlive;
            for (int i = 0; i < right.Count && i < enemyStartHp.Count; i++)
                res.damage += Mathf.Max(0, enemyStartHp[i] - Mathf.Max(0, right[i].Health.Current));
            FillReport(res);
            if (custom.kind is "boss" or "expedition" or "war" or "temple") Remember("Alliance", custom.enemyName, res);   // the others send a report
            Quests.Report(Quests.Battle);
            string xpLine = custom.kind == "ranked" || custom.kind == "unranked" ? null : PlayerXp.Fight(won);
            try { custom.onDone?.Invoke(res); }
            catch (System.Exception e) { Debug.LogException(e); }
            if (xpLine != null) (res.lines ??= new List<string>()).Add(xpLine);
            StartCoroutine(ShowCustomResult(res));
            return;
        }
        var f = server?.fight;
        if (f != null)   // the server's result and pay are the ones that count
        {
            outcome = f.won ? BattleManager.Outcome.LeftWon : f.draw ? BattleManager.Outcome.Draw : BattleManager.Outcome.RightWon;
            won = f.won;
        }
        var fight = new CustomBattle.Result { won = won, neutral = !won && outcome != BattleManager.Outcome.RightWon, round = battle.Round, maxRounds = battle.MaxRounds, record = record };
        FillReport(fight);
        Remember("Campaign", $"Stage {level.Id}", fight);
        bool replay = f != null ? f.replay : levelIndex <= PlayerProgress.HighestCleared;     // checked before this clear is recorded
        if (f != null)
        {
            rewards = FromServer(f);
            SaveSync.ApplyFromServer(server.wallet);
            SaveSync.ApplyHeroesFromServer(server.heroes);
            CampaignStars.ApplyServer(f.stars);
        }
        else
        {
            rewards = LevelRewards.Grant(levelIndex, won, replay, teamHeroes);
            // campaign stars: win, no hero falls, a quick win (recorded before the clear, so a first clear counts as new)
            CampaignStars.Current.Record(levelIndex, won, left.All(c => !c.Health.IsDead), battle.Round);
        }
        playerXpLine = PlayerXp.Fight(won);
        if (won && !replay) CampaignScreen.JustCleared = levelIndex;   // the map walks the hero on to the next level
        if (won) PlayerProgress.MarkCleared(levelIndex);
        if (won) Alliance.Service.ReportCampaignWin();
        Quests.Report(Quests.Battle);
        if (won) Quests.Report(Quests.Win);
        StartCoroutine(ShowResult(outcome));
    }

    /// <summary>The server's pay in the result screen's shape.</summary>
    static LevelRewards.Result FromServer(WorldServer.CampaignFightWire f)
    {
        var r = new LevelRewards.Result { won = f.won, replay = f.replay, coins = f.coins, gems = f.gems, xp = f.xp };
        var cat = GameCatalog.Instance;
        foreach (var g in f.heroes ?? new WorldServer.CampaignHeroGain[0])
            if (cat?.Hero(g.hero) is { } def) r.heroes.Add(new LevelRewards.HeroGain { hero = def, xp = g.xp, levelsGained = g.levelsGained, level = g.level, atCap = g.atCap });
        return r;
    }


    BattleResultView NewResult()
    {
        if (resultPanel != null) Destroy(resultPanel);
        var r = Instantiate(UiScreens.Instance.battleResult, canvasRoot, false);
        r.name = "ResultPanel";
        UiKit.Stretch((RectTransform)r.transform);
        resultPanel = r.gameObject;
        if (header != null) header.gameObject.SetActive(false);   // the result screen has its own banner
        // the fighters' health bars (a small canvas over each) showed through over the result's title
        foreach (var c in FindObjectsByType<Canvas>())
            if (c.renderMode == RenderMode.WorldSpace) c.gameObject.SetActive(false);
        r.endNote.gameObject.SetActive(false);
        r.levelUps.gameObject.SetActive(false);
        return r;
    }

    /// <summary>Ribbon colour and words for the outcome.</summary>
    static void SetHead(BattleResultView r, string text, int kind)   // 0 win, 1 lose, 2 draw / neutral
    {
        r.head.text = text;
        // canvas: gold for a win, dark red for a defeat (with a red wash), grey otherwise
        r.ribbon.color = kind == 0 ? new Color32(0x5A, 0x35, 0x10, 255) : kind == 1 ? new Color32(0x3A, 0x15, 0x12, 255) : new Color32(0x3B, 0x3B, 0x3B, 255);
        if (r.ribbonFill != null) r.ribbonFill.color = kind == 0 ? new Color32(0xE9, 0xA5, 0x2D, 255) : kind == 1 ? new Color32(0x9A, 0x2E, 0x24, 255) : new Color32(0x8A, 0x8A, 0x8A, 255);
        if (r.defeatTint != null) r.defeatTint.SetActive(kind == 1);
    }

    /// <summary>A row per hero on your side: damage dealt (bar against the best), the MVP, and XP from this fight.</summary>
    void FillTeam(BattleResultView r, LevelRewards.Result gains)
    {
        foreach (Transform c in r.rows) Destroy(c.gameObject);
        int best = 0;
        var team = Replaying && custom.replayMineRight ? right : left;
        foreach (var c in team) if (c != null && damageDealt.TryGetValue(c, out int d)) best = Mathf.Max(best, d);
        var progress = PlayerHeroes.Current;
        foreach (var c in team)
        {
            if (c == null || c.Hero.Definition == null) continue;
            var def = c.Hero.Definition;
            damageDealt.TryGetValue(c, out int dmg);
            var row = Instantiate(r.rowPrefab, r.rows, false);
            bool mvp = best > 0 && dmg == best;
            row.background.color = mvp ? row.mvpRow : row.normalRow;
            row.heroName.text = c.Hero.DisplayName + (mvp ? " <size=70%><color=#C07A1A>MVP</color></size>" : "") + (c.Health.IsDead ? " <size=70%><color=#B04A3A>fallen</color></size>" : "");
            row.face.sprite = HeroMenuArt.Portrait(def);
            bool owned = teamHeroes.Contains(def);   // borrowed heroes aren't yours
            int rarity = owned ? (int)progress.RarityOf(def.name) : 0;
            if (row.rarityFrames != null && rarity < row.rarityFrames.Length && row.rarityFrames[rarity] != null)
                row.frame.sprite = row.rarityFrames[rarity];
            row.damage.text = dmg >= 10000 ? (dmg / 1000f).ToString("0.#") + "K" : dmg.ToString("N0");
            row.damageBar.Value = best > 0 ? dmg / (float)best : 0f;

            var gain = gains != null ? gains.heroes.Find(g => g.hero == def) : null;
            if (gain != null)
            {
                int lv = gain.level;
                int xpNow = progress.Hero(def.name).xp;
                row.xp.text = $"+{gain.xp} · Lv.{lv}" + (gain.levelsGained > 0 ? " <color=#C07A1A>UP!</color>" : "");
                // the XP earned climbs: from where this level's bar stood before the battle (empty after a level up)
                float need = Progression.XpToNext(lv);
                float after = gain.atCap ? 1f : Mathf.Clamp01(xpNow / need);
                float before = gain.levelsGained > 0 ? 0f : Mathf.Clamp01((xpNow - gain.xp) / need);
                row.levelBar.SlideBetween(before, after);
            }
            else
            {
                row.xp.text = owned || Replaying ? "" : "<color=#8A6A4C>borrowed</color>";
                row.levelBar.gameObject.SetActive(false);
            }
        }
    }

    IEnumerator ShowCustomResult(CustomBattle.Result res)
    {
        yield return new WaitForSecondsRealtime(1.2f);
        // lines that come from the server (alliance boss, expedition, war): wait for them without freezing the game
        for (float t = 0f; res.pending != null && !res.pending.IsCompleted && t < 8f; t += Time.unscaledDeltaTime) yield return null;
        if (canvasRoot == null) yield break;
        var r = NewResult();
        if (custom.headline != null) SetHead(r, custom.headline, res.won ? 0 : 2);
        else if (custom.damageMode) SetHead(r, $"{res.damage:N0} DAMAGE", 2);
        else if (res.neutral) SetHead(r, "DRAW", 2);
        else SetHead(r, res.won ? "VICTORY" : "DEFEAT", res.won ? 0 : 1);
        bool starred = res.won && (custom.kind == "war" || custom.kind == "temple");
        r.SetStars(res.stars, starred);
        r.subtitle.text = custom.title + $" · Round {battle.Round}";
        FillTeam(r, null);
        r.coinTile.SetActive(false);
        r.xpTile.SetActive(false);
        if (r.gemTile != null) r.gemTile.SetActive(false);
        r.rewards.text = res.lines.Count > 0 ? string.Join("\n", res.lines) : "";
        // the rewards text takes the panel's whole body when there are no tiles
        var lrt = r.rewards.rectTransform;
        lrt.offsetMax = new Vector2(lrt.offsetMax.x, -62f);
        r.town.gameObject.SetActive(false);
        SetupLog(r);
        bool arena = custom.kind == "arena";
        bool ranked = custom.kind == "ranked";
        bool unranked = custom.kind == "unranked";
        bool tutorial = Tutorial;
        r.primaryLabel.text = Replaying ? "Back" : tutorial ? "Back to Town" : arena ? "Back to Arena" : ranked ? "Back to Ranked" : unranked ? "Back to Unranked" : "Back to Alliance";
        r.primary.onClick.AddListener(() =>
        {
            if (Replaying) { SceneTransition.Load(custom.returnScene); return; }
            if (tutorial) Onboarding.Step = res.won ? Onboarding.GoodLuck : Onboarding.TapLevel0;   // a loss: try Level 0 again
            else if (arena) CustomBattle.ReturnToArena = true;
            else if (ranked) Pvp.Reopen = Pvp.Mode.Ranked;
            else if (unranked) Pvp.Reopen = Pvp.Mode.Unranked;
            else CustomBattle.ReturnToAlliance = true;
            SceneTransition.Load(GameScenes.Town);
        });
        if (tutorial && onboarding != null)
        {
            tutorialResult = r;
            tutorialWon = res.won;
            Onboarding.Step = Onboarding.TapLog;
            var prizes = Onboarding.Level0Rewards;
            if (res.won && prizes != null && prizes.Count > 0)
                RewardsPopup.Show(canvasRoot, prizes, "Level 0 rewards", RunOnboarding);   // the tutorial carries on once it's closed
            else RunOnboarding();
        }
    }

    /// <summary>Level 0's tutorial steps: before the fight, then on the result screen.</summary>
    void RunOnboarding()
    {
        if (!LiveGameData.AllowTutorial)
        {
            onboarding?.Hide();
            return;
        }
        string R(string text) => $"<color=#B0442E>{text}</color>";
        void AtStep(int s, Component target, string defaultText, System.Action tap, bool defaultAnywhere = false) =>
            onboarding.Show(BlueprintOnboarding.Message(s, defaultText),
                () => target != null ? onboarding.RectOf((RectTransform)target.transform) : (Rect?)null, tap,
                BlueprintOnboarding.TapAnywhere(s, defaultAnywhere));
        void Go(int next) { Onboarding.Step = next; RunOnboarding(); }
        var r = tutorialResult;
        switch (Onboarding.Step)
        {
            case Onboarding.BattleIntro:
                AtStep(Onboarding.Step, null, $"Battles are {R("automatic")}: your heroes fight on their own for up to {R($"{battle.MaxRounds} rounds")}.", () => Go(Onboarding.BattleSkills));
                break;
            case Onboarding.BattleSkills:
                AtStep(Onboarding.Step, null, $"Each skill {R("triggers by its chance")} and does its own work: hitting, healing, shielding or weakening.", () => Go(Onboarding.BattleHp));
                break;
            case Onboarding.BattleHp:
                AtStep(Onboarding.Step, null, $"If neither team is defeated after {battle.MaxRounds} rounds, the team with the {R("most HP left")} wins.", () => Go(Onboarding.SpeedUp));
                break;
            case Onboarding.SpeedUp:
                // during the fight the overlay only blocks: no pause, speed or back while Level 0 plays
                if (header == null || header.speed == null || !header.speed.gameObject.activeSelf) { Onboarding.Step = Onboarding.Fighting; onboarding.Block(); break; }
                AtStep(Onboarding.Step, header.speed, $"Tap the {R("speed")} button to watch it faster. Here we go!",
                    () => { header.speed.onClick.Invoke(); Onboarding.Step = Onboarding.Fighting; onboarding.Block(); });
                break;
            case Onboarding.TapLog:
                if (r == null || !r.log.gameObject.activeSelf) { Go(Onboarding.BattleTown); break; }
                AtStep(Onboarding.Step, r.log, tutorialWon ? $"{R("Victory!")} Tap {R("Battle Log")} to see how it went." : $"Not this time. Tap {R("Battle Log")} to see how it went.",
                    () => { r.log.onClick.Invoke(); Go(Onboarding.LogInfo); });
                break;
            case Onboarding.LogInfo:
                AtStep(Onboarding.Step, logCards != null ? logCards.transform : null, $"The {R("battle log")} lists every attack, skill and effect, round by round: handy for working out why a fight went the way it did.",
                    () => Go(Onboarding.BattleTown), true);
                break;
            default:   // BattleTown
                if (r == null) { onboarding.Hide(); break; }
                AtStep(Onboarding.Step, r.primary, $"Tap {R("Back to Town")}.", () => { onboarding.Hide(); r.primary.onClick.Invoke(); });
                break;
        }
    }

    IEnumerator ShowResult(BattleManager.Outcome outcome)
    {
        yield return new WaitForSecondsRealtime(1.2f);
        if (canvasRoot == null) yield break;

        bool won = outcome == BattleManager.Outcome.LeftWon;
        var db = LevelDatabase.Instance;
        Tracking.Event("level_end", ("level_name", level.Id), ("success", won ? 1 : 0), ("rounds", battle.Round));
        bool hasNext = won && db.Get(levelIndex + 1) != null;
        var r = NewResult();
        if (won) SetHead(r, "VICTORY", 0);
        else if (outcome == BattleManager.Outcome.RightWon) SetHead(r, "DEFEAT", 1);
        else SetHead(r, "DRAW", 2);

        // stars from this fight: win, no hero fell, a quick win
        int stars = 0;
        if (server != null) { for (int b = server.fight.starBits; b != 0; b >>= 1) stars += b & 1; }   // the server's stars
        else if (won)
        {
            stars = 1;
            if (left.All(c => !c.Health.IsDead)) stars++;
            if (battle.Round <= CampaignStars.QuickRounds) stars++;
        }
        r.SetStars(stars, true);
        r.subtitle.text = $"Stage {level.Id}" + (string.IsNullOrEmpty(level.title) ? "" : " · " + level.title) + $" · Round {battle.Round}";

        FillTeam(r, rewards);
        if (rewards != null)
        {
            r.coinTile.SetActive(rewards.coins > 0);
            r.coinValue.text = RewardItem.Short(rewards.coins);
            r.xpTile.SetActive(rewards.heroes.Count > 0);
            r.xpValue.text = "+" + rewards.xp;
            if (r.gemTile != null) { r.gemTile.SetActive(rewards.gems > 0); r.gemValue.text = RewardItem.Short(rewards.gems); }
            var lines = new List<string>();
            if (!won) lines.Add("No coins on a loss · heroes still get half the XP");
            else lines.Add(rewards.replay ? "Replay: 50% coins" : "First clear bonus included · replays give 50% coins");
            if (rewards.heroes.Count > 0) lines.Add($"+{rewards.xp} XP for each hero you own");
            if (playerXpLine != null) lines.Add(playerXpLine);
            if (borrowedNote != null) lines.Add(borrowedNote);
            foreach (var g in rewards.heroes)   // the top rarity can't star up: no hint for those
                if (g.atCap && PlayerHeroes.Current.RarityOf(g.hero.name) < Progression.TopRarity)
                    lines.Add($"<color=#B04A3A>{g.hero.displayName} is at max level: star up</color>");
            var chapters = server?.fight?.chapterHeroes;
            if (chapters is { Length: > 0 })   // a chapter finished for the first time: its hero (or shards)
            {
                var items = new List<RewardItem>();
                foreach (var c in chapters)
                {
                    var def = GameCatalog.Instance.Hero(c.hero);
                    string name = def != null ? def.displayName : c.hero;
                    lines.Insert(0, c.shards > 0 ? $"<color=#C07A1A>Chapter {c.chapter} complete: +{c.shards} {name} shards</color>"
                                                 : $"<color=#C07A1A>Chapter {c.chapter} complete: {name} joins you!</color>");
                    items.Add(c.shards > 0 ? RewardItem.HeroShards(def, c.shards) : RewardItem.NewHero(def));
                    Tracking.Event("unlock_achievement", ("achievement_id", $"chapter_{c.chapter}"));
                }
                StartCoroutine(ShowChapterReward(items, chapters[chapters.Length - 1].chapter));
            }
            if (won && !rewards.replay && UnlockLine() is { } unlock) lines.Add(unlock);
            r.rewards.text = string.Join("\n", lines);
        }
        if (won && !hasNext)
        {
            r.endNote.gameObject.SetActive(true);
            r.endNote.text = "That was the last level so far.";
        }
        if (outcome == BattleManager.Outcome.RightWon && !Replaying && !Tutorial && Onboarding.IsDone) ShowTips(r);

        // a win goes back to the level select (the Town reopens the campaign map), a loss to the Town (canvas)
        if (r.townLabel != null) r.townLabel.text = won ? "Levels" : "Town";
        r.town.onClick.AddListener(() =>
        {
            if (hasNext) PlayerProgress.SelectedLevel = levelIndex + 1;    // the Campaign button in the Town goes on to the next level
            if (won && hasNext) CampaignScreen.ReopenArea = CampaignAreas.AreaOf(levelIndex + 1);   // the level select opens where the player is now
            if (won) SceneTransition.Load(GameScenes.Town); else GoHome();
        });
        if (hasNext)
        {
            // after a chapter's last stage the next one starts a new chapter (user 2027-01-02)
            bool newChapter = CampaignAreas.AreaOf(levelIndex + 1) != CampaignAreas.AreaOf(levelIndex);
            r.primaryLabel.text = newChapter ? "Next Chapter" : "Next Stage";
            r.primary.onClick.AddListener(() =>
            {
                PlayerProgress.SelectedLevel = levelIndex + 1;
                CampaignScreen.ReopenArea = CampaignAreas.AreaOf(levelIndex + 1);   // coming back later: this chapter's map, not the one started from
                SceneTransition.Load(GameScenes.Battle);
            });
        }
        else if (!won)
        {
            r.primaryLabel.text = "Try Again";
            r.primary.onClick.AddListener(() => SceneTransition.Load(GameScenes.Battle));
        }
        else
        {
            r.primaryLabel.text = "Back to Town";
            r.primary.onClick.AddListener(GoHome);
        }
        SetupLog(r);
    }

    /// <summary>After a first clear: the features this stage opened, or the next one and how many stages away it is.</summary>
    static string UnlockLine()
    {
        int cleared = PlayerProgress.HighestCleared + 1;   // stages cleared, as TownFeatures.RequiredStage counts them
        var now = TownFeatures.All.Where(f => f.built && BlueprintLiveOps.FeatureLive(f.id) && TownFeatures.RequiredStage(f.id) == cleared).Select(f => f.name).ToList();
        if (now.Count > 0) return $"<color=#2F7D43>Unlocked: {string.Join(", ", now)}!</color>";
        var next = TownFeatures.NextByStage();
        if (next == null) return null;
        int at = TownFeatures.RequiredStage(next.id), left = at - cleared;
        return $"Next unlock: {next.name} in {left} stage{(left == 1 ? "" : "s")} ({TownFeatures.StageName(at)})";
    }

    /// <summary>Defeat advice (RetentionPlan step 6): why it was lost and what to do, two tips with a GO each.</summary>
    void ShowTips(BattleResultView r)
    {
        if (r.tips == null) return;
        var tips = DefeatAdvice.For(left, right);
        r.tips.SetActive(tips.Count > 0);
        if (tips.Count == 0) return;
        var lines = r.rewards.rectTransform;   // the reward lines stop above the tips
        lines.offsetMin = new Vector2(lines.offsetMin.x, ((RectTransform)r.tips.transform).offsetMax.y + 8f);
        for (int i = 0; i < r.tipRows.Length; i++)
        {
            r.tipRows[i].SetActive(i < tips.Count);
            if (i >= tips.Count) continue;
            var tip = tips[i];
            r.tipTexts[i].text = tip.text;
            r.tipGo[i].onClick.AddListener(() =>
            {
                Tracking.Event("defeat_tip_go", ("tip", tip.go.ToString()));
                if (tip.go == DefeatAdvice.Go.Lineup) { SceneTransition.Load(GameScenes.Lineup); return; }
                TownController.GoOnArrival = tip.go switch { DefeatAdvice.Go.Skills => QuestGo.Skills, DefeatAdvice.Go.Summon => QuestGo.Summon, _ => QuestGo.Heroes };
                GoHome();
            });
        }
        Tracking.Event("defeat_tip_shown", ("tip", tips[0].go.ToString()), ("stage", level.Id));
    }

    /// <summary>The chapter's hero in the usual rewards popup, a moment after the result screen opens.</summary>
    IEnumerator ShowChapterReward(List<RewardItem> items, int chapter)
    {
        yield return new WaitForSecondsRealtime(0.8f);
        if (canvasRoot != null) RewardsPopup.Show(canvasRoot, items, $"Chapter {chapter} complete!");
    }

    /// <summary>Back to the Town on its plain view: the campaign map isn't reopened.</summary>
    static void GoHome()
    {
        CampaignScreen.ReopenArea = -1;
        SceneTransition.Load(GameScenes.Town);
    }

    /// <summary>
    /// Battle Log: the fight laid out like the Profile's battle record (BattlesPage): a light card, the teams first, then
    /// one parchment card per round, the player's names green and the enemy's red. It takes the team panel's place; the
    /// button flips back to the team. Rewards and the other buttons stay.
    /// </summary>
    void SetupLog(BattleResultView r)
    {
        if (battle == null || battle.BattleLog == null) { r.log.gameObject.SetActive(false); return; }
        var team = (RectTransform)r.rows.parent;
        r.log.onClick.AddListener(() =>
        {
            bool open = logCards == null || !logCards.activeSelf;
            if (open && logCards == null) logCards = BuildLogCards(r, team);
            logCards.SetActive(open);
            team.gameObject.SetActive(!open);
            r.logLabel.text = open ? "Team" : "Battle Log";
        });
    }

    GameObject logCards;
    static readonly Color LogInk = new Color32(0x4A, 0x37, 0x28, 0xFF), LogCard = new Color32(0xFB, 0xF3, 0xE4, 0xFF), LogHead = new Color32(0xEA, 0xD9, 0xBE, 0xFF);

    GameObject BuildLogCards(BattleResultView r, RectTransform team)
    {
        var rt = UiKit.Make("BattleLogCards", team.parent);
        rt.SetSiblingIndex(team.GetSiblingIndex() + 1);
        rt.anchorMin = team.anchorMin; rt.anchorMax = team.anchorMax; rt.pivot = team.pivot;
        rt.offsetMin = team.offsetMin; rt.offsetMax = team.offsetMax;
        var bg = rt.gameObject.AddComponent<Image>();
        if (team.TryGetComponent<Image>(out var teamBg)) { bg.sprite = teamBg.sprite; bg.type = teamBg.type; bg.pixelsPerUnitMultiplier = teamBg.pixelsPerUnitMultiplier; }
        bg.color = LogCard;

        TMP_Text Label(RectTransform parent, string text, float size, bool title)
        {
            var t = UiKit.Make("Text", parent).gameObject.AddComponent<TextMeshProUGUI>();
            var like = title ? r.primaryLabel : r.subtitle;
            t.font = like.font;
            t.fontSharedMaterial = like.font.material;
            t.text = text; t.fontSize = size; t.color = LogInk; t.richText = true; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }
        var head = Label(rt, "Battle log      <size=70%><color=#23723A>Your team</color>   <color=#A3372B>Enemy</color></size>", 30, true);
        var hr = head.rectTransform;
        hr.anchorMin = new Vector2(0f, 1f); hr.anchorMax = new Vector2(1f, 1f); hr.pivot = new Vector2(0.5f, 1f);
        hr.offsetMin = new Vector2(26f, -60f); hr.offsetMax = new Vector2(-26f, -14f);
        head.alignment = TextAlignmentOptions.MidlineLeft;

        var area = UiKit.Make("Area", rt);
        UiKit.Stretch(area, 20, 66, 20, 18);
        var list = UiKit.ScrollArea(area, false, out var scroll);
        var col = list.gameObject.AddComponent<VerticalLayoutGroup>();
        col.spacing = 12f; col.childControlHeight = col.childControlWidth = true; col.childForceExpandHeight = false;
        col.padding = new RectOffset(4, 4, 4, 4);
        list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var fight = new QuickBattle.Result { lines = new List<string>(battle.BattleLog.Lines), leftHex = battle.Hex(true), rightHex = battle.Hex(false) };
        foreach (var (title, lines) in BattlesPage.Rounds(fight, false))
        {
            var round = UiKit.Make("Round", list);
            var rc = round.gameObject.AddComponent<VerticalLayoutGroup>();
            rc.spacing = 6f; rc.childControlHeight = rc.childControlWidth = true; rc.childForceExpandHeight = false;
            var bar = UiKit.Make("Head", round);
            var barImg = bar.gameObject.AddComponent<Image>();
            if (teamBg != null) { barImg.sprite = teamBg.sprite; barImg.type = teamBg.type; barImg.pixelsPerUnitMultiplier = teamBg.pixelsPerUnitMultiplier; }
            barImg.color = LogHead;
            bar.gameObject.AddComponent<LayoutElement>().preferredHeight = 42f;
            var barText = Label(bar, title, 26, true);
            UiKit.Stretch(barText.rectTransform, 14, 0, 14, 0);
            barText.alignment = TextAlignmentOptions.MidlineLeft;
            var body = Label(round, lines, 22, false);
            body.lineSpacing = 12f;
            body.margin = new Vector4(14f, 0f, 14f, 0f);
        }
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 1f;   // from the teams and round 1 on
        return rt.gameObject;
    }
}
