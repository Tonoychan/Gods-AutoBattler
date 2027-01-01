using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Campaign in the parchment look: area select (painted area cards in a scrolling row) and the area map (the painted
/// map with its path, level nodes and marker, plus a parchment level panel).   Tools > UI > Parchment > Rebuild Campaign
/// </summary>
public static partial class HyperCasualKit
{
    static readonly Color PinRed = new Color(0.88f, 0.27f, 0.16f);

    [MenuItem("Tools/UI/Parchment/Rebuild Campaign", priority = 43)]
    public static void RebuildCampaign()
    {
        var reg = Screens();
        BuildCampaign(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildCampaign(UiScreens reg, bool overwrite)
    {
        reg.areaCard = SavePrefab<AreaCardView>(MakeAreaCard(), ItemDir, "AreaCard", overwrite);
        reg.levelNode = SavePrefab<LevelNodeView>(MakeLevelNode(), ItemDir, "LevelNode", overwrite);
        reg.enemyTile = SavePrefab<EnemyTileView>(MakeEnemyTile(), ItemDir, "EnemyTile", overwrite);
        reg.mapMarker = SavePrefab<MapMarkerView>(MakeMapMarker(), ItemDir, "MapMarker", overwrite);
        reg.campaign = SavePrefab<CampaignView>(MakeCampaign(), ScreenDir, "Campaign", overwrite);
    }

    static Image Circle(Transform parent, string name, float size, Color color, Vector2 anchor, Vector2 pos)
    {
        var img = Icon(parent, name, Baked("Fx_Circle", SummonArt.Circle), anchor, pos, size, color);
        img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        return img;
    }

    /// <summary>The coins pill used on parchment screens (top right).</summary>
    static TextMeshProUGUI PCoins(Transform parent)
    {
        var pill = PImage(parent, "Coins", "Pill_Dark", TR, new Vector2(-24f, -28f), new Vector2(330f, 62f));
        var coin = NewUI("Coin", pill.transform);
        Pin((RectTransform)coin.transform, ML, new Vector2(10f, 0f), new Vector2(46f, 46f));
        AddImage(coin, UiTheme.Instance.coinIcon, false).raycastTarget = false;
        var value = PText(pill.transform, "Value", "0", 30, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(value.rectTransform, 66, 0, 66, 3);
        PStorePlus(pill.transform, true);
        return value;
    }

    // ---------------------------------------------------------------- area card

    static GameObject MakeAreaCard()
    {
        const float W = 440f, H = 760f;
        var go = NewUI("AreaCard");
        Size(go, W, H);
        Flex(go, W, H);
        var v = go.AddComponent<AreaCardView>();
        var bg = AddImage(go, ParchmentKit.S("Card"), true);
        CornerRadius(bg, 26f);
        bg.color = ParchmentKit.Hex("3B2A1E");
        v.button = PTap(go, bg, null, 1.025f);
        v.badgeOpen = ParchmentKit.S("Button_Gold");
        v.badgeLocked = ParchmentKit.S("Button_Grey");

        var clip = PClip(go.transform, "Clip", 6f, 22f);
        var art = NewUI("Art", clip);
        Stretch((RectTransform)art.transform, 0, 0, 0, 0);
        v.art = AddImage(art, null, false);
        v.art.raycastTarget = false;
        v.artFit = art.AddComponent<AspectRatioFitter>();
        v.artFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        v.light = Icon(clip, "Light", Baked("Fx_Glow", SummonArt.Glow), MC, new Vector2(0f, 120f), 560f, Color.white);
        v.light.rectTransform.pivot = new Vector2(0.5f, 0.5f);

        // the dark name plate along the bottom
        var plate = PSolid(clip, "Plate", new Color(0.12f, 0.07f, 0.04f, 0.78f));
        BottomStrip(plate.rectTransform, 0, 0, 0, 220);
        v.title = PText(clip, "Title", "Area", 42, Color.white, TextAlignmentOptions.BottomLeft, PFont.TitleOutlined, BL, new Vector2(22f, 140f), new Vector2(W - 56f, 70f));
        v.title.enableAutoSizing = true;
        v.title.fontSizeMin = 26;
        v.title.fontSizeMax = 42;
        v.range = PText(clip, "Range", "Levels 1-1 – 1-10", 22, ParchmentKit.Hex("E8D6BB"), TextAlignmentOptions.Left, PFont.Black, BL, new Vector2(22f, 104f), new Vector2(W - 56f, 32f));

        var prog = NewUI("Progress", clip);
        Stretch((RectTransform)prog.transform, 0, 0, 0, 0);
        v.progressRoot = prog;
        v.progress = PBar(prog.transform, "Bar", "Bar_Fill_Green", 3f);
        Pin((RectTransform)v.progress.transform, BL, new Vector2(22f, 64f), new Vector2(W - 56f, 26f));
        v.done = PText(prog.transform, "Done", "0 / 10 cleared", 22, ParchmentKit.Hex("FFE7B0"), TextAlignmentOptions.Left, PFont.Black, BL, new Vector2(22f, 20f), new Vector2(220f, 34f));
        var star = PImage(prog.transform, "Star", "Star", BR, new Vector2(-120f, 20f), new Vector2(34f, 34f));
        star.preserveAspect = true;
        v.stars = PText(prog.transform, "Stars", "0 / 30", 22, ParchmentKit.Hex("FFD24A"), TextAlignmentOptions.Left, PFont.Black, BR, new Vector2(-22f, 20f), new Vector2(94f, 34f));

        var lck = NewUI("Locked", clip);
        Stretch((RectTransform)lck.transform, 0, 0, 0, 0);
        v.lockRoot = lck;
        var lb = PImage(lck.transform, "Lock", "Card", MC, new Vector2(0f, 60f), new Vector2(124f, 124f));
        lb.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        lb.rectTransform.anchoredPosition = new Vector2(0f, 60f);
        CornerRadius(lb, 62f);
        lb.color = new Color(0.12f, 0.07f, 0.04f, 0.8f);
        var li = Icon(lb.transform, "Icon", UiTheme.Instance.lockIcon, MC, Vector2.zero, 66f, Color.white);
        li.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.why = PText(lck.transform, "Why", "Coming soon", 22, ParchmentKit.Hex("E8D6BB"), TextAlignmentOptions.Left, PFont.Black, BL, new Vector2(22f, 28f), new Vector2(W - 56f, 34f));
        lck.SetActive(false);

        // the "Area N" ribbon, top left
        v.badge = PImage(go.transform, "Badge", "Button_Gold", TL, new Vector2(18f, -18f), new Vector2(170f, 60f));
        v.badgeText = PText(v.badge.transform, "Text", "Area 1", 28, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.badgeText.rectTransform, 0, 0, 0, 8);

        // a gold edge on open areas
        var frame = PImage(go.transform, "Frame", "Outline");
        Stretch(frame.rectTransform, 0, 0, 0, 0);
        frame.color = ParchmentKit.Hex("F5C542");
        v.openFrame = frame.gameObject;
        return go;
    }

    // ---------------------------------------------------------------- map items

    static GameObject MakeLevelNode()
    {
        var go = NewUI("LevelNode");
        Size(go, 84f, 84f);
        ((RectTransform)go.transform).pivot = new Vector2(0.5f, 0.5f);
        var v = go.AddComponent<LevelNodeView>();
        var hit = AddImage(go, Baked("Fx_Circle", SummonArt.Circle), false);
        hit.color = new Color(1f, 1f, 1f, 0f);
        v.button = go.AddComponent<Button>();
        v.button.targetGraphic = hit;
        v.button.transition = Selectable.Transition.None;
        go.AddComponent<UiButtonFx>().HoverScale = 1.08f;
        v.selection = Circle(go.transform, "Selected", 96f, new Color(1f, 0.92f, 0.45f, 0.95f), MC, Vector2.zero).gameObject;
        var shadow = Circle(go.transform, "Shadow", 76f, new Color(0f, 0f, 0f, 0.3f), MC, new Vector2(0f, -5f));
        shadow.rectTransform.anchoredPosition = new Vector2(0f, -5f);
        v.disc = Circle(go.transform, "Disc", 76f, new Color(0.55f, 0.3f, 0.08f), MC, Vector2.zero);
        v.face = Circle(v.disc.transform, "Face", 64f, new Color(0.96f, 0.62f, 0.2f), MC, Vector2.zero);
        v.label = PText(v.face.transform, "Text", "1", 38, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.label.rectTransform, 0, 0, 0, 4);

        // three small stars under the disc
        var row = NewUI("Stars", go.transform);
        Pin((RectTransform)row.transform, BC, new Vector2(0f, -30f), new Vector2(96f, 32f));
        ((RectTransform)row.transform).pivot = new Vector2(0.5f, 0.5f);
        v.starRow = row;
        v.starOn = ParchmentKit.S("Star");
        v.starOff = ParchmentKit.S("Star_Off");
        v.stars = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            var st = NewUI("Star" + (i + 1), row.transform);
            float x = (i - 1) * 28f, y = i == 1 ? 4f : 0f;
            Pin((RectTransform)st.transform, MC, new Vector2(x, y), new Vector2(30f, 30f));
            ((RectTransform)st.transform).pivot = new Vector2(0.5f, 0.5f);
            v.stars[i] = AddImage(st, v.starOn, false);
            v.stars[i].preserveAspect = true;
            v.stars[i].raycastTarget = false;
        }
        return go;
    }

    static GameObject MakeEnemyTile()
    {
        var go = NewUI("EnemyTile");
        Size(go, 76f, 76f);
        var v = go.AddComponent<EnemyTileView>();
        var slot = PImage(go.transform, "Slot", "Card");
        Stretch(slot.rectTransform, 0, 0, 0, 0);
        CornerRadius(slot, 12f);
        slot.color = ParchmentKit.Hex("8E3B2E");
        slot.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var face = NewUI("Face", slot.transform);
        Pin((RectTransform)face.transform, TC, new Vector2(0f, 4f), new Vector2(144f, 144f));   // head and shoulders
        v.face = AddImage(face, null, false);
        v.face.preserveAspect = true;
        v.face.raycastTarget = false;
        var edge = PImage(slot.transform, "Edge", "Outline");
        Stretch(edge.rectTransform, 0, 0, 0, 0);
        edge.color = ParchmentKit.Hex("5A1F16");
        // the name only shows as a tooltip-sized strip along the bottom
        var strip = PSolid(slot.transform, "Strip", new Color(0f, 0f, 0f, 0.55f));
        BottomStrip(strip.rectTransform, 0, 0, 0, 20);
        v.heroName = PText(strip.transform, "Name", "Hero", 14, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.heroName.rectTransform, 2, 0, 2, 1);
        v.heroName.enableAutoSizing = true;
        v.heroName.fontSizeMin = 9;
        v.heroName.fontSizeMax = 14;
        return go;
    }

    static GameObject MakeMapMarker()
    {
        var go = NewUI("MapMarker");
        Size(go, 0f, 0f);
        ((RectTransform)go.transform).pivot = new Vector2(0.5f, 0.5f);
        var v = go.AddComponent<MapMarkerView>();
        // the hero stands on top of the disc: its feet a little above the centre
        var hero = NewUI("Hero", go.transform);
        var hrt = (RectTransform)hero.transform;
        hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0.5f);
        hrt.anchoredPosition = new Vector2(0f, 26f);
        v.hero = AddImage(hero, null, false);
        v.hero.raycastTarget = false;
        v.height = 170f;
        // "Me" in a speech bubble overhead (the code bobs it)
        var me = Bubble(go.transform, "Me", new Vector2(96f, 58f), Color.white, ParchmentKit.Hex("3B2A1E"));
        me.anchorMin = me.anchorMax = new Vector2(0.5f, 0.5f);
        me.pivot = new Vector2(0.5f, 0f);
        me.anchoredPosition = new Vector2(0f, 216f);
        var t = PText(me, "Text", "Me", 30, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
        Stretch(t.rectTransform, 0, 0, 0, 4);
        v.me = me;
        return go;
    }

    // ---------------------------------------------------------------- the screen

    static GameObject MakeCampaign()
    {
        var t = UiTheme.Instance;
        var root = NewUI("Campaign");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<CampaignView>();

        // ================================================================ area select
        var areas = PRoot("AreaSelect");
        areas.transform.SetParent(root.transform, false);
        v.areaView = areas;
        (v.areaBack, _) = PHeader(areas.transform, "Choose an Area");
        v.coins = PCoins(areas.transform);

        var panel = PImage(areas.transform, "Panel", "Card");
        CornerRadius(panel, 24f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, 24, 116, 24, 24);

        var rowArea = NewUI("Areas", panel.transform);
        Stretch((RectTransform)rowArea.transform, 0, 20, 0, 80);
        v.areaScroll = rowArea.AddComponent<ScrollRect>();
        v.areaScroll.horizontal = true;
        v.areaScroll.vertical = false;
        v.areaScroll.scrollSensitivity = 45;
        v.areaScroll.movementType = ScrollRect.MovementType.Clamped;
        var viewport = NewUI("Viewport", rowArea.transform);
        Stretch((RectTransform)viewport.transform, 0, 0, 0, 0);
        viewport.AddComponent<RectMask2D>();
        viewport.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
        var row = NewUI("Content", viewport.transform);
        v.areaRow = (RectTransform)row.transform;
        v.areaRow.anchorMin = Vector2.zero;
        v.areaRow.anchorMax = new Vector2(0f, 1f);
        v.areaRow.pivot = new Vector2(0f, 0.5f);
        v.areaRow.sizeDelta = Vector2.zero;
        var h = row.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 30;
        h.padding = new RectOffset(40, 40, 16, 16);
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        row.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        v.areaScroll.viewport = (RectTransform)viewport.transform;
        v.areaScroll.content = v.areaRow;
        PText(panel.transform, "Hint", "Scroll sideways for more areas  ·  Clear every level of an area to unlock the next one",
              22, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, 26f), new Vector2(1500f, 36f));

        // ================================================================ area map
        var map = PRoot("AreaMap");
        map.transform.SetParent(root.transform, false);
        v.mapView = map;
        (v.mapBack, _) = PHeader(map.transform, "Campaign");

        // ‹ Area 1 · Forest ›  in the middle of the header
        Button Arrow(string name, float x, bool flip)
        {
            var bg = PImage(map.transform, name, "Pill_Dark", TC, new Vector2(x, -30f), new Vector2(64f, 60f), true);
            var b = PTap(bg.gameObject, bg, null, 1.06f);
            var rimA = PImage(bg.transform, "Edge", "Outline");
            Stretch(rimA.rectTransform, 0, 0, 0, 0);
            rimA.color = ParchmentKit.Hex("C9A97E");
            // the teal Back arrow, small (it points left; mirrored for "next")
            var a = PImage(bg.transform, "Arrow", "BackArrow", MC, Vector2.zero, new Vector2(44f, 34f));
            a.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            a.rectTransform.anchoredPosition = new Vector2(0f, 1f);
            a.preserveAspect = true;
            a.transform.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
            return b;
        }
        var namePill = PImage(map.transform, "AreaName", "Pill_Dark", TC, new Vector2(0f, -30f), new Vector2(660f, 60f));
        v.mapTitle = PText(namePill.transform, "Text", "Area 1 · Forest", 32, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.mapTitle.rectTransform, 16, 0, 16, 4);
        v.mapTitle.enableAutoSizing = true;
        v.mapTitle.fontSizeMin = 20;
        v.mapTitle.fontSizeMax = 32;
        v.prevArea = Arrow("PrevArea", -372f, false);
        v.nextArea = Arrow("NextArea", 372f, true);

        // ★ 21 / 30, top right
        var starPill = PImage(map.transform, "Stars", "Pill_Dark", TR, new Vector2(-24f, -28f), new Vector2(230f, 62f));
        var sIcon = PImage(starPill.transform, "Star", "Star", ML, new Vector2(12f, 2f), new Vector2(46f, 46f));
        sIcon.preserveAspect = true;
        v.starTotal = PText(starPill.transform, "Value", "0 / 30", 30, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.starTotal.rectTransform, 68, 0, 14, 3);

        const float PW = 460f;
        var mapFrame = PImage(map.transform, "Map", "Card");
        CornerRadius(mapFrame, 24f);
        mapFrame.color = ParchmentKit.Hex("EED9A8");
        Stretch(mapFrame.rectTransform, 24, 116, 24 + PW + 16, 24);
        var mapClip = PClip(mapFrame.transform, "Clip", 6f, 20f);
        var artClip = NewUI("ArtClip", mapClip);
        Stretch((RectTransform)artClip.transform, 0, 0, 0, 0);
        v.mapArtClip = artClip;
        var art = NewUI("Art", artClip.transform);
        v.mapArt = AddImage(art, null, false);
        v.mapArt.raycastTarget = false;
        v.mapArtFit = art.AddComponent<AspectRatioFitter>();
        v.mapArtFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        var vig = NewUI("Vignette", mapClip);
        Stretch((RectTransform)vig.transform, 80, 80, 80, 80);
        var vi = AddImage(vig, Baked("Fx_Glow", SummonArt.Glow), false);
        vi.preserveAspect = false;
        vi.color = new Color(1f, 0.97f, 0.85f, 0.55f);
        vi.raycastTarget = false;
        v.mapVignette = vig;
        var path = NewUI("Path", mapClip);
        Stretch((RectTransform)path.transform, 40, 40, 40, 40);
        v.mapContent = (RectTransform)path.transform;

        // "Next unlock: Arena at 1-10", top left of the map (Docs/RetentionPlan.md 5a); the screen hides it when none is left
        var unlock = PImage(mapClip, "NextUnlock", "Pill_Dark", TL, new Vector2(16f, -16f), new Vector2(560f, 56f));
        v.mapProgress = PText(unlock.transform, "Text", "Next unlock: Arena at 1-10", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.mapProgress.rectTransform, 16, 0, 16, 3);
        v.mapProgress.enableAutoSizing = true;
        v.mapProgress.fontSizeMin = 18;
        v.mapProgress.fontSizeMax = 26;

        // the area chest, bottom left of the map
        var chest = PImage(mapClip, "Chest", "Pill_Dark", BR, new Vector2(-16f, 16f), new Vector2(520f, 74f), true);
        v.chest = PTap(chest.gameObject, chest, null, 1.02f);
        v.chestClosed = GameIcon("Chest_Rare");
        v.chestOpen = GameIcon("Chest_Rare_Open");
        var glow = Icon(chest.transform, "Ready", Baked("Fx_Glow", SummonArt.Glow), ML, new Vector2(-20f, 6f), 130f, new Color(1f, 0.85f, 0.3f, 0.9f));
        v.chestReady = glow.gameObject;
        var ci = NewUI("Icon", chest.transform);
        Pin((RectTransform)ci.transform, ML, new Vector2(4f, 8f), new Vector2(84f, 84f));
        v.chestIcon = AddImage(ci, v.chestClosed, false);
        v.chestIcon.preserveAspect = true;
        v.chestIcon.raycastTarget = false;
        PText(chest.transform, "Label", "Area chest", 24, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined, ML, new Vector2(96f, 2f), new Vector2(150f, 40f));
        v.chestBar = PBar(chest.transform, "Bar", "Bar_Fill_Gold", 3f);
        Pin((RectTransform)v.chestBar.transform, ML, new Vector2(246f, 0f), new Vector2(160f, 24f));
        v.chestText = PText(chest.transform, "Value", "0 / 30", 24, ParchmentKit.Hex("FFD24A"), TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(416f, 1f), new Vector2(100f, 36f));

        var edge = PImage(mapFrame.transform, "Edge", "Outline");
        Stretch(edge.rectTransform, 0, 0, 0, 0);
        edge.color = ParchmentKit.Hex("3B2A1E");

        // ================================================================ the level panel (right)
        var lp = PImage(map.transform, "LevelPanel", "Card");
        CornerRadius(lp, 24f);
        lp.color = ParchmentKit.Parchment;
        var lrt = lp.rectTransform;
        lrt.anchorMin = new Vector2(1f, 0f);
        lrt.anchorMax = Vector2.one;
        lrt.pivot = new Vector2(1f, 0.5f);
        lrt.offsetMin = new Vector2(-24f - PW, 24f);
        lrt.offsetMax = new Vector2(-24f, -116f);
        var p = lp.transform;
        const float IW = PW - 32f;

        v.levelId = PText(p, "Id", "Stage 1-1", 44, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(22f, -14f), new Vector2(300f, 56f));
        v.levelTag = PText(p, "Tag", "Next", 26, ParchmentKit.Hex("BF3324"), TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(-22f, -22f), new Vector2(130f, 40f));
        v.tagBg = null;
        v.levelName = PText(p, "Name", "Level", 24, ParchmentKit.Hex("2A6F74"), TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(22f, -70f), new Vector2(IW, 34f));
        v.levelName.enableAutoSizing = true;
        v.levelName.fontSizeMin = 16;
        v.levelName.fontSizeMax = 24;

        Image Box(string name, float y, float h)
        {
            var b = PImage(p, name, "Card_Outlined", TL, new Vector2(16f, y), new Vector2(IW, h));
            return b;
        }
        // enemies
        var eb = Box("Enemies", -112f, 150f);
        PText(eb.transform, "Label", "ENEMIES", 20, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(14f, -10f), new Vector2(130f, 30f));
        v.enemyCount = PText(eb.transform, "Power", "power 0", 20, ParchmentKit.Hex("8E3B2E"), TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(118f, -11f), new Vector2(260f, 30f));
        var eg = NewUI("Grid", eb.transform);
        Pin((RectTransform)eg.transform, TL, new Vector2(12f, -48f), new Vector2(IW - 24f, 90f));
        v.enemyGrid = (RectTransform)eg.transform;
        var g = eg.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(76f, 76f);
        g.spacing = new Vector2(6f, 6f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 5;
        g.childAlignment = TextAnchor.UpperLeft;

        // rewards
        var rb = Box("Rewards", -276f, 150f);
        v.rewardLabel = PText(rb.transform, "Label", "FIRST CLEAR REWARDS", 20, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(14f, -10f), new Vector2(IW - 28f, 30f));
        (TMP_Text value, TMP_Text note) Reward(string name, float x, bool coin)
        {
            var tile = PImage(rb.transform, name, coin ? "Rarity_Legendary" : "Rarity_Uncommon", TL, new Vector2(x, -46f), new Vector2(92f, 92f));
            var rim = PImage(tile.transform, "Edge", "Outline");
            Stretch(rim.rectTransform, 0, 0, 0, 0);
            rim.color = ParchmentKit.Hex(coin ? "6B3F0A" : "1E5230");
            if (coin)
            {
                var ic = Icon(tile.transform, "Icon", t.coinIcon, MC, new Vector2(0f, 10f), 54f, Color.white);
                ic.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                ic.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            }
            else
            {
                var xt = PText(tile.transform, "Xp", "XP", 34, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, MC, new Vector2(0f, 10f), new Vector2(80f, 50f));
                xt.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                xt.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            }
            var val = PText(tile.transform, "Value", "0", 22, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 2f), new Vector2(88f, 30f));
            var nt = PText(rb.transform, name + "Note", coin ? "coins" : "per hero", 18, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(x + 100f, -76f), new Vector2(96f, 30f));
            nt.enableAutoSizing = true;
            nt.fontSizeMin = 11;
            nt.fontSizeMax = 18;
            return (val, nt);
        }
        // coin, gem, XP tiles side by side; only XP keeps a note ("per hero"): the icons say the rest
        (v.coinValue, v.coinNote) = Reward("CoinReward", 14f, true);
        v.coinNote.gameObject.SetActive(false);
        var gemTile = PImage(rb.transform, "GemReward", "Rarity_Epic", TL, new Vector2(14f + 106f, -46f), new Vector2(92f, 92f));
        var gemRim = PImage(gemTile.transform, "Edge", "Outline");
        Stretch(gemRim.rectTransform, 0, 0, 0, 0);
        gemRim.color = ParchmentKit.Hex("3E2878");
        var gemIc = Icon(gemTile.transform, "Icon", t.gemIcon != null ? t.gemIcon : GameIcon("GemPile"), MC, new Vector2(0f, 10f), 54f, Color.white);
        gemIc.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        gemIc.rectTransform.anchoredPosition = new Vector2(0f, 10f);
        v.gemValue = PText(gemTile.transform, "Value", "0", 22, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 2f), new Vector2(88f, 30f));
        v.gemNote = PText(rb.transform, "GemRewardNote", "gems", 18, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(14f + 103f + 100f, -76f), new Vector2(120f, 30f));
        v.gemNote.enableAutoSizing = true;
        v.gemNote.gameObject.SetActive(false);
        gemTile.gameObject.SetActive(false);
        (v.xpValue, _) = Reward("XpReward", 14f + 212f, false);

        // the three star goals
        PText(p, "GoalLabel", "STAR GOALS", 20, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(22f, -440f), new Vector2(IW, 30f));
        v.goalStars = new Image[3];
        v.goalTexts = new TMP_Text[3];
        v.starOn = ParchmentKit.S("Star");
        v.starOff = ParchmentKit.S("Star_Off");
        for (int i = 0; i < 3; i++)
        {
            var chip = PImage(p, "Goal" + (i + 1), "Card_Outlined", TL, new Vector2(16f, -476f - i * 60f), new Vector2(IW, 52f));
            var st = PImage(chip.transform, "Star", "Star", ML, new Vector2(10f, 1f), new Vector2(38f, 38f));
            st.preserveAspect = true;
            v.goalStars[i] = st;
            v.goalTexts[i] = PText(chip.transform, "Text", "Goal", 22, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
            Stretch(v.goalTexts[i].rectTransform, 58, 0, 10, 2);
        }

        (v.editLineup, _) = PButton(p, "Lineup", "Button_Grey", "Lineup", 30, BL, new Vector2(16f, 16f), new Vector2(150f, 104f));
        (v.fight, v.fightLabel) = PButton(p, "Battle", "Button_Teal", "Battle", 48, BR, new Vector2(-16f, 16f), new Vector2(IW - 162f, 104f));
        v.lockedText = PText(p, "Locked", "Locked", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, 40f), new Vector2(IW, 80f));
        v.lockedText.textWrappingMode = TextWrappingModes.Normal;
        map.SetActive(false);
        v.callout = PCallout(root.transform);
        return root;
    }
}
