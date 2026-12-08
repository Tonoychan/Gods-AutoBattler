using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Backpack: a full screen of what the player has collected from the gacha, with tabs along the top.
///   RESOURCES    - Gacha tokens.
///   HERO SHARDS  - shard stacks per hero (x/10). COMBINE turns 10 shards into the hero.
///   SKILL SHARDS - shard stacks per equip skill, the same way.
/// Whole heroes and skills are not shown here (they get their own screen). A hero or skill already unlocked
/// only appears while it has spare shards, shown as a plain "x2" (kept for star-ups later).
/// </summary>
public class BackpackScreen
{
    enum Tab { Resources, HeroShards, SkillShards }
    enum Filter { All, Collecting, Ready, Spare }

    const int Columns = 7;
    const float CardW = 230, CardH = 300;

    static readonly Color Lilac = new Color(0.8f, 0.72f, 0.94f);
    static readonly Color TitleGold = new Color(1f, 0.9f, 0.66f);
    static readonly Color ChipOn = new Color(1f, 0.82f, 0.48f);
    static readonly Color ReadyGreen = new Color(0.18f, 0.75f, 0.37f);

    // card looks: fill, border
    static readonly Color CollectFill = new Color(0.24f, 0.14f, 0.47f), CollectEdge = new Color(0.43f, 0.31f, 0.69f);
    static readonly Color ReadyFill = new Color(0.35f, 0.23f, 0.06f), ReadyEdge = new Color(1f, 0.82f, 0.48f);
    static readonly Color SpareFill = new Color(0.18f, 0.31f, 0.27f), SpareEdge = new Color(0.37f, 0.82f, 0.54f);

    readonly UiKit ui;
    readonly RectTransform root, content, filterRow;
    readonly ScrollRect scroll;
    readonly TMP_Text tokensLabel, caption, message;
    readonly List<(Tab tab, Image bg, TMP_Text label, GameObject dot)> tabs = new List<(Tab, Image, TMP_Text, GameObject)>();
    readonly List<(Filter filter, Image bg, TMP_Text label)> filters = new List<(Filter, Image, TMP_Text)>();
    Tab tab = Tab.HeroShards;
    Filter filter = Filter.All;
    float messageUntil;

    public bool IsOpen => root.gameObject.activeSelf;

