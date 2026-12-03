using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The Lineup scene: place up to 5 heroes on your 4x4 grid (front column nearest the enemy, on the right),
/// give each up to two equip skills (each skill once per team), pick an unlocked level, see the enemy
/// formation, and start the battle. The lineup is saved on the device.
///
/// Tap a hero in the roster, then a cell to place it. Tap a placed hero to see / change its skills;
/// then tap an empty cell to move it there. Tapping a hero already in a cell (with one held from the roster) replaces it.
/// </summary>
public class LineupController : MonoBehaviour
{
    [SerializeField] RectTransform canvasRoot;

    const float Cell = 148, Gap = 10, EnemyCell = 98, EnemyGap = 8;
    static readonly Color CellEmpty = new Color(0.32f, 0.24f, 0.55f, 0.85f);
    static readonly Color CellTarget = new Color(0.35f, 0.75f, 0.45f, 0.9f);
    static readonly Color CellSelected = new Color(1f, 0.82f, 0.3f, 1f);
    static readonly Color CellFilled = new Color(0.55f, 0.45f, 0.85f, 1f);

    UiKit ui;
    GameCatalog cat;
    LevelDatabase db;
    PlayerLineup lineup;
    int levelIndex;

    HeroDefinition held;              // picked in the roster, waiting for a cell
    Vector2Int? selected;             // a placed hero
    EnemyUnit inspectedEnemy;         // an enemy shown in the details panel
    int pickingSlot = -1;
    SkillType filter = SkillType.None;

    class CellView { public Image bg, portrait; public TMP_Text name; }
    readonly Dictionary<Vector2Int, CellView> cells = new Dictionary<Vector2Int, CellView>();
    readonly Dictionary<Vector2Int, CellView> enemyCells = new Dictionary<Vector2Int, CellView>();
    readonly Dictionary<HeroDefinition, (Image bg, TMP_Text tag)> rosterCards = new Dictionary<HeroDefinition, (Image, TMP_Text)>();

    TMP_Text levelLabel, countLabel, toast, enemyHeader, detailsTitle, detailsBody;
    Image detailsPortrait;
    Button battleButton, removeButton;
    readonly Button[] slotButtons = new Button[SkillLoadout.EquipSlotCount];
    readonly TMP_Text[] slotLabels = new TMP_Text[SkillLoadout.EquipSlotCount];
    GameObject slotsRow, picker;
    TMP_Text pickerTitle;
    RectTransform pickerContent;
    readonly List<(SkillType type, Image img)> tabs = new List<(SkillType, Image)>();
    float toastUntil;

    void Start()
    {
        cat = GameCatalog.Instance;
        db = LevelDatabase.Instance;
        if (cat == null || db == null || db.Count == 0) { Debug.LogError("LineupController: no game catalog or levels (Tools > Levels > Level Editor)."); return; }
        if (canvasRoot == null) canvasRoot = (RectTransform)FindFirstObjectByType<Canvas>().transform;
        ui = new UiKit(UiTheme.Instance);
        lineup = PlayerLineup.Load();
        levelIndex = Mathf.Clamp(PlayerProgress.SelectedLevel, 0, Mathf.Min(PlayerProgress.HighestUnlocked, db.Count - 1));

        BuildTopBar();
        BuildPlayerGrid();
        BuildDetails();
        BuildEnemyGrid();
        BuildRoster();
        BuildPicker();
        Refresh();
    }

    void Update()
    {
        if (toast != null && toast.text.Length > 0 && Time.unscaledTime > toastUntil) toast.text = "";
    }

    void Toast(string msg)
    {
        toast.text = msg;
        toastUntil = Time.unscaledTime + 2.5f;
    }

    // ================================================================ layout

