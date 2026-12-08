using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// The Heroes screen (H in the Town): your heroes down the left, the selected hero standing on a glowing platform in
/// the middle, and on the right their level, stats, skills (signature + 2 equip slots) and star-up shards.
/// Tapping a skill opens its details; equip slots can be changed or cleared there (or by tapping an empty slot).
/// Level, EXP, rarity (one star per rarity step) and stats come from PlayerHeroes; STAR UP spends spare shards.
/// </summary>
public class HeroesScreen
{
    enum Sort { Name, Shards, Team }

    const float TileW = 162, TileH = 190;
    const float GridHover = 1.035f;   // gentle, so a hovered tile and its gold frame stay inside the scroll area

    readonly UiKit ui;
    readonly RectTransform root, rosterContent, statsGrid, skillsList;
    readonly ScrollRect rosterScroll;
    readonly TMP_Text countLabel, sortLabel, heroName, rarity, levelText, expText, shardText, message;
    readonly Image heroImage, expFill, shardFill;
    readonly SkillPicker picker;
    readonly RectTransform rarityBox, lockedBanner;
    readonly TMP_Text shardLabel, starUpLabel, lockedText;
    readonly Image starUpImage;
    static readonly Color LockedTint = new Color(0.32f, 0.29f, 0.42f, 1f);
    RectTransform starRow;
    readonly SkillPopup popup;
    readonly List<(string hero, RectTransform tile)> tiles = new List<(string, RectTransform)>();
    Sort sort = Sort.Name;
    string selected;
    float messageUntil;

    public bool IsOpen => root.gameObject.activeSelf;

