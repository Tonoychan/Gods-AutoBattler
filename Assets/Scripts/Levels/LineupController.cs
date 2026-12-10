using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The Lineup scene: place up to 5 heroes on your 4x4 grid (front column nearest the enemy, on the right),
/// and give each up to two equip skills (each skill once per team). The lineup is saved on the device; FIGHT in the
/// Town starts the battle with it.
///
/// Tap a hero in the roster, then a cell to place it. Tap a placed hero to see / change its skills;
/// then tap an empty cell to move it there. Tapping a hero already in a cell (with one held from the roster) replaces it.
/// Layout: the Lineup, LineupCell and RosterCard prefabs (Assets/UI/Prefabs); this places the cells and fills them in.
/// </summary>
public class LineupController : MonoBehaviour
{
    [SerializeField] RectTransform canvasRoot;

    const float Cell = 148, Gap = 10;

    UiKit ui;
    GameCatalog cat;
    PlayerLineup lineup;
    LineupView v;

    HeroDefinition held;              // picked in the roster, waiting for a cell
    Vector2Int? selected;             // a placed hero

    readonly Dictionary<Vector2Int, LineupCellView> cells = new Dictionary<Vector2Int, LineupCellView>();
    readonly Dictionary<HeroDefinition, RosterCardView> rosterCards = new Dictionary<HeroDefinition, RosterCardView>();

    SkillPicker picker;
    float toastUntil;

    void Start()
    {
        cat = GameCatalog.Instance;
        if (cat == null) { Debug.LogError("LineupController: no GameCatalog in Resources."); return; }
        if (canvasRoot == null) canvasRoot = (RectTransform)FindFirstObjectByType<Canvas>().transform;
        ui = new UiKit(UiTheme.Instance);
        lineup = PlayerLineup.Load();

        v = Instantiate(UiScreens.Instance.lineup, canvasRoot, false);
        v.name = "Lineup";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(() => SceneManager.LoadScene(GameScenes.Town));
        v.remove.onClick.AddListener(RemoveSelected);
        for (int i = 0; i < SkillLoadout.EquipSlotCount && i < v.slotButtons.Length; i++)
        {
            int slot = i;
            v.slotButtons[i].onClick.AddListener(() => OpenPicker(slot));
            v.slotClear[i].onClick.AddListener(() => SetSkill(slot, null));
        }

        BuildGrid();
        BuildRoster();
        picker = new SkillPicker(ui, canvasRoot, PlayerInventory.Current.OwnedSkills(cat));   // only skills you own (Gacha)
        SafeAreaLayout.Apply(canvasRoot);   // panels pinned to the edges stay clear of notches
        Refresh();
    }

    void Update()
    {
        if (v != null && v.toast.text.Length > 0 && Time.unscaledTime > toastUntil) v.toast.text = "";
    }

    void Toast(string msg)
    {
        v.toast.text = msg;
        toastUntil = Time.unscaledTime + 2.5f;
    }

    // ================================================================ layout

    void BuildGrid()
    {
        for (int lane = 0; lane < FormationGrid.Rows; lane++)
            for (int col = 0; col < FormationGrid.Columns; col++)
            {
                var cell = new Vector2Int(col, lane);
                int shown = FormationGrid.Columns - 1 - col;          // the front column is on the right, facing the enemy
                var c = Instantiate(UiScreens.Instance.lineupCell, v.grid, false);
                c.name = "Cell " + FormationGrid.CellName(cell);
                var rt = (RectTransform)c.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(shown * (Cell + Gap), -lane * (Cell + Gap));
                rt.sizeDelta = new Vector2(Cell, Cell);
                c.cellLabel.text = FormationGrid.CellName(cell);
                c.button.onClick.AddListener(() => OnCellClicked(cell));
                cells[cell] = c;
            }
    }

    void BuildRoster()
    {
        // only heroes you own (summoned at the Town's shrine)
        var owned = PlayerInventory.Current.OwnedHeroes(cat).ToList();
        v.rosterEmpty.SetActive(owned.Count == 0);
        foreach (var hero in owned)
        {
            var def = hero;
            var card = Instantiate(UiScreens.Instance.rosterCard, v.rosterContent, false);
            card.name = "Card " + def.name;
            card.face.sprite = def.FaceSprite;
            card.heroName.text = def.displayName;
            card.button.onClick.AddListener(() => OnRosterClicked(def));
            rosterCards[def] = card;
        }
    }

    // ================================================================ interaction

    LineupEntry Selected => selected.HasValue ? lineup.At(selected.Value) : null;

    void OnRosterClicked(HeroDefinition def)
    {
        var placed = lineup.Of(def.name);
        if (placed != null) { held = null; selected = placed.cell; Refresh(); return; }
        held = held == def ? null : def;
        selected = null;
        if (held != null) Toast($"Tap a cell to place {def.displayName}");
        Refresh();
    }

