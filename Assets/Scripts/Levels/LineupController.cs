using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using static CollectionUi;

/// <summary>
/// The Lineup scene: place up to 5 heroes on your 4x4 grid (front column nearest the enemy, on the right),
/// and give each up to two equip skills (each skill once per team). The lineup is saved on the device; FIGHT in the
/// Town starts the battle with it.
///
/// Tap a hero in the roster, then a cell to place it. Tap a placed hero to see / change its skills;
/// then tap an empty cell to move it there. Tapping a hero already in a cell (with one held from the roster) replaces it.
/// Layout: the Lineup, LineupCell and RosterCard prefabs (built by HyperCasualKit.MakeLineup); this fills them in.
/// Cells, roster cards, stat items and skill rows are made once and refilled, never rebuilt.
/// </summary>
public class LineupController : MonoBehaviour
{
    [SerializeField] RectTransform canvasRoot;

    const float Cell = 148, Gap = 10;   // matches HyperCasualKit.LineupCellSize / LineupCellGap
    static readonly Color Ink = new Color(0.23f, 0.16f, 0.12f), InkSoft = new Color(0.42f, 0.32f, 0.25f);
    static readonly Color TargetTint = new Color(0.74f, 0.93f, 0.92f);   // empty cells you can place / move to
    static readonly Color CellLabel = new Color(0.85f, 0.77f, 0.64f), TargetLabel = new Color(0.25f, 0.55f, 0.55f);

    UiKit ui;
    GameCatalog cat;
    PlayerLineup lineup;
    LineupView v;
    bool arena;
    /// <summary>Editing a World Map squad (World.EditingSquad), not the campaign team.</summary>
    int worldSquad = -1;
    bool World => worldSquad >= 0;
    bool pvp;
    Pvp.Mode pvpMode;

    HeroDefinition held;              // picked in the roster, waiting for a cell
    Vector2Int? selected;             // a placed hero

    readonly Dictionary<Vector2Int, LineupCellView> cells = new Dictionary<Vector2Int, LineupCellView>();
    readonly Dictionary<HeroDefinition, RosterCardView> rosterCards = new Dictionary<HeroDefinition, RosterCardView>();
    readonly List<StatItemView> stats = new List<StatItemView>();
    readonly List<SkillRowView> skillRows = new List<SkillRowView>();   // [0] unique, [1..] equip slots
    readonly Dictionary<Vector2Int, string> shownHero = new Dictionary<Vector2Int, string>();   // to pop a cell when its hero changes

    SkillPicker picker;
    SkillPopup popup;
    OnboardingOverlay onboarding;

    void Start()
    {
        cat = GameCatalog.Instance;
        if (cat == null) { Debug.LogError("LineupController: no GameCatalog in Resources."); return; }
        if (canvasRoot == null) canvasRoot = (RectTransform)FindObjectsByType<Canvas>().First(c => c.isRootCanvas && c.gameObject.scene == gameObject.scene).transform;
        ui = new UiKit(UiTheme.Instance);
        worldSquad = global::World.EditingSquad;
        arena = !World && Arena.Editing == Arena.Team.Lineup;
        pvpMode = arena || World ? Pvp.Mode.None : Pvp.Editing;
        pvp = pvpMode != Pvp.Mode.None;
        lineup = World ? new PlayerLineup { entries = global::World.Service.Squad(worldSquad).team.Select(e => new LineupEntry { hero = e.hero, cell = e.cell, equipped = (string[])e.equipped?.Clone() }).ToList() }
               : arena ? Arena.LoadTeam() : pvp ? Pvp.LoadTeam() : PlayerLineup.Load();
        if (World) lineup.Sanitize();

        v = Instantiate(UiScreens.Instance.lineup, canvasRoot, false);
        v.name = "Lineup";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Leave);
        v.remove.onClick.AddListener(RemoveSelected);
        v.copyCampaign.gameObject.SetActive(arena || pvp || World);
        if (World && v.transform.Find("Title")?.GetComponent<TMPro.TMP_Text>() is TMPro.TMP_Text title)
        {
            title.text = worldSquad == WorldRules.CastleDefence ? "Castle Defence" : worldSquad == WorldRules.BuildingDefence ? "Building Defence" : $"Squad {worldSquad + 1}";
            // the hero count sits after the title, which is longer here than "Lineup"
            var c = v.count.rectTransform;
            c.anchoredPosition = new Vector2(Mathf.Max(c.anchoredPosition.x, title.rectTransform.anchoredPosition.x + title.preferredWidth + 28f), c.anchoredPosition.y);
        }
        v.copyCampaign.onClick.AddListener(CopyCampaign);
        if (v.auto != null) v.auto.onClick.AddListener(AutoLineup);
        WireModes();

