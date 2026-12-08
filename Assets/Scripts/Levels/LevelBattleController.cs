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
    [SerializeField] float frontX = 2.7f;
    [SerializeField] float columnSpacing = 1.95f;
    [Tooltip("Height of the top lane's feet; the other lanes go down from here.")]
    [SerializeField] float topLaneY = -0.5f;
    [SerializeField] float laneSpacing = 1.0f;
    [Tooltip("Upper lanes sit a bit further out, for depth.")]
    [SerializeField] float laneSkew = 0.25f;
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
    UiKit ui;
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

        var lineup = PlayerLineup.Load();
        if (lineup.entries.Count == 0) lineup = PlayerLineup.Default();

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
        if (custom != null && custom.damageMode) battle.ShowBanner = false;
        battle.Targeting = BattleManager.TargetRule.FrontLine;
        battle.FightEnded += OnFightEnded;

        ui = new UiKit(UiTheme.Instance);
        BuildHeader();
        if (canvasRoot != null) SafeAreaLayout.Apply((RectTransform)canvasRoot.GetComponentInParent<Canvas>().rootCanvas.transform);   // header and battle HUD clear of notches
        StartCoroutine(StartFight());
    }

    void OnDestroy()
    {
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

    IEnumerator StartFight()
    {
        yield return null;          // after BattleManager.Start, which shows the FIGHT-button hint of the test scenes
        battle.ClearStatus();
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
        c.GridCell = cell;
        c.Row = cell.x == 0 ? FormationRow.Front : FormationRow.Back;
        c.RecordHome();
        return c;
    }

    // ------------------------------------------------------------------ UI

    void BuildHeader()
    {
        if (canvasRoot == null) return;
        var bar = UiKit.Make("LevelHeader", canvasRoot);
        UiKit.Place(bar, 24, 20, 470, 70);
        var row = UiKit.Row(bar, 70);
        UiKit.Stretch(row);
        var back = ui.Btn(row, "< TOWN", ui.Violet, () => { if (custom != null) CustomBattle.ReturnToAlliance = true; SceneManager.LoadScene(GameScenes.Town); }, 60, 22);
        UiKit.Width(back.gameObject, 150);
        var title = ui.Text(row, $"<color=#ffd84a>{(custom != null ? custom.title : level.DisplayName)}</color>", 32, Color.white, TextAlignmentOptions.Left, true);
        UiKit.Flex(title.gameObject);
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

    void OnFightEnded()
    {
        var outcome = battle.LastOutcome;
        bool won = outcome == BattleManager.Outcome.LeftWon;
        if (custom != null)
        {
            var res = new CustomBattle.Result { won = won, teamSize = left.Count, survivors = left.Count(c => !c.Health.IsDead) };
            res.stars = CustomBattle.Stars(won, res.survivors, res.teamSize);
            for (int i = 0; i < right.Count && i < enemyStartHp.Count; i++)
                res.damage += Mathf.Max(0, enemyStartHp[i] - Mathf.Max(0, right[i].Health.Current));
            try { custom.onDone?.Invoke(res); }
            catch (System.Exception e) { Debug.LogException(e); }
            StartCoroutine(ShowCustomResult(res));
            return;
        }
        bool replay = levelIndex <= PlayerProgress.HighestCleared;     // checked before this clear is recorded
        rewards = LevelRewards.Grant(levelIndex, won, replay, teamHeroes);
        if (won) PlayerProgress.MarkCleared(levelIndex);
        if (won) Alliance.Service.ReportCampaignWin();
        StartCoroutine(ShowResult(outcome));
    }

    IEnumerator ShowCustomResult(CustomBattle.Result res)
    {
        yield return new WaitForSecondsRealtime(1.2f);
        if (canvasRoot == null) yield break;
        var panel = UiKit.Make("ResultPanel", canvasRoot);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
        panel.pivot = new Vector2(0.5f, 0f);
        panel.anchoredPosition = new Vector2(0, 40);
        panel.sizeDelta = new Vector2(760, 190 + res.lines.Count * 34);
        UiKit.Img(panel, ui.Panel, Color.white);
        resultPanel = panel.gameObject;
        var col = UiKit.Column(panel, 10);
        UiKit.Stretch(col, 26, 18, 26, 20);
        string head = custom.damageMode
            ? $"<color=#ffb37a>{res.damage:N0} DAMAGE</color>"
            : res.won ? $"<color=#8dff9a>VICTORY</color>{(custom.kind == "war" || custom.kind == "temple" ? $"  <color=#ffd84a>{res.stars}/3 STARS</color>" : "")}"
            : "<color=#ff7a7a>DEFEAT</color>";
        var t = ui.Text(col, $"{head}  <size=70%><color=#d8d2f0>{custom.title}</color></size>", 40, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Height(t.rectTransform, 56);
        foreach (var line in res.lines)
        {
            var l = ui.Text(col, line, 22, new Color(0.9f, 0.88f, 1f), TextAlignmentOptions.Center, true);
            UiKit.Height(l.rectTransform, 30);
        }
        var row = UiKit.Row(col, 76, 14);
        UiKit.Flex(ui.Btn(row, "BACK TO ALLIANCE", ui.Orange, () => { CustomBattle.ReturnToAlliance = true; SceneManager.LoadScene(GameScenes.Town); }, 76, 26).gameObject);
    }

    IEnumerator ShowResult(BattleManager.Outcome outcome)
    {
        yield return new WaitForSecondsRealtime(1.2f);
        if (canvasRoot == null) yield break;
        if (resultPanel != null) Destroy(resultPanel);

        bool won = outcome == BattleManager.Outcome.LeftWon;
        var db = LevelDatabase.Instance;
        bool hasNext = won && db.Get(levelIndex + 1) != null;

        var panel = UiKit.Make("ResultPanel", canvasRoot);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
        panel.pivot = new Vector2(0.5f, 0f);
        panel.anchoredPosition = new Vector2(0, 40);                       // at the bottom; moves above the log when it is open
        panel.sizeDelta = new Vector2(760, (won && !hasNext ? 220 : 190) + 66 + 80);
        UiKit.Img(panel, ui.Panel, Color.white);
        resultPanel = panel.gameObject;

        var col = UiKit.Column(panel, 10);
        UiKit.Stretch(col, 26, 18, 26, 20);
        string head = won ? "<color=#8dff9a>VICTORY</color>" : outcome == BattleManager.Outcome.RightWon ? "<color=#ff7a7a>DEFEAT</color>" : "<color=#ffe27a>DRAW</color>";
        var t = ui.Text(col, $"{head}  <size=70%><color=#d8d2f0>{level.DisplayName}</color></size>", 40, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Height(t.rectTransform, 56);

        // rewards: coins and each hero's XP / level-ups
        if (rewards != null)
        {
            string coins = rewards.coins > 0
                ? $"<color=#ffd27a>+{rewards.coins} coins</color>{(rewards.replay ? " <size=80%><color=#9aa4b5>(replay: 50%)</color></size>" : " <size=80%><color=#9aa4b5>(first clear)</color></size>")}"
                : "<color=#9aa4b5>No coins</color>";
            string xp = rewards.heroes.Count > 0
                ? $"<color=#8dff9a>+{rewards.xp} XP</color> each{(rewards.won ? "" : " <size=80%><color=#9aa4b5>(25% on a loss)</color></size>")}"
                : "<color=#9aa4b5>No XP (no heroes you own in the team)</color>";
            var line1 = ui.Text(col, coins + "    " + xp, 24, Color.white, TextAlignmentOptions.Center, true);
            UiKit.Height(line1.rectTransform, 32);
            var ups = new System.Text.StringBuilder();
            if (borrowedNote != null) ups.Append(borrowedNote + "   ");
            foreach (var g in rewards.heroes)
            {
                if (ups.Length > 0) ups.Append("   ");
                ups.Append(g.levelsGained > 0
                    ? $"<color=#ffe27a>{g.hero.displayName} Lv {g.level}!</color>"
                    : $"{g.hero.displayName} Lv {g.level}{(g.atCap ? " <color=#ff9a9a>(max: star up)</color>" : "")}");
            }
            var line2 = ui.Text(col, ups.ToString(), 18, new Color(0.85f, 0.82f, 0.95f), TextAlignmentOptions.Center);
            line2.enableAutoSizing = true;
            line2.fontSizeMin = 12;
            line2.fontSizeMax = 18;
            UiKit.Height(line2.rectTransform, 40);
        }

        var row = UiKit.Row(col, 76, 14);
        if (hasNext)
            UiKit.Flex(ui.Btn(row, "NEXT LEVEL", ui.Orange, () => { PlayerProgress.SelectedLevel = levelIndex + 1; SceneManager.LoadScene(GameScenes.Battle); }, 76, 26).gameObject);
        UiKit.Flex(ui.Btn(row, "RETRY", ui.Green, () => SceneManager.LoadScene(GameScenes.Battle), 76, 26).gameObject);
        UiKit.Flex(ui.Btn(row, "TOWN", ui.Violet, () =>
        {
            if (hasNext && won) PlayerProgress.SelectedLevel = levelIndex + 1;    // FIGHT in the Town goes on to the next level
            SceneManager.LoadScene(GameScenes.Town);
        }, 76, 26).gameObject);
        if (won && !hasNext)
        {
            var end = ui.Text(col, "<color=#9aa4b5>That was the last level so far.</color>", 20, Color.white, TextAlignmentOptions.Center);
            UiKit.Height(end.rectTransform, 24);
        }

        if (logPanel != null)
        {
            var logRow = UiKit.Row(col, 56, 14);
            var logBtn = ui.Btn(logRow, "", ui.Violet, null, 56, 22);
            UiKit.Width(logBtn.gameObject, 320);
            var logLabel = logBtn.GetComponentInChildren<TMP_Text>();
            void SetLabel() => logLabel.text = logPanel.activeSelf ? "HIDE BATTLE LOG" : "VIEW BATTLE LOG";
            logBtn.onClick.AddListener(() =>
            {
                logPanel.SetActive(!logPanel.activeSelf);
                panel.anchoredPosition = new Vector2(0, logPanel.activeSelf ? 300 : 40);
                SetLabel();
            });
            SetLabel();
        }
    }
}