    public BackpackScreen(UiKit ui, RectTransform canvasRoot)
    {
        this.ui = ui;

        // full screen, blocks the Town behind it
        root = UiKit.Make("BackpackScreen", canvasRoot);
        UiKit.Stretch(root);
        UiKit.Img(root, null, new Color(0.08f, 0.04f, 0.19f, 1f));
        var glow = SummonArt.Deco(root, "Glow", SummonArt.Glow, new Color(0.42f, 0.24f, 0.85f, 0.55f), new Vector2(2200f, 1500f), new Vector2(0f, 120f));

        // ---------------------------------------------------------------- top bar
        var back = GachaScreen.RoundButton(root, "Back", new Color(0.08f, 0.04f, 0.18f, 0.85f), 78f, Close);
        back.anchorMin = back.anchorMax = new Vector2(0f, 1f);
        back.pivot = new Vector2(0f, 1f);
        back.anchoredPosition = new Vector2(36f, -27f);
        GachaScreen.AddRing(back, new Color(1f, 0.82f, 0.48f, 0.6f));
        SummonArt.Deco(back, "Chevron", SummonArt.Chevron, UiKit.Gold, new Vector2(40f, 40f), new Vector2(-3f, 0f));

        var title = ui.Text(root, "BACKPACK", 50, TitleGold, TextAlignmentOptions.Left, true);
        var trt = title.rectTransform;
        trt.anchorMin = trt.anchorMax = new Vector2(0f, 1f);
        trt.pivot = new Vector2(0f, 1f);
        trt.anchoredPosition = new Vector2(136f, -30f);
        trt.sizeDelta = new Vector2(320f, 72f);

        var tabRow = UiKit.Make("Tabs", root);
        tabRow.anchorMin = tabRow.anchorMax = new Vector2(0f, 1f);
        tabRow.pivot = new Vector2(0f, 1f);
        tabRow.anchoredPosition = new Vector2(470f, -32f);
        tabRow.sizeDelta = new Vector2(900f, 66f);
        var th = tabRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        th.spacing = 12;
        th.childForceExpandWidth = th.childForceExpandHeight = false;
        th.childControlWidth = th.childControlHeight = true;
        AddTab(tabRow, Tab.Resources, "Resources", 220f);
        AddTab(tabRow, Tab.HeroShards, "Hero Shards", 250f);
        AddTab(tabRow, Tab.SkillShards, "Skill Shards", 250f);

        var tokens = UiKit.Make("Tokens", root);
        tokens.anchorMin = tokens.anchorMax = new Vector2(1f, 1f);
        tokens.pivot = new Vector2(1f, 1f);
        tokens.anchoredPosition = new Vector2(-36f, -27f);
        tokens.sizeDelta = new Vector2(340f, 72f);
        var tImg = tokens.gameObject.AddComponent<Image>();
        tImg.sprite = SummonArt.Pill;
        tImg.type = Image.Type.Sliced;
        tImg.raycastTarget = false;
        var icon = SummonArt.Deco(tokens, "Icon", GachaCards.TokenSprite, Color.white, new Vector2(54f, 54f), Vector2.zero);
        icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        icon.rectTransform.anchoredPosition = new Vector2(37f, 0f);
        tokensLabel = ui.Text(tokens, "0", 34, Color.white, TextAlignmentOptions.Left, true);
        UiKit.Stretch(tokensLabel.rectTransform, 76, 4, 0, 8);
        var tokenName = ui.Text(tokens, PlayerInventory.TokenName + "s", 20, Lilac, TextAlignmentOptions.Right);
        UiKit.Stretch(tokenName.rectTransform, 0, 4, 26, 6);

        // ---------------------------------------------------------------- content panel
        var panel = UiKit.Make("Panel", root);
        UiKit.Stretch(panel, 36, 126, 36, 70);
        var pImg = panel.gameObject.AddComponent<Image>();
        pImg.sprite = SummonArt.SoftPill;
        pImg.type = Image.Type.Sliced;
        pImg.color = new Color(0.04f, 0.02f, 0.12f, 0.5f);

        filterRow = UiKit.Make("Filters", panel);
        filterRow.anchorMin = new Vector2(0f, 1f);
        filterRow.anchorMax = new Vector2(1f, 1f);
        filterRow.pivot = new Vector2(0.5f, 1f);
        filterRow.offsetMin = new Vector2(24f, -74f);
        filterRow.offsetMax = new Vector2(-24f, -20f);
        var fh = filterRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        fh.spacing = 10;
        fh.childAlignment = TextAnchor.MiddleLeft;
        fh.childForceExpandWidth = fh.childForceExpandHeight = false;
        fh.childControlWidth = fh.childControlHeight = true;
        AddFilter(Filter.All, "All", 110f);
        AddFilter(Filter.Collecting, "Collecting", 180f);
        AddFilter(Filter.Ready, "Ready to combine", 260f);
        AddFilter(Filter.Spare, "Spare (star-up)", 240f);

        caption = ui.Text(panel, "", 20, Lilac, TextAlignmentOptions.Right);
        var crt = caption.rectTransform;
        crt.anchorMin = new Vector2(0.5f, 1f);
        crt.anchorMax = new Vector2(1f, 1f);
        crt.pivot = new Vector2(1f, 1f);
        crt.offsetMin = new Vector2(0f, -74f);
        crt.offsetMax = new Vector2(-28f, -20f);

        var area = UiKit.Make("Items", panel);
        UiKit.Stretch(area, 24, 92, 44, 20);   // leaves room on the right for the scrollbar
        content = UiKit.ScrollArea(area, false, out scroll);
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.elasticity = 0.12f;
        scroll.verticalScrollbar = MakeScrollbar(panel);
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;   // only when there is more to scroll to
        var g = content.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(CardW, CardH);
        g.spacing = new Vector2(18, 18);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = Columns;
        g.childAlignment = TextAnchor.UpperLeft;
        g.padding = new RectOffset(4, 4, 6, 6);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        message = ui.Text(root, "", 26, new Color(0.55f, 1f, 0.6f), TextAlignmentOptions.Center, true);
        var mrt = message.rectTransform;
        mrt.anchorMin = new Vector2(0f, 0f);
        mrt.anchorMax = new Vector2(1f, 0f);
        mrt.pivot = new Vector2(0.5f, 0f);
        mrt.offsetMin = new Vector2(0f, 18f);
        mrt.offsetMax = new Vector2(0f, 58f);

        PlayerInventory.Changed += OnChanged;
        root.gameObject.SetActive(false);
    }