    void BuildTopBar()
    {
        var bar = UiKit.Make("TopBar", canvasRoot);
        UiKit.Place(bar, 30, 18, 1860, 96);
        UiKit.Img(bar, ui.Panel, Color.white);
        var row = UiKit.Row(bar, 96, 14);
        UiKit.Stretch(row, 26, 12, 22, 12);

        var title = ui.Text(row, "LINEUP", 44, UiKit.Gold, TextAlignmentOptions.Left, true);
        UiKit.Width(title.gameObject, 220);
        UiKit.Width(ui.Btn(row, "<", ui.Violet, () => ChangeLevel(-1), 64, 28).gameObject, 64);
        levelLabel = ui.Text(row, "", 28, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Width(levelLabel.gameObject, 520);
        UiKit.Width(ui.Btn(row, ">", ui.Violet, () => ChangeLevel(1), 64, 28).gameObject, 64);
        toast = ui.Text(row, "", 20, new Color(1f, 0.8f, 0.5f), TextAlignmentOptions.Center);
        UiKit.Flex(toast.gameObject);
        countLabel = ui.Text(row, "", 26, Color.white, TextAlignmentOptions.Right);
        UiKit.Width(countLabel.gameObject, 150);
        battleButton = ui.Btn(row, "BATTLE!", ui.Orange, StartBattle, 70, 30);
        UiKit.Width(battleButton.gameObject, 230);
    }

    void BuildPlayerGrid()
    {
        var panel = UiKit.Make("PlayerGrid", canvasRoot);
        UiKit.Place(panel, 30, 130, 700, 720);
        UiKit.Img(panel, ui.Panel, Color.white);
        var head = ui.Text(panel, "YOUR FORMATION  <size=75%><color=#9aa4b5>front line →</color></size>", 22, UiKit.HeaderColor, TextAlignmentOptions.Left);
        UiKit.Place(head.rectTransform, 30, 20, 640, 34);

        for (int lane = 0; lane < FormationGrid.Rows; lane++)
            for (int col = 0; col < FormationGrid.Columns; col++)
            {
                var cell = new Vector2Int(col, lane);
                int shown = FormationGrid.Columns - 1 - col;          // the front column is on the right, facing the enemy
                cells[cell] = MakeCell(panel, 35 + shown * (Cell + Gap), 66 + lane * (Cell + Gap), Cell, cell, () => OnCellClicked(cell), 18);
            }
    }

    void BuildEnemyGrid()
    {
        var panel = UiKit.Make("EnemyGrid", canvasRoot);
        UiKit.Place(panel, 1400, 130, 490, 720);
        UiKit.Img(panel, ui.Panel, Color.white);
        enemyHeader = ui.Text(panel, "", 22, UiKit.HeaderColor, TextAlignmentOptions.Left);
        UiKit.Place(enemyHeader.rectTransform, 30, 20, 440, 34);

        for (int lane = 0; lane < FormationGrid.Rows; lane++)
            for (int col = 0; col < FormationGrid.Columns; col++)
            {
                var cell = new Vector2Int(col, lane);
                enemyCells[cell] = MakeCell(panel, 30 + col * (EnemyCell + EnemyGap), 66 + lane * (EnemyCell + EnemyGap), EnemyCell, cell,
                                            () => OnEnemyClicked(cell), 14);
            }
        var hint = ui.Text(panel, "<color=#9aa4b5>← their front line\nTap an enemy to see it.</color>", 18, Color.white, TextAlignmentOptions.TopLeft);
        UiKit.Place(hint.rectTransform, 30, 500, 440, 60);
    }

    CellView MakeCell(RectTransform parent, float x, float y, float size, Vector2Int cell, UnityEngine.Events.UnityAction onClick, float font)
    {
        var rt = UiKit.Make("Cell " + FormationGrid.CellName(cell), parent);
        UiKit.Place(rt, x, y, size, size);
        var v = new CellView { bg = UiKit.Img(rt, ui.Violet, CellEmpty) };
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = v.bg;
        b.onClick.AddListener(onClick);
        var pr = UiKit.Make("Portrait", rt);
        UiKit.Stretch(pr, 6, 4, 6, font + 8);
        v.portrait = pr.gameObject.AddComponent<Image>();
        v.portrait.preserveAspect = true;
        v.portrait.raycastTarget = false;
        v.name = ui.Text(rt, "", font, Color.white, TextAlignmentOptions.Bottom);
        UiKit.Stretch(v.name.rectTransform, 2, 0, 2, 4);
        var label = ui.Text(rt, FormationGrid.CellName(cell), font * 0.8f, new Color(1, 1, 1, 0.35f), TextAlignmentOptions.TopLeft);
        UiKit.Stretch(label.rectTransform, 8, 4, 4, 4);
        return v;
    }

    void BuildDetails()
    {
        var panel = UiKit.Make("Details", canvasRoot);
        UiKit.Place(panel, 750, 130, 630, 720);
        UiKit.Img(panel, ui.Panel, Color.white);
        var col = UiKit.Column(panel, 10);
        UiKit.Stretch(col, 30, 24, 30, 24);

        var top = UiKit.Row(col, 150, 16);
        var pr = UiKit.Make("Portrait", top);
        UiKit.Width(pr.gameObject, 130);
        detailsPortrait = pr.gameObject.AddComponent<Image>();
        detailsPortrait.preserveAspect = true;
        detailsPortrait.raycastTarget = false;
        detailsTitle = ui.Text(top, "", 34, Color.white, TextAlignmentOptions.Left, true);
        detailsTitle.textWrappingMode = TextWrappingModes.Normal;
        UiKit.Flex(detailsTitle.gameObject);

        detailsBody = ui.Text(col, "", 20, new Color(0.9f, 0.87f, 1f), TextAlignmentOptions.TopLeft);
        detailsBody.textWrappingMode = TextWrappingModes.Normal;
        var le = UiKit.Layout(detailsBody.gameObject);
        le.flexibleHeight = 1;
        le.minHeight = 120;

        var slots = UiKit.Column(col, 8);
        slotsRow = slots.gameObject;
        ui.Header(slots, "EQUIP SKILLS");
        for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
        {
            int slot = i;
            var row = UiKit.Row(slots, 64);
            slotButtons[i] = ui.Btn(row, "", ui.Violet, () => OpenPicker(slot), 64, 20);
            UiKit.Flex(slotButtons[i].gameObject);
            slotLabels[i] = slotButtons[i].GetComponentInChildren<TMP_Text>();
            UiKit.Width(ui.Btn(row, "X", ui.Violet, () => SetSkill(slot, null), 64, 24).gameObject, 64);
        }
        removeButton = ui.Btn(col, "REMOVE FROM LINEUP", ui.Violet, RemoveSelected, 56, 20);
    }

    void BuildRoster()
    {
        var panel = UiKit.Make("Roster", canvasRoot);
        UiKit.Place(panel, 30, 866, 1860, 200);
        UiKit.Img(panel, ui.Panel, Color.white);
        var area = UiKit.Make("Area", panel);
        UiKit.Stretch(area, 20, 16, 20, 14);
        var content = UiKit.ScrollArea(area, true, out _);
        var h = content.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 10;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        foreach (var hero in cat.heroes.Where(x => x != null))
        {
            var def = hero;
            var card = UiKit.Make("Card " + def.name, content);
            UiKit.Width(card.gameObject, 132);
            var bg = UiKit.Img(card, ui.Violet, CellEmpty);
            var b = card.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => OnRosterClicked(def));
            var pr = UiKit.Make("Portrait", card);
            UiKit.Stretch(pr, 8, 22, 8, 34);
            var img = pr.gameObject.AddComponent<Image>();
            img.sprite = def.PreviewSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var name = ui.Text(card, def.displayName, 17, Color.white, TextAlignmentOptions.Bottom);
            UiKit.Stretch(name.rectTransform, 2, 0, 2, 8);
            var tag = ui.Text(card, "", 15, new Color(0.55f, 1f, 0.6f), TextAlignmentOptions.TopRight);
            UiKit.Stretch(tag.rectTransform, 4, 4, 8, 4);
            rosterCards[def] = (bg, tag);
        }
    }

