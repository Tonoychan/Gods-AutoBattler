using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// The Heroes screen (H in the Town), two pages:
///   Roster: every hero as a rarity card (level, stars, star-up arrow, shards), filter chips, a sort button, and
///           Lineup / Summon Heroes buttons.
///   Details: tap a card. The hero on a rarity stage (arrows step through the filtered list), level and EXP,
///           stats, skills (signature + 2 equip slots; tap to see, change or clear) and star-up shards.
/// The layout is the prefab Assets/UI/Prefabs/Screens/Heroes.prefab (see HeroesView); this class fills it in.
/// </summary>
public class HeroesScreen
{
    enum Filter { All, Owned, Team, Locked }
    enum Sort { Rarity, Level, Name }

    static readonly Color LockedTint = new Color(0.42f, 0.4f, 0.38f, 1f);
    static readonly Color Ink = new Color(0.231f, 0.165f, 0.118f);
    static readonly Color InkSoft = new Color(0.42f, 0.32f, 0.25f);
    const string Alert = "c8323a";
    const string Soft = "8a6a4c";

    /// <summary>Lineup / Summon Heroes buttons; set by the Town.</summary>
    public System.Action OnLineup, OnSummon;

    readonly UiKit ui;
    readonly HeroesView v;
    readonly SkillPicker picker;
    readonly SkillPopup popup;
    readonly List<HeroDefinition> shown = new List<HeroDefinition>();
    Filter filter = Filter.All;
    Sort sort = Sort.Rarity;
    string selected;

    // the stage's Idle animation
    Sprite[] idleFrames;
    string idleHero;   // whose sheet is loaded; a refresh of this hero must not unload it
    HeroAnimationFrames idleAnim;
    float idleTime;
    int idleShown = -1;
    float idleScale = 1f;

    public bool IsOpen => v.gameObject.activeSelf;
    /// <summary>The tutorial points at the Summon button and presses it.</summary>
    public RectTransform SummonButton => (RectTransform)v.summon.transform;
    /// <summary>A hero's card in the roster (the tutorial lights it), or null.</summary>
    /// <summary>A hero's card (inside its pantheon's section), or null while that section is folded.</summary>
    public RectTransform Tile(string hero) =>
        v.rosterContent.GetComponentsInChildren<HeroTileView>().FirstOrDefault(t => t.name == hero)?.transform as RectTransform;
    public void PressSummon() => v.summon.onClick.Invoke();
    bool DetailsOpen => v.details.activeSelf;
    bool detailsOnly;   // opened straight on one hero (from the Backpack): back closes the whole screen

