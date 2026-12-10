using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Town building pop-up menu and upgrade panel.</summary>
public static partial class HyperCasualKit
{
    static void BuildBuildings(UiScreens reg, bool overwrite)
    {
        reg.benefitRow = SavePrefab<BenefitRowView>(MakeBenefitRow(), ItemDir, "BenefitRow", overwrite);
        reg.buildingMenu = SavePrefab<BuildingMenuView>(MakeBuildingMenu(), ScreenDir, "BuildingMenu", overwrite);
        reg.buildingPanel = SavePrefab<BuildingPanelView>(MakeBuildingPanel(), ScreenDir, "BuildingPanel", overwrite);
    }

    static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = NewUI(name, parent);
        var rt = (RectTransform)go.transform;
        Pin(rt, anchor, pos, size);
        return rt;
    }

    static Image Icon(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pos, float size, Color color)
    {
        var go = NewUI(name, parent);
        Pin((RectTransform)go.transform, anchor, pos, new Vector2(size, size));
        var img = AddImage(go, sprite, false);
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static GameObject MakeBenefitRow()
    {
        var go = NewUI("BenefitRow");
        Size(go, 738f, 60f);
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = 60f;
        var v = go.AddComponent<BenefitRowView>();
        var line = NewUI("Line", go.transform);
        var lr = (RectTransform)line.transform;
        lr.anchorMin = new Vector2(0f, 1f);
        lr.anchorMax = Vector2.one;
        lr.pivot = new Vector2(0.5f, 1f);
        lr.sizeDelta = new Vector2(0f, 2f);
        AddImage(line, null, false).color = new Color(1f, 1f, 1f, 0.12f);
        v.label = Label(go.transform, "Label", "Benefit", 27, false, TextAlignmentOptions.Left, Ink, ML, Vector2.zero, new Vector2(320f, 56f));
        v.label.enableAutoSizing = true;
        v.label.fontSizeMin = 16;
        v.label.fontSizeMax = 27;
        v.now = Label(go.transform, "Now", "0", 27, true, TextAlignmentOptions.Right, Ink, ML, new Vector2(330f, 0f), new Vector2(160f, 56f));
        v.arrow = Icon(go.transform, "Arrow", Baked("Hud_Arrow", HudIcons.Arrow), ML, new Vector2(505f, 0f), 30f, new Color(0.49f, 0.95f, 0.56f)).gameObject;
        v.next = Label(go.transform, "Next", "0", 27, true, TextAlignmentOptions.Right, new Color(0.49f, 0.95f, 0.56f), MR, Vector2.zero, new Vector2(198f, 56f));
        return go;
    }

    static GameObject MakeBuildingMenu()
    {
        var root = NewUI("BuildingMenu");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<BuildingMenuView>();
        var catcher = AddImage(root, null, false);
        catcher.color = new Color(0f, 0f, 0f, 0.001f);
        v.catcher = root.AddComponent<Button>();
        v.catcher.transition = Selectable.Transition.None;
        v.catcher.targetGraphic = catcher;

        const float size = 96f, spacing = 132f;
        var group = NewUI("Buttons", root.transform);
        v.group = (RectTransform)group.transform;
        v.group.anchorMin = v.group.anchorMax = Vector2.zero;
        v.group.pivot = new Vector2(0.5f, 0f);
        v.group.sizeDelta = new Vector2(spacing + size, size + 40f);

        (Button, Image, TMP_Text) MenuButton(string kit, string name, float x, Sprite icon)
        {
            var (b, label) = KitButton(group.transform, kit, name, "", 1, TC, new Vector2(x, 0f), new Vector2(size, size));
            label.gameObject.SetActive(false);
            var ic = Icon(b.transform, "Icon", icon, MC, new Vector2(0f, 3f), 50f, Color.white);
            var pill = MakeSurface(UiTheme.Instance.pillSprite, new Vector2(132f, 38f), false);
            pill.name = name + "Label";
            pill.transform.SetParent(group.transform, false);
            Pin((RectTransform)pill.transform, TC, new Vector2(x, -size - 4f), new Vector2(132f, 38f));
            var t = Child(pill, "Text", name, 18, true, TextAlignmentOptions.Center, Ink);
            Stretch(t.rectTransform, 6, 0, 6, 4);
            t.enableAutoSizing = true;
            t.fontSizeMin = 11;
            t.fontSizeMax = 18;
            return (b, ic, t);
        }
        (v.open, v.openIcon, v.openLabel) = MenuButton("Button_Purple", "Open", -spacing * 0.5f, Baked("Hud_Enter", HudIcons.Enter));
        (v.upgrade, v.upgradeIcon, v.upgradeLabel) = MenuButton("Button_Orange", "Upgrade", spacing * 0.5f, Baked("Hud_Up", HudIcons.Up));
        var dot = Kit("Dot", v.upgrade.transform);
        dot.name = "Ready";
        Pin((RectTransform)dot.transform, TR, new Vector2(6f, 6f), new Vector2(30f, 30f));
        v.readyDot = dot;
        return root;
    }

    static GameObject MakeBuildingPanel()
    {
        var t = UiTheme.Instance;
        const float W = 1500f, H = 840f, Pad = 44f, ArtW = 570f, Gap = 48f, RightW = W - Pad * 2f - ArtW - Gap;
        var root = NewUI("BuildingPanel");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<BuildingPanelView>();
        var win = Modal(root, new Vector2(W, H), out v.dim);

        // ---------------------------------------------------------------- left: the next look
        var left = MakeSurface(t.rowSprite, new Vector2(ArtW, H - Pad * 2f), false);
        left.name = "NextLook";
        left.transform.SetParent(win, false);
        Pin((RectTransform)left.transform, TL, new Vector2(Pad, -Pad), new Vector2(ArtW, H - Pad * 2f));
        left.AddComponent<RectMask2D>();
        var haze = Icon(left.transform, "Haze", Baked("Fx_Glow", SummonArt.Glow), MC, new Vector2(0f, -30f), ArtW * 1.3f, new Color(0.35f, 0.85f, 0.85f, 0.55f));
        haze.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.glow = Icon(left.transform, "Glow", Baked("Fx_Glow", SummonArt.Glow), MC, new Vector2(0f, -10f), 480f, new Color(1f, 0.84f, 0.47f, 0.6f));
        v.art = Box(left.transform, "Building", MC, new Vector2(0f, 10f), new Vector2(500f, 500f));
        v.artImage = AddImage(v.art.gameObject, null, false);
        v.artImage.preserveAspect = true;
        v.artImage.raycastTarget = false;
        var tag = MakeSurface(t.pillSprite, new Vector2(210f, 50f), false);
        tag.name = "Tag";
        tag.transform.SetParent(left.transform, false);
        Pin((RectTransform)tag.transform, TL, new Vector2(24f, -24f), new Vector2(210f, 50f));
        v.artTag = Child(tag, "Text", "NEXT LOOK", 20, true, TextAlignmentOptions.Center, HyperColors.Title);
        Stretch(v.artTag.rectTransform, 0, 0, 0, 4);
        v.artTag.characterSpacing = 6f;

        var badges = Box(left.transform, "Levels", BC, new Vector2(0f, 26f), new Vector2(360f, 62f));
        var from = MakeSurface(t.pillSprite, new Vector2(130f, 62f), false);
        from.name = "From";
        from.transform.SetParent(badges, false);
        Pin((RectTransform)from.transform, ML, Vector2.zero, new Vector2(130f, 62f));
        v.fromLevel = Child(from, "Text", "I", 32, true, TextAlignmentOptions.Center, Ink);
        Stretch(v.fromLevel.rectTransform, 0, 0, 0, 5);
        v.levelArrow = Icon(badges, "Arrow", Baked("Hud_Arrow", HudIcons.Arrow), MC, Vector2.zero, 44f, new Color(0.49f, 0.95f, 0.56f)).gameObject;
        v.levelArrow.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0.5f);
        var to = MakeSurface(t.greenSprite, new Vector2(130f, 62f), false);
        to.name = "To";
        to.transform.SetParent(badges, false);
        Pin((RectTransform)to.transform, MR, Vector2.zero, new Vector2(130f, 62f));
        v.toBadge = to;
        v.toLevel = Child(to, "Text", "II", 32, true, TextAlignmentOptions.Center, Ink);
        Stretch(v.toLevel.rectTransform, 0, 0, 0, 6);

        // ---------------------------------------------------------------- right: the details
        var right = Box(win, "Details", TL, new Vector2(Pad + ArtW + Gap, -Pad), new Vector2(RightW, H - Pad * 2f));
        v.close = CloseButton(win);
        v.title = Label(right, "Title", "Building", 60, true, TextAlignmentOptions.Left, HyperColors.Title, TL, Vector2.zero, new Vector2(RightW - 110f, 70f));
        v.title.enableAutoSizing = true;
        v.title.fontSizeMin = 30;
        v.title.fontSizeMax = 60;
        var pill = MakeSurface(t.pillSprite, new Vector2(220f, 48f), false);
        pill.name = "Level";
        pill.transform.SetParent(right, false);
        Pin((RectTransform)pill.transform, TL, new Vector2(0f, -80f), new Vector2(220f, 48f));
        v.levelPill = Child(pill, "Text", "LEVEL I", 22, true, TextAlignmentOptions.Center, HyperColors.Title);
        Stretch(v.levelPill.rectTransform, 0, 0, 0, 4);
        v.levelPill.characterSpacing = 6f;
        v.description = Label(right, "Description", "", 25, false, TextAlignmentOptions.TopLeft, Ink, TL, new Vector2(0f, -144f), new Vector2(RightW, 80f));
        v.description.textWrappingMode = TextWrappingModes.Normal;
        v.description.enableAutoSizing = true;
        v.description.fontSizeMin = 16;
        v.description.fontSizeMax = 25;

        var box = MakeSurface(t.rowSprite, new Vector2(RightW, 250f), false);
        box.name = "Benefits";
        box.transform.SetParent(right, false);
        v.benefitBox = (RectTransform)box.transform;
        Pin(v.benefitBox, TL, new Vector2(0f, -236f), new Vector2(RightW, 250f));
        var head = Box(box.transform, "Head", TL, new Vector2(28f, -18f), new Vector2(RightW - 56f, 32f));
        Label(head, "Benefit", "BENEFIT", 18, true, TextAlignmentOptions.Left, HyperColors.Muted, TL, Vector2.zero, new Vector2(300f, 32f)).characterSpacing = 6f;
        Label(head, "Now", "NOW", 18, true, TextAlignmentOptions.Right, HyperColors.Muted, TL, new Vector2(330f, 0f), new Vector2(160f, 32f)).characterSpacing = 6f;
        v.nextHead = Label(head, "Next", "LEVEL II", 18, true, TextAlignmentOptions.Right, new Color(0.49f, 0.95f, 0.56f), TR, Vector2.zero, new Vector2(198f, 32f));
        v.nextHead.characterSpacing = 6f;
        var rows = NewUI("Rows", box.transform);
        v.benefitRows = (RectTransform)rows.transform;
        v.benefitRows.anchorMin = new Vector2(0f, 1f);
        v.benefitRows.anchorMax = Vector2.one;
        v.benefitRows.pivot = new Vector2(0.5f, 1f);
        v.benefitRows.offsetMin = new Vector2(28f, -56f - 400f);
        v.benefitRows.offsetMax = new Vector2(-28f, -56f);
        var vl = VList(rows, 0f);
        vl.childAlignment = TextAnchor.UpperCenter;

        var chips = Box(right, "Chips", TL, new Vector2(0f, -508f), new Vector2(RightW, 80f));
        v.chips = chips;
        float cw = (RightW - 32f) / 3f;
        Image ChipBg(string name, float x)
        {
            var c = NewUI(name, chips);
            Pin((RectTransform)c.transform, TL, new Vector2(x, 0f), new Vector2(cw, 80f));
            var img = AddImage(c, Baked("Fx_Pill", SummonArt.SoftPill), true);
            img.pixelsPerUnitMultiplier = 1.2f;
            img.color = new Color(0f, 0.1f, 0.12f, 0.35f);
            img.raycastTarget = false;
            return img;
        }
        TextMeshProUGUI ChipText(Image chip, float left, float size)
        {
            var tx = Child(chip.gameObject, "Text", "", size, true, TextAlignmentOptions.Left, Ink);
            Stretch(tx.rectTransform, left, 0, 10, 4);
            tx.enableAutoSizing = true;
            tx.fontSizeMin = 14;
            tx.fontSizeMax = size;
            return tx;
        }
        v.reqBg = ChipBg("Requirement", 0f);
        v.reqIcon = Icon(v.reqBg.transform, "Icon", Baked("Hud_Check", HudIcons.Check), ML, new Vector2(18f, 0f), 36f, new Color(0.49f, 0.95f, 0.56f));
        v.reqText = ChipText(v.reqBg, 64f, 22);
        var cost = ChipBg("Cost", cw + 16f);
        Icon(cost.transform, "Coin", t.coinIcon, ML, new Vector2(14f, 0f), 44f, Color.white);
        v.costText = ChipText(cost, 66f, 26);
        var time = ChipBg("Time", (cw + 16f) * 2f);
        Icon(time.transform, "Clock", Baked("Hud_Clock", HudIcons.Clock), ML, new Vector2(18f, 0f), 38f, HyperColors.Title);
        v.timeText = ChipText(time, 66f, 26);

        var bottom = Box(right, "Bottom", BL, Vector2.zero, new Vector2(RightW, 110f));
        (v.upgrade, v.upgradeLabel) = KitButton(bottom, "Button_Orange", "Upgrade", "UPGRADE", 42, BR, Vector2.zero, new Vector2(RightW, 110f));
        v.upgradeLabel.characterSpacing = 10f;
        var build = NewUI("Building", bottom);
        Stretch((RectTransform)build.transform, 0, 0, 0, 0);
        v.buildGroup = build;
        v.buildLabel = Label(build.transform, "Label", "Upgrading", 26, true, TextAlignmentOptions.Left, new Color(0.49f, 0.95f, 0.56f), TL, new Vector2(0f, -4f), new Vector2(RightW * 0.6f, 40f));
        v.buildLeft = Label(build.transform, "Left", "", 26, true, TextAlignmentOptions.Right, Ink, TR, new Vector2(0f, -4f), new Vector2(RightW * 0.4f, 40f));
        var bar = Kit("ProgressBar", build.transform);
        bar.name = "Bar";
        Pin((RectTransform)bar.transform, BL, new Vector2(0f, 16f), new Vector2(RightW, 36f));
        v.buildBar = bar.GetComponent<UiProgressBar>();
        build.SetActive(false);
        return root;
    }
}