    void BuildPicker()
    {
        var win = ui.Popup(canvasRoot, "SkillPicker", new Vector2(1240, 900), ClosePicker, out picker);
        var col = UiKit.Column(win, 12);
        UiKit.Stretch(col, 34, 30, 34, 30);
        var top = UiKit.Row(col, 56);
        pickerTitle = ui.Text(top, "", 34, UiKit.Gold, TextAlignmentOptions.Left, true);
        UiKit.Flex(pickerTitle.gameObject);
        UiKit.Width(ui.Btn(top, "None", ui.Violet, () => Choose(null), 56, 22).gameObject, 130);
        UiKit.Width(ui.Btn(top, "X", ui.Orange, ClosePicker, 56, 26).gameObject, 70);

        var tabRow = UiKit.Row(col, 52);
        foreach (var t in new[] { SkillType.None, SkillType.Assault, SkillType.Active, SkillType.Passive, SkillType.Command })
        {
            var type = t;
            int n = t == SkillType.None ? cat.equipSkills.Count : cat.equipSkills.Count(s => s != null && s.type == t);
            var b = ui.Btn(tabRow, (t == SkillType.None ? "ALL" : t.ToString().ToUpper()) + $" <size=70%>({n})</size>", ui.Violet,
                           () => { filter = type; Populate(); }, 52, 20);
            UiKit.Flex(b.gameObject);
            tabs.Add((type, b.GetComponent<Image>()));
        }
        var area = UiKit.Make("Area", col);
        UiKit.Layout(area.gameObject).flexibleHeight = 1;
        pickerContent = UiKit.ScrollArea(area, false, out _);
        var grid = pickerContent.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(576, 104);
        grid.spacing = new Vector2(12, 10);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        pickerContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        picker.SetActive(false);
    }