    public HeroesScreen(UiKit ui, RectTransform canvasRoot)
    {
        this.ui = ui;
        v = Object.Instantiate(UiScreens.Instance.heroes, canvasRoot, false);
        v.name = "HeroesScreen";
        UiKit.Stretch((RectTransform)v.transform);

        v.back.onClick.AddListener(Close);
        v.detailsBack.onClick.AddListener(() => { if (detailsOnly) Close(); else CloseDetails(); });
        v.sort.onClick.AddListener(() => { sort = (Sort)(((int)sort + 1) % 3); Populate(); });
        for (int i = 0; i < v.filters.Length; i++)
        {
            var f = (Filter)i;
            v.filters[i].onClick.AddListener(() => { filter = f; Populate(); v.rosterScroll.verticalNormalizedPosition = 1f; });
        }
        v.lineup.onClick.AddListener(() => OnLineup?.Invoke());
        v.summon.onClick.AddListener(() => { Close(); OnSummon?.Invoke(); });
        v.prev.onClick.AddListener(() => Step(-1));
        v.next.onClick.AddListener(() => Step(1));
        v.starUp.onClick.AddListener(StarUp);

        picker = new SkillPicker(ui, canvasRoot, new SkillDefinition[0]);
        popup = new SkillPopup(ui, canvasRoot);

        PlayerInventory.Changed += OnChanged;
        PlayerLoadouts.Changed += OnChanged;
        PlayerHeroes.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    // ================================================================ open / close

    public void Open()
    {
        detailsOnly = false;
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        v.details.SetActive(false);
        HideCallout();
        Populate();
        v.rosterScroll.verticalNormalizedPosition = 1f;
    }

    public void Close()
    {
        StopIdle();
        popup.Close();
        picker.Close();
        v.gameObject.SetActive(false);
    }

    /// <summary>Opens straight on <paramref name="hero"/>'s details page; back returns to whatever was open before.</summary>
    public void OpenHero(string hero)
    {
        Open();
        detailsOnly = true;
        OpenDetails(hero);
    }

    /// <summary>Esc: closes the topmost thing (picker, popup, the details page, then the screen).</summary>
    public void Back()
    {
        if (picker.IsOpen) picker.Close();
        else if (popup.IsOpen) popup.Close();
        else if (DetailsOpen && detailsOnly) Close();
        else if (DetailsOpen) CloseDetails();
        else Close();
    }

    public void Tick()
    {
        if (DetailsOpen) AnimateIdle();
    }

    void OnChanged()
    {
        if (v == null || !v.gameObject.activeSelf) return;
        Populate();
    }

    public void Dispose()
    {
        PlayerInventory.Changed -= OnChanged;
        PlayerLoadouts.Changed -= OnChanged;
        PlayerHeroes.Changed -= OnChanged;
    }

    /// <summary>A callout bubble pointing at the button that caused the message (at null: top middle of the screen).</summary>
    void Say(string msg, RectTransform at = null) => v.callout.GetComponent<CalloutView>().Say(msg, at);

    void HideCallout() => v.callout.gameObject.SetActive(false);

    static void Clear(Transform t)
    {
        foreach (Transform c in t) Object.Destroy(c.gameObject);
    }

    // ================================================================ roster page

    List<HeroDefinition> Ordered()
    {
        var inv = PlayerInventory.Current;
        var prog = PlayerHeroes.Current;
        var team = PlayerLineup.Load();
        IEnumerable<HeroDefinition> list = LiveGameData.FilterRoster(GameCatalog.Instance.heroes.Where(h => h != null));
        list = filter switch
        {
            Filter.Owned => list.Where(h => inv.OwnsHero(h.name)),
            Filter.Team => list.Where(h => team.Of(h.name) != null),
            Filter.Locked => list.Where(h => !inv.OwnsHero(h.name)),
            _ => list,
        };
        // the ones you have first, then the rest (dimmed, "not yet summoned")
        var owned = list.OrderByDescending(h => inv.OwnsHero(h.name));
        return sort switch
        {
            Sort.Level => owned.ThenByDescending(h => prog.Level(h.name)).ThenByDescending(h => prog.RarityOf(h.name)).ThenBy(h => h.displayName).ToList(),
            Sort.Name => owned.ThenBy(h => h.displayName).ToList(),
            _ => owned.ThenByDescending(h => prog.RarityOf(h.name)).ThenByDescending(h => prog.Level(h.name))
                      .ThenByDescending(h => inv.HeroShards(h.name)).ThenBy(h => h.displayName).ToList(),
        };
    }

    void Populate()
    {
        var inv = PlayerInventory.Current;
        var team = PlayerLineup.Load();
        var all = LiveGameData.FilterRoster(GameCatalog.Instance.heroes.Where(h => h != null)).ToList();
        v.count.text = $"{all.Count(h => inv.OwnsHero(h.name))} / {all.Count} in roster";
        v.sortLabel.text = sort.ToString();
        for (int i = 0; i < v.filters.Length; i++)
        {
            bool on = i == (int)filter;
            ((Image)v.filters[i].targetGraphic).sprite = on ? v.chipOn : v.chipOff;
            var label = v.filters[i].GetComponentInChildren<TMPro.TMP_Text>();
            if (label != null) label.color = on ? Ink : new Color(0.91f, 0.84f, 0.73f);
        }

        // one section a pantheon, the player's civilization's first; each keeps the filter's order (user 2027-01-02)
        var ordered = Ordered();
        shown.Clear();
        Clear(v.rosterContent);
        var teams = HeroDuties.Lineups();
        foreach (var pantheon in Pantheons.OrderFor(CivClient.Current?.civ))
        {
            var heroes = ordered.Where(h => Pantheons.Of(h.name) == pantheon).ToList();
            if (heroes.Count == 0) continue;
            shown.AddRange(heroes);   // the details' arrows step in the order shown
            var sec = Object.Instantiate(UiScreens.Instance.heroSection, v.rosterContent, false);
            sec.name = pantheon;
            bool folded = Folded.Contains(pantheon);
            int inPantheon = all.Count(h => Pantheons.Of(h.name) == pantheon);
            sec.title.text = pantheon;
            sec.count.text = $"{all.Count(h => Pantheons.Of(h.name) == pantheon && inv.OwnsHero(h.name))} / {inPantheon}";
            sec.arrow.localEulerAngles = new Vector3(0f, 0f, folded ? 90f : 0f);
            sec.grid.gameObject.SetActive(!folded);
            string p = pantheon;
            sec.header.onClick.AddListener(() => { if (!Folded.Remove(p)) Folded.Add(p); Populate(); });
            if (!folded) foreach (var h in heroes) Card(h, teams.TryGetValue(h.name, out var inTeams) ? inTeams : null, inv.OwnsHero(h.name), inv.HeroShards(h.name), sec.grid);
        }
        if (shown.Count == 0) Say(filter == Filter.All ? "Summon heroes at the Summon Shrine" : "No heroes here", (RectTransform)v.filters[(int)filter].transform);

        if (DetailsOpen)
        {
            if (selected == null || GameCatalog.Instance.Hero(selected) == null) CloseDetails();
            else ShowSelected();
        }
    }

    /// <summary>Opens the section of this hero's pantheon (the tutorial points at a card, which a folded section hides).</summary>
    public void Unfold(string hero)
    {
        if (Folded.Remove(Pantheons.Of(hero)) && IsOpen) Populate();
    }

    /// <summary>The pantheons folded shut this session.</summary>
    static readonly HashSet<string> Folded = new HashSet<string>();

    void Card(HeroDefinition h, List<string> inTeams, bool owned, int shards, Transform parent)
    {
        var t = Object.Instantiate(UiScreens.Instance.heroTile, parent, false);
        t.name = h.name;
        t.button.onClick.AddListener(() => OpenDetails(h.name));
        var prog = PlayerHeroes.Current.Hero(h.name);
        int r = (int)prog.rarity;
        if (t.frame != null && v.rarityFrames != null && r < v.rarityFrames.Length) t.frame.sprite = v.rarityFrames[owned ? r : 0];
        if (t.frame != null) t.frame.color = owned ? Color.white : new Color(0.8f, 0.8f, 0.8f);
        t.face.sprite = HeroMenuArt.Portrait(h);
        t.face.color = owned ? Color.white : LockedTint;
        if (t.backdrop != null) t.backdrop.gameObject.SetActive(false);
        t.heroName.text = LiveGameData.DisplayName(h);
        if (t.level != null) t.level.text = owned ? $"Lv.{prog.level}" : "";
        if (t.stars != null)
            for (int i = 0; i < t.stars.Length; i++)
            {
                t.stars[i].gameObject.SetActive(owned);
                t.stars[i].sprite = i <= r ? v.star : v.starOff;
            }
        if (t.upBadge != null) t.upBadge.SetActive(owned && PlayerHeroes.Current.CanStarUp(h.name));
        if (t.dot != null) t.dot.SetActive(PlayerInventory.Current.CanCombineHero(h.name));
        t.role.Show(h);
        t.ShowTeams(owned ? inTeams : null);
        t.lockedTag.SetActive(!owned);
        t.lockedText.text = PlayerInventory.Current.CanCombineHero(h.name) ? "COMBINE"
                          : shards > 0 ? $"{shards}/{PlayerInventory.ShardsPerUnit}" : "LOCKED";
        if (t.selection != null) t.selection.SetActive(false);
    }

    // ================================================================ details page

    void OpenDetails(string hero)
    {
        selected = hero;
        v.details.SetActive(true);
        v.details.transform.SetAsLastSibling();
        v.message.transform.SetAsLastSibling();
        ShowSelected();
    }

    void CloseDetails()
    {
        StopIdle();
        popup.Close();
        picker.Close();
        v.details.SetActive(false);
    }

    /// <summary>The arrows: the previous / next hero in the roster's current filter and order.</summary>
    void Step(int dir)
    {
        if (shown.Count == 0) return;
        int i = shown.FindIndex(h => h.name == selected);
        i = ((i < 0 ? 0 : i + dir) % shown.Count + shown.Count) % shown.Count;
        selected = shown[i].name;
        ShowSelected();
    }

    string barsHero;   // the hero the exp / shard bars last showed

    void ShowSelected()
    {
        var cat = GameCatalog.Instance;
        var h = cat.Hero(selected);
        Clear(v.statsGrid);
        Clear(v.skillsList);
        Clear(v.stars);
        if (h == null) { CloseDetails(); return; }
        bool many = shown.Count > 1;
        v.prev.gameObject.SetActive(many);
        v.next.gameObject.SetActive(many);

        bool owned = PlayerInventory.Current.OwnsHero(h.name);
        int shardCount = PlayerInventory.Current.HeroShards(h.name);
        var prog = PlayerHeroes.Current.Hero(h.name);
        int r = (int)prog.rarity;
        StartIdle(h);
        v.hero.color = owned ? Color.white : LockedTint;
        if (v.stageFrame != null && v.rarityFrames != null && r < v.rarityFrames.Length) v.stageFrame.sprite = v.rarityFrames[owned ? r : 0];
        v.lockedBanner.SetActive(!owned);
        v.lockedText.text = shardCount > 0 ? $"Not yet summoned · {shardCount}/{PlayerInventory.ShardsPerUnit} shards" : "Not yet summoned";
        v.heroName.text = LiveGameData.DisplayName(h);
        v.role.Show(h);

        v.rarity.text = Progression.RarityName(prog.rarity);
        int total = (int)Progression.TopRarity + 1;
        for (int i = 0; i < total; i++) Star(v.stars, i <= r ? v.star : v.starOff);

        int cap = Progression.LevelCap(prog.rarity), need = Progression.XpToNext(prog.level);
        bool atCap = prog.level >= cap;
        v.level.text = prog.level.ToString();
        v.exp.text = atCap
            ? (prog.rarity >= Progression.TopRarity
                ? $"Level {prog.level} / {cap} · max level"   // the top rarity: nothing left to star up
                : $"Level {prog.level} / {cap} · <color=#{Alert}>max: star up</color>")
            : $"Level {prog.level} / {cap} · EXP {prog.xp} / {need}";
        // the bars slide only for the same hero's progress; paging to another hero just shows theirs
        bool sameHero = barsHero == h.name;
        barsHero = h.name;
        float exp = atCap ? 1f : prog.xp / (float)need;
        if (sameHero) v.expBar.Value = exp; else v.expBar.SetInstant(exp);

        var s = PlayerHeroes.Current.StatsOf(h);
        Stat("HP", "Health", PlayerHeroes.Current.MaxHealthOf(h), new Color(0.88f, 0.33f, 0.3f));
        Stat("ATK", "Attack", s.attack, new Color(0.93f, 0.55f, 0.2f));
        Stat("DEF", "Defense", s.defense, new Color(0.25f, 0.55f, 0.85f));
        Stat("SPD", "Speed", s.speed, new Color(0.3f, 0.7f, 0.4f));
        Stat("ARM", "Armour", s.armour, new Color(0.47f, 0.52f, 0.58f));
        Stat("INT", "Intellect", s.intelligence, new Color(0.55f, 0.38f, 0.85f));
        Stat("LCK", "Luck", s.luck, new Color(0.85f, 0.65f, 0.1f));

        SkillRow(h.skills != null ? SkillScaler.Scaled(h.skills.unique, Progression.SignatureLevel(PlayerHeroes.Current.Level(h.name))) : null, -1, h, owned);
        for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
            SkillRow(cat.Skill(PlayerLoadouts.Current.Get(h.name, i)), i, h, owned);

        bool top = prog.rarity >= Progression.TopRarity;
        int cost = owned ? (top ? 0 : Progression.StarUpCost(prog.rarity)) : PlayerInventory.ShardsPerUnit;
        bool canCombine = !owned && PlayerInventory.Current.CanCombineHero(h.name);
        bool canStar = (owned && PlayerHeroes.Current.CanStarUp(h.name)) || canCombine;
        v.shardLabel.text = canCombine ? "Enough shards: combine them into the hero!"
                          : !owned ? $"Collect {PlayerInventory.ShardsPerUnit} shards to combine the hero"
                          : top ? "Mythic: the highest rarity"
                          : $"Star up to <color=#{UiKit.Hex(Color.Lerp(Progression.RarityColor(prog.rarity + 1), Ink, 0.4f))}>{Progression.RarityName(prog.rarity + 1)}</color> · +{Mathf.RoundToInt(Progression.PerRarity * 100)}% stats, Lv {Progression.LevelCap(prog.rarity + 1)} max";
        v.starUpLabel.text = canCombine ? "Combine" : !owned ? "Locked" : top ? "Max" : "Star Up";
        ((Image)v.starUp.targetGraphic).sprite = canStar ? v.buttonOn : v.buttonOff;
        v.shardText.text = top ? "" : $"{shardCount}/{cost}";
        float shardFill = top ? 1f : shardCount / (float)Mathf.Max(1, cost);
        if (sameHero) v.shardBar.Value = shardFill; else v.shardBar.SetInstant(shardFill);
    }

    static void Star(RectTransform row, Sprite sprite)
    {
        var go = new GameObject("Star", typeof(RectTransform), typeof(Image), typeof(LayoutElement)) { layer = 5 };
        go.transform.SetParent(row, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        var le = go.GetComponent<LayoutElement>();
        le.preferredWidth = le.preferredHeight = 46f;
    }

    // ================================================================ stage animation

    const float StageHeight = 660f;   // the tallest Idle frame gets this height on the stage

    void StartIdle(HeroDefinition h)
    {
        // Star-up spends shards and saves, which refreshes this page for the hero already on stage.
        // Unloading that Idle sheet and loading it again in the same frame gives the Image a sprite
        // whose texture is already gone, so the hero disappears until a later load (other hero, or reopen).
        if (h != null && idleHero == h.name && idleFrames != null && idleFrames.Length > 0 && idleFrames[0] != null)
        {
            v.hero.enabled = true;
            int i = idleShown >= 0 && idleShown < idleFrames.Length ? idleShown : 0;
            if (idleFrames[i] != null) v.hero.sprite = idleFrames[i];
            return;
        }

        StopIdle();
        idleFrames = HeroMenuArt.Idle(h);
        idleHero = h != null ? h.name : null;
        idleAnim = h != null ? h.GetAnimation(HeroAnimation.Idle) : null;
        idleTime = 0f;
        idleShown = -1;
        float tallest = 1f, widest = 1f;
        foreach (var f in idleFrames) { tallest = Mathf.Max(tallest, f.rect.height); widest = Mathf.Max(widest, f.rect.width); }
        idleScale = Mathf.Min(StageHeight / tallest, 640f / widest);
        v.hero.enabled = idleFrames.Length > 0;
        AnimateIdle();
    }

    void StopIdle()
    {
        HeroMenuArt.Release(idleFrames);
        idleFrames = null;
        idleHero = null;
    }

    /// <summary>Shows the Idle frame for the time; each frame at its own size around its pivot, so the feet stay put.</summary>
    void AnimateIdle()
    {
        if (idleFrames == null || idleFrames.Length == 0) return;
        idleTime += Time.unscaledDeltaTime;
        int i = 0;
        if (idleAnim != null && idleAnim.Duration > 0f && idleAnim.frames.Count == idleFrames.Length)
            i = Mathf.Max(0, idleAnim.FrameAtLoopTime(idleTime / idleAnim.Duration));
        else i = (int)(idleTime * 8f) % idleFrames.Length;
        if (i == idleShown) return;
        idleShown = i;
        var sp = idleFrames[i];
        var rt = v.hero.rectTransform;
        v.hero.sprite = sp;
        v.hero.preserveAspect = false;
        rt.pivot = new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height);
        rt.sizeDelta = sp.rect.size * idleScale;
    }

    void StarUp()
    {
        var inv = PlayerInventory.Current;
        var at = (RectTransform)v.starUp.transform;
        if (!inv.OwnsHero(selected))
        {
            if (inv.CombineHero(selected))
            {
                Say($"{GameCatalog.Instance.Hero(selected)?.displayName ?? selected} joins your heroes!", at);
                Populate();
                ShowSelected();
            }
            else Say($"Collect {PlayerInventory.ShardsPerUnit} shards or summon this hero to unlock them", at);
            return;
        }
        var r = PlayerHeroes.Current.RarityOf(selected);
        if (r >= Progression.TopRarity) { Say("Already Mythic: the highest rarity", at); return; }
        int cost = Progression.StarUpCost(r);
        if (inv.HeroShards(selected) < cost) { Say($"Need {cost} shards to star up ({inv.HeroShards(selected)} now)", at); return; }
        if (PlayerHeroes.Current.StarUp(selected))
        {
            var name = GameCatalog.Instance.Hero(selected)?.displayName ?? selected;
            Say($"{name} is now {Progression.RarityName(PlayerHeroes.Current.RarityOf(selected))}!", at);
            ShowSelected();
        }
    }

    void Stat(string shortName, string label, int value, Color color)
    {
        var item = Object.Instantiate(UiScreens.Instance.statItem, v.statsGrid, false);
        item.name = label;
        item.Set(shortName, label, value, color);
    }

    /// <summary>One skill row: the signature (slot -1) or an equip slot (0, 1), empty or filled.</summary>
    void SkillRow(SkillDefinition s, int slot, HeroDefinition h, bool owned)
    {
        bool signature = slot < 0;
        var row = Object.Instantiate(UiScreens.Instance.skillRow, v.skillsList, false);
        row.name = signature ? "Signature" : "Slot" + (slot + 2);
        row.signatureFrame.SetActive(signature);
        row.button.onClick.AddListener(() =>
        {
            if (!owned && !signature) { Say($"Summon {h.displayName} to equip skills", (RectTransform)row.transform); return; }
            if (s == null) { if (!signature) OpenPicker(h, slot); }
            else popup.Show(s, signature ? $"Signature · Lv {Progression.SignatureLevel(PlayerHeroes.Current.Level(h.name))}" : $"Equip slot {slot + 2}", owned ? h.displayName : h.displayName + " (not yet summoned)",
                            signature ? null : (System.Action)(() => OpenPicker(h, slot)),
                            signature ? null : (System.Action)(() => { PlayerLoadouts.Current.Set(h.name, slot, null); popup.Close(); Say($"{s.DisplayName} unequipped", v.skillsList); }),
                            signature ? null : (System.Action<string>)(m => Say(m, v.skillsList)));
        });

        SkillIcon(ui, row, s);
        if (!owned && !signature) Dim(row.iconHolder);
        row.title.text = s != null ? s.DisplayName : owned || signature ? "Empty slot" : "Locked slot";
        row.title.color = s != null ? Ink : InkSoft;
        row.sub.text = s == null ? (owned ? "Tap to equip a skill" : "Summon this hero to equip skills")
                     : $"<color=#{UiKit.Hex(Color.Lerp(TypeColor(s), Ink, 0.35f))}>{TypeName(s)}</color> · {Trigger(s)}"
                       + (signature ? $" · Lv {Progression.SignatureLevel(PlayerHeroes.Current.Level(h.name))}" : "");
    }

    /// <summary>The skill's icon in a row; skills without art get the old coloured gem.</summary>
    public static void SkillIcon(UiKit ui, SkillRowView row, SkillDefinition s)
    {
        bool hasIcon = s != null && s.icon != null;
        row.icon.gameObject.SetActive(hasIcon);
        if (hasIcon) { row.icon.sprite = s.icon; return; }
        var gem = Gem(ui, row.iconHolder, s, row.iconHolder.rect.width > 0 ? row.iconHolder.rect.width : 72f);
        UiKit.Stretch(gem);
    }

    void OpenPicker(HeroDefinition h, int slot)
    {
        var cat = GameCatalog.Instance;
        var loadouts = PlayerLoadouts.Current;
        picker.SetSkills(PlayerInventory.Current.OwnedSkills(cat));
        picker.Open($"{h.displayName} · equip slot {slot + 2}", "Each equip skill can be on one hero at a time: picking one moves it here",
            cat.Skill(loadouts.Get(h.name, slot)),
            s =>
            {
                var owner = loadouts.OwnerOf(s.name);
                if (owner == null) return "";
                if (owner == h.name) return "On this hero";
                var oh = cat.Hero(owner);
                return $"On {(oh != null ? oh.displayName : owner)}";
            },
            s =>
            {
                popup.Close();
                loadouts.Set(h.name, slot, s != null ? s.name : null);
                Say(s != null ? $"{s.DisplayName} equipped on {h.displayName}" : "Slot cleared", v.skillsList);
            });
    }
}