/// <summary>Town Hall, Coin Mine and Academy research screens.</summary>
public static partial class HyperCasualKit
{
    static void BuildBuildingScreens(UiScreens reg, bool overwrite)
    {
        reg.featureRow = SavePrefab<FeatureRowView>(MakeFeatureRow(), ItemDir, "FeatureRow", overwrite);
        reg.townHall = SavePrefab<TownHallView>(MakeTownHall(), ScreenDir, "TownHall", overwrite);
        reg.coinMine = SavePrefab<CoinMineView>(MakeCoinMine(), ScreenDir, "CoinMine", overwrite);
        reg.researchNode = SavePrefab<ResearchNodeView>(MakeResearchNode(), ItemDir, "ResearchNode", overwrite);
        reg.research = SavePrefab<ResearchView>(MakeResearch(), ScreenDir, "Research", overwrite);
    }

    static readonly Color OkGreen = new Color(0.49f, 0.95f, 0.56f);

    /// <summary>Modal with a title, a level line and a close button (BuildingWindowView's parts).</summary>
    static T BuildingWindow<T>(string name, Vector2 size, out GameObject root) where T : BuildingWindowView
    {
        root = NewUI(name);
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<T>();
        v.window = Modal(root, size, out v.dim);
        v.close = CloseButton(v.window);
        v.title = Label(v.window, "Title", "Building", 56, true, TextAlignmentOptions.Left, HyperColors.Title, TL, new Vector2(44f, -32f), new Vector2(size.x - 200f, 68f));
        v.subtitle = Label(v.window, "Subtitle", "", 22, false, TextAlignmentOptions.Left, HyperColors.Muted, TL, new Vector2(46f, -100f), new Vector2(size.x - 200f, 32f));
        v.subtitle.enableAutoSizing = true;
        v.subtitle.fontSizeMin = 14;
        v.subtitle.fontSizeMax = 22;
        return v;
    }

