using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Deals screen (Design boards "Deals: bundles", "Deals: daily gift", "Deals: growth packs", "Deals: monthly cards"):
/// four tabs, each a page. Tools > UI > Parchment > Rebuild Deals
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Deals", priority = 47)]
    public static void RebuildDeals()
    {
        var reg = Screens();
        reg.deals = SavePrefab<DealsView>(MakeDeals(), ScreenDir, "Deals", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static readonly Color DealGreen = ParchmentKit.Hex("3E9B4F");
    static readonly Color DealRed = ParchmentKit.Hex("D24539");
    static readonly Color DealMuted = ParchmentKit.Hex("8A6A4C");

    static GameObject MakeDeals()
    {
        const float head = 116f, side = 20f, P = 24f;
        var root = PRoot("Deals");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<DealsView>();
        v.goldButton = ParchmentKit.S("Button_Gold");
        v.tealButton = ParchmentKit.S("Button_Teal");
        v.greyButton = ParchmentKit.S("Button_Grey");
        var theme = UiTheme.Instance;
        v.coinIcon = theme != null && theme.coinIcon != null ? theme.coinIcon : GameIcon("Coin");
        v.gemIcon = theme != null && theme.gemIcon != null ? theme.gemIcon : GameIcon("GemPile");
        var townArt = TownBuildingArt.Instance;
        v.resourceIcons = new[] { GameIcon("FoodPack"), GameIcon("WoodPack"), GameIcon("StonePack"),
            townArt != null ? townArt.For(Buildings.Storehouse, 1)?.sprite : null,      // the bundle: a full storehouse
            townArt != null ? townArt.For(Buildings.Workshop, 1)?.sprite : null };      // the builder: Vishvakarma's Workshop

        var header = PHeader(root.transform, "Deals");
        v.back = header.back;
        header.title.rectTransform.sizeDelta = new Vector2(220f, 76f);

        // ---------------------------------------------------------------- tabs
        // seven tabs between the title and the coin / gem pills (narrower tabs, labels shrink to fit)
        string[] names = { "Bundles", "Daily gift", "Growth", "Monthly card", "Hero Packs", "Skill Packs", "Resources" };
        int n = names.Length;
        v.tabs = new Button[n];
        v.tabImages = new Image[n];
        v.tabLabels = new TMP_Text[n];
        v.tabDots = new GameObject[n];
        v.tabOn = ParchmentKit.S("Tab_Active");
        v.tabOff = ParchmentKit.S("Tab_Inactive");
        for (int i = 0; i < n; i++)
        {
            var t = PImage(root.transform, "Tab" + i, i == 0 ? "Tab_Active" : "Tab_Inactive", TL, new Vector2(290f + i * 148f, -(head - 84f)), new Vector2(144f, 84f), true);
            v.tabImages[i] = t;
            v.tabLabels[i] = PText(t.transform, "Label", names[i], 28, i == 0 ? v.tabOnText : v.tabOffText, TextAlignmentOptions.Center, PFont.Title);
            v.tabLabels[i].enableAutoSizing = true;
            v.tabLabels[i].fontSizeMin = 16f;
            v.tabLabels[i].fontSizeMax = 28f;
            Stretch(v.tabLabels[i].rectTransform, 6, 0, 6, 6);
            v.tabs[i] = PTap(t.gameObject, t, null, 1.03f);
            v.tabDots[i] = PDot(t.transform, TR, new Vector2(8f, 8f), 34f);
            v.tabDots[i].SetActive(false);
        }

        // ---------------------------------------------------------------- coins and gems
        v.gems = CurrencyPill(root.transform, "Gems", v.gemIcon, -24f, 270f);
        v.coins = CurrencyPill(root.transform, "Coins", v.coinIcon, -310f, 270f);   // room for 7 digits next to the "+"

        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        v.pages = new GameObject[n];
        RectTransform Page(int i, string name)
        {
            var p = NewUI(name, panel.transform);
            Stretch((RectTransform)p.transform, P, P, P, P);
            v.pages[i] = p;
            if (i != 0) p.SetActive(false);
            return (RectTransform)p.transform;
        }

        MakeBundlesPage(v, Page(0, "Bundles"));
        MakeDailyPage(v, Page(1, "Daily"));
        MakeGrowthPage(v, Page(2, "Growth"));
        MakeCardsPage(v, Page(3, "Monthly"));
        v.heroPackTemplate = MakePacksPage(Page(4, "HeroPacks"), "Hero packs", "Packs for the heroes you have · buy as many as you like", true);
        v.skillPackTemplate = MakePacksPage(Page(5, "SkillPacks"), "Skill packs", "Packs for the skills you have · buy as many as you like", false);
        v.resourcePackTemplate = MakePacksPage(Page(6, "Resources"), "Resources", "Food, Wood and Stone with coins and gems as a gift · and a 2nd builder", false);

        MakeGiftHeroChooser(v, root.transform);
        v.callout = PCallout(root.transform);
        return root;
    }

    /// <summary>A dark coin / gem count pill at the top right of a full screen (Deals, Store).</summary>
    static TMP_Text CurrencyPill(Transform root, string name, Sprite icon, float x, float width = 280f)
    {
        var pill = PImage(root, name, "Pill_Dark", TR, new Vector2(x, -30f), new Vector2(width, 62f));
        var ic = NewUI("Icon", pill.transform);
        Pin((RectTransform)ic.transform, ML, new Vector2(10f, 0f), new Vector2(46f, 46f));
        var img = AddImage(ic, icon, false);
        img.preserveAspect = true;
        img.raycastTarget = false;
        var t = PText(pill.transform, "Value", "0", 30, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(t.rectTransform, 66, 0, 66, 3);
        t.enableAutoSizing = true;   // a long amount shrinks instead of running under the "+"
        t.fontSizeMin = 18f;
        t.fontSizeMax = 30f;
        PStorePlus(pill.transform, name == "Coins");
        return t;
    }

    /// <summary>A sideways ScrollRect filling parent below <paramref name="top"/>; returns its content: a row of cards at
    /// their preferred width, or (twoRowGrid) a grid two cards tall that fills column by column.</summary>
    static RectTransform HorizontalScroll(Transform parent, string name, float spacing, float top = 0f, bool twoRowGrid = false)
    {
        var area = Area(parent, name, 0, top, 0, 0);
        var scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.scrollSensitivity = 45;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var viewport = Area(area, "Viewport", 0, 0, 0, 0);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
        var content = (RectTransform)NewUI("Content", viewport).transform;
        content.anchorMin = new Vector2(0f, 0f);
        content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 0.5f);
        content.sizeDelta = Vector2.zero;
        if (twoRowGrid)
        {
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.spacing = new Vector2(spacing, spacing);
            grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
            grid.constraintCount = 2;
            grid.startAxis = GridLayoutGroup.Axis.Vertical;
            grid.childAlignment = TextAnchor.UpperLeft;
        }
        else
        {
            var row = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = spacing;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = true;
        }
        content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = content;
        return content;
    }

    /// <summary>A column of a row of n equal columns (gap between them) inside parent.</summary>
    static RectTransform DealColumn(Transform parent, string name, int i, int n, float gap, float top = 0f, float bottom = 0f)
    {
        var go = NewUI(name, parent);
        var rt = (RectTransform)go.transform;
        float w = 1f / n;
        rt.anchorMin = new Vector2(i * w, 0f);
        rt.anchorMax = new Vector2((i + 1) * w, 1f);
        rt.offsetMin = new Vector2(i == 0 ? 0f : gap * 0.5f, bottom);
        rt.offsetMax = new Vector2(i == n - 1 ? 0f : -gap * 0.5f, -top);
        return rt;
    }

    static (Button b, TMP_Text label, Image img) DealButton(Transform parent, string name, string sprite, string text, float size, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var (b, l) = PButton(parent, name, sprite, text, size, anchor, pos, box);
        return (b, l, b.GetComponent<Image>());
    }

    // ================================================================ Bundles

    static void MakeBundlesPage(DealsView v, RectTransform page)
    {
        // sideways scroll: one hidden template card, DealsScreen pools a copy per offer
        var content = HorizontalScroll(page, "Scroll", 24f);
        {
            var col = (RectTransform)NewUI("Bundle", content).transform;
            col.gameObject.AddComponent<LayoutElement>().preferredWidth = 590f;
            var bv = col.gameObject.AddComponent<DealBundleView>();
            bv.edge = PImage(col, "Edge", "Card");
            CornerRadius(bv.edge, 26f);
            Stretch(bv.edge.rectTransform, 0, 0, 0, 0);
            bv.background = PImage(col, "Back", "Card");
            CornerRadius(bv.background, 22f);
            Stretch(bv.background.rectTransform, 6, 6, 6, 6);
            var clip = PClip(col, "Clip", 6f, 22f);
            bv.art = PImage(clip, "Art", "Card");
            bv.art.type = Image.Type.Simple;
            bv.art.preserveAspect = true;
            var art = bv.art.rectTransform;
            art.anchorMin = art.anchorMax = new Vector2(1f, 1f);
            art.pivot = new Vector2(1f, 1f);
            art.anchoredPosition = new Vector2(70f, -40f);
            art.sizeDelta = new Vector2(440f, 440f);

            var kick = PImage(col, "Kicker", "Card", TL, new Vector2(24f, -24f), new Vector2(260f, 40f));
            CornerRadius(kick, 12f);
            kick.color = new Color(0.16f, 0.08f, 0.03f, 0.55f);
            bv.kicker = PText(kick.transform, "Text", "LIMITED", 22, ParchmentKit.Hex("FFE27A"), TextAlignmentOptions.Center, PFont.Black);
            Stretch(bv.kicker.rectTransform, 6, 0, 6, 2);
            bv.title = PText(col, "Title", "Durga Starter", 48, Color.white, TextAlignmentOptions.TopLeft, PFont.TitleOutlined, TL, new Vector2(24f, -74f), new Vector2(340f, 130f));
            bv.title.textWrappingMode = TextWrappingModes.Normal;
            bv.timer = PText(col, "Timer", "Ends in 2d 14h", 26, Color.white, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(26f, -206f), new Vector2(340f, 40f));

            var box = PImage(col, "Contains", "Card");
            CornerRadius(box, 20f);
            box.color = new Color(0.984f, 0.965f, 0.925f, 0.96f);
            BottomStrip(box.rectTransform, 18, 136, 18, 260);
            PText(box.transform, "Label", "CONTAINS", 22, DealMuted, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(18f, -10f), new Vector2(200f, 34f));
            bv.limit = PText(box.transform, "Limit", "BUY ONCE", 22, DealMuted, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-18f, -10f), new Vector2(260f, 34f));
            bv.lineIcons = new Image[4];
            bv.lineTexts = new TMP_Text[4];
            for (int k = 0; k < 4; k++)
            {
                var ic = PImage(box.transform, "Icon" + k, "Card", TL, new Vector2(18f, -50f - k * 50f), new Vector2(42f, 42f));
                ic.type = Image.Type.Simple;
                ic.preserveAspect = true;
                bv.lineIcons[k] = ic;
                bv.lineTexts[k] = PText(box.transform, "Line" + k, "Item", 26, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(72f, -48f - k * 50f), new Vector2(420f, 46f));
                bv.lineTexts[k].overflowMode = TextOverflowModes.Ellipsis;
            }

            var val = PImage(col, "Value", "Card", BL, new Vector2(24f, 34f), new Vector2(190f, 56f));
            CornerRadius(val, 14f);
            val.color = DealRed;
            bv.value = PText(val.transform, "Text", "500% value", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(bv.value.rectTransform, 4, 0, 4, 2);
            var buy = DealButton(col, "Buy", "Button_Gold", "$4.99", 40, BR, new Vector2(-24f, 22f), new Vector2(330f, 96f));
            (bv.buy, bv.buyLabel, bv.buyImage) = buy;
            v.bundleTemplate = bv;
        }
    }

    // ================================================================ Daily gift

    static void MakeDailyPage(DealsView v, RectTransform page)
    {
        var gift = PImage(page, "Gift", "Card");
        CornerRadius(gift, 24f);
        gift.color = ParchmentKit.Hex("F5C56B");
        var grt = gift.rectTransform;
        grt.anchorMin = new Vector2(0f, 0f);
        grt.anchorMax = new Vector2(0f, 1f);
        grt.pivot = new Vector2(0f, 0.5f);
        grt.offsetMin = Vector2.zero;
        grt.offsetMax = new Vector2(660f, 0f);
        var rays = PImage(gift.transform, "Rays", "Rays", MC, new Vector2(0f, 120f), new Vector2(560f, 560f));
        rays.color = new Color(1f, 0.95f, 0.75f, 0.55f);
        rays.type = Image.Type.Simple;
        var chest = NewUI("Chest", gift.transform);
        Pin((RectTransform)chest.transform, MC, new Vector2(0f, 130f), new Vector2(280f, 280f));
        var ci = AddImage(chest, GameIcon("Chest_Epic"), false);
        ci.preserveAspect = true;
        ci.raycastTarget = false;
        PText(gift.transform, "Title", "Free every day", 46, ParchmentKit.Hex("5B3612"), TextAlignmentOptions.Center, PFont.Title, MC, new Vector2(0f, -40f), new Vector2(600f, 64f));
        PText(gift.transform, "Sub", "A new prize each day of your streak", 26, ParchmentKit.Hex("6B3F14"), TextAlignmentOptions.Center, PFont.Black, MC, new Vector2(0f, -94f), new Vector2(600f, 40f));
        (v.giftClaim, v.giftLabel, v.giftImage) = DealButton(gift.transform, "Claim", "Button_Gold", "Claim free", 42, MC, new Vector2(0f, -190f), new Vector2(420f, 100f));
        v.giftNext = PText(gift.transform, "Next", "Next gift in 14h 22m", 24, ParchmentKit.Hex("6B3F14"), TextAlignmentOptions.Center, PFont.Black, MC, new Vector2(0f, -278f), new Vector2(600f, 40f));

        var right = NewUI("Streak", page);
        var rrt = (RectTransform)right.transform;
        Stretch(rrt, 660f + 28f, 0, 0, 0);
        PText(right.transform, "Title", "Login streak", 40, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(0f, -6f), new Vector2(320f, 56f));
        v.streakText = PText(right.transform, "Sub", "Day 4 of 7 · miss a day and it starts again", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(300f, -18f), new Vector2(860f, 40f));
        // 4 + 3 grid: days 1-4 on top, 5-6 below, and day 7 (the final prize) two cells wide
        const float cellH = 338f, gap = 16f;
        v.days = new DealDayView[7];
        for (int i = 0; i < 7; i++)
        {
            int r = i / 4, c = i % 4, span = i == 6 ? 2 : 1;
            bool big = i == 6;
            var cell = (RectTransform)NewUI("Day" + (i + 1), right.transform).transform;
            cell.anchorMin = new Vector2(c / 4f, 1f);
            cell.anchorMax = new Vector2((c + span) / 4f, 1f);
            cell.pivot = new Vector2(0.5f, 1f);
            cell.offsetMin = new Vector2(c == 0 ? 0f : gap * 0.5f, -(90f + r * (cellH + gap) + cellH));
            cell.offsetMax = new Vector2(c + span == 4 ? 0f : -gap * 0.5f, -(90f + r * (cellH + gap)));
            var col = cell;
            var d = col.gameObject.AddComponent<DealDayView>();
            d.background = col.gameObject.AddComponent<Image>();
            d.background.sprite = ParchmentKit.S("Card_Outlined");
            d.background.type = Image.Type.Sliced;
            d.day = PText(col, "Day", "Day " + (i + 1), big ? 36 : 30, ParchmentKit.InkSoft, TextAlignmentOptions.Center, big ? PFont.Title : PFont.Black, TC, new Vector2(0f, -12f), new Vector2(big ? 500f : 330f, 50f));
            if (big)
            {
                // the final prize: big icon on the left, its text beside it
                d.icon = PImage(col, "Icon", "Card", ML, new Vector2(40f, -14f), new Vector2(240f, 240f));
                d.prize = PText(col, "Prize", "50 gems", 34, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
                Stretch(d.prize.rectTransform, 286, 80, 12, 70);
            }
            else
            {
                d.icon = PImage(col, "Icon", "Card", TC, new Vector2(0f, -62f), new Vector2(150f, 150f));
                d.prize = PText(col, "Prize", "500 coins", 30, ParchmentKit.Ink, TextAlignmentOptions.Top, PFont.Black, TC, new Vector2(0f, -220f), new Vector2(330f, 84f));
            }
            d.icon.type = Image.Type.Simple;
            d.icon.preserveAspect = true;
            d.prize.textWrappingMode = TextWrappingModes.Normal;
            d.prize.enableAutoSizing = true;
            d.prize.fontSizeMin = 20f;
            d.prize.fontSizeMax = d.prize.fontSize;
            d.state = PText(col, "State", "Claimed", 28, DealGreen, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, 10f), new Vector2(big ? 500f : 330f, 40f));
            v.days[i] = d;
        }
        // gift hero: Day 5 and Day 7 pay this hero's shards; Change opens the chooser
        var gh = PImage(right.transform, "GiftHero", "Card_Outlined");
        TopStrip(gh.rectTransform, 0, 90f + 2f * cellH + gap + 14f, 0, 92f);
        var face = NestItem(AvatarIconPrefab(), gh.transform, "Face");
        Pin((RectTransform)face.transform, ML, new Vector2(12f, 0f), new Vector2(72f, 72f));
        v.giftHeroFace = face.GetComponent<AvatarIconView>();
        PText(gh.transform, "Label", "Gift hero", 24, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black, TL, new Vector2(100f, -10f), new Vector2(300f, 34f));
        v.giftHeroName = PText(gh.transform, "Name", "Random hero", 32, ParchmentKit.Ink, TextAlignmentOptions.BottomLeft, PFont.Title, BL, new Vector2(100f, 8f), new Vector2(420f, 46f));
        PText(gh.transform, "Note", "Day 5 and Day 7 give this hero's shards", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-260f, 0f), new Vector2(560f, 40f));
        (v.giftHeroChange, _) = PButton(gh.transform, "Change", "Button_Teal", "Change", 32, MR, new Vector2(-12f, 3f), new Vector2(220f, 76f));
    }

    // ================================================================ Growth

    static void MakeGrowthPage(DealsView v, RectTransform page)
    {
        PText(page, "Title", "Growth packs", 40, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(0f, -6f), new Vector2(320f, 56f));
        PText(page, "Sub", "Unlock as you grow · each can be bought once", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(300f, -18f), new Vector2(900f, 40f));
        var list = VerticalScroll(page, "Scroll", 0, 82, 0, 0, out _);
        var vl = list.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 16f;
        vl.childControlWidth = vl.childForceExpandWidth = true;
        vl.childControlHeight = vl.childForceExpandHeight = false;
        {
            var r = PImage(list, "Pack", "Card_Outlined");
            r.gameObject.AddComponent<LayoutElement>().preferredHeight = 134f;
            var g = r.gameObject.AddComponent<DealGrowthRowView>();
            g.background = r;
            g.chip = PImage(r.transform, "Need", "Card", ML, new Vector2(22f, 0f), new Vector2(140f, 60f));
            CornerRadius(g.chip, 16f);
            g.need = PText(g.chip.transform, "Text", "TH III", 28, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(g.need.rectTransform, 4, 0, 4, 2);
            g.items = PText(r.transform, "Items", "5,000 coins + Agni shards x10 + 100 gems", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
            Stretch(g.items.rectTransform, 190, 0, 560, 0);
            g.items.overflowMode = TextOverflowModes.Ellipsis;
            g.value = PText(r.transform, "Value", "600% value", 28, DealRed, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-280f, 0f), new Vector2(240f, 50f));
            (g.buy, g.buyLabel, g.buyImage) = DealButton(r.transform, "Buy", "Button_Gold", "$0.99", 34, MR, new Vector2(-22f, 4f), new Vector2(230f, 86f));
            v.growthTemplate = g;
        }
    }

    // ================================================================ Hero / skill packs

    /// <summary>A titled page with a 3-column scrolling grid; returns the hidden card template DealsScreen pools.</summary>
    static DealPackView MakePacksPage(RectTransform page, string title, string sub, bool hero)
    {
        PText(page, "Title", title, 40, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(0f, -6f), new Vector2(320f, 56f));
        PText(page, "Sub", sub, 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(300f, -18f), new Vector2(900f, 40f));
        // two rows that scroll left to right; DealsScreen sizes the cells so three columns fill the view
        var grid = HorizontalScroll(page, "Scroll", 24f, 82f, true);
        grid.GetComponent<GridLayoutGroup>().cellSize = new Vector2(594f, 395f);

        var card = PImage(grid, "Pack", "Card_Outlined");
        var pv = card.gameObject.AddComponent<DealPackView>();
        pv.background = card;
        const float art = 250f;
        if (hero)
        {
            var face = NestItem(AvatarIconPrefab(), card.transform, "Avatar");
            Pin((RectTransform)face.transform, ML, new Vector2(18f, 0f), new Vector2(art, art));
            pv.avatar = face.GetComponent<AvatarIconView>();
        }
        else
        {
            pv.icon = PImage(card.transform, "Icon", "Card", ML, new Vector2(18f, 0f), new Vector2(art, art));
            pv.icon.type = Image.Type.Simple;
            pv.icon.preserveAspect = true;
        }
        // text column right of the art: name, type + value chips, contents, then the price button at the bottom
        float x = art + 36f;
        // name gets the full width (shrinks for long names); type and value chips share the line under it
        pv.title = PText(card.transform, "Title", "Agni", 38, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Title, TL, new Vector2(x, -22f), new Vector2(290f, 54f));
        pv.title.enableAutoSizing = true;
        pv.title.fontSizeMin = 24f;
        pv.title.fontSizeMax = 38f;
        pv.title.textWrappingMode = TextWrappingModes.NoWrap;
        pv.typeChip = PImage(card.transform, "Type", "Card", TL, new Vector2(x, -84f), new Vector2(160f, 36f));
        CornerRadius(pv.typeChip, 10f);
        pv.type = PText(pv.typeChip.transform, "Text", "Hero pack", 20, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(pv.type.rectTransform, 4, 0, 4, 2);
        pv.type.enableAutoSizing = true;
        pv.type.fontSizeMin = 14f;
        pv.type.fontSizeMax = 20f;
        pv.items = PText(card.transform, "Items", "Agni shards x20\n5,000 coins\n50 gems", 24, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Black, TL, new Vector2(x, -138f), new Vector2(290f, 120f));
        pv.items.lineSpacing = 8f;
        pv.items.enableAutoSizing = true;
        pv.items.fontSizeMin = 16f;
        pv.items.fontSizeMax = 26f;
        var val = PImage(card.transform, "Value", "Card", TL, new Vector2(x + 168f, -84f), new Vector2(124f, 36f));
        CornerRadius(val, 12f);
        val.color = DealRed;
        pv.value = PText(val.transform, "Text", "400% value", 20, Color.white, TextAlignmentOptions.Center, PFont.Black);
        pv.value.enableAutoSizing = true;
        pv.value.fontSizeMin = 14f;
        pv.value.fontSizeMax = 20f;
        Stretch(pv.value.rectTransform, 4, 0, 4, 2);
        (pv.buy, pv.buyLabel) = PButton(card.transform, "Buy", "Button_Gold", "$4.99", 36, BR, new Vector2(-16f, 14f), new Vector2(310f, 80f));
        BottomStrip((RectTransform)pv.buy.transform, x, 18f, 16f, 86f);
        return pv;
    }

    // ================================================================ gift hero chooser

    static void MakeGiftHeroChooser(DealsView v, Transform root)
    {
        var go = NewUI("GiftHeroChooser", root);
        Stretch((RectTransform)go.transform, 0, 0, 0, 0);
        var panel = PModal(go, new Vector2(1500f, 900f), "Choose gift hero", out _, out v.chooserClose, out _);
        v.chooser = go;
        PText(panel, "Hint", "Day 5 and Day 7 of the login streak give this hero's shards", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(24f, -18f), new Vector2(1000f, 40f));
        (v.chooserRandom, _) = PButton(panel, "Random", "Button_Brown", "Random", 30, TR, new Vector2(-20f, -8f), new Vector2(220f, 70f));
        var grid = VerticalScroll(panel, "Scroll", 20, 92, 20, 20, out _);
        var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
        gl.cellSize = new Vector2(170f, 214f);
        gl.spacing = new Vector2(18f, 18f);
        gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        gl.constraintCount = 7;
        gl.childAlignment = TextAnchor.UpperCenter;

        var cell = NewUI("Hero", grid);
        var hit = AddImage(cell, null, false);
        hit.color = new Color(0f, 0f, 0f, 0f);
        var pk = cell.AddComponent<DealHeroPickView>();
        var face = NestItem(AvatarIconPrefab(), cell.transform, "Avatar");
        Pin((RectTransform)face.transform, TC, Vector2.zero, new Vector2(170f, 170f));
        pk.avatar = face.GetComponent<AvatarIconView>();
        pk.label = PText(cell.transform, "Name", "Agni", 24, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black, BC, Vector2.zero, new Vector2(170f, 38f));
        pk.label.overflowMode = TextOverflowModes.Ellipsis;
        pk.button = PTap(cell, hit, null, 1.04f);
        v.pickTemplate = pk;
    }

    // ================================================================ Monthly cards

    static void MakeCardsPage(DealsView v, RectTransform page)
    {
        v.cards = new DealCardView[PlayerDeals.Cards.Length];
        for (int i = 0; i < v.cards.Length; i++)
        {
            var col = DealColumn(page, "Card" + i, i, v.cards.Length, 24f);
            var c = col.gameObject.AddComponent<DealCardView>();
            c.background = PImage(col, "Back", "Card");
            CornerRadius(c.background, 22f);
            Stretch(c.background.rectTransform, 0, 0, 0, 250);
            var clip = PClip(col, "Clip", 0f, 22f);
            Stretch(clip, 0, 0, 0, 250);
            c.art = PImage(clip, "Art", "Card");
            c.art.type = Image.Type.Simple;
            c.art.preserveAspect = true;
            var art = c.art.rectTransform;
            art.anchorMin = art.anchorMax = new Vector2(1f, 0f);
            art.pivot = new Vector2(1f, 0f);
            art.anchoredPosition = new Vector2(60f, -60f);
            art.sizeDelta = new Vector2(320f, 320f);

            var tag = PImage(col, "Size", "Card", TL, new Vector2(22f, -22f), new Vector2(150f, 40f));
            CornerRadius(tag, 12f);
            tag.color = new Color(0f, 0f, 0f, 0.3f);
            c.size = PText(tag.transform, "Text", "Small", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(c.size.rectTransform, 4, 0, 4, 2);
            c.title = PText(col, "Title", "Blessing of Hanuman", 42, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined, TL, new Vector2(22f, -72f), new Vector2(560f, 60f));
            c.now = PText(col, "Now", "300 coins right away", 26, Color.white, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(24f, -140f), new Vector2(560f, 40f));
            c.daily = PText(col, "Daily", "+ 100 coins every day for 30 days", 26, Color.white, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(24f, -182f), new Vector2(560f, 40f));
            c.total = PText(col, "Total", "3,300 coins in total", 26, ParchmentKit.Hex("FFE27A"), TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(24f, -224f), new Vector2(560f, 40f));
            c.extra = PText(col, "Extra", "", 24, Color.white, TextAlignmentOptions.TopLeft, PFont.Black, TL, new Vector2(24f, -268f), new Vector2(560f, 120f));
            c.extra.textWrappingMode = TextWrappingModes.Normal;

            var st = PImage(col, "Status", "Card_Outlined");
            BottomStrip(st.rectTransform, 0, 130, 0, 100);
            c.status = PText(st.transform, "Text", "Not active", 24, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(18f, -10f), new Vector2(380f, 36f));
            c.left = PText(st.transform, "Left", "", 24, DealGreen, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-18f, -10f), new Vector2(220f, 36f));
            c.bar = PBar(st.transform, "Bar", "Bar_Fill_Green", 3f);
            var brt = (RectTransform)c.bar.transform;
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(1f, 0f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.offsetMin = new Vector2(18f, 16f);
            brt.offsetMax = new Vector2(-18f, 42f);
            (c.button, c.buttonLabel, c.buttonImage) = DealButton(col, "Button", "Button_Gold", "Buy $0.99", 38, BC, new Vector2(0f, 4f), new Vector2(560f, 104f));
            var b = (RectTransform)c.button.transform;
            b.anchorMin = new Vector2(0f, 0f);
            b.anchorMax = new Vector2(1f, 0f);
            b.offsetMin = new Vector2(0f, 4f);
            b.offsetMax = new Vector2(0f, 108f);
            v.cards[i] = c;
        }
    }
}
