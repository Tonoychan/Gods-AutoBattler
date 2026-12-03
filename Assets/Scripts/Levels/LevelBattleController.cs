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
    LevelDefinition level;
    int levelIndex;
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
        levelIndex = Mathf.Clamp(PlayerProgress.SelectedLevel, 0, db.Count - 1);
        level = db.Get(levelIndex);

        var lineup = PlayerLineup.Load();
        if (lineup.entries.Count == 0) lineup = PlayerLineup.Default();

        foreach (var e in lineup.entries)
        {
            var def = cat.Hero(e.hero);
            if (def == null) continue;
            var c = Spawn(def, e.cell, true);
            c.Skills.SetUnique(def.skills.unique);
            for (int i = 0; i < SkillLoadout.EquipSlotCount; i++) c.Skills.Equip(i, cat.Skill(e.GetEquipped(i)));
            left.Add(c);
        }
        foreach (var u in level.enemies.Where(u => u != null && u.hero != null).Take(FormationGrid.MaxUnits))
        {
            var c = Spawn(u.hero, u.cell, false);
            if (u.customStats) c.Hero.Initialize(u.hero, u.stats, u.maxHealth);
            c.Skills.SetUnique(u.useUnique ? u.hero.skills.unique : null);
            for (int i = 0; i < SkillLoadout.EquipSlotCount; i++) c.Skills.Equip(i, u.GetEquipped(i));
            right.Add(c);
        }

        battle.SetTeams(left, right);
        battle.SetTeamNames("Your team", level.DisplayName);
        battle.MaxRounds = level.maxRounds;
        battle.DecideByHealth = true;
        battle.Targeting = BattleManager.TargetRule.FrontLine;
        battle.FightEnded += OnFightEnded;

        ui = new UiKit(UiTheme.Instance);
        BuildHeader();
        StartCoroutine(StartFight());
    }

    void OnDestroy()
    {
        if (battle != null) battle.FightEnded -= OnFightEnded;
    }

    IEnumerator StartFight()
    {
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
        var back = ui.Btn(row, "LINEUP", ui.Violet, () => SceneManager.LoadScene(GameScenes.Lineup), 60, 22);
        UiKit.Width(back.gameObject, 150);
        var title = ui.Text(row, $"<color=#ffd84a>{level.DisplayName}</color>", 32, Color.white, TextAlignmentOptions.Left, true);
        UiKit.Flex(title.gameObject);
    }

    void OnFightEnded()
    {
        var outcome = battle.LastOutcome;
        if (outcome == BattleManager.Outcome.LeftWon) PlayerProgress.MarkCleared(levelIndex);
        StartCoroutine(ShowResult(outcome));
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
        panel.sizeDelta = new Vector2(760, (won && !hasNext ? 220 : 190) + 66);
        UiKit.Img(panel, ui.Panel, Color.white);
        resultPanel = panel.gameObject;

        var col = UiKit.Column(panel, 10);
        UiKit.Stretch(col, 26, 18, 26, 20);
        string head = won ? "<color=#8dff9a>VICTORY</color>" : outcome == BattleManager.Outcome.RightWon ? "<color=#ff7a7a>DEFEAT</color>" : "<color=#ffe27a>DRAW</color>";
        var t = ui.Text(col, $"{head}  <size=70%><color=#d8d2f0>{level.DisplayName}</color></size>", 40, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Height(t.rectTransform, 56);

        var row = UiKit.Row(col, 76, 14);
        if (hasNext)
            UiKit.Flex(ui.Btn(row, "NEXT LEVEL", ui.Orange, () => { PlayerProgress.SelectedLevel = levelIndex + 1; SceneManager.LoadScene(GameScenes.Battle); }, 76, 26).gameObject);
        UiKit.Flex(ui.Btn(row, "RETRY", ui.Green, () => SceneManager.LoadScene(GameScenes.Battle), 76, 26).gameObject);
        UiKit.Flex(ui.Btn(row, "LINEUP", ui.Violet, () =>
        {
            if (hasNext) PlayerProgress.SelectedLevel = levelIndex + 1;    // the lineup screen opens on the next level
            SceneManager.LoadScene(GameScenes.Lineup);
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