    static GameObject MakeFeatureRow()
    {
        var t = UiTheme.Instance;
        const float W = 1072f, H = 96f;
        var go = MakeSurface(t.rowSprite, new Vector2(W, H), false);
        go.name = "FeatureRow";
        Flex(go, -1f, H);
        var v = go.AddComponent<FeatureRowView>();
        v.background = go.GetComponent<Image>();
        var badge = MakeSurface(t.greenSprite, new Vector2(104f, 62f), false);
        badge.name = "Level";
        badge.transform.SetParent(go.transform, false);
        Pin((RectTransform)badge.transform, ML, new Vector2(16f, 0f), new Vector2(104f, 62f));
        v.badge = badge.GetComponent<Image>();
        v.badgeText = Child(badge, "Text", "TH I", 22, true, TextAlignmentOptions.Center, Ink);
        Stretch(v.badgeText.rectTransform, 0, 0, 0, 6);
        v.featureName = Label(go.transform, "Name", "Feature", 30, true, TextAlignmentOptions.Left, Ink, TL, new Vector2(140f, -10f), new Vector2(580f, 42f));
        v.description = Label(go.transform, "Description", "", 20, false, TextAlignmentOptions.Left, HyperColors.Muted, TL, new Vector2(140f, -52f), new Vector2(640f, 32f));
        v.description.enableAutoSizing = true;
        v.description.fontSizeMin = 13;
        v.description.fontSizeMax = 20;
        v.icon = Icon(go.transform, "Icon", Baked("Hud_Check", HudIcons.Check), MR, new Vector2(-250f, 0f), 32f, OkGreen);
        v.status = Label(go.transform, "Status", "UNLOCKED", 22, true, TextAlignmentOptions.Left, OkGreen, MR, new Vector2(-20f, 0f), new Vector2(220f, 70f));
        return go;
    }

