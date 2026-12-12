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
public class LevelBattleController : MonoBehaviour
{
    [SerializeField] BattleManager battle;
    [SerializeField] RectTransform canvasRoot;
    [Tooltip("Objects hidden in this scene (e.g. the test FIGHT button: the fight starts by itself).")]
    [SerializeField] GameObject[] hideOnStart;
    [Tooltip("The sprite behind the fight; replaced by the level's area painting. Empty: finds 'Backdrop'.")]
    [SerializeField] SpriteRenderer backdrop;

    [Header("Grid layout (world units)")]
    [Tooltip("Distance from the middle of the screen to the front column.")]
    [SerializeField] float frontX = 2.2f;
    [SerializeField] float columnSpacing = 2.2f;
    [Tooltip("Height of the top lane's feet; the other lanes go down from here.")]
    [SerializeField] float topLaneY = -0.6f;
    [SerializeField] float laneSpacing = 1.5f;
    [Tooltip("Upper lanes sit a bit further out, for depth.")]
    [SerializeField] float laneSkew = 0.3f;
    [SerializeField] float startDelay = 0.8f;

    readonly List<HeroCombatant> left = new List<HeroCombatant>();
    readonly List<HeroCombatant> right = new List<HeroCombatant>();
    readonly List<HeroDefinition> teamHeroes = new List<HeroDefinition>();
    LevelRewards.Result rewards;
    LevelDefinition level;
    int levelIndex;
    CustomBattle.Request custom;
    readonly List<int> enemyStartHp = new List<int>();
    string borrowedNote;
    GameObject resultPanel;
    GameObject logPanel;

    void Start()
    {
        if (battle == null) { Debug.LogError("LevelBattleController: assign the BattleManager."); return; }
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
            return;
        }
        custom = CustomBattle.Pending;
        CustomBattle.Pending = null;
        levelIndex = Mathf.Clamp(custom != null ? custom.backdropLevel : PlayerProgress.SelectedLevel, 0, db.Count - 1);
        level = db.Get(levelIndex);
        ApplyBackdrop();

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

        var progress = PlayerHeroes.Current;
        foreach (var e in lineup.entries)
        {
            var def = cat.Hero(e.hero);
            if (def == null) continue;
            var c = Spawn(def, e.cell, true);
            c.Hero.Initialize(def, progress.StatsOf(def), progress.MaxHealthOf(def));     // level + rarity stats
            c.Skills.SetUnique(def.skills.unique);
            for (int i = 0; i < SkillLoadout.EquipSlotCount; i++) c.Skills.Equip(i, SkillScaler.ForPlayer(cat.Skill(e.GetEquipped(i))));   // skill levels
            left.Add(c);
            teamHeroes.Add(def);
        }
        if (custom == null) SpawnBorrowed(lineup);