    public HeroesScreen(UiKit ui, RectTransform canvasRoot)
    {
        this.ui = ui;
        root = UiKit.Make("HeroesScreen", canvasRoot);
        UiKit.Stretch(root);
        UiKit.Img(root, null, ScreenBg);
        SummonArt.Deco(root, "Glow", SummonArt.Glow, new Color(0.45f, 0.26f, 0.85f, 0.6f), new Vector2(1700f, 1300f), new Vector2(-60f, -120f));

        BackButton(root, Close);
        ScreenTitle(ui, root, "HEROES");

        // ---------------------------------------------------------------- roster (left)
        var roster = At(UiKit.Make("Roster", root), TopLeft, new Vector2(36f, -126f), new Vector2(390f, 0f));
        roster.anchorMin = new Vector2(0f, 0f);
        roster.offsetMin = new Vector2(36f, 36f);
        roster.offsetMax = new Vector2(426f, -126f);
        Rounded(roster, PanelFill, 20f);
        Frame(roster, new Color(1f, 0.82f, 0.48f, 0.3f), 20f);

        countLabel = ui.Text(roster, "", 24, Gold, TextAlignmentOptions.Left, true);
        At(countLabel.rectTransform, TopLeft, new Vector2(18f, -14f), new Vector2(170f, 44f));
        var sortBtn = At(UiKit.Make("Sort", roster), TopRight, new Vector2(-14f, -14f), new Vector2(190f, 44f));
        Rounded(sortBtn, new Color(1f, 1f, 1f, 0.08f), 22f);
        Clickable(sortBtn, () => { sort = (Sort)(((int)sort + 1) % 3); Populate(); });
        sortLabel = ui.Text(sortBtn, "", 19, new Color(0.9f, 0.86f, 1f), TextAlignmentOptions.Center, true);
        UiKit.Stretch(sortLabel.rectTransform, 0, 0, 0, 2);

        var area = UiKit.Make("Tiles", roster);
        UiKit.Stretch(area, 14, 70, 10, 12);
        rosterContent = UiKit.ScrollArea(area, false, out rosterScroll);
        var g = rosterContent.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(TileW, TileH);
        g.spacing = new Vector2(12f, 12f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 2;
        g.padding = new RectOffset(12, 12, 12, 12);   // room for the hover grow + gold frame
        rosterContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // ---------------------------------------------------------------- stage (middle)
        var stage = UiKit.Make("Stage", root);
        stage.anchorMin = new Vector2(0f, 0f);
        stage.anchorMax = new Vector2(1f, 1f);
        stage.offsetMin = new Vector2(450f, 36f);
        stage.offsetMax = new Vector2(-700f, -100f);
        var platform = SummonArt.Deco(stage, "Platform", SummonArt.Glow, new Color(1f, 0.78f, 0.4f, 0.75f), new Vector2(620f, 170f), Vector2.zero);
        At(platform.rectTransform, Bottom, new Vector2(0f, 120f), new Vector2(620f, 170f));
        var ring = SummonArt.Deco(stage, "Ring", SummonArt.Ring, new Color(1f, 0.85f, 0.5f, 0.55f), Vector2.zero, Vector2.zero);
        At(ring.rectTransform, Bottom, new Vector2(0f, 150f), new Vector2(520f, 110f));
        var heroRt = At(UiKit.Make("Hero", stage), Bottom, new Vector2(0f, 175f), new Vector2(640f, 640f));
        heroImage = heroRt.gameObject.AddComponent<Image>();
        heroImage.preserveAspect = true;
        heroImage.raycastTarget = false;

        heroName = ui.Text(stage, "", 60, TitleGold, TextAlignmentOptions.Left, true);
        At(heroName.rectTransform, BottomLeft, new Vector2(20f, 64f), new Vector2(720f, 76f));
        heroName.outlineWidth = 0.18f;
        heroName.outlineColor = Ink;
        var rarityRt = rarityBox = At(UiKit.Make("Rarity", stage), BottomLeft, new Vector2(20f, 8f), new Vector2(330f, 50f));
        Rounded(rarityRt, new Color(0.04f, 0.02f, 0.12f, 0.6f), 14f);
        rarity = ui.Text(rarityRt, "", 24, Gold, TextAlignmentOptions.Left, true);
        UiKit.Stretch(rarity.rectTransform, 18, 0, 10, 3);

        // "not yet summoned" banner over the platform (only for heroes you don't have)
        lockedBanner = At(UiKit.Make("Locked", stage), Top, new Vector2(0f, -40f), new Vector2(480f, 64f));
        Rounded(lockedBanner, new Color(0.04f, 0.02f, 0.12f, 0.85f), 32f);
        Frame(lockedBanner, new Color(1f, 1f, 1f, 0.3f), 32f);
        lockedText = ui.Text(lockedBanner, "", 24, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(lockedText.rectTransform, 10, 0, 10, 3);

        // ---------------------------------------------------------------- details (right)
        var panel = UiKit.Make("Details", root);
        panel.anchorMin = new Vector2(1f, 0f);
        panel.anchorMax = new Vector2(1f, 1f);
        panel.pivot = new Vector2(1f, 0.5f);
        panel.offsetMin = new Vector2(-676f, 36f);
        panel.offsetMax = new Vector2(-36f, -36f);
        Rounded(panel, PanelFill, 24f);
        Frame(panel, new Color(1f, 0.82f, 0.48f, 0.35f), 24f);

        // level diamond + EXP
        var diamond = At(UiKit.Make("Level", panel), TopLeft, new Vector2(46f, -38f), new Vector2(92f, 92f));
        var dBg = UiKit.Make("Bg", diamond);
        UiKit.Stretch(dBg);
        dBg.localRotation = Quaternion.Euler(0f, 0f, 45f);
        dBg.localScale = Vector3.one * 0.72f;
        Rounded(dBg, new Color(0.3f, 0.17f, 0.56f), 16f);
        Frame(dBg, Gold, 16f);
        levelText = ui.Text(diamond, "1", 40, TitleGold, TextAlignmentOptions.Center, true);
        UiKit.Stretch(levelText.rectTransform, 0, 0, 0, 4);
        expText = ui.Text(panel, "", 21, Lilac, TextAlignmentOptions.Left);
        At(expText.rectTransform, TopLeft, new Vector2(170f, -40f), new Vector2(440f, 30f));
        var expBar = At(UiKit.Make("Exp", panel), TopLeft, new Vector2(170f, -80f), new Vector2(440f, 16f));
        Rounded(expBar, new Color(0f, 0f, 0f, 0.5f), 8f);
        expFill = Bar(expBar, new Color(0.66f, 0.48f, 1f));

        // stats
        var statsBox = UiKit.Make("Stats", panel);
        statsBox.anchorMin = new Vector2(0f, 1f);
        statsBox.anchorMax = new Vector2(1f, 1f);
        statsBox.pivot = new Vector2(0.5f, 1f);
        statsBox.offsetMin = new Vector2(24f, -390f);
        statsBox.offsetMax = new Vector2(-24f, -150f);
        Rounded(statsBox, new Color(1f, 1f, 1f, 0.05f), 16f);
        statsGrid = UiKit.Make("Grid", statsBox);
        UiKit.Stretch(statsGrid, 20, 14, 20, 14);
        var sg = statsGrid.gameObject.AddComponent<GridLayoutGroup>();
        sg.cellSize = new Vector2(264f, 50f);
        sg.spacing = new Vector2(24f, 4f);
        sg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        sg.constraintCount = 2;

        // skills
        skillsList = UiKit.Make("Skills", panel);
        skillsList.anchorMin = new Vector2(0f, 1f);
        skillsList.anchorMax = new Vector2(1f, 1f);
        skillsList.pivot = new Vector2(0.5f, 1f);
        skillsList.offsetMin = new Vector2(24f, -680f);
        skillsList.offsetMax = new Vector2(-24f, -410f);
        var sv = skillsList.gameObject.AddComponent<VerticalLayoutGroup>();
        sv.spacing = 12;
        sv.childControlWidth = sv.childControlHeight = true;
        sv.childForceExpandWidth = true;
        sv.childForceExpandHeight = false;

        // star-up
        shardLabel = ui.Text(panel, "Star-up shards", 19, Lilac, TextAlignmentOptions.Left);
        At(shardLabel.rectTransform, BottomLeft, new Vector2(26f, 70f), new Vector2(310f, 28f));
        shardLabel.enableAutoSizing = true;
        shardLabel.fontSizeMin = 13;
        shardLabel.fontSizeMax = 19;
        var shardBar = At(UiKit.Make("ShardBar", panel), BottomLeft, new Vector2(26f, 44f), new Vector2(300f, 16f));
        Rounded(shardBar, new Color(0f, 0f, 0f, 0.5f), 8f);
        shardFill = Bar(shardBar, new Color(0.66f, 0.48f, 1f));
        shardText = ui.Text(panel, "", 24, Color.white, TextAlignmentOptions.Left, true);
        At(shardText.rectTransform, BottomLeft, new Vector2(340f, 34f), new Vector2(90f, 36f));
        var starUp = ActionButton(ui, panel, "STAR UP", true, StarUp);
        starUpLabel = starUp.GetComponentInChildren<TMP_Text>();
        starUpImage = starUp.GetComponent<Image>();
        At((RectTransform)starUp.transform, BottomRight, new Vector2(-24f, 24f), new Vector2(196f, 70f));
        UiKit.Layout(starUp.gameObject).ignoreLayout = true;

        message = ui.Text(root, "", 26, new Color(1f, 0.85f, 0.55f), TextAlignmentOptions.Center, true);
        At(message.rectTransform, Top, new Vector2(0f, -40f), new Vector2(900f, 50f));
        message.outlineWidth = 0.2f;
        message.outlineColor = Ink;

        picker = new SkillPicker(ui, canvasRoot, new SkillDefinition[0]);
        popup = new SkillPopup(ui, canvasRoot);

        PlayerInventory.Changed += OnChanged;
        PlayerLoadouts.Changed += OnChanged;
        PlayerHeroes.Changed += OnChanged;
        root.gameObject.SetActive(false);
    }

    static Image Bar(RectTransform bar, Color color)
    {
        var fill = UiKit.Make("Fill", bar);
        fill.anchorMin = fill.anchorMax = fill.pivot = new Vector2(0f, 0.5f);
        fill.sizeDelta = new Vector2(0f, bar.sizeDelta.y);
        return Rounded(fill, color, bar.sizeDelta.y / 2f);
    }

    static void SetBar(Image fill, float frac)
    {
        var bar = (RectTransform)fill.transform.parent;
        float w = bar.sizeDelta.x, h = bar.sizeDelta.y;
        fill.gameObject.SetActive(frac > 0f);
        fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(h, w * Mathf.Clamp01(frac)), h);
    }

    // ================================================================ open / close

    public void Open()
    {
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        message.text = "";
        Populate();
        rosterScroll.verticalNormalizedPosition = 1f;
    }

    public void Close()
    {
        popup.Close();
        picker.Close();
        root.gameObject.SetActive(false);
    }

    /// <summary>Esc: closes the topmost thing (picker, popup, then the screen).</summary>
    public void Back()
    {
        if (picker.IsOpen) picker.Close();
        else if (popup.IsOpen) popup.Close();
        else Close();
    }

    public void Tick()
    {
        if (message.text.Length > 0 && Time.unscaledTime > messageUntil) message.text = "";
    }

    void OnChanged() { if (root != null && root.gameObject.activeSelf) Populate(); }

    public void Dispose()
    {
        PlayerInventory.Changed -= OnChanged;
        PlayerLoadouts.Changed -= OnChanged;
        PlayerHeroes.Changed -= OnChanged;
    }

    void Say(string msg)
    {
        message.text = msg;
        messageUntil = Time.unscaledTime + 2.5f;
        message.transform.SetAsLastSibling();
    }

    // ================================================================ content

    List<HeroDefinition> Owned()
    {
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;
        var team = PlayerLineup.Load();
        // every hero in the game: the ones you have first, then the rest (shown dimmed, "not yet summoned")
        var list = cat.heroes.Where(h => h != null).ToList();
        var owned = list.OrderByDescending(h => inv.OwnsHero(h.name));
        return sort switch
        {
            Sort.Shards => owned.ThenByDescending(h => inv.HeroShards(h.name)).ThenBy(h => h.displayName).ToList(),
            Sort.Team => owned.ThenByDescending(h => team.Of(h.name) != null).ThenBy(h => h.displayName).ToList(),
            _ => owned.ThenBy(h => h.displayName).ToList(),
        };
    }

    void Populate()
    {
        var inv = PlayerInventory.Current;
        var heroes = Owned();
        var team = PlayerLineup.Load();
        countLabel.text = $"{heroes.Count(h => inv.OwnsHero(h.name))} / {heroes.Count}";
        sortLabel.text = "Sort: " + (sort == Sort.Team ? "In team" : sort.ToString());

        if (heroes.Count == 0) selected = null;
        else if (selected == null || heroes.All(h => h.name != selected)) selected = heroes[0].name;

        foreach (Transform c in rosterContent) Object.Destroy(c.gameObject);
        tiles.Clear();
        foreach (var h in heroes) tiles.Add((h.name, Tile(h, team.Of(h.name) != null, inv.OwnsHero(h.name), inv.HeroShards(h.name))));

        ShowSelected();
    }

    RectTransform Tile(HeroDefinition h, bool inTeam, bool owned, int shards)
    {
        var rt = UiKit.Make(h.name, rosterContent);
        Rounded(rt, owned ? new Color(0.24f, 0.14f, 0.47f) : new Color(0.1f, 0.06f, 0.2f), 16f);
        Clickable(rt, () => { selected = h.name; ShowSelected(); }, GridHover);
        var face = UiKit.Make("Face", rt);
        UiKit.Stretch(face, 8, 8, 8, 40);
        var img = face.gameObject.AddComponent<Image>();
        img.sprite = h.FaceSprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        if (!owned)
        {
            img.color = LockedTint;
            var tag = At(UiKit.Make("Locked", rt), TopLeft, new Vector2(6f, -6f), new Vector2(shards > 0 ? 70f : 120f, 24f));
            Rounded(tag, new Color(0.04f, 0.02f, 0.12f, 0.85f), 10f);
            var t = ui.Text(tag, shards > 0 ? $"{shards}/{PlayerInventory.ShardsPerUnit}" : "NOT SUMMONED", 14,
                            shards > 0 ? new Color(0.8f, 0.68f, 1f) : Lilac, TextAlignmentOptions.Center, true);
            UiKit.Stretch(t.rectTransform, 0, 0, 0, 1);
        }
        var strip = At(UiKit.Make("Name", rt), Bottom, Vector2.zero, new Vector2(TileW, 40f));
        Rounded(strip, new Color(0.04f, 0.02f, 0.12f, 0.85f), 16f);
        var n = ui.Text(strip, h.displayName, 20, owned ? Color.white : Lilac, TextAlignmentOptions.Center, true);
        UiKit.Stretch(n.rectTransform, 4, 0, 4, 3);
        n.enableAutoSizing = true;
        n.fontSizeMin = 13;
        n.fontSizeMax = 20;
        if (inTeam)
        {
            var tag = At(UiKit.Make("InTeam", rt), TopLeft, new Vector2(6f, -6f), new Vector2(86f, 24f));
            Rounded(tag, new Color(0.91f, 0.45f, 0.1f), 10f);
            var t = ui.Text(tag, "IN TEAM", 14, Color.white, TextAlignmentOptions.Center, true);
            UiKit.Stretch(t.rectTransform, 0, 0, 0, 1);
        }
        var frame = Frame(rt, new Color(1f, 1f, 1f, 0.15f), 16f);
        frame.name = "Selection";
        return rt;
    }

    void ShowSelected()
    {
        foreach (var (hero, tile) in tiles)
            tile.Find("Selection").GetComponent<Image>().color = hero == selected ? Gold : new Color(1f, 1f, 1f, 0.15f);

        var cat = GameCatalog.Instance;
        var h = cat.Hero(selected);
        foreach (Transform c in statsGrid) Object.Destroy(c.gameObject);
        foreach (Transform c in skillsList) Object.Destroy(c.gameObject);
        heroImage.enabled = h != null;
        if (h == null)
        {
            heroName.text = "No heroes yet";
            rarity.text = "";
            if (starRow != null) Object.Destroy(starRow.gameObject);
            Say("Summon heroes at the Summon Shrine");
            return;
        }

        bool owned = PlayerInventory.Current.OwnsHero(h.name);
        int shardCount = PlayerInventory.Current.HeroShards(h.name);
        heroImage.sprite = h.PreviewSprite;
        heroImage.color = owned ? Color.white : LockedTint;
        lockedBanner.gameObject.SetActive(!owned);
        lockedText.text = shardCount > 0 ? $"Not yet summoned  ·  <color=#cbb8f0>{shardCount}/{PlayerInventory.ShardsPerUnit} shards</color>"
                                         : "Not yet summoned";
        heroName.text = h.displayName;
        heroName.color = owned ? TitleGold : Lilac;
        var prog = PlayerHeroes.Current.Hero(h.name);
        rarity.text = Progression.RarityName(prog.rarity);
        rarity.color = Progression.RarityColor(prog.rarity);
        if (starRow != null) Object.Destroy(starRow.gameObject);
        starRow = Stars(rarityBox, (int)prog.rarity + 1, (int)Progression.TopRarity + 1, 26f);
        At(starRow, new Vector2(0f, 0.5f), new Vector2(150f, 0f), starRow.sizeDelta);
        int cap = Progression.LevelCap(prog.rarity), need = Progression.XpToNext(prog.level);
        bool atCap = prog.level >= cap;
        levelText.text = prog.level.ToString();
        expText.text = atCap
            ? $"Level {prog.level} / {cap}   ·   <color=#ff9a9a>max for {rarity.text}: star up</color>"
            : $"Level {prog.level} / {cap}   ·   EXP {prog.xp} / {need}";
        SetBar(expFill, atCap ? 1f : prog.xp / (float)need);

        var s = PlayerHeroes.Current.StatsOf(h);
        Stat("HP", "HP", PlayerHeroes.Current.MaxHealthOf(h), new Color(1f, 0.6f, 0.6f));
        Stat("ATK", "Attack", s.attack, new Color(1f, 0.69f, 0.44f));
        Stat("DEF", "Defense", s.defense, new Color(0.56f, 0.82f, 1f));
        Stat("SPD", "Speed", s.speed, new Color(0.56f, 0.94f, 0.66f));
        Stat("ARM", "Armour", s.armour, new Color(0.79f, 0.83f, 0.88f));
        Stat("INT", "Intelligence", s.intelligence, new Color(0.79f, 0.66f, 1f));
        Stat("LCK", "Luck", s.luck, new Color(1f, 0.89f, 0.48f));

        SkillRow(h.skills != null ? h.skills.unique : null, -1, h, owned);
        for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
            SkillRow(cat.Skill(PlayerLoadouts.Current.Get(h.name, i)), i, h, owned);

        int shards = shardCount;
        bool top = prog.rarity >= Progression.TopRarity;
        int cost = owned ? (top ? 0 : Progression.StarUpCost(prog.rarity)) : PlayerInventory.ShardsPerUnit;
        bool canStar = owned && PlayerHeroes.Current.CanStarUp(h.name);
        shardLabel.text = !owned ? "Shards to unlock (combine in the Backpack)"
                        : top ? "Mythic: the highest rarity"
                        : $"Star up to <color=#{UiKit.Hex(Progression.RarityColor(prog.rarity + 1))}>{Progression.RarityName(prog.rarity + 1)}</color>  ·  +{Mathf.RoundToInt(Progression.PerRarity * 100)}% stats, Lv {Progression.LevelCap(prog.rarity + 1)} max";
        starUpLabel.text = !owned ? "LOCKED" : top ? "MAX" : "STAR UP";
        starUpImage.color = canStar ? Color.white : new Color(0.45f, 0.42f, 0.5f, 1f);
        shardText.text = top ? "" : $"{shards}<color=#9f8fc4>/{cost}</color>";
        SetBar(shardFill, top ? 1f : shards / (float)Mathf.Max(1, cost));
    }

    void StarUp()
    {
        var inv = PlayerInventory.Current;
        if (!inv.OwnsHero(selected)) { Say($"Collect {PlayerInventory.ShardsPerUnit} shards or summon this hero to unlock them"); return; }
        var r = PlayerHeroes.Current.RarityOf(selected);
        if (r >= Progression.TopRarity) { Say("Already Mythic: the highest rarity"); return; }
        int cost = Progression.StarUpCost(r);
        if (inv.HeroShards(selected) < cost) { Say($"Need {cost} shards to star up ({inv.HeroShards(selected)} now)"); return; }
        if (PlayerHeroes.Current.StarUp(selected))
        {
            var name = GameCatalog.Instance.Hero(selected)?.displayName ?? selected;
            Say($"{name} is now {Progression.RarityName(PlayerHeroes.Current.RarityOf(selected))}!");
            ShowSelected();
        }
    }

    void Stat(string shortName, string label, int value, Color color)
    {
        var rt = UiKit.Make(label, statsGrid);
        var badge = At(UiKit.Make("Badge", rt), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(44f, 34f));
        Rounded(badge, color, 9f);
        var b = ui.Text(badge, shortName, 15, Ink, TextAlignmentOptions.Center, true);
        UiKit.Stretch(b.rectTransform, 0, 0, 0, 1);
        var l = ui.Text(rt, label, 21, Lilac, TextAlignmentOptions.Left);
        UiKit.Stretch(l.rectTransform, 56, 0, 70, 2);
        var v = ui.Text(rt, value.ToString(), 23, Color.white, TextAlignmentOptions.Right, true);
        UiKit.Stretch(v.rectTransform, 150, 0, 4, 2);
    }

    /// <summary>One skill row: the signature (slot -1) or an equip slot (0, 1), empty or filled.</summary>
    void SkillRow(SkillDefinition s, int slot, HeroDefinition h, bool owned)
    {
        bool signature = slot < 0;
        var rt = UiKit.Make(signature ? "Signature" : "Slot" + (slot + 2), skillsList);
        UiKit.Height(rt, 80f);
        Rounded(rt, signature ? new Color(1f, 0.78f, 0.3f, 0.26f) : s != null ? new Color(1f, 1f, 1f, 0.07f) : new Color(0f, 0f, 0f, 0.25f), 16f);
        Frame(rt, signature ? new Color(1f, 0.82f, 0.48f, 0.7f) : new Color(1f, 1f, 1f, s != null ? 0.18f : 0.25f), 16f);
        Clickable(rt, () =>
        {
            if (!owned && !signature) { Say($"Summon {h.displayName} to equip skills"); return; }
            if (s == null) { if (!signature) OpenPicker(h, slot); }
            else popup.Show(s, signature ? "Signature" : $"Equip slot {slot + 2}", owned ? h.displayName : h.displayName + " (not yet summoned)",
                            signature ? null : (System.Action)(() => OpenPicker(h, slot)),
                            signature ? null : (System.Action)(() => { PlayerLoadouts.Current.Set(h.name, slot, null); popup.Close(); Say($"{s.DisplayName} unequipped"); }),
                            signature ? null : (System.Action<string>)Say);
        });

        var gem = Gem(ui, rt, s, 60f);
        At(gem, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(60f, 60f));
        if (!owned && !signature) Dim(gem);
        var name = ui.Text(rt, s != null ? s.DisplayName : owned || signature ? "Empty slot" : "Locked slot", 25, signature ? TitleGold : s != null ? Color.white : Lilac, TextAlignmentOptions.Left, true);
        UiKit.Stretch(name.rectTransform, 88, 8, 50, 36);
        name.enableAutoSizing = true;
        name.fontSizeMin = 16;
        name.fontSizeMax = 25;
        string sub = s == null ? (owned ? "Tap to equip a skill" : "Summon this hero to equip skills")
                   : $"<color=#{UiKit.Hex(TypeColor(s))}>{TypeName(s)}</color>  ·  {Trigger(s)}";
        var subT = ui.Text(rt, sub, 17, Lilac, TextAlignmentOptions.Left);
        UiKit.Stretch(subT.rectTransform, 88, 44, 50, 8);
        subT.overflowMode = TextOverflowModes.Ellipsis;
        var arrow = ui.Text(rt, "›", 40, Lilac, TextAlignmentOptions.Center, true);
        At(arrow.rectTransform, new Vector2(1f, 0.5f), new Vector2(-12f, 2f), new Vector2(30f, 60f));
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
                if (owner == h.name) return "<color=#ffe27a>ON THIS HERO</color>";
                var oh = cat.Hero(owner);
                return $"<color=#ffb347>ON {(oh != null ? oh.displayName : owner).ToUpper()}</color>";
            },
            s =>
            {
                popup.Close();
                loadouts.Set(h.name, slot, s != null ? s.name : null);
                Say(s != null ? $"{s.DisplayName} equipped on {h.displayName}" : "Slot cleared");
            });
    }
}