    static GameObject MakeTownHall()
    {
        var size = new Vector2(1160f, 880f);
        var v = BuildingWindow<TownHallView>("TownHall", size, out var root);
        v.title.text = "Town Hall";
        v.list = VerticalScroll(v.window, "Features", 44f, 148f, 44f, 40f, out _);
        VList(v.list.gameObject, 12f);
        return root;
    }

    static GameObject MakeCoinMine()
    {
        var size = new Vector2(980f, 620f);
        var v = BuildingWindow<CoinMineView>("CoinMine", size, out var root);
        v.title.text = "Coin Mine";
        var w = v.window;
        var rateBox = Surface(w, "Rate", UiTheme.Instance.rowSprite, 44f, 150f, 44f, 380f);
        Icon(rateBox.transform, "Coin", UiTheme.Instance.coinIcon, ML, new Vector2(18f, 0f), 60f, Color.white);
        v.rate = Label(rateBox.transform, "Text", "0 coins / hour", 36, true, TextAlignmentOptions.Left, Ink, ML, new Vector2(94f, 0f), new Vector2(700f, 56f));
        var stored = Label(w, "StoredLabel", "STORED", 20, true, TextAlignmentOptions.Left, HyperColors.Muted, TL, new Vector2(46f, -268f), new Vector2(300f, 30f));
        stored.characterSpacing = 6f;
        v.stored = Label(w, "Stored", "0 / 0", 28, true, TextAlignmentOptions.Right, Ink, TR, new Vector2(-46f, -262f), new Vector2(500f, 38f));
        var bar = Kit("ProgressBar", w);
        bar.name = "Bar";
        Pin((RectTransform)bar.transform, TL, new Vector2(46f, -308f), new Vector2(size.x - 92f, 44f));
        v.bar = bar.GetComponent<UiProgressBar>();
        v.fullIn = Label(w, "FullIn", "", 22, false, TextAlignmentOptions.Left, HyperColors.Muted, TL, new Vector2(46f, -366f), new Vector2(size.x - 92f, 32f));
        (v.collect, v.collectLabel) = KitButton(w, "Button_Green", "Collect", "COLLECT", 40, BC, new Vector2(0f, 44f), new Vector2(size.x - 92f, 110f));
        return root;
    }