    // ================================================================ open / close

    public void Open()
    {
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        message.text = "";
        Populate();
        scroll.verticalNormalizedPosition = 1f;
    }

    public void Close() => root.gameObject.SetActive(false);

    public void Tick()
    {
        if (message.text.Length > 0 && Time.unscaledTime > messageUntil) message.text = "";
    }

    void OnChanged() { if (root != null && root.gameObject.activeSelf) Populate(); }

    public void Dispose() => PlayerInventory.Changed -= OnChanged;

    // ================================================================ tabs and filters

    void AddTab(RectTransform row, Tab t, string label, float width)
    {
        var rt = UiKit.Make(t.ToString(), row);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = width;
        le.preferredHeight = 66f;
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = SummonArt.SoftPill;
        img.type = Image.Type.Sliced;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(() => { tab = t; filter = Filter.All; Populate(); scroll.verticalNormalizedPosition = 1f; });
        rt.gameObject.AddComponent<UiButtonFx>();
        var text = ui.Text(rt, label, 26, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(text.rectTransform, 0, 0, 0, 3);

        // green dot: something in this tab can be combined
        var dot = SummonArt.Deco(rt, "ReadyDot", SummonArt.Circle, ReadyGreen, new Vector2(24f, 24f), Vector2.zero);
        dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(1f, 1f);
        dot.rectTransform.anchoredPosition = new Vector2(-6f, -6f);
        tabs.Add((t, img, text, dot.gameObject));
    }

    void AddFilter(Filter f, string label, float width)
    {
        var rt = UiKit.Make(f.ToString(), filterRow);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = width;
        le.preferredHeight = 50f;
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = SummonArt.SoftPill;
        img.type = Image.Type.Sliced;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(() => { filter = f; Populate(); scroll.verticalNormalizedPosition = 1f; });
        rt.gameObject.AddComponent<UiButtonFx>();
        var text = ui.Text(rt, label, 21, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(text.rectTransform, 0, 0, 0, 2);
        filters.Add((f, img, text));
    }

    void StyleTabsAndFilters(PlayerInventory inv, GameCatalog cat)
    {
        foreach (var (t, bg, label, dot) in tabs)
        {
            bool on = t == tab;
            bg.color = on ? new Color(0.96f, 0.56f, 0.15f) : new Color(1f, 1f, 1f, 0.08f);
            label.color = on ? new Color(0.23f, 0.1f, 0f) : Color.white;
            dot.SetActive(t == Tab.HeroShards ? cat.heroes.Any(h => h != null && inv.CanCombineHero(h.name))
                        : t == Tab.SkillShards && cat.equipSkills.Any(s => s != null && inv.CanCombineSkill(s.name)));
        }
        filterRow.gameObject.SetActive(tab != Tab.Resources);
        foreach (var (f, bg, label) in filters)
        {
            bool on = f == filter;
            bg.color = on ? ChipOn : new Color(1f, 1f, 1f, 0.07f);
            label.color = on ? new Color(0.16f, 0.09f, 0.31f) : new Color(0.9f, 0.86f, 1f);
        }
    }

    // ================================================================ content

    struct Entry
    {
        public string id;
        public int shards;
        public bool unlocked, ready;
        public HeroDefinition hero;
        public SkillDefinition skill;
    }

    void Populate()
    {
        foreach (Transform child in content) Object.Destroy(child.gameObject);
        // as many columns as fit the panel (fewer on narrow screens)
        float w = content.rect.width;
        if (w > 0f) content.GetComponent<GridLayoutGroup>().constraintCount = Mathf.Max(1, Mathf.FloorToInt((w - 8f + 18f) / (CardW + 18f)));
        var inv = PlayerInventory.Current;
        var cat = GameCatalog.Instance;
        tokensLabel.text = inv.tokens.ToString();
        StyleTabsAndFilters(inv, cat);

        if (tab == Tab.Resources)
        {
            caption.text = "Coins from the Coin Mine will appear here later";
            TokenCard(inv);
            return;
        }
        caption.text = $"{PlayerInventory.ShardsPerUnit} shards unlock it  ·  extra shards are kept for star-ups";

        // only shard stacks: an unlocked hero/skill with no spare shards is not shown
        var entries = tab == Tab.HeroShards
            ? cat.heroes.Where(h => h != null && inv.HeroShards(h.name) > 0)
                        .Select(h => new Entry { id = h.name, hero = h, shards = inv.HeroShards(h.name), unlocked = inv.OwnsHero(h.name), ready = inv.CanCombineHero(h.name) })
            : cat.equipSkills.Where(s => s != null && inv.SkillShards(s.name) > 0)
                             .Select(s => new Entry { id = s.name, skill = s, shards = inv.SkillShards(s.name), unlocked = inv.OwnsSkill(s.name), ready = inv.CanCombineSkill(s.name) });

        var list = entries.Where(e => filter == Filter.All
                                   || (filter == Filter.Ready && e.ready)
                                   || (filter == Filter.Spare && e.unlocked)
                                   || (filter == Filter.Collecting && !e.unlocked && !e.ready))
                          .OrderByDescending(e => e.ready).ThenBy(e => e.unlocked).ThenByDescending(e => e.shards)
                          .ToList();

        if (list.Count == 0)
        {
            string what = tab == Tab.HeroShards ? "hero" : "skill";
            Empty(filter == Filter.All ? $"No {what} shards yet.\nSummon at the Summon Shrine in the Town."
                                       : "Nothing here with this filter.");
            return;
        }
        foreach (var e in list) ShardCard(e, inv);
    }

    void Empty(string text)
    {
        var holder = UiKit.Make("Empty", content);
        var t = ui.Text(holder, text, 26, Lilac, TextAlignmentOptions.TopLeft);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0f, 1f);
        t.rectTransform.pivot = new Vector2(0f, 1f);
        t.rectTransform.anchoredPosition = new Vector2(10f, -10f);
        t.rectTransform.sizeDelta = new Vector2(1200f, 100f);   // spills over the grid cell: one message, not a card
    }

    void TokenCard(PlayerInventory inv)
    {
        var c = Card(CollectFill, CollectEdge);
        GachaCards.ShowToken(c);
        Lay(c, 38f);   // same layout as the shard cards: name, sub line, then the count
        c.name.text = PlayerInventory.TokenName;
        Sub(c, "For the Summon Shrine", 38f);
        Sub(c, $"<color=#ffe27a><size=150%><b>x{inv.tokens}</b></size></color>", 4f);
    }

    void ShardCard(Entry e, PlayerInventory inv)
    {
        var c = Card(e.ready ? ReadyFill : e.unlocked ? SpareFill : CollectFill,
                     e.ready ? ReadyEdge : e.unlocked ? SpareEdge : CollectEdge);
        string name;
        if (e.hero != null) { GachaCards.ShowHero(c, e.hero, true); name = e.hero.displayName; }
        else { GachaCards.ShowSkill(c, e.skill, true); name = e.skill.DisplayName; }
        c.picture.color = e.hero != null ? Color.white : FightTestController.TypeColor(e.skill.type);

        // the shard crystal sits in the top-left corner of the card
        var mark = c.root.Find("ShardMark") as RectTransform;
        if (mark != null)
        {
            mark.anchorMin = mark.anchorMax = mark.pivot = new Vector2(0f, 1f);
            mark.anchoredPosition = new Vector2(10f, -10f);
        }

        // bottom up: one slot (COMBINE when ready, the shard bar while collecting, "xN" for spare), sub line, name, picture
        const float lift = 0f;
        // every card keeps the same picture size; the bottom slot holds the shard bar, or "xN" for spare shards
        Lay(c, lift + 38f);
        c.name.text = name + " Shards";
        Sub(c, e.ready ? $"<color=#8dff9a>{e.shards}/{PlayerInventory.ShardsPerUnit}  ·  ready!</color>" : e.hero != null ? "Hero shards"
                 : $"<color=#{UiKit.Hex(FightTestController.TypeColor(e.skill.type))}>{e.skill.type}</color> skill shards", lift + 38f);
        if (e.unlocked) Sub(c, $"<color=#8dff9a><size=150%><b>x{e.shards}</b></size></color>", lift + 4f);
        else if (!e.ready) Bar(c, e.shards, false, lift);

        if (!e.ready) return;
        var btn = ui.Btn(c.root, "COMBINE", ui.Orange, () => Combine(e, inv), 42, 21);
        var rt = (RectTransform)btn.transform;
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.offsetMin = new Vector2(14f, 0f);
        rt.offsetMax = new Vector2(-14f, 0f);
        rt.anchoredPosition = new Vector2(0f, 10f);
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, 42f);
        UiKit.Layout(btn.gameObject).ignoreLayout = true;
    }