        if (custom != null)
        {
            foreach (var u in custom.enemies)
            {
                var def = cat.Hero(u.hero);
                if (def == null) continue;
                var c = Spawn(def, u.cell, false);
                var stats = Progression.Stats(def.baseStats, u.level, (Rarity)u.rarity);
                if (u.power != 1f)
                {
                    stats.attack = Mathf.RoundToInt(stats.attack * u.power);
                    stats.intelligence = Mathf.RoundToInt(stats.intelligence * u.power);
                }
                int hp = u.hp > 0 ? u.hp : Progression.MaxHealth(def.maxHealth, u.level, (Rarity)u.rarity);
                c.Hero.Initialize(def, stats, hp, string.IsNullOrEmpty(u.displayName) ? null : u.displayName);
                c.Skills.SetUnique(u.useUnique ? def.skills.unique : null);
                for (int i = 0; i < SkillLoadout.EquipSlotCount && u.skills != null && i < u.skills.Length; i++)
                    c.Skills.Equip(i, SkillScaler.Scaled(cat.Skill(u.skills[i]), u.skillLevel));
                if (u.scale != 1f) c.transform.localScale *= u.scale;
                var sr = c.Hero.Visual != null ? c.Hero.Visual.GetComponent<SpriteRenderer>() : null;
                if (sr != null && u.tint != Color.white) sr.color = u.tint;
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

        battle.SetTeams(left, right);
        battle.SetTeamNames("Your team", custom != null ? custom.enemyName : level.DisplayName);
        battle.MaxRounds = custom != null ? custom.maxRounds : level.maxRounds;
        battle.DecideByHealth = true;
        battle.Targeting = BattleManager.TargetRule.FrontLine;
        battle.FightEnded += OnFightEnded;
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
        if (Tutorial && canvasRoot != null)
        {
            // Level 0: the fight waits for the tutorial's explanations
            Onboarding.Step = Onboarding.BattleIntro;
            onboarding = new OnboardingOverlay(canvasRoot);
            RunOnboarding();
            while (Onboarding.Step < Onboarding.Fighting) yield return null;
        }
        yield return new WaitForSeconds(startDelay);
        battle.Fight();
    }

    // ------------------------------------------------------------------ spawning

    /// <summary>World position of a grid cell: the front column is nearest the middle of the screen.</summary>
    public Vector3 CellPosition(Vector2Int cell, bool leftSide)
    {
        float outward = frontX + cell.x * columnSpacing + (FormationGrid.Rows - 1 - cell.y) * laneSkew;
        return new Vector3(leftSide ? -outward : outward, topLaneY - cell.y * laneSpacing, 0f);
    }

    HeroCombatant Spawn(HeroDefinition def, Vector2Int cell, bool leftSide)
    {
        var cat = GameCatalog.Instance;
        var parent = transform.Find(leftSide ? "PlayerTeam" : "EnemyTeam");
        if (parent == null) parent = new GameObject(leftSide ? "PlayerTeam" : "EnemyTeam").transform;
        var go = Instantiate(cat.heroPrefab, CellPosition(cell, leftSide), Quaternion.identity, parent);
        go.name = (leftSide ? "P_" : "E_") + def.name;
        var hero = go.GetComponent<Hero>();
        var c = go.GetComponent<HeroCombatant>();
        hero.Initialize(def);
        var sr = hero.Visual != null ? hero.Visual.GetComponent<SpriteRenderer>() : null;
        if (sr != null)
        {
            sr.flipX = !leftSide;                     // enemies face left
            sr.sortingOrder = 2 + cell.y * 2;         // lower lanes stand in front
        }
        var hud = go.GetComponentInChildren<HeroHUD>(true);
        if (hud != null) hud.SetSide(leftSide);   // green bars for your team, red for the enemy
        c.GridCell = cell;
        c.Row = cell.x == 0 ? FormationRow.Front : FormationRow.Back;
        c.RecordHome();
        return c;
    }

    // ------------------------------------------------------------------ UI (prefabs: BattleHeader, BattleResult)

    void BuildHeader()
    {
        if (canvasRoot == null) return;
        var h = Instantiate(UiScreens.Instance.battleHeader, canvasRoot, false);
        h.name = "BattleHud";
        UiKit.Stretch((RectTransform)h.transform);
        header = h;
        h.back.onClick.AddListener(() =>
        {
            battle.Paused = false;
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
            h.speedLabel.text = battle.SpeedText;
            h.speed.onClick.AddListener(() => { battle.CycleSpeed(); h.speedLabel.text = battle.SpeedText; });
        }
        if (h.pause != null && h.pausePanel != null)
        {
            h.pausePanel.SetActive(false);
            h.pause.onClick.AddListener(() => { battle.Paused = true; h.pausePanel.SetActive(true); });
            h.resume.onClick.AddListener(() => { battle.Paused = false; h.pausePanel.SetActive(false); });
        }
        UpdateTeamHealth();
    }

    BattleHeaderView header;

    void Update() => UpdateTeamHealth();

    /// <summary>Total health still standing on each side, for the bar at the top.</summary>
    void UpdateTeamHealth()
    {
        if (header == null) return;
        int a = 0, b = 0, aMax = 0, bMax = 0;
        foreach (var c in left) if (c != null) { a += Mathf.Max(0, c.Health.Current); aMax += c.Health.Max; }
        foreach (var c in right) if (c != null) { b += Mathf.Max(0, c.Health.Current); bMax += c.Health.Max; }
        header.SetTeamHealth(a, b, aMax, bMax);
        if (header.speedLabel != null && header.speedLabel.text != battle.SpeedText) header.speedLabel.text = battle.SpeedText;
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
        c.Skills.SetUnique(def.skills.unique);
        left.Add(c);
        borrowedNote = $"{def.displayName} Lv {loan.level}, lent by {loan.memberName}, fought with you.";
    }

    string playerXpLine;

    /// <summary>Who fought, their level, damage dealt and who fell: kept in the mail's battle reports.</summary>
    void FillReport(CustomBattle.Result res)
    {
        var progress = PlayerHeroes.Current;
        var enemyLevels = new List<CustomBattle.Unit>(custom.enemies ?? new List<CustomBattle.Unit>());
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

    void OnFightEnded()
    {
        var outcome = battle.LastOutcome;
        bool won = outcome == BattleManager.Outcome.LeftWon;
        if (custom != null)
        {
            var res = new CustomBattle.Result { won = won, neutral = !won && outcome != BattleManager.Outcome.RightWon, teamSize = left.Count, survivors = left.Count(c => !c.Health.IsDead) };
            res.stars = CustomBattle.Stars(won, res.survivors, res.teamSize);
            res.round = battle.Round;
            res.maxRounds = battle.MaxRounds;
            int enemyAlive = 0;
            for (int i = 0; i < right.Count; i++)
                if (right[i] != null && !right[i].Health.IsDead && !right[i].IsSummon) enemyAlive++;
            res.enemySurvivors = enemyAlive;
            for (int i = 0; i < right.Count && i < enemyStartHp.Count; i++)
                res.damage += Mathf.Max(0, enemyStartHp[i] - Mathf.Max(0, right[i].Health.Current));
            FillReport(res);
            Quests.Report(Quests.Battle);
            string xpLine = custom.kind == "ranked" || custom.kind == "unranked" ? null : PlayerXp.Fight(won);
            try { custom.onDone?.Invoke(res); }
            catch (System.Exception e) { Debug.LogException(e); }
            if (xpLine != null) (res.lines ??= new List<string>()).Add(xpLine);
            StartCoroutine(ShowCustomResult(res));
            return;
        }
        bool replay = levelIndex <= PlayerProgress.HighestCleared;     // checked before this clear is recorded
        rewards = LevelRewards.Grant(levelIndex, won, replay, teamHeroes);
        playerXpLine = PlayerXp.Fight(won);
        // campaign stars: win, no hero falls, a quick win (recorded before the clear, so a first clear counts as new)
        CampaignStars.Current.Record(levelIndex, won, left.All(c => !c.Health.IsDead), battle.Round);
        if (won && !replay) CampaignScreen.JustCleared = levelIndex;   // the map walks the hero on to the next level
        if (won) PlayerProgress.MarkCleared(levelIndex);
        if (won) Alliance.Service.ReportCampaignWin();
        Quests.Report(Quests.Battle);
        if (won) Quests.Report(Quests.Win);
        StartCoroutine(ShowResult(outcome));
    }


    BattleResultView NewResult()
    {
        if (resultPanel != null) Destroy(resultPanel);
        var r = Instantiate(UiScreens.Instance.battleResult, canvasRoot, false);
        r.name = "ResultPanel";
        UiKit.Stretch((RectTransform)r.transform);
        resultPanel = r.gameObject;
        if (header != null) header.gameObject.SetActive(false);   // the result screen has its own banner
        r.endNote.gameObject.SetActive(false);
        r.levelUps.gameObject.SetActive(false);
        return r;
    }

    /// <summary>Ribbon colour and words for the outcome.</summary>
    static void SetHead(BattleResultView r, string text, int kind)   // 0 win, 1 lose, 2 draw / neutral
    {
        r.head.text = text;
        r.ribbon.sprite = kind == 0 ? r.ribbonWin : kind == 1 ? r.ribbonLose : r.ribbonDraw;
    }

    /// <summary>A row per hero on your side: damage dealt (bar against the best), the MVP, and XP from this fight.</summary>
    void FillTeam(BattleResultView r, LevelRewards.Result gains)
    {
        foreach (Transform c in r.rows) Destroy(c.gameObject);
        int best = 0;
        foreach (var c in left) if (c != null && damageDealt.TryGetValue(c, out int d)) best = Mathf.Max(best, d);
        var progress = PlayerHeroes.Current;
        foreach (var c in left)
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
                row.xp.text = owned ? "" : "<color=#8A6A4C>borrowed</color>";
                row.levelBar.gameObject.SetActive(false);
            }
        }
    }

    IEnumerator ShowCustomResult(CustomBattle.Result res)
    {
        yield return new WaitForSecondsRealtime(1.2f);
        if (canvasRoot == null) yield break;
        var r = NewResult();
        if (custom.damageMode) SetHead(r, $"{res.damage:N0} DAMAGE", 2);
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
        r.primaryLabel.text = tutorial ? "Back to Town" : arena ? "Back to Arena" : ranked ? "Back to Ranked" : unranked ? "Back to Unranked" : "Back to Alliance";
        r.primary.onClick.AddListener(() =>
        {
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
        string R(string text) => $"<color=#B0442E>{text}</color>";
        void At(Component target, string text, System.Action tap, bool anywhere = false) =>
            onboarding.Show(text, () => target != null ? onboarding.RectOf((RectTransform)target.transform) : (Rect?)null, tap, anywhere);
        void Go(int next) { Onboarding.Step = next; RunOnboarding(); }
        var r = tutorialResult;
        switch (Onboarding.Step)
        {
            case Onboarding.BattleIntro:
                At(null, $"Battles are {R("automatic")}: your heroes fight on their own for up to {R($"{battle.MaxRounds} rounds")}.", () => Go(Onboarding.BattleSkills));
                break;
            case Onboarding.BattleSkills:
                At(null, $"Each skill {R("triggers by its chance")} and does its own work: hitting, healing, shielding or weakening.", () => Go(Onboarding.BattleHp));
                break;
            case Onboarding.BattleHp:
                At(null, $"If neither team is defeated after {battle.MaxRounds} rounds, the team with the {R("most HP left")} wins.", () => Go(Onboarding.SpeedUp));
                break;
            case Onboarding.SpeedUp:
                // during the fight the overlay only blocks: no pause, speed or back while Level 0 plays
                if (header == null || header.speed == null) { Onboarding.Step = Onboarding.Fighting; onboarding.Block(); break; }
                At(header.speed, $"Tap the {R("speed")} button to watch it faster. Here we go!",
                    () => { header.speed.onClick.Invoke(); Onboarding.Step = Onboarding.Fighting; onboarding.Block(); });
                break;
            case Onboarding.TapLog:
                if (r == null || !r.log.gameObject.activeSelf) { Go(Onboarding.BattleTown); break; }
                At(r.log, tutorialWon ? $"{R("Victory!")} Tap {R("Battle Log")} to see how it went." : $"Not this time. Tap {R("Battle Log")} to see how it went.",
                    () => { r.log.onClick.Invoke(); Go(Onboarding.LogInfo); });
                break;
            case Onboarding.LogInfo:
                At(logPanel != null ? logPanel.transform : null, $"The {R("battle log")} lists every attack, skill and effect, round by round: handy for working out why a fight went the way it did.",
                    () => Go(Onboarding.BattleTown), true);
                break;
            default:   // BattleTown
                if (r == null) { onboarding.Hide(); break; }
                At(r.primary, $"Tap {R("Back to Town")}.", () => { onboarding.Hide(); r.primary.onClick.Invoke(); });
                break;
        }
    }

    IEnumerator ShowResult(BattleManager.Outcome outcome)
    {
        yield return new WaitForSecondsRealtime(1.2f);
        if (canvasRoot == null) yield break;

        bool won = outcome == BattleManager.Outcome.LeftWon;
        var db = LevelDatabase.Instance;
        bool hasNext = won && db.Get(levelIndex + 1) != null;
        var r = NewResult();
        if (won) SetHead(r, "VICTORY", 0);
        else if (outcome == BattleManager.Outcome.RightWon) SetHead(r, "DEFEAT", 1);
        else SetHead(r, "DRAW", 2);

        // stars from this fight: win, no hero fell, a quick win
        int stars = 0;
        if (won)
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
            r.coinValue.text = rewards.coins.ToString("N0");
            r.xpTile.SetActive(rewards.heroes.Count > 0);
            r.xpValue.text = "+" + rewards.xp;
            if (r.gemTile != null) { r.gemTile.SetActive(rewards.gems > 0); r.gemValue.text = rewards.gems.ToString("N0"); }
            var lines = new List<string>();
            if (!won) lines.Add("No coins on a loss · heroes still get 25% XP");
            else lines.Add(rewards.replay ? "Replay: 50% coins" : "First clear bonus included · replays give 50% coins");
            if (rewards.heroes.Count > 0) lines.Add($"+{rewards.xp} XP for each hero you own");
            if (playerXpLine != null) lines.Add(playerXpLine);
            if (borrowedNote != null) lines.Add(borrowedNote);
            foreach (var g in rewards.heroes) if (g.atCap) lines.Add($"<color=#B04A3A>{g.hero.displayName} is at max level: star up</color>");
            r.rewards.text = string.Join("\n", lines);
        }
        if (won && !hasNext)
        {
            r.endNote.gameObject.SetActive(true);
            r.endNote.text = "That was the last level so far.";
        }

        r.town.onClick.AddListener(() =>
        {
            if (hasNext) PlayerProgress.SelectedLevel = levelIndex + 1;    // the Campaign button in the Town goes on to the next level
            GoHome();
        });
        if (hasNext)
        {
            r.primaryLabel.text = "Next Stage";
            r.primary.onClick.AddListener(() => { PlayerProgress.SelectedLevel = levelIndex + 1; SceneTransition.Load(GameScenes.Battle); });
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

    /// <summary>Back to the Town on its plain view: the campaign map isn't reopened.</summary>
    static void GoHome()
    {
        CampaignScreen.ReopenArea = -1;
        SceneTransition.Load(GameScenes.Town);
    }

    /// <summary>
    /// Battle Log: the battle's turn-by-turn log takes the team panel's place (same size, dark plate, the parchment fonts);
    /// the button flips back to the team. Rewards and the other buttons stay.
    /// </summary>
    void SetupLog(BattleResultView r)
    {
        if (logPanel == null) { r.log.gameObject.SetActive(false); return; }
        var team = (RectTransform)r.rows.parent;
        bool styled = false;
        r.log.onClick.AddListener(() =>
        {
            bool open = !logPanel.activeSelf;
            if (open && !styled) { DockLog(r, team); styled = true; }
            logPanel.SetActive(open);
            team.gameObject.SetActive(!open);
            r.logLabel.text = open ? "Team" : "Battle Log";
        });
    }

    /// <summary>Moves the log panel into the result screen over the team panel's rect and restyles it to match.</summary>
    void DockLog(BattleResultView r, RectTransform team)
    {
        var rt = (RectTransform)logPanel.transform;
        rt.SetParent(team.parent, false);
        rt.SetSiblingIndex(team.GetSiblingIndex() + 1);
        rt.anchorMin = team.anchorMin; rt.anchorMax = team.anchorMax; rt.pivot = team.pivot;
        rt.offsetMin = team.offsetMin; rt.offsetMax = team.offsetMax;

        var teamBg = team.GetComponent<Image>();
        var bg = logPanel.GetComponent<Image>();
        if (bg != null && teamBg != null)
        {
            bg.sprite = teamBg.sprite;
            bg.type = teamBg.type;
            bg.pixelsPerUnitMultiplier = teamBg.pixelsPerUnitMultiplier;
            bg.color = new Color(0.18f, 0.13f, 0.094f, 1f);   // dark plate: the log's coloured names stay readable
        }
        var header = logPanel.transform.Find("Header") is Transform h ? h.GetComponent<TMP_Text>() : null;
        if (header != null)
        {
            header.font = r.primaryLabel.font;
            header.fontSharedMaterial = r.primaryLabel.fontSharedMaterial;
            header.fontSize = 34;
            header.text = "BATTLE LOG";
            header.color = Color.white;
            var hr = header.rectTransform;
            hr.offsetMin = new Vector2(28f, -60f); hr.offsetMax = new Vector2(-28f, -14f);
        }
        var clear = logPanel.transform.Find("ClearButton");
        if (clear != null) clear.gameObject.SetActive(false);
        var scroll = logPanel.transform.Find("Scroll") as RectTransform;
        if (scroll != null)
        {
            scroll.offsetMin = new Vector2(24f, 20f); scroll.offsetMax = new Vector2(-20f, -70f);
            var bar = scroll.GetComponentInChildren<Scrollbar>(true);
            if (bar != null)
            {
                if (bar.TryGetComponent<Image>(out var track)) track.color = new Color(1f, 1f, 1f, 0.08f);
                if (bar.handleRect != null && bar.handleRect.TryGetComponent<Image>(out var handle)) handle.color = new Color(0.96f, 0.65f, 0.14f);
            }
        }
        foreach (var t in logPanel.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t == header) continue;
            t.font = r.subtitle.font;
            t.fontSharedMaterial = r.subtitle.font.material;
            t.fontSize = 24;
            t.lineSpacing = 6f;
        }
    }
}