    // ================================================================ interaction

    LevelDefinition Level => db.Get(levelIndex);
    LineupEntry Selected => selected.HasValue ? lineup.At(selected.Value) : null;

    void ChangeLevel(int step)
    {
        int max = Mathf.Min(PlayerProgress.HighestUnlocked, db.Count - 1);
        int next = levelIndex + step;
        if (next < 0 || next > max)
        {
            if (next > max && next < db.Count) Toast($"Clear {Level.Id} to unlock the next level");
            return;
        }
        levelIndex = next;
        PlayerProgress.SelectedLevel = levelIndex;
        inspectedEnemy = null;
        Refresh();
    }

    void OnRosterClicked(HeroDefinition def)
    {
        inspectedEnemy = null;
        var placed = lineup.Of(def.name);
        if (placed != null) { held = null; selected = placed.cell; Refresh(); return; }
        held = held == def ? null : def;
        selected = null;
        if (held != null) Toast($"Tap a cell to place {def.displayName}");
        Refresh();
    }

    void OnCellClicked(Vector2Int cell)
    {
        inspectedEnemy = null;
        var occupant = lineup.At(cell);
        if (held != null)
        {
            if (occupant == null && lineup.IsFull) { Toast($"At most {FormationGrid.MaxUnits} heroes. Remove one first."); return; }
            if (occupant != null) lineup.entries.Remove(occupant);      // replaced: back to the roster
            lineup.entries.Add(new LineupEntry { hero = held.name, cell = cell });
            held = null;
            selected = cell;
            Save();
            return;
        }
        if (occupant == null && Selected != null)
        {
            Selected.cell = cell;                                       // move the selected hero to the empty cell
            selected = cell;
            Save();
            return;
        }
        selected = occupant != null && selected != cell ? cell : (Vector2Int?)null;
        Refresh();
    }

    void OnEnemyClicked(Vector2Int cell)
    {
        var e = Level.At(cell);
        if (e == null || e.hero == null) return;
        inspectedEnemy = inspectedEnemy == e ? null : e;
        selected = null;
        held = null;
        Refresh();
    }

    void RemoveSelected()
    {
        var s = Selected;
        if (s == null) return;
        lineup.entries.Remove(s);
        selected = null;
        Save();
    }

    void SetSkill(int slot, SkillDefinition skill)
    {
        var s = Selected;
        if (s == null) return;
        if (skill != null)
        {
            // each equip skill once per team: take it from whoever had it
            var owner = lineup.WithSkill(skill.name);
            if (owner != null)
                for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
                    if (owner.GetEquipped(i) == skill.name) owner.SetEquipped(i, owner == s ? s.GetEquipped(slot) : null);
            if (owner != null && owner != s) Toast($"{skill.DisplayName} moved from {HeroName(owner)}");
        }
        s.SetEquipped(slot, skill != null ? skill.name : null);
        Save();
    }

    void Save()
    {
        lineup.Save();
        Refresh();
    }

    void StartBattle()
    {
        if (lineup.entries.Count == 0) { Toast("Place at least one hero"); return; }
        lineup.Save();
        PlayerProgress.SelectedLevel = levelIndex;
        SceneManager.LoadScene(GameScenes.Battle);
    }

    // ================================================================ skill picker