    void Combine(Entry e, PlayerInventory inv)
    {
        if (e.hero != null) { if (inv.CombineHero(e.id)) Say($"{e.hero.displayName} joins your heroes!"); }
        else if (inv.CombineSkill(e.id)) Say($"{e.skill.DisplayName} is ready to equip!");
    }


    /// <summary>A thin gold scrollbar down the right edge of the panel.</summary>
    static Scrollbar MakeScrollbar(RectTransform panel)
    {
        var track = UiKit.Make("Scrollbar", panel);
        track.anchorMin = new Vector2(1f, 0f);
        track.anchorMax = new Vector2(1f, 1f);
        track.pivot = new Vector2(1f, 0.5f);
        track.offsetMin = new Vector2(-28f, 24f);
        track.offsetMax = new Vector2(-16f, -96f);
        var tImg = track.gameObject.AddComponent<Image>();
        tImg.sprite = SummonArt.SoftPill;
        tImg.type = Image.Type.Sliced;
        tImg.color = new Color(1f, 1f, 1f, 0.08f);

        var area = UiKit.Make("Sliding", track);
        UiKit.Stretch(area);
        var handle = UiKit.Make("Handle", area);
        UiKit.Stretch(handle);
        var hImg = handle.gameObject.AddComponent<Image>();
        hImg.sprite = SummonArt.SoftPill;
        hImg.type = Image.Type.Sliced;
        hImg.color = new Color(1f, 0.82f, 0.48f, 0.8f);

        var bar = track.gameObject.AddComponent<Scrollbar>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle;
        bar.targetGraphic = hImg;
        return bar;
    }