    static GameObject MakeResearchNode()
    {
        const float D = 112f;
        var go = NewUI("ResearchNode");
        Size(go, D, D);
        var v = go.AddComponent<ResearchNodeView>();
        var circle = Baked("Fx_Circle", SummonArt.Circle);
        var sel = Icon(go.transform, "Selected", circle, MC, Vector2.zero, D + 22f, Color.white);
        sel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.selection = sel.gameObject;
        var ringGo = NewUI("Ring", go.transform);
        Stretch((RectTransform)ringGo.transform, 0, 0, 0, 0);
        v.ring = AddImage(ringGo, circle, false);
        v.fill = Icon(ringGo.transform, "Fill", circle, MC, Vector2.zero, D - 12f, new Color(0.14f, 0.4f, 0.45f));
        v.fill.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.icon = Icon(ringGo.transform, "Icon", Baked("Hud_Swords", HudIcons.Swords), MC, Vector2.zero, 56f, Color.white);
        v.icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.button = ringGo.AddComponent<Button>();
        v.button.targetGraphic = v.ring;
        v.button.transition = Selectable.Transition.None;
        var lockBg = Icon(go.transform, "Lock", circle, BR, new Vector2(6f, -6f), 42f, new Color(0.05f, 0.18f, 0.2f));
        v.lockBadge = lockBg.gameObject;
        var li = Icon(lockBg.transform, "Icon", UiTheme.Instance.lockIcon, MC, Vector2.zero, 26f, Color.white);
        li.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.researchName = Label(go.transform, "Name", "Research", 21, true, TextAlignmentOptions.Center, Ink, BC, new Vector2(0f, -46f), new Vector2(250f, 32f));
        v.researchName.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        var lvl = NewUI("Level", go.transform);
        Pin((RectTransform)lvl.transform, BC, new Vector2(0f, -76f), new Vector2(88f, 30f));
        ((RectTransform)lvl.transform).pivot = new Vector2(0.5f, 0.5f);
        v.levelBg = AddImage(lvl, Baked("Fx_Pill", SummonArt.SoftPill), true);
        v.levelBg.pixelsPerUnitMultiplier = 2.4f;
        v.levelBg.raycastTarget = false;
        v.level = Child(lvl, "Text", "0/5", 19, true, TextAlignmentOptions.Center, Ink);
        Stretch(v.level.rectTransform, 0, 0, 0, 3);
        return go;
    }