    void OnCellClicked(Vector2Int cell)
    {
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

    // ================================================================ skill picker

    void OpenPicker(int slot)
    {
        var me = Selected;
        if (me == null) return;
        picker.Open($"Equip slot {slot + 1}", $"{HeroName(me)} · each equip skill can be used by one hero in your team",
            cat.Skill(me.GetEquipped(slot)),
            s =>
            {
                var owner = lineup.WithSkill(s.name);
                if (owner == null) return "";
                return owner == me ? "<color=#ffe27a>OTHER SLOT</color>" : $"<color=#ffb347>USED BY {HeroName(owner).ToUpper()}</color>";
            },
            s => SetSkill(slot, s));
    }

    // ================================================================ refresh

    string HeroName(LineupEntry e) { var d = cat.Hero(e.hero); return d != null ? d.displayName : e.hero; }

    void Refresh()
    {
        var theme = UiTheme.Instance;
        v.count.text = $"Heroes <color=#{UiKit.Hex(HyperColors.Title)}>{lineup.entries.Count}/{FormationGrid.MaxUnits}</color>";

        foreach (var kv in cells)
        {
            var e = lineup.At(kv.Key);
            var def = e != null ? cat.Hero(e.hero) : null;
            var c = kv.Value;
            c.portrait.sprite = def != null ? def.PreviewSprite : null;
            c.portrait.enabled = def != null;
            c.heroName.text = def != null ? def.displayName : "";
            c.background.sprite = selected == kv.Key ? theme.yellowSprite
                                : held != null || (selected.HasValue && def == null) ? theme.greenSprite
                                : def != null ? theme.blueSprite : theme.slotSprite;
        }

        foreach (var kv in rosterCards)
        {
            var placed = lineup.Of(kv.Key.name);
            kv.Value.cellTag.text = placed != null ? FormationGrid.CellName(placed.cell) : "";
            kv.Value.background.sprite = held == kv.Key ? theme.yellowSprite : placed != null ? theme.greenSprite : theme.blueSprite;
        }
        RefreshDetails();
    }

    void RefreshDetails()
    {
        var s = Selected;
        if (s == null)
        {
            var who = held;
            v.detailsPortrait.sprite = who != null ? who.PreviewSprite : null;
            v.detailsPortrait.enabled = who != null;
            v.detailsPortrait.transform.parent.gameObject.SetActive(who != null);   // no empty frame before a hero is picked
            v.detailsTitle.text = who != null ? who.displayName : "Build your team";
            v.detailsBody.text = who != null
                ? $"Tap an empty cell on your grid to place {who.displayName}.\n\n{SkillText("Unique", who.skills.unique)}"
                : "1. Tap a hero in the roster below.\n2. Tap a cell on your grid to place it.\n3. Tap a placed hero to give it up to two equip skills, " +
                  "or tap an empty cell to move it.\n\nThe right-hand column is your front line: enemies hit the front-most column first. " +
                  $"Up to {FormationGrid.MaxUnits} heroes; each equip skill can be used by one hero.";
            v.slotsRoot.SetActive(false);
            v.remove.gameObject.SetActive(false);
            return;
        }
        var def = cat.Hero(s.hero);
        var st = def.baseStats;
        v.detailsPortrait.sprite = def.PreviewSprite;
        v.detailsPortrait.enabled = true;
        v.detailsPortrait.transform.parent.gameObject.SetActive(true);
        v.detailsTitle.text = $"{def.displayName}\n<size=60%><color=#{UiKit.Hex(HyperColors.Muted)}>cell {FormationGrid.CellName(s.cell)}</color></size>";
        v.detailsBody.text = $"<color=#{UiKit.Hex(HyperColors.Title)}>HP {def.maxHealth}</color> · ATK {st.attack} · DEF {st.defense} · SPD {st.speed} · ARM {st.armour} · INT {st.intelligence} · LUK {st.luck}\n\n" +
                             SkillText("Unique", def.skills.unique);
        v.slotsRoot.SetActive(true);
        v.remove.gameObject.SetActive(true);
        var theme = UiTheme.Instance;
        for (int i = 0; i < SkillLoadout.EquipSlotCount && i < v.slotButtons.Length; i++)
        {
            var sk = cat.Skill(s.GetEquipped(i));
            v.slotLabels[i].text = sk == null
                ? $"Slot {i + 1}: empty  <size=75%><color=#{UiKit.Hex(HyperColors.Muted)}>(tap to equip)</color></size>"
                : $"<size=72%><color=#{UiKit.Hex(HyperColors.Title)}>{sk.type.ToString().ToUpper()}</color></size>\n{sk.DisplayName}";
            v.slotIcons[i].enabled = sk != null;
            if (sk != null) SkillsScreen.SetIcon(v.slotIcons[i], sk);
            v.slotButtons[i].image.sprite = sk == null ? theme.slotSprite : theme.blueSprite;
            v.slotClear[i].gameObject.SetActive(sk != null);
        }
    }

    static string SkillText(string tag, SkillDefinition s) => s == null ? $"<color=#{UiKit.Hex(HyperColors.Muted)}>{tag}: none</color>"
        : $"<color=#{UiKit.Hex(HyperColors.Title)}>{s.DisplayName}</color> <size=75%><color=#{UiKit.Hex(HyperColors.Muted)}>{tag.ToUpper()}</color></size>\n<size=90%>{s.description}</size>";
}