    void OpenPicker(int slot)
    {
        if (Selected == null) return;
        pickingSlot = slot;
        pickerTitle.text = $"{HeroName(Selected)} · equip slot {slot + 1}";
        picker.SetActive(true);
        picker.transform.SetAsLastSibling();
        Populate();
    }

    void ClosePicker()
    {
        pickingSlot = -1;
        if (picker != null) picker.SetActive(false);
    }

    void Choose(SkillDefinition s)
    {
        if (pickingSlot >= 0) SetSkill(pickingSlot, s);
        ClosePicker();
    }

    void Populate()
    {
        foreach (var (type, img) in tabs) img.color = type == filter ? Color.white : new Color(0.62f, 0.6f, 0.75f);
        for (int i = pickerContent.childCount - 1; i >= 0; i--) Destroy(pickerContent.GetChild(i).gameObject);
        var me = Selected;
        foreach (var s in cat.equipSkills.Where(s => s != null && (filter == SkillType.None || s.type == filter)))
        {
            var skill = s;
            var owner = lineup.WithSkill(s.name);
            bool here = me != null && me.GetEquipped(pickingSlot) == s.name;
            string tag = here ? "  <size=70%><color=#8dff9a>EQUIPPED</color></size>"
                       : owner == me && owner != null ? "  <size=70%><color=#ffe27a>OTHER SLOT</color></size>"
                       : owner != null ? $"  <size=70%><color=#ffb347>USED BY {HeroName(owner).ToUpper()}</color></size>" : "";
            string label = $"<color=#{UiKit.Hex(s.color)}><b>{s.DisplayName}</b></color>  <size=65%><color=#{UiKit.Hex(FightTestController.TypeColor(s.type))}>{s.type.ToString().ToUpper()}</color></size>{tag}\n" +
                           $"<size=72%><color=#e6dcff>{s.description}</color></size>";
            var b = ui.Btn(pickerContent, label, here ? ui.Green : ui.Violet, () => Choose(skill), 104, 22);
            var t = b.GetComponentInChildren<TMP_Text>();
            t.alignment = TextAlignmentOptions.MidlineLeft;
            t.margin = new Vector4(22, 6, 18, 8);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.lineSpacing = -8;
        }
        var sr = pickerContent.GetComponentInParent<ScrollRect>();
        if (sr != null) sr.verticalNormalizedPosition = 1f;
    }

    // ================================================================ refresh

    string HeroName(LineupEntry e) { var d = cat.Hero(e.hero); return d != null ? d.displayName : e.hero; }

    void Refresh()
    {
        var level = Level;
        bool cleared = levelIndex <= PlayerProgress.HighestCleared;
        levelLabel.text = $"{level.DisplayName}" + (cleared ? "  <size=70%><color=#8dff9a>CLEARED</color></size>" : "");
        countLabel.text = $"Heroes <color=#ffe27a>{lineup.entries.Count}/{FormationGrid.MaxUnits}</color>";
        battleButton.interactable = lineup.entries.Count > 0;

        foreach (var kv in cells)
        {
            var e = lineup.At(kv.Key);
            var def = e != null ? cat.Hero(e.hero) : null;
            var v = kv.Value;
            v.portrait.sprite = def != null ? def.PreviewSprite : null;
            v.portrait.enabled = def != null;
            v.name.text = def != null ? def.displayName : "";
            v.bg.color = selected == kv.Key ? CellSelected
                       : held != null || (selected.HasValue && def == null) ? CellTarget
                       : def != null ? CellFilled : CellEmpty;
        }

        int enemies = level.enemies.Count(u => u != null && u.hero != null);
        enemyHeader.text = $"ENEMY  <size=75%><color=#9aa4b5>{enemies} hero{(enemies == 1 ? "" : "es")}</color></size>";
        foreach (var kv in enemyCells)
        {
            var u = level.At(kv.Key);
            var v = kv.Value;
            bool has = u != null && u.hero != null;
            v.portrait.sprite = has ? u.hero.PreviewSprite : null;
            v.portrait.enabled = has;
            if (v.portrait.enabled) v.portrait.rectTransform.localScale = new Vector3(-1, 1, 1);   // enemies face left
            v.name.text = has ? u.hero.displayName : "";
            v.bg.color = has && inspectedEnemy == u ? CellSelected : has ? new Color(0.7f, 0.35f, 0.4f, 1f) : CellEmpty;
        }

        foreach (var kv in rosterCards)
        {
            var placed = lineup.Of(kv.Key.name);
            kv.Value.tag.text = placed != null ? FormationGrid.CellName(placed.cell) : "";
            kv.Value.bg.color = held == kv.Key ? CellSelected : placed != null ? new Color(0.35f, 0.55f, 0.4f, 1f) : CellFilled;
        }
        RefreshDetails();
    }