        BuildGrid();
        BuildRoster();
        SetupDrag();
        BuildDetails();
        var pickerSkills = pvp ? Pvp.LegalSkills() : PlayerInventory.Current.OwnedSkills(cat);
        picker = new SkillPicker(ui, canvasRoot, pickerSkills);
        popup = new SkillPopup(ui, canvasRoot);   // the signature skill's details, as on the Heroes screen   // only skills you own (Gacha); Pvp also keeps the season list
        SafeAreaLayout.Apply(canvasRoot);   // panels pinned to the edges stay clear of notches
        Refresh();

        int step = Onboarding.Step;
        if (LiveGameData.AllowTutorial && !arena && !pvp && !World && step >= Onboarding.InLineup && step < Onboarding.TapLevel0)
        {
            // the tutorial team is built from scratch each time the Lineup opens mid-tutorial
            Onboarding.Step = Onboarding.PickHero1;
            lineup.entries.Clear();
            held = null; selected = null;
            Save();
            onboarding = new OnboardingOverlay(canvasRoot);
            if (v.auto != null) v.auto.gameObject.SetActive(false);   // the tutorial has the player place heroes by hand
            RunOnboarding();
        }
    }

    /// <summary>The tutorial's lineup steps: each points at one cell / card / button and only that tap goes through.</summary>
    void RunOnboarding()
    {
        if (!LiveGameData.AllowTutorial)
        {
            onboarding?.Hide();
            return;
        }
        int step = Onboarding.Step;
        var h1 = cat.Hero(Onboarding.FirstHeroName);
        var h2 = cat.Hero(Onboarding.SecondHeroName);
        if (h1 == null || h2 == null || !rosterCards.ContainsKey(h1) || !rosterCards.ContainsKey(h2)) { onboarding.Hide(); return; }
        var front1 = BlueprintOnboarding.LineupHero1Cell;
        var front2 = BlueprintOnboarding.LineupHero2Cell;
        var second2 = BlueprintOnboarding.LineupMoveHero2Cell;
        int equipSlot = BlueprintOnboarding.LineupEquipSlotIndex;
        string equipSkillId = BlueprintOnboarding.LineupEquipSkillId;
        string R(string text) => $"<color=#B0442E>{text}</color>";
        RectTransform Rt(Component c) => c != null ? (RectTransform)c.transform : null;
        void AtStep(int s, Component target, string defaultText, System.Action tap, bool defaultAnywhere = false) =>
            onboarding.Show(BlueprintOnboarding.Message(s, defaultText),
                () => target != null ? onboarding.RectOf(Rt(target)) : (Rect?)null, tap, BlueprintOnboarding.TapAnywhere(s, defaultAnywhere));
        void Go(int next) { Onboarding.Step = next; RunOnboarding(); }
        void Select(Vector2Int cell) { held = null; selected = cell; Refresh(); }   // a plain cell tap would toggle an already selected hero off
        string n1 = h1.displayName, n2 = h2.displayName;

        switch (step)
        {
            case Onboarding.PickHero1:
                AtStep(step, rosterCards[h1], $"Let's build your team. Tap {R(n1)}.", () => { OnRosterClicked(h1, rosterCards[h1]); Go(Onboarding.PlaceHero1); });
                break;
            case Onboarding.PlaceHero1:
                AtStep(step, cells[front1], $"This column is your {R("front line")}: it faces the enemy. Tap this cell to place {n1}.", () => { OnCellClicked(front1); Go(Onboarding.PickHero2); });
                break;
            case Onboarding.PickHero2:
                AtStep(step, rosterCards[h2], $"Now tap {R(n2)}.", () => { OnRosterClicked(h2, rosterCards[h2]); Go(Onboarding.PlaceHero2); });
                break;
            case Onboarding.PlaceHero2:
                AtStep(step, cells[front2], $"Place {n2} in the front line too.", () => { OnCellClicked(front2); Go(Onboarding.AttackOrder); });
                break;
            case Onboarding.AttackOrder:
                AtStep(step, v.grid, $"Enemies attack a random hero in your {R("front line")}. Only when the whole front line falls do they reach the {R("next line")} behind it.", () => Go(Onboarding.SelectHero2), true);
                break;
            case Onboarding.SelectHero2:
                AtStep(step, cells[front2], $"Let's keep {n2} safer. Tap {R(n2)} to select him.", () => { Select(front2); Go(Onboarding.MoveHero2); });
                break;
            case Onboarding.MoveHero2:
                AtStep(step, cells[second2], $"Tap this cell in the {R("second line")} to move him there.", () => { OnCellClicked(second2); Go(Onboarding.SignatureSkill); });
                break;
            case Onboarding.SignatureSkill:
                AtStep(step, skillRows[0], $"Every hero has one {R("signature skill")}: it is unique to that hero.", () => Go(Onboarding.EquipSlots), true);
                break;
            case Onboarding.EquipSlots:
                AtStep(step, skillRows[1], $"On top of it, each hero can equip {R("any 2 skills")} you own.", () => Go(Onboarding.SelectHero1), true);
                break;
            case Onboarding.SelectHero1:
                AtStep(step, cells[front1], $"Tap {R(n1)}.", () => { Select(front1); Go(Onboarding.TapSlot); });
                break;
            case Onboarding.TapSlot:
                AtStep(step, skillRows[equipSlot + 1], $"Tap his first {R("skill slot")}.", () => { OnSkillRowClicked(equipSlot, skillRows[equipSlot + 1]); Go(Onboarding.PickSkill); });
                break;
            case Onboarding.PickSkill:
                if (!picker.IsOpen || picker.FirstRow == null) { Go(Onboarding.Experiment); break; }
                AtStep(step, picker.FirstRow, $"Pick {R(cat.Skill(equipSkillId)?.DisplayName ?? "the skill")}, the skill you combined.", () => { picker.PressFirstRow(); Go(Onboarding.EquipSkill); });
                break;
            case Onboarding.EquipSkill:
                AtStep(step, picker.EquipButton, $"Tap {R("Equip")}.", () => { picker.PressEquip(); Go(Onboarding.Experiment); });
                break;
            case Onboarding.Experiment:
                AtStep(step, null, $"That's a team! As you unlock more heroes and skills, try {R("any hero on any cell")} with different skills.", () => Go(Onboarding.MaxTeam));
                break;
            case Onboarding.MaxTeam:
                AtStep(step, v.count, $"A team holds up to {R($"{FormationGrid.MaxUnits} heroes")}.", () => Go(Onboarding.LeaveLineup), true);
                break;
            default:   // LeaveLineup
                AtStep(step, v.back, $"Your lineup {R("saves itself")} whenever you change it. Tap {R("Back")} to return to the town.",
                    () => { Onboarding.Step = Onboarding.TapLevel0; onboarding.Hide(); Leave(); });
                break;
        }
    }

    void Say(string msg, Transform at) => v.callout.Say(msg, (RectTransform)at);

    // ================================================================ which team (Campaign / Unranked / Ranked / Arena)

    /// <summary>Where Back goes after switching teams with the chips: the team the Lineup was first opened on.</summary>
    static int openedFrom = -1;
    static bool switchingMode;

    int Mode => arena ? 3 : pvpMode == Pvp.Mode.Ranked ? 2 : pvpMode == Pvp.Mode.Unranked ? 1 : 0;

    void WireModes()
    {
        if (!switchingMode) openedFrom = Mode;
        switchingMode = false;
        if (v.modes == null || v.modes.Length == 0) return;
        // World Map squads and the tutorial keep their own screen
        v.modes[0].transform.parent.gameObject.SetActive(!World && Onboarding.IsDone);
        for (int i = 0; i < v.modes.Length; i++)
        {
            var b = v.modes[i];
            bool on = i == Mode;
            ((UnityEngine.UI.Image)b.targetGraphic).sprite = on ? v.chipOn : v.chipOff;
            var label = b.GetComponentInChildren<TMPro.TMP_Text>();
            if (label != null) label.color = on ? new Color(0.231f, 0.165f, 0.118f) : new Color(0.91f, 0.84f, 0.73f);
            int m = i;
            b.onClick.AddListener(() => SwitchMode(m, b.transform));
        }
    }

    void SwitchMode(int m, Transform at)
    {
        if (m == Mode) return;
        string feature = m == 1 ? TownFeatures.UnrankedPvp : m == 2 ? TownFeatures.RankedPvp : m == 3 ? TownFeatures.Arena : null;
        if (feature != null && !TownFeatures.IsUnlocked(feature))
        {
            Say($"{TownFeatures.Get(feature).name} unlocks at Town Hall {TownFeatures.RequiredTownHall(feature)}", at);
            return;
        }
        Save();
        Arena.Editing = m == 3 ? Arena.Team.Lineup : Arena.Team.None;
        Pvp.Editing = m == 1 ? Pvp.Mode.Unranked : m == 2 ? Pvp.Mode.Ranked : Pvp.Mode.None;
        switchingMode = true;
        SceneTransition.Load(GameScenes.Lineup);
    }

    void Leave()
    {
        if (World)
        {
            global::World.EditingSquad = -1;
            SceneTransition.Load(EventFightScreen.Reopen != null ? GameScenes.Town : GameScenes.WorldMap);   // Samudra Manthan fights with the map's squads
            return;
        }
        // switched teams with the chips: back to where the Lineup was opened (the Town, or Events on Arena / PvP)
        if (openedFrom >= 0 && openedFrom != Mode)
        {
            Arena.Editing = Arena.Team.None;
            Pvp.Editing = Pvp.Mode.None;
            if (openedFrom == 3) CustomBattle.ReturnToArena = true;
            else if (openedFrom > 0) Pvp.Reopen = openedFrom == 2 ? Pvp.Mode.Ranked : Pvp.Mode.Unranked;
            openedFrom = -1;
            SceneTransition.Load(GameScenes.Town);
            return;
        }
        openedFrom = -1;
        if (arena)
        {
            Arena.Editing = Arena.Team.None;
            CustomBattle.ReturnToArena = true;
        }
        else if (pvp)
        {
            Pvp.Reopen = pvpMode;
            Pvp.Editing = Pvp.Mode.None;
        }
        SceneTransition.Load(GameScenes.Town);
    }

    void CopyCampaign()
    {
        var src = PlayerLineup.Load();
        if (src.entries.Count == 0)
        {
            Say("Your campaign team is empty.", v.count.transform);
            return;
        }
        lineup.entries.Clear();
        for (int i = 0; i < src.entries.Count; i++)
        {
            var e = src.entries[i];
            var copy = new LineupEntry { hero = e.hero, cell = e.cell };
            copy.equipped = e.equipped != null ? (string[])e.equipped.Clone() : new string[SkillLoadout.EquipSlotCount];
            lineup.entries.Add(copy);
        }
        int copied = src.entries.Count;
        Save();
        if (pvp && lineup.entries.Count == 0)
            Say("None of that team is in this season's roster.", v.count.transform);
        else if (pvp && lineup.entries.Count < copied)
            Say("Copied the season heroes from your campaign team.", v.count.transform);
        else
            Say("Copied. This team keeps these heroes and skills.", v.count.transform);
    }

    /// <summary>The team Auto picks from heroes sorted by power: the strongest 2 tanks, 1 healer or support and 2 attackers;
    /// a missing role's place goes to the strongest hero left.</summary>
    public static List<HeroDefinition> PickTeam(IEnumerable<HeroDefinition> byPower)
    {
        var all = byPower.ToList();
        var team = all.Where(d => d.role == HeroRole.Tank).Take(2)
            .Concat(all.Where(d => d.role is HeroRole.Healer or HeroRole.Support).Take(1))
            .Concat(all.Where(d => d.role == HeroRole.Attacker).Take(2)).ToList();
        return team.Concat(all.Where(d => !team.Contains(d))).Take(FormationGrid.MaxUnits).ToList();
    }

    /// <summary>Auto's team from these free heroes, written into <paramref name="lineup"/> (also used by the World Map's squad Auto).
    /// Returns the heroes placed, front to back, or null when there is none.</summary>
    public static List<HeroDefinition> AutoTeam(IEnumerable<HeroDefinition> free, PlayerLineup lineup, IEnumerable<SkillDefinition> skills, bool campaign)
    {
        var ph = PlayerHeroes.Current;
        var picks = PickTeam(free.OrderByDescending(d => PlayerPower.HeroPower(d)));
        if (picks.Count == 0) return null;

        int Tank(HeroDefinition d) { var s = ph.StatsOf(d); return ph.MaxHealthOf(d) + PlayerPower.HeroStatWeight * (s.defense + s.armour); }
        bool Ranged(HeroDefinition d) => d.attackStyle == HeroAttackStyle.RangedOnly;
        var order = picks.OrderBy(d => d.role == HeroRole.Tank ? 0 : Ranged(d) ? 2 : 1).ThenByDescending(Tank).ToList();
        // front to back (column 0 is the front line), centre rows first
        Vector2Int[] slots = { new(0, 1), new(0, 2), new(1, 1), new(1, 2), new(2, 1) };

        var old = lineup.entries.ToDictionary(e => e.hero);
        lineup.entries.Clear();
        for (int i = 0; i < order.Count; i++)
        {
            var e = new LineupEntry { hero = order[i].name, cell = slots[i] };
            for (int k = 0; k < SkillLoadout.EquipSlotCount; k++)
                e.SetEquipped(k, old.TryGetValue(e.hero, out var o) ? o.GetEquipped(k) : campaign ? PlayerLoadouts.Current.Get(e.hero, k) : null);
            lineup.entries.Add(e);
        }

        // each skill once per team and legal here; then fill the empty slots
        var pool = skills.ToList();
        var used = new HashSet<string>();
        foreach (var e in lineup.entries)
            for (int k = 0; k < SkillLoadout.EquipSlotCount; k++)
                if (e.GetEquipped(k) is string s && s != "" && (!pool.Any(p => p.name == s) || !used.Add(s))) e.SetEquipped(k, null);
        var left = new Queue<SkillDefinition>(pool.Where(s => !used.Contains(s.name)).OrderByDescending(s => ph.SkillLevel(s.name)));
        foreach (var d in picks)
        {
            var e = lineup.Of(d.name);
            for (int k = 0; k < SkillLoadout.EquipSlotCount && left.Count > 0; k++)
                if (string.IsNullOrEmpty(e.GetEquipped(k))) e.SetEquipped(k, left.Dequeue().name);
        }
        return order;
    }

    /// <summary>Replaces the team with the strongest free heroes by role (PickTeam): tanks in front, ranged at the back.
    /// Skills they already had stay; empty slots get the highest-level unused skills, the strongest heroes first.</summary>
    void AutoLineup()
    {
        var picks = rosterCards.Keys.Where(d => Duty(d).tag == null).ToList();
        var pool = pvp ? Pvp.LegalSkills() : PlayerInventory.Current.OwnedSkills(cat);
        var order = AutoTeam(picks, lineup, pool, !arena && !pvp && !World);   // campaign skills live on the heroes (PlayerLoadouts)
        if (order == null) { Say("No free heroes to place", v.auto.transform); return; }
        held = null;
        selected = null;
        Save();
        int Count(params HeroRole[] roles) => order.Count(d => roles.Contains(d.role));
        Say($"Auto team: {Count(HeroRole.Tank)} tank, {Count(HeroRole.Healer, HeroRole.Support)} healer / support, {Count(HeroRole.Attacker)} attacker", v.auto.transform);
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
        // only heroes you own (summoned at the Town's shrine), strongest first
        var prog = PlayerHeroes.Current;
        var owned = PlayerInventory.Current.OwnedHeroes(cat)
            .Where(h => h != null && (!pvp || Pvp.HeroLegal(h.name)))
            .OrderByDescending(h => prog.RarityOf(h.name)).ThenByDescending(h => prog.Level(h.name)).ThenBy(h => h.displayName).ToList();
        v.rosterEmpty.SetActive(owned.Count == 0);
        foreach (var hero in owned)
        {
            var def = hero;
            var card = Instantiate(UiScreens.Instance.rosterCard, v.rosterContent, false);
            card.name = "Card " + def.name;
            card.avatar.Show(def);
            card.role.Show(def);
            card.heroName.text = def.displayName;
            card.button.onClick.AddListener(() => OnRosterClicked(def, card));
            rosterCards[def] = card;
        }
    }

    /// <summary>Why a hero can't join this team: a tag for its face and a sentence; nulls when it can.
    /// Arena / PvP teams take heroes on a Town duty.</summary>
    (string tag, string why) Duty(HeroDefinition def)
    {
        if (arena || pvp) return (null, null);
        if (HeroDuties.Busy(def.name) is string busy) return (HeroDuties.Tag(def.name), $"{def.displayName} is away: {busy}");
        // World Map: a hero is in one march squad only (the defence lineups are separate setups)
        for (int i = 0; World && worldSquad < WorldRules.MaxSquads && i < WorldRules.MaxSquads; i++)
            if (i != worldSquad && global::World.Service.MarchOf(i) is March m && m.heroes.Contains(def.name)) return ("MARCHING", $"{def.displayName} is still out with Squad {i + 1}");
            else if (i != worldSquad && global::World.Service.Squad(i).team.Any(e => e.hero == def.name)) return ($"SQUAD {i + 1}", $"{def.displayName} is in Squad {i + 1}");
        return (null, null);
    }

    /// <summary>A face greyed under its duty tag, or as usual when the hero is free.</summary>
    static void ShowDuty(AvatarIconView avatar, GameObject tag, TMPro.TMP_Text text, HeroDefinition def, string duty)
    {
        avatar.Show(def);
        if (duty != null) avatar.Dim();
        tag.SetActive(duty != null);
        if (duty != null) text.text = duty;
    }

    void BuildDetails()
    {
        string[] shortNames = { "HP", "ATK", "DEF", "SPD", "ARM", "INT", "LCK" };
        foreach (var n in shortNames)
        {
            var item = Instantiate(UiScreens.Instance.statItem, v.statsGrid, false);
            item.name = n;
            stats.Add(item);
        }
        for (int i = -1; i < SkillLoadout.EquipSlotCount; i++)
        {
            int slot = i;
            var row = Instantiate(UiScreens.Instance.skillRow, v.skillsList, false);
            row.name = slot < 0 ? "Signature" : "Slot" + (slot + 2);
            row.signatureFrame.SetActive(slot < 0);
            row.button.onClick.AddListener(() => OnSkillRowClicked(slot, row));
            skillRows.Add(row);
        }
    }

    // ================================================================ interaction

    LineupEntry Selected => selected.HasValue ? lineup.At(selected.Value) : null;

    // ---------------------------------------------------------------- drag and drop (as the event boards: user)
    // From the roster onto a cell places a hero (one there goes back to the roster); a placed hero dragged onto another
    // cell moves there (swapping with one there); a drop anywhere else does nothing. Taps work as before. Off while the
    // Lineup tutorial runs: it waits for its taps.

    AvatarIconView dragGhost;
    HeroDefinition dragHero;
    Vector2Int? dragFrom;

    bool TutorialHere => LiveGameData.AllowTutorial && !arena && !pvp && !World && Onboarding.Step >= Onboarding.InLineup && Onboarding.Step < Onboarding.TapLevel0;

    void SetupDrag()
    {
        var src = UiScreens.Instance != null && UiScreens.Instance.rosterCard != null ? UiScreens.Instance.rosterCard.avatar : null;
        if (src == null) return;
        dragGhost = Instantiate(src, v.transform, false);
        dragGhost.name = "DragGhost";
        var g = (RectTransform)dragGhost.transform;
        g.anchorMin = g.anchorMax = g.pivot = new Vector2(0.5f, 0.5f);
        g.sizeDelta = new Vector2(120f, 120f);
        dragGhost.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
        dragGhost.gameObject.SetActive(false);
        var scroll = v.rosterContent.GetComponentInParent<UnityEngine.UI.ScrollRect>();
        foreach (var (def, card) in rosterCards)
        {
            var d = card.gameObject.AddComponent<PickOrScroll>();
            d.scroll = scroll;
            d.canPick = () => !TutorialHere && Duty(def).why == null;
            d.began = e => { dragHero = def; dragFrom = lineup.Of(def.name)?.cell; Ghost(e); };
            d.moved = Ghost;
            d.ended = Drop;
        }
        foreach (var kv in cells)
        {
            var cell = kv.Key;
            var h = kv.Value.gameObject.AddComponent<DragHandle>();
            h.began = e =>
            {
                if (TutorialHere || lineup.At(cell) is not LineupEntry on) return;
                dragHero = cat.Hero(on.hero);
                dragFrom = cell;
                Ghost(e);
            };
            h.moved = Ghost;
            h.ended = Drop;
        }
    }

    void Ghost(UnityEngine.EventSystems.PointerEventData e)
    {
        bool on = dragHero != null && dragGhost != null;
        if (dragGhost != null) dragGhost.gameObject.SetActive(on);
        if (!on) return;
        dragGhost.Show(dragHero);
        dragGhost.transform.SetAsLastSibling();
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)v.transform, e.position, e.pressEventCamera, out var at)) dragGhost.transform.position = at;
    }

    void Drop(UnityEngine.EventSystems.PointerEventData e)
    {
        var hero = dragHero;
        var from = dragFrom;
        dragHero = null;
        dragFrom = null;
        if (dragGhost != null) dragGhost.gameObject.SetActive(false);
        if (hero == null) return;
        Vector2Int? to = null;
        foreach (var kv in cells)
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)kv.Value.transform, e.position, e.pressEventCamera)) { to = kv.Key; break; }
        if (to == null || to == from) return;
        var there = lineup.At(to.Value);
        var mine = from.HasValue ? lineup.At(from.Value) : null;
        if (mine != null)
        {
            if (there != null) there.cell = from.Value;   // they swap places
            mine.cell = to.Value;
        }
        else
        {
            if (there == null && lineup.IsFull) { Say($"At most {FormationGrid.MaxUnits} heroes: remove one first", cells[to.Value].transform); return; }
            if (there != null) lineup.entries.Remove(there);   // replaced: back to the roster
            lineup.entries.Add(new LineupEntry { hero = hero.name, cell = to.Value });
        }
        held = null;
        selected = to;
        Save();
    }

    void OnRosterClicked(HeroDefinition def, RosterCardView card)
    {
        var placed = lineup.Of(def.name);
        if (placed == null && Duty(def).why is string why) { Say(why, card.transform); return; }
        if (placed != null) { held = null; selected = placed.cell; Refresh(); return; }
        held = held == def ? null : def;
        selected = null;
        if (held != null) Say($"Tap a cell to place {def.displayName}", card.transform);
        Refresh();
    }

    void OnCellClicked(Vector2Int cell)
    {
        var occupant = lineup.At(cell);
        if (held != null)
        {
            if (occupant == null && lineup.IsFull) { Say($"At most {FormationGrid.MaxUnits} heroes: remove one first", cells[cell].transform); return; }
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

    void OnSkillRowClicked(int slot, SkillRowView row)
    {
        if (slot < 0)
        {
            var hero = Selected != null ? cat.Hero(Selected.hero) : held;
            int sig = Progression.SignatureLevel(PlayerHeroes.Current.Level(hero != null ? hero.name : ""));
            var s = hero != null && hero.skills != null ? SkillScaler.Scaled(hero.skills.unique, sig) : null;
            if (s != null) popup.Show(s, $"Signature · Lv {sig}", hero.displayName, null, null, null);   // no say: signature skills have no levels (no bar, no Upgrade)
            return;
        }
        if (Selected == null) { if (held != null) Say($"Place {held.displayName} first", row.transform); return; }
        OpenPicker(slot);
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
            Say(owner != null && owner != s ? $"{skill.DisplayName} moved from {HeroName(owner)}" : $"{skill.DisplayName} equipped", v.skillsList);
        }
        else Say("Slot cleared", v.skillsList);
        s.SetEquipped(slot, skill != null ? skill.name : null);
        Save();
    }

    void Save()
    {
        // Arena teams must not call PlayerLineup.Save: that writes these skills onto the campaign heroes.
        if (World) global::World.Service.SaveSquad(worldSquad, lineup);
        else if (arena) Arena.SaveTeam(lineup);
        else if (pvp) Pvp.SaveTeam(lineup);
        else lineup.Save();
        Refresh();
    }

    // ================================================================ skill picker

    void OpenPicker(int slot)
    {
        var me = Selected;
        if (me == null) return;
        picker.SetSkills(pvp ? Pvp.LegalSkills() : PlayerInventory.Current.OwnedSkills(cat));
        picker.Open($"{HeroName(me)} · equip slot {slot + 2}", "Each equip skill can be used by one hero in your team: picking one moves it here",
            cat.Skill(me.GetEquipped(slot)),
            s =>
            {
                var owner = lineup.WithSkill(s.name);
                if (owner == null) return "";
                return owner == me ? "In the other slot" : $"Used by {HeroName(owner)}";
            },
            s => SetSkill(slot, s));
    }

    // ================================================================ refresh

    string HeroName(LineupEntry e) { var d = cat.Hero(e.hero); return d != null ? d.displayName : e.hero; }

    void Refresh()
    {
        string which = arena ? "Arena" : pvp ? (pvpMode == Pvp.Mode.Ranked ? "Ranked" : "Unranked") : null;
        v.count.text = which != null
            ? $"{which} team · {lineup.entries.Count} / {FormationGrid.MaxUnits}"
            : $"{lineup.entries.Count} / {FormationGrid.MaxUnits} heroes";
        if (v.power != null)
        {
            string p = Pvp.LineupPower(lineup.entries).ToString("N0");
            if (v.power.text != p && shownHero.Count > 0) UiPunch.Play(v.power.transform);   // pops on change, not on open
            v.power.text = p;
        }
        // empty cells light up only where a tap would place or move someone (a full team can only swap)
        bool placing = (held != null && !lineup.IsFull) || Selected != null;

        foreach (var kv in cells)
        {
            var e = lineup.At(kv.Key);
            var def = e != null ? cat.Hero(e.hero) : null;
            var c = kv.Value;
            bool has = def != null, isSelected = selected == kv.Key;
            c.avatar.gameObject.SetActive(has);
            c.role.Show(has ? def : null);
            c.dutyTag.SetActive(false);
            if (has) { ShowDuty(c.avatar, c.dutyTag, c.dutyText, def, Duty(def).tag); c.avatar.SetPicked(isSelected); }
            if (c.rank != null) c.rank.Show(def);
            if (c.heroName != null) c.heroName.text = has ? def.displayName : "";
            c.cellLabel.gameObject.SetActive(!has);
            c.background.sprite = isSelected ? v.cellSelected : v.cellNormal;
            bool target = !has && placing;
            c.background.color = target ? TargetTint : Color.white;
            c.cellLabel.color = target ? TargetLabel : CellLabel;

            // a cell whose hero just changed gives a little pop
            shownHero.TryGetValue(kv.Key, out var before);
            string now = has ? def.name : null;
            if (before != now && has && shownHero.Count > 0) UiPunch.Play(c.avatar.transform);
            shownHero[kv.Key] = now;
        }
        if (shownHero.Count == 0) foreach (var k in cells.Keys) shownHero[k] = null;

        foreach (var kv in rosterCards)
        {
            var placed = lineup.Of(kv.Key.name);
            var card = kv.Value;
            ShowDuty(card.avatar, card.dutyTag, card.dutyText, kv.Key, Duty(kv.Key).tag);
            if (card.rank != null) card.rank.Show(kv.Key);
            card.cellTag.SetActive(placed != null);
            if (placed != null) card.cellText.text = FormationGrid.CellName(placed.cell);
            bool picked = held == kv.Key || (Selected != null && Selected.hero == kv.Key.name);
            card.background.sprite = picked ? v.cellSelected : v.cellNormal;
            card.avatar.SetPicked(picked);
        }
        RefreshDetails();
    }

    void RefreshDetails()
    {
        var s = Selected;
        var def = s != null ? cat.Hero(s.hero) : held;
        v.heroPart.SetActive(def != null);
        v.emptyPart.SetActive(def == null);
        if (def == null) return;

        var prog = PlayerHeroes.Current.Hero(def.name);
        v.avatar.Show(def);
        v.avatar.SetPicked(true);
        v.heroName.text = def.displayName;
        string rank = $"Level {prog.level} · {Progression.RarityName(prog.rarity)}";
        v.heroInfo.text = s != null
            ? $"{rank}\n<color=#9A5A12>On cell {FormationGrid.CellName(s.cell)}</color> · tap an empty cell to move"
            : $"{rank}\n<color=#9A5A12>Tap an empty cell to place {def.displayName}</color>";
        v.remove.gameObject.SetActive(s != null);

        var st = PlayerHeroes.Current.StatsOf(def);
        stats[0].Set("HP", "Health", PlayerHeroes.Current.MaxHealthOf(def), new Color(0.88f, 0.33f, 0.3f));
        stats[1].Set("ATK", "Attack", st.attack, new Color(0.93f, 0.55f, 0.2f));
        stats[2].Set("DEF", "Defense", st.defense, new Color(0.25f, 0.55f, 0.85f));
        stats[3].Set("SPD", "Speed", st.speed, new Color(0.3f, 0.7f, 0.4f));
        stats[4].Set("ARM", "Armour", st.armour, new Color(0.47f, 0.52f, 0.58f));
        stats[5].Set("INT", "Intellect", st.intelligence, new Color(0.55f, 0.38f, 0.85f));
        stats[6].Set("LCK", "Luck", st.luck, new Color(0.85f, 0.65f, 0.1f));

        int sig = Progression.SignatureLevel(PlayerHeroes.Current.Level(def.name));
        var unique = SkillScaler.Scaled(def.skills != null ? def.skills.unique : null, sig);   // its trigger chance at that level
        FillRow(skillRows[0], unique, "Signature skill");
        if (unique != null) skillRows[0].sub.text += $" · Lv {sig}";
        for (int i = 0; i < SkillLoadout.EquipSlotCount && i + 1 < skillRows.Count; i++)
        {
            var sk = s != null ? cat.Skill(s.GetEquipped(i)) : arena || pvp ? null : cat.Skill(PlayerLoadouts.Current.Get(def.name, i));
            FillRow(skillRows[i + 1], sk, s != null ? "Tap to equip a skill" : "Place this hero to equip skills");
        }
    }

    void FillRow(SkillRowView row, SkillDefinition s, string emptyHint)
    {
        // a row that showed a coloured gem (skill without an icon) gets a fresh holder
        for (int i = row.iconHolder.childCount - 1; i >= 0; i--)
        {
            var child = row.iconHolder.GetChild(i);
            if (child != row.icon.transform) Destroy(child.gameObject);
        }
        HeroesScreen.SkillIcon(ui, row, s);
        row.title.text = s != null ? s.DisplayName : "Empty slot";
        row.title.color = s != null ? Ink : InkSoft;
        row.sub.text = s == null ? emptyHint
                     : $"<color=#{UiKit.Hex(Color.Lerp(TypeColor(s), Ink, 0.35f))}>{TypeName(s)}</color> · {Trigger(s)}";
    }
}