    // ================================================================ card pieces

    GachaCards.Card Card(Color fill, Color edge)
    {
        var c = GachaCards.Make(ui, content, fill);
        c.bg.sprite = SummonArt.SoftPill;
        c.bg.type = Image.Type.Sliced;
        var frame = SummonArt.Deco(c.root, "Frame", SummonArt.SoftFrame, edge, Vector2.zero, Vector2.zero);
        frame.type = Image.Type.Sliced;
        UiKit.Stretch(frame.rectTransform);
        frame.transform.SetSiblingIndex(1);
        return c;
    }

    /// <summary>Name above the sub line; the picture fills the space above them.</summary>
    static void Lay(GachaCards.Card c, float bottom)
    {
        var n = c.name.rectTransform;
        n.anchorMin = new Vector2(0f, 0f);
        n.anchorMax = new Vector2(1f, 0f);
        n.pivot = new Vector2(0.5f, 0f);
        n.offsetMin = new Vector2(8f, 0f);
        n.offsetMax = new Vector2(-8f, 0f);
        n.anchoredPosition = new Vector2(0f, bottom + 44f);
        n.sizeDelta = new Vector2(n.sizeDelta.x, 30f);
        c.name.alignment = TextAlignmentOptions.Center;
        c.name.textWrappingMode = TextWrappingModes.NoWrap;
        c.name.enableAutoSizing = true;
        c.name.fontSizeMin = 13;
        c.name.fontSizeMax = 21;
        c.name.fontStyle = FontStyles.Bold;
        c.picture.rectTransform.offsetMin = new Vector2(20f, bottom + 82f);
        c.picture.rectTransform.offsetMax = new Vector2(-20f, -20f);
        c.tag.text = c.badge.text = "";
    }