    static GameObject MakeResearch()
    {
        var t = UiTheme.Instance;
        const float TreeW = 1230f, TreeH = 894f, DetailW = 594f, P = 34f, IW = DetailW - P * 2f;
        var root = ScreenRoot("Research", new Color(0.35f, 0.85f, 0.85f, 0.35f));
        var v = root.AddComponent<ResearchView>();
        (v.back, _) = Header(root.transform, "RESEARCH");
        v.subtitle = Label(root.transform, "Subtitle", "", 22, true, TextAlignmentOptions.Left, HyperColors.Muted, TL, new Vector2(158f, -110f), new Vector2(900f, 32f));

        // top right: coins, research slot
        v.coins = CoinPill(root.transform);
        var slot = MakeSurface(t.pillSprite, new Vector2(520f, 72f), false);
        slot.name = "Slot";
        slot.transform.SetParent(root.transform, false);
        Pin((RectTransform)slot.transform, TR, new Vector2(-386f, -38f), new Vector2(520f, 72f));
        Icon(slot.transform, "Clock", Baked("Hud_Clock", HudIcons.Clock), ML, new Vector2(22f, 0f), 34f, OkGreen);
        v.slotText = Label(slot.transform, "Text", "Research slot free", 22, true, TextAlignmentOptions.Left, Ink, ML, new Vector2(66f, 0f), new Vector2(436f, 50f));
        v.slotText.enableAutoSizing = true;
        v.slotText.fontSizeMin = 14;
        v.slotText.fontSizeMax = 22;

        // body: tree + details, centred
        var body = Box(root.transform, "Body", TC, new Vector2(0f, -158f), new Vector2(TreeW + 24f + DetailW, TreeH));
        ((RectTransform)body).pivot = new Vector2(0.5f, 1f);
        var tree = MakeSurface(t.panelSprite, new Vector2(TreeW, TreeH), false);
        tree.name = "Tree";
        tree.transform.SetParent(body, false);
        Pin((RectTransform)tree.transform, TL, Vector2.zero, new Vector2(TreeW, TreeH));
        v.treeContent = VerticalScroll(tree.transform, "Area", 14f, 14f, 14f, 14f, out v.treeScroll);
        Object.DestroyImmediate(v.treeContent.GetComponent<ContentSizeFitter>());

        // details
        var det = MakeSurface(t.panelSprite, new Vector2(DetailW, TreeH), false);
        det.name = "Details";
        det.transform.SetParent(body, false);
        Pin((RectTransform)det.transform, TR, Vector2.zero, new Vector2(DetailW, TreeH));
        var d = det.transform;
        var circle = Baked("Fx_Circle", SummonArt.Circle);
        v.iconBg = Icon(d, "Icon", circle, TL, new Vector2(P, -P), 112f, new Color(0.14f, 0.4f, 0.45f));
        v.icon = Icon(v.iconBg.transform, "Glyph", Baked("Hud_Swords", HudIcons.Swords), MC, Vector2.zero, 58f, Color.white);
        v.icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.researchName = Label(d, "Name", "Research", 40, true, TextAlignmentOptions.Left, HyperColors.Title, TL, new Vector2(P + 132f, -P), new Vector2(IW - 132f, 52f));
        v.researchName.enableAutoSizing = true;
        v.researchName.fontSizeMin = 22;
        v.researchName.fontSizeMax = 40;
        v.what = Label(d, "What", "", 21, false, TextAlignmentOptions.Left, HyperColors.Muted, TL, new Vector2(P + 132f, -P - 56f), new Vector2(IW - 132f, 30f));
        var tag = MakeSurface(t.greenSprite, new Vector2(200f, 44f), false);
        tag.name = "Tag";
        tag.transform.SetParent(d, false);
        Pin((RectTransform)tag.transform, TL, new Vector2(P + 132f, -P - 92f), new Vector2(200f, 44f));
        v.tagBg = tag.GetComponent<Image>();
        v.tagText = Child(tag, "Text", "READY", 18, true, TextAlignmentOptions.Center, Ink);
        Stretch(v.tagText.rectTransform, 0, 0, 0, 5);
        v.tagText.characterSpacing = 4f;

        v.pips = Box(d, "Pips", TL, new Vector2(P, -184f), new Vector2(IW, 16f));
        var ph = v.pips.gameObject.AddComponent<HorizontalLayoutGroup>();
        ph.spacing = 10f;
        ph.childControlWidth = ph.childControlHeight = true;
        ph.childForceExpandWidth = ph.childForceExpandHeight = true;

        var box = MakeSurface(t.rowSprite, new Vector2(IW, 120f), false);
        box.name = "Bonus";
        box.transform.SetParent(d, false);
        Pin((RectTransform)box.transform, TL, new Vector2(P, -220f), new Vector2(IW, 120f));
        var b = box.transform;
        Label(b, "BonusHead", "BONUS", 17, true, TextAlignmentOptions.Left, HyperColors.Muted, TL, new Vector2(22f, -16f), new Vector2(200f, 26f)).characterSpacing = 5f;
        Label(b, "NowHead", "NOW", 17, true, TextAlignmentOptions.Right, HyperColors.Muted, TL, new Vector2(IW - 300f, -16f), new Vector2(110f, 26f)).characterSpacing = 5f;
        v.nextHead = Label(b, "NextHead", "LEVEL 1", 17, true, TextAlignmentOptions.Right, OkGreen, TL, new Vector2(IW - 150f, -16f), new Vector2(128f, 26f));
        v.nextHead.characterSpacing = 5f;
        v.stat = Label(b, "Stat", "Attack", 26, true, TextAlignmentOptions.Left, Ink, TL, new Vector2(22f, -58f), new Vector2(IW - 330f, 42f));
        v.now = Label(b, "Now", "0%", 26, true, TextAlignmentOptions.Right, Ink, TL, new Vector2(IW - 300f, -58f), new Vector2(110f, 42f));
        Icon(b, "Arrow", Baked("Hud_Arrow", HudIcons.Arrow), TL, new Vector2(IW - 176f, -66f), 26f, OkGreen);
        v.next = Label(b, "Next", "+2%", 26, true, TextAlignmentOptions.Right, OkGreen, TL, new Vector2(IW - 150f, -58f), new Vector2(128f, 42f));

        Label(d, "ReqHead", "REQUIRES", 18, true, TextAlignmentOptions.Left, HyperColors.Muted, TL, new Vector2(P, -364f), new Vector2(IW, 28f)).characterSpacing = 6f;
        v.requirements = Box(d, "Requirements", TL, new Vector2(P, -400f), new Vector2(IW, 200f));

        // cost, time, RESEARCH (or the research in progress)
        float cw = (IW - 16f) / 2f;
        Image Chip(string name, float x)
        {
            var c = NewUI(name, d);
            Pin((RectTransform)c.transform, BL, new Vector2(x, 160f), new Vector2(cw, 76f));
            var img = AddImage(c, Baked("Fx_Pill", SummonArt.SoftPill), true);
            img.pixelsPerUnitMultiplier = 1.2f;
            img.color = new Color(0f, 0.1f, 0.12f, 0.35f);
            img.raycastTarget = false;
            return img;
        }
        var cost = Chip("Cost", P);
        Icon(cost.transform, "Coin", t.coinIcon, ML, new Vector2(12f, 0f), 44f, Color.white);
        v.cost = Label(cost.transform, "Text", "0", 24, true, TextAlignmentOptions.Left, Ink, ML, new Vector2(64f, 0f), new Vector2(cw - 74f, 44f));
        v.cost.enableAutoSizing = true;
        v.cost.fontSizeMin = 14;
        v.cost.fontSizeMax = 24;
        var time = Chip("Time", P + cw + 16f);
        Icon(time.transform, "Clock", Baked("Hud_Clock", HudIcons.Clock), ML, new Vector2(18f, 0f), 36f, HyperColors.Title);
        v.time = Label(time.transform, "Text", "", 24, true, TextAlignmentOptions.Left, Ink, ML, new Vector2(66f, 0f), new Vector2(cw - 76f, 44f));

        (v.research, v.researchLabel) = KitButton(d, "Button_Orange", "Research", "RESEARCH", 38, BL, new Vector2(P, 34f), new Vector2(IW, 106f));
        v.researchLabel.characterSpacing = 8f;
        var busy = NewUI("Busy", d);
        Pin((RectTransform)busy.transform, BL, new Vector2(P, 34f), new Vector2(IW, 106f));
        v.busy = busy;
        v.busyLabel = Label(busy.transform, "Label", "Researching", 24, true, TextAlignmentOptions.Left, OkGreen, TL, Vector2.zero, new Vector2(IW * 0.6f, 38f));
        v.busyLeft = Label(busy.transform, "Left", "", 24, true, TextAlignmentOptions.Right, Ink, TR, Vector2.zero, new Vector2(IW * 0.4f, 38f));
        var bar = Kit("ProgressBar", busy.transform);
        bar.name = "Bar";
        Pin((RectTransform)bar.transform, BL, new Vector2(0f, 12f), new Vector2(IW, 38f));
        v.busyBar = bar.GetComponent<UiProgressBar>();
        busy.SetActive(false);
        return root;
    }
}
