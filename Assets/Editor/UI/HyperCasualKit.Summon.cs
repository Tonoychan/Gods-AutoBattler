using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Summon screen in the parchment look (Design boards "Summon Shrine", "Summon results", "Drop rates"): the game's
/// temple background and lotus portal / petal VFX stay; the frame, ribbon, buttons, cards and popups are parchment.
/// Tools > UI > Parchment > Rebuild Summon Screen
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Summon Screen", priority = 42)]
    public static void RebuildSummon()
    {
        var reg = Screens();
        BuildSummon(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildSummon(UiScreens reg, bool overwrite)
    {
        reg.rewardCard = SavePrefab<RewardCardView>(MakeRewardCard(), ItemDir, "RewardCard", overwrite);
        reg.infoRow = SavePrefab<InfoRowView>(MakeInfoRow(), ItemDir, "InfoRow", overwrite);
        reg.logEntry = SavePrefab<LogEntryView>(MakeLogEntry(), ItemDir, "LogEntry", overwrite);
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.summon = SavePrefab<SummonView>(MakeSummonScreen(reg.rewardTile), ScreenDir, "Summon", overwrite);
        reg.summonInfo = SavePrefab<SummonInfoView>(MakeSummonInfo(), ScreenDir, "SummonInfo", overwrite);
        reg.summonLog = SavePrefab<SummonLogView>(MakeSummonLog(), ScreenDir, "SummonLog", overwrite);
    }

    static LayoutElement Flex(GameObject go, float width = -1f, float height = -1f)
    {
        var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
        if (width > 0f) le.preferredWidth = width; else le.flexibleWidth = 1f;
        if (height > 0f) le.preferredHeight = le.minHeight = height;
        return le;
    }

    // ---------------------------------------------------------------- items

    /// <summary>A reward card: a coloured back (gold = new hero, blue = new skill, parchment = shards), the picture,
    /// a dark name strip at the bottom, a count / kind tag top-right and a NEW / DUPE badge top-left.</summary>
    static GameObject MakeRewardCard()
    {
        var go = NewUI("RewardCard");
        Size(go, 260f, 336f);
        var v = go.AddComponent<RewardCardView>();
        v.heroBack = ParchmentKit.S("Rarity_Legendary");
        v.skillBack = ParchmentKit.S("Rarity_Rare");
        v.shardBack = ParchmentKit.S("Rarity_Common");
        v.background = AddImage(go, v.shardBack, true);
        v.background.raycastTarget = false;

        var clip = PClip(go.transform, "Clip", 7f, 18f);
        var pic = NewUI("Picture", clip);
        Stretch((RectTransform)pic.transform, 0, 0, 0, 84);   // the whole card above the name strip
        v.picture = AddImage(pic, null, false);
        v.picture.preserveAspect = true;
        v.picture.raycastTarget = false;
        var strip = PSolid(clip, "NameStrip", new Color(0.12f, 0.07f, 0.04f, 0.72f));
        BottomStrip(strip.rectTransform, 0, 0, 0, 84);
        v.cardName = PText(strip.transform, "Name", "Name", 23, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.cardName.rectTransform, 6, 4, 6, 6);
        v.cardName.textWrappingMode = TextWrappingModes.Normal;
        v.cardName.enableAutoSizing = true;
        v.cardName.fontSizeMin = 14;
        v.cardName.fontSizeMax = 23;
        v.cardName.lineSpacing = -8f;

        v.cornerTag = PText(go.transform, "Tag", "", 28, Color.white, TextAlignmentOptions.TopRight, PFont.TitleOutlined);
        Stretch(v.cornerTag.rectTransform, 8, 10, 14, 8);
        v.badge = PText(go.transform, "Badge", "", 26, ParchmentKit.Hex("8DFF9A"), TextAlignmentOptions.TopLeft, PFont.TitleOutlined);
        Stretch(v.badge.rectTransform, 14, 10, 8, 8);
        var mark = NewUI("ShardMark", go.transform);
        Pin((RectTransform)mark.transform, BL, new Vector2(12f, 92f), new Vector2(46f, 46f));
        AddImage(mark, GameIcon("HeroShard"), false).raycastTarget = false;
        v.shardMark = mark;
        mark.SetActive(false);
        return go;
    }

    static GameObject MakeInfoRow()
    {
        var go = NewUI("InfoRow");
        Size(go, 416f, 96f);
        AddImage(go, ParchmentKit.S("Card_Outlined"), true).raycastTarget = false;
        var v = go.AddComponent<InfoRowView>();
        var back = PImage(go.transform, "PictureBack", "Card", ML, new Vector2(12f, 2f), new Vector2(70f, 70f));
        back.color = ParchmentKit.Hex("E2D2B6");
        CornerRadius(back, 12f);
        back.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var pic = NewUI("Picture", back.transform);
        Pin((RectTransform)pic.transform, TC, new Vector2(0f, 4f), new Vector2(110f, 110f));
        v.picture = AddImage(pic, null, false);
        v.picture.preserveAspect = true;
        v.picture.raycastTarget = false;
        v.itemName = PText(go.transform, "Name", "Name", 24, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Black);
        Stretch(v.itemName.rectTransform, 96, 14, 150, 10);
        v.itemName.overflowMode = TextOverflowModes.Ellipsis;
        v.itemName.enableAutoSizing = true;
        v.itemName.fontSizeMin = 16;
        v.itemName.fontSizeMax = 24;
        v.sub = PText(go.transform, "Sub", "Hero", 18, ParchmentKit.InkSoft, TextAlignmentOptions.BottomLeft, PFont.Black);
        Stretch(v.sub.rectTransform, 96, 10, 150, 18);
        v.rates = PText(go.transform, "Rates", "", 18, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black);
        Stretch(v.rates.rectTransform, 0, 8, 16, 14);
        return go;
    }

    static GameObject MakeLogEntry()
    {
        var go = NewUI("LogEntry");
        Size(go, 1200f, 110f);
        AddImage(go, ParchmentKit.S("Card_Outlined"), true).raycastTarget = false;
        var v = go.AddComponent<LogEntryView>();
        var col = VList(go, 6f);
        col.padding = new RectOffset(22, 22, 14, 20);
        var top = NewUI("Top", go.transform);
        Flex(top, -1f, 38f);
        HRow(top, 18f, TextAnchor.MiddleLeft);
        v.kind = PText(top.transform, "Kind", "Summon x10", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        Flex(v.kind.gameObject, 220f);
        v.when = PText(top.transform, "When", "Today", 20, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        Flex(v.when.gameObject);
        v.cost = PText(top.transform, "Cost", "0 coins", 20, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black);
        Flex(v.cost.gameObject, 180f);
        v.items = PText(go.transform, "Items", "", 20, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Black);
        v.items.textWrappingMode = TextWrappingModes.Normal;
        v.items.lineSpacing = 10f;
        return go;
    }

    // ---------------------------------------------------------------- Summon screen

    static GameObject MakeSummonScreen(RewardTileView rewardTile)
    {
        var t = UiTheme.Instance;
        var root = NewUI("Summon");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        root.AddComponent<Image>().color = ParchmentKit.Frame;
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<SummonView>();

        // the banner's picture fills the screen; GachaScreen hangs the lotus portal (and its petals) on it
        var bg = NewUI("Background", root.transform);
        Stretch((RectTransform)bg.transform, 0, 0, 0, 0);
        v.background = AddImage(bg, null, false);
        v.background.raycastTarget = false;
        var fit = bg.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = 16f / 9f;

        // ---------------------------------------------------------------- main view
        var main = NewUI("Main", root.transform);
        Stretch((RectTransform)main.transform, 0, 0, 0, 0);
        v.mainView = main;
        const float head = 116f, side = 22f;

        // the brown frame around the stage: a header band, thin sides, and a darker inner edge
        var frame = NewUI("Frame", main.transform);
        Stretch((RectTransform)frame.transform, 0, 0, 0, 0);
        TopStrip(PSolid(frame.transform, "Top", ParchmentKit.Frame).rectTransform, 0, 0, 0, head);
        BottomStrip(PSolid(frame.transform, "Bottom", ParchmentKit.Frame).rectTransform, 0, 0, 0, side);
        var l = PSolid(frame.transform, "Left", ParchmentKit.Frame).rectTransform;
        l.anchorMin = Vector2.zero; l.anchorMax = new Vector2(0f, 1f); l.pivot = new Vector2(0f, 0.5f);
        l.offsetMin = new Vector2(0f, side); l.offsetMax = new Vector2(side, -head);
        var r = PSolid(frame.transform, "Right", ParchmentKit.Frame).rectTransform;
        r.anchorMin = new Vector2(1f, 0f); r.anchorMax = Vector2.one; r.pivot = new Vector2(1f, 0.5f);
        r.offsetMin = new Vector2(-side, side); r.offsetMax = new Vector2(0f, -head);
        var edge = PImage(frame.transform, "Edge", "Outline");
        Stretch(edge.rectTransform, side - 4, head - 4, side - 4, side - 4);
        edge.color = ParchmentKit.Hex("3B2A1E");

        // the brown corners left between the straight strips and the rounded edge
        foreach (var (a, p) in new[] { (TL, new Vector2(side, -head)), (TR, new Vector2(-side, -head)), (BL, new Vector2(side, side)), (BR, new Vector2(-side, side)) })
        {
            var c = PSolid(frame.transform, "Corner", ParchmentKit.Frame);
            Pin(c.rectTransform, a, p, new Vector2(10f, 10f));
        }
        edge.transform.SetAsLastSibling();

        // header: back, title, shrine level, Log, coins
        (v.back, _) = PHeader(main.transform, "Summon Shrine");
        var lvPill = PImage(main.transform, "ShrineLevel", "Card", TL, new Vector2(560f, -38f), new Vector2(150f, 44f));
        CornerRadius(lvPill, 12f);
        lvPill.color = ParchmentKit.Parchment;
        v.shrineLevel = PText(lvPill.transform, "Text", "Shrine I", 22, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.shrineLevel.rectTransform, 6, 0, 6, 2);

        var coinPill = PImage(main.transform, "Coins", "Pill_Dark", TR, new Vector2(-24f, -28f), new Vector2(330f, 62f));
        var coin = NewUI("Coin", coinPill.transform);
        Pin((RectTransform)coin.transform, ML, new Vector2(10f, 0f), new Vector2(46f, 46f));
        AddImage(coin, t.coinIcon, false).raycastTarget = false;
        v.coins = PText(coinPill.transform, "Value", "0", 30, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.coins.rectTransform, 66, 0, 66, 3);
        v.addCoins = PStorePlus(coinPill.transform, true, "AddCoins");

        var logBtn = PImage(main.transform, "Log", "Button_Square", TR, new Vector2(-372f, -24f), new Vector2(150f, 70f), true);
        var logLabel = PText(logBtn.transform, "Label", "Log", 30, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
        Stretch(logLabel.rectTransform, 8, 0, 8, 8);
        v.log = PTap(logBtn.gameObject, logBtn, null, 1.05f);

        // the banner's name at the top middle (canvas): a flat dark-edged ribbon with a shine line, so it reads as a title, not a button
        var ribbon = PImage(main.transform, "BannerTitle", "Card", TC, new Vector2(0f, -136f), new Vector2(740f, 100f));
        CornerRadius(ribbon, 14f);
        ribbon.color = ParchmentKit.Hex("4A1A12");
        ribbon.raycastTarget = false;
        var ribbonFill = PImage(ribbon.transform, "Ribbon", "Card");
        CornerRadius(ribbonFill, 10f);
        ribbonFill.color = ParchmentKit.Hex("C0392B");
        Stretch(ribbonFill.rectTransform, 10, 6, 10, 6);
        ribbonFill.raycastTarget = false;
        var shine = PSolid(ribbon.transform, "Shine", new Color(1f, 0.86f, 0.63f, 0.55f));
        TopStrip(shine.rectTransform, 60, 12, 60, 4);
        shine.raycastTarget = false;
        v.bannerTitle = PText(ribbon.transform, "Text", "Divine Summon", 50, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.bannerTitle.rectTransform, 40, 0, 40, 12);
        v.bannerTitle.enableAutoSizing = true;
        v.bannerTitle.fontSizeMin = 26;
        v.bannerTitle.fontSizeMax = 50;
        var info = PImage(main.transform, "Info", "Button_Square", TC, new Vector2(422f, -146f), new Vector2(76f, 76f), true);
        CornerRadius(info, 38f);
        var iLabel = PText(info.transform, "Label", "i", 46, ParchmentKit.Hex("2A6F74"), TextAlignmentOptions.Center, PFont.Title);
        Stretch(iLabel.rectTransform, 0, 0, 0, 6);
        v.info = PTap(info.gameObject, info, null, 1.08f);

        v.message = PText(main.transform, "Message", "", 28, ParchmentKit.Hex("FFE7B0"), TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 372f), new Vector2(1400f, 40f));
        // a dark pill behind the coins line: it sits over the altar's lamps and was hard to read
        var hintBack = PImage(main.transform, "HintBack", "Pill_Dark", TC, new Vector2(0f, -240f), new Vector2(680f, 44f));   // under the title (canvas)
        hintBack.raycastTarget = false;
        v.hint = PText(main.transform, "Hint", "", 22, ParchmentKit.Hex("FFF3D6"), TextAlignmentOptions.Center, PFont.Black, TC, new Vector2(0f, -246f), new Vector2(1000f, 32f));
        var hs = v.hint.gameObject.AddComponent<Shadow>();
        hs.effectColor = new Color(0f, 0f, 0f, 0.6f);
        hs.effectDistance = new Vector2(0f, -2f);
        v.hint.gameObject.SetActive(true);

        // the pull buttons (bottom right, one row of three; the "Can drop" strip is gone): teal x1, gold x10, purple x100
        (v.pullHundred, v.pullHundredLabel) = PButton(main.transform, "SummonHundred", "Button_Grey", "Summon x100", 46, BR, new Vector2(-side - 20f, side + 20f), new Vector2(380f, 150f));
        v.pullHundred.image.color = ParchmentKit.Hex("A77BFF");   // the kit has no purple button: the grey one, tinted
        (v.pullTen, v.pullTenLabel) = PButton(main.transform, "SummonTen", "Button_Gold", "Summon x10", 46, BR, new Vector2(-side - 420f, side + 20f), new Vector2(380f, 150f));
        (v.pullOne, v.pullOneLabel) = PButton(main.transform, "SummonOne", "Button_Teal", "Summon x1", 46, BR, new Vector2(-side - 820f, side + 20f), new Vector2(380f, 150f));
        v.pullOneLabel.lineSpacing = v.pullTenLabel.lineSpacing = v.pullHundredLabel.lineSpacing = -12f;

        // ---------------------------------------------------------------- results view
        var results = NewUI("Results", root.transform);
        Stretch((RectTransform)results.transform, 0, 0, 0, 0);
        v.resultsView = results;
        var dim = results.AddComponent<Image>();
        dim.color = new Color(0.09f, 0.05f, 0.13f, 0.62f);
        v.skip = results.AddComponent<Button>();
        v.skip.transition = Selectable.Transition.None;
        v.skip.targetGraphic = dim;
        var cards = NewUI("Cards", results.transform);   // hidden while the festival's hero arrives
        Stretch((RectTransform)cards.transform, 0, 0, 0, 0);
        // a dark title plate with gold lettering, so the heading doesn't read as another gold button
        var banner = PImage(cards.transform, "TitlePlate", "Pill_Dark", TC, new Vector2(0f, -26f), new Vector2(760f, 100f));
        banner.color = new Color(0.12f, 0.07f, 0.04f, 0.82f);
        v.resultsTitle = PText(banner.transform, "Title", "Summon x10", 58, ParchmentKit.Hex("FFC23A"), TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.resultsTitle.rectTransform, 20, 0, 20, 6);
        // the coins left (canvas), as on the shrine
        var rCoins = PImage(cards.transform, "Coins", "Pill_Dark", TR, new Vector2(-24f, -28f), new Vector2(330f, 62f));
        var rCoin = NewUI("Coin", rCoins.transform);
        Pin((RectTransform)rCoin.transform, ML, new Vector2(10f, 0f), new Vector2(46f, 46f));
        AddImage(rCoin, t.coinIcon, false).raycastTarget = false;
        v.resultsCoins = PText(rCoins.transform, "Value", "0", 30, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.resultsCoins.rectTransform, 66, 0, 16, 3);
        // the cards scroll when there are more than fit (a Summon x100 shows up to 9 a row, smaller: GachaScreen.Reveal)
        var gridView = NewUI("GridView", cards.transform);
        Pin((RectTransform)gridView.transform, MC, new Vector2(0f, 20f), new Vector2(1720f, 700f));
        gridView.AddComponent<RectMask2D>();
        gridView.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);   // catches drags and the wheel: the cards take no raycasts
        var gScroll = gridView.AddComponent<ScrollRect>();
        gScroll.horizontal = false;
        gScroll.movementType = ScrollRect.MovementType.Clamped;
        gScroll.scrollSensitivity = 45;
        var grid = NewUI("Grid", gridView.transform);
        v.grid = (RectTransform)grid.transform;
        v.grid.anchorMin = new Vector2(0f, 1f);
        v.grid.anchorMax = Vector2.one;
        v.grid.pivot = new Vector2(0.5f, 1f);
        v.grid.sizeDelta = Vector2.zero;
        v.grid.anchoredPosition = Vector2.zero;
        grid.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        gScroll.viewport = (RectTransform)gridView.transform;
        gScroll.content = v.grid;
        var g = grid.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(260f, 336f);
        g.spacing = new Vector2(24f, 24f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 5;
        g.childAlignment = TextAnchor.UpperCenter;
        v.resultsSummary = PText(cards.transform, "Summary", "", 26, ParchmentKit.Hex("FFE7B0"), TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, 146f), new Vector2(1700f, 36f));
        v.resultsSummary.textWrappingMode = TextWrappingModes.NoWrap;
        v.resultsSummary.enableAutoSizing = true;   // a long line shrinks to the box instead of running off the screen
        v.resultsSummary.fontSizeMin = 16;
        v.resultsSummary.fontSizeMax = 26;
        var ss = v.resultsSummary.gameObject.AddComponent<Shadow>();
        ss.effectColor = new Color(0f, 0f, 0f, 0.6f);
        ss.effectDistance = new Vector2(0f, -2f);
        var doneImg = PImage(cards.transform, "Done", "Button_Square", BC, new Vector2(-230f, 26f), new Vector2(320f, 104f), true);
        var doneLabel = PText(doneImg.transform, "Label", "Done", 40, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
        Stretch(doneLabel.rectTransform, 8, 0, 8, 10);
        v.done = PTap(doneImg.gameObject, doneImg, null, 1.04f);
        (v.again, v.againLabel) = PButton(cards.transform, "Again", "Button_Gold", "Summon x10", 40, BC, new Vector2(190f, 26f), new Vector2(420f, 104f));
        v.againLabel.lineSpacing = -14f;
        results.SetActive(false);
        var normal = new[] { ribbon.gameObject, info.gameObject, hintBack.gameObject, v.hint.gameObject, v.pullOne.gameObject, v.pullTen.gameObject, v.pullHundred.gameObject };
        v.festival = MakeSummonFestival(root, main.transform, results.transform, cards, normal, rewardTile);
        return root;
    }

    // ---------------------------------------------------------------- popups

    /// <summary>A parchment popup: a dim backdrop that blocks the screen behind (it doesn't close the popup: only the
    /// red X does), a brown framed window with an outlined title, and the parchment panel inside (returned).</summary>
    static RectTransform PModal(GameObject root, Vector2 size, string title, out Button dim, out Button close, out TextMeshProUGUI titleText)
    {
        var img = root.GetComponent<Image>() ?? root.AddComponent<Image>();
        img.color = new Color(0.08f, 0.05f, 0.03f, 0.74f);
        img.raycastTarget = true;   // swallows taps meant for the screen behind
        dim = null;                 // no tap-outside-to-close: a tap inside the window would bubble up to it
        var win = PImage(root.transform, "Window", "Card", MC, Vector2.zero, size, true);   // raycast: taps inside don't close
        CornerRadius(win, 28f);
        win.color = ParchmentKit.Frame;
        titleText = PText(win.transform, "Title", title, 46, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, TC, new Vector2(0f, -14f), new Vector2(size.x - 220f, 68f));
        (close, _) = PButton(win.transform, "Close", "Button_Red", "X", 40, TR, new Vector2(-16f, -12f), new Vector2(76f, 76f));
        var panel = PImage(win.transform, "Panel", "Card");
        CornerRadius(panel, 22f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, 16, 96, 16, 16);
        return panel.rectTransform;
    }

    static GameObject MakeSummonInfo()
    {
        var root = NewUI("SummonInfo");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<SummonInfoView>();
        var panel = PModal(root, new Vector2(1440f, 960f), "Drop rates", out v.dim, out v.close, out var title);
        v.title = title;

        var cats = NewUI("Categories", panel);
        TopStrip((RectTransform)cats.transform, 24, 24, 24, 110);
        var row = HRow(cats, 16f, TextAnchor.MiddleCenter);
        row.childForceExpandWidth = true;
        row.childControlWidth = row.childControlHeight = true;
        v.categoryLabels = new TMP_Text[4];
        v.categoryValues = new TMP_Text[4];
        string[] icons = { "Nav_Heroes", "Tile_War", "HeroShard", "SkillBook" };
        for (int i = 0; i < 4; i++)
        {
            var box = PImage(cats.transform, "Category" + i, "Card_Outlined");
            Flex(box.gameObject);
            if (icons[i] != null)
            {
                var ic = NewUI("Icon", box.transform);
                Pin((RectTransform)ic.transform, ML, new Vector2(14f, 2f), new Vector2(70f, 70f));
                AddImage(ic, GameIcon(icons[i]), false).raycastTarget = false;
            }
            float left = 96f;
            v.categoryValues[i] = PText(box.transform, "Value", "0%", 46, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Title);
            Stretch(v.categoryValues[i].rectTransform, left, 6, 10, 40);
            v.categoryLabels[i] = PText(box.transform, "Label", "Kind", 19, ParchmentKit.InkSoft, TextAlignmentOptions.BottomLeft, PFont.Black);
            Stretch(v.categoryLabels[i].rectTransform, left, 10, 10, 18);
        }

        var tabs = NewUI("Tabs", panel);
        TopStrip((RectTransform)tabs.transform, 24, 152, 24, 72);
        var hl = HRow(tabs, 14f, TextAnchor.MiddleLeft);
        hl.childControlWidth = hl.childControlHeight = true;
        hl.childForceExpandWidth = false;
        TextMeshProUGUI MakeTab(string name, string text, float w, out Button b)
        {
            var img = PImage(tabs.transform, name, "Button_Teal", true);
            Flex(img.gameObject, w, 72f);
            var label = PText(img.transform, "Label", text, 28, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
            Stretch(label.rectTransform, 10, 0, 10, 10);
            b = PTap(img.gameObject, img, label, 1.04f);
            return label;
        }
        v.heroTabLabel = MakeTab("Heroes", "Heroes", 300f, out v.heroTab);
        v.skillTabLabel = MakeTab("Skills", "Equip skills", 340f, out v.skillTab);
        v.tabOn = ParchmentKit.S("Button_Teal");
        v.tabOff = ParchmentKit.S("Button_Grey");
        v.note = PText(tabs.transform, "Note", "", 20, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black);
        Flex(v.note.gameObject);

        var area = PImage(panel, "List", "Card");
        CornerRadius(area, 18f);
        area.color = ParchmentKit.Hex("E2D2B6");
        Stretch(area.rectTransform, 24, 244, 24, 24);
        v.list = VerticalScroll(area.transform, "Rows", 0, 0, 0, 0, out v.scroll);
        var g = v.list.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(416f, 96f);
        g.spacing = new Vector2(14f, 12f);
        g.padding = new RectOffset(16, 16, 16, 16);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 3;
        g.childAlignment = TextAnchor.UpperCenter;
        return root;
    }

    static GameObject MakeSummonLog()
    {
        var root = NewUI("SummonLog");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<SummonLogView>();
        var panel = PModal(root, new Vector2(1440f, 960f), "Summon log", out v.dim, out v.close, out _);
        v.totals = PText(panel, "Totals", "", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(28f, -18f), new Vector2(1300f, 36f));
        v.totals.enableAutoSizing = true;
        v.totals.fontSizeMin = 14;
        v.totals.fontSizeMax = 22;

        var area = PImage(panel, "List", "Card");
        CornerRadius(area, 18f);
        area.color = ParchmentKit.Hex("E2D2B6");
        Stretch(area.rectTransform, 24, 66, 24, 66);
        v.list = VerticalScroll(area.transform, "Entries", 0, 0, 0, 0, out v.scroll);
        VList(v.list.gameObject, 12f, 14);
        v.empty = PText(area.transform, "Empty", "No summons yet. Summon from the shrine and every result will be recorded here.",
                        26, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black).gameObject;
        Stretch((RectTransform)v.empty.transform, 60, 60, 60, 60);
        PText(panel, "Foot", "Newest first. Every summon is kept, with all the shards it gave.", 20, ParchmentKit.InkSoft, TextAlignmentOptions.Left,
              PFont.Black, BL, new Vector2(28f, 18f), new Vector2(1200f, 34f));
        return root;
    }
}