    void RefreshDetails()
    {
        var s = Selected;
        if (inspectedEnemy != null)
        {
            var u = inspectedEnemy;
            var st = u.customStats ? u.stats : u.hero.baseStats;
            int hp = u.customStats ? u.maxHealth : u.hero.maxHealth;
            ShowHero(u.hero, $"<color=#ff9a9a>ENEMY</color>  {u.hero.displayName}", hp, st,
                     u.useUnique ? u.hero.skills.unique : null, new[] { u.GetEquipped(0), u.GetEquipped(1) }, FormationGrid.CellName(u.cell));
            slotsRow.SetActive(false);
            removeButton.gameObject.SetActive(false);
            return;
        }
        if (s == null)
        {
            var who = held != null ? held : null;
            detailsPortrait.sprite = who != null ? who.PreviewSprite : null;
            detailsPortrait.enabled = who != null;
            detailsTitle.text = who != null ? who.displayName : "Build your team";
            detailsBody.text = who != null
                ? $"Tap an empty cell on your grid to place {who.displayName}.\n\n{SkillText("Unique", who.skills.unique)}"
                : "1. Tap a hero in the roster below.\n2. Tap a cell on your grid to place it.\n3. Tap a placed hero to give it up to two equip skills, " +
                  "or tap an empty cell to move it.\n\nThe right-hand column is your front line: enemies hit the front-most column first. " +
                  $"Up to {FormationGrid.MaxUnits} heroes; each equip skill can be used by one hero.";
            slotsRow.SetActive(false);
            removeButton.gameObject.SetActive(false);
            return;
        }
        var def = cat.Hero(s.hero);
        ShowHero(def, def.displayName, def.maxHealth, def.baseStats, def.skills.unique, null, FormationGrid.CellName(s.cell));
        slotsRow.SetActive(true);
        removeButton.gameObject.SetActive(true);
        for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
        {
            var sk = cat.Skill(s.GetEquipped(i));
            slotLabels[i].text = sk == null
                ? $"<color=#d8d2f0>Slot {i + 1}: empty</color>  <size=70%>(tap to equip)</size>"
                : $"<size=70%><color=#{UiKit.Hex(FightTestController.TypeColor(sk.type))}>{sk.type.ToString().ToUpper()}</color></size>\n<color=#{UiKit.Hex(sk.color)}><b>{sk.DisplayName}</b></color>";
            var slotImg = slotButtons[i].GetComponent<Image>();
            slotImg.sprite = ui.Violet;
            slotImg.color = sk == null ? new Color(0.62f, 0.6f, 0.75f) : Color.white;
        }
    }

    void ShowHero(HeroDefinition def, string title, int hp, HeroStats s, SkillDefinition unique, SkillDefinition[] equips, string cell)
    {
        detailsPortrait.sprite = def.PreviewSprite;
        detailsPortrait.enabled = true;
        detailsTitle.text = $"{title}\n<size=60%><color=#9aa4b5>cell {cell}</color></size>";
        var text = $"<color=#ffe27a>HP {hp}</color> · ATK {s.attack} · DEF {s.defense} · SPD {s.speed} · ARM {s.armour} · INT {s.intelligence} · LUK {s.luck}\n\n" +
                   SkillText("Unique", unique);
        if (equips != null)
            foreach (var e in equips.Where(e => e != null)) text += "\n\n" + SkillText(e.type.ToString(), e);
        detailsBody.text = text;
    }

    static string SkillText(string tag, SkillDefinition s) => s == null ? $"<color=#9aa4b5>{tag}: none</color>"
        : $"<color=#{UiKit.Hex(s.color)}><b>{s.DisplayName}</b></color> <size=75%><color=#9aa4b5>{tag.ToUpper()}</color></size>\n<size=90%>{s.description}</size>";
}