    void Sub(GachaCards.Card c, string text, float bottom)
    {
        var t = ui.Text(c.root, text, 17, Lilac, TextAlignmentOptions.Center);
        var rt = t.rectTransform;
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.offsetMin = new Vector2(8f, 0f);
        rt.offsetMax = new Vector2(-8f, 0f);
        rt.anchoredPosition = new Vector2(0f, bottom + 16f);
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, 26f);
    }

    /// <summary>A slim rounded shard bar with the "4/10" count beside it (not on top of the fill).</summary>
    void Bar(GachaCards.Card c, int shards, bool ready, float bottom)
    {
        const float trackH = 14f, countW = 58f, trackW = CardW - 32f - countW - 8f;
        int need = PlayerInventory.ShardsPerUnit;
        float frac = Mathf.Clamp01(shards / (float)need);

        var row = UiKit.Make("ShardBar", c.root);
        row.anchorMin = row.anchorMax = row.pivot = new Vector2(0f, 0f);
        row.anchoredPosition = new Vector2(16f, bottom + 16f);
        row.sizeDelta = new Vector2(CardW - 32f, 26f);

        var track = UiKit.Make("Track", row);
        track.anchorMin = track.anchorMax = track.pivot = new Vector2(0f, 0.5f);
        track.anchoredPosition = Vector2.zero;
        track.sizeDelta = new Vector2(trackW, trackH);
        Rounded(track, new Color(0.04f, 0.02f, 0.12f, 0.9f));

        if (frac > 0f)
        {
            // the fill is rounded too, and never narrower than its own height so the ends stay round
            var fill = UiKit.Make("Fill", track);
            fill.anchorMin = fill.anchorMax = fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = Vector2.zero;
            fill.sizeDelta = new Vector2(Mathf.Max(trackH, trackW * frac), trackH);
            Rounded(fill, ready ? new Color(0.45f, 0.95f, 0.55f) : new Color(0.66f, 0.48f, 1f));
        }

        var count = ui.Text(row, $"<b>{shards}</b><color=#9f8fc4>/{need}</color>", 19, Color.white, TextAlignmentOptions.Right, true);
        var crt = count.rectTransform;
        crt.anchorMin = new Vector2(1f, 0f);
        crt.anchorMax = new Vector2(1f, 1f);
        crt.pivot = new Vector2(1f, 0.5f);
        crt.anchoredPosition = Vector2.zero;
        crt.sizeDelta = new Vector2(countW, 0f);
    }

    /// <summary>A sliced SoftPill with corners small enough for a slim bar (radius = half the height).</summary>
    static void Rounded(RectTransform rt, Color color)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = SummonArt.SoftPill;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 24f / (rt.sizeDelta.y * 0.5f);   // the sprite's corner is 24px
        img.color = color;
        img.raycastTarget = false;
    }

    void Say(string msg)
    {
        message.text = msg;
        messageUntil = Time.unscaledTime + 3f;
    }
}
