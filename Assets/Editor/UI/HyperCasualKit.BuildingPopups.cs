using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Town building popups in the parchment look: the Open / Upgrade buttons over a tapped building, the upgrade
/// panel (next look, benefits now → next, requirement, time, gold Upgrade with its cost), the Town Hall (features it
/// unlocks) and the Coin Mine (rate, stored, Collect).
///   Tools > UI > Parchment > Rebuild Buildings
/// Writes Items/BenefitRow, Items/FeatureRow, Screens/BuildingMenu, Screens/BuildingPanel, Screens/TownHall and
/// Screens/CoinMine (overwriting them).
/// </summary>
public static partial class HyperCasualKit
{
    static readonly Color BGreen = ParchmentKit.Hex("3E9B4F");

    [MenuItem("Tools/UI/Parchment/Rebuild Buildings", priority = 53)]
    public static void RebuildBuildings()
    {
        var reg = Screens();
        reg.benefitRow = SavePrefab<BenefitRowView>(MakeBenefitRow(), ItemDir, "BenefitRow", true);
        reg.buildingMenu = SavePrefab<BuildingMenuView>(MakeBuildingMenu(), ScreenDir, "BuildingMenu", true);
        reg.buildingPanel = SavePrefab<BuildingPanelView>(MakeBuildingPanel(), ScreenDir, "BuildingPanel", true);
        reg.featureRow = SavePrefab<FeatureRowView>(MakeFeatureRow(), ItemDir, "FeatureRow", true);
        reg.townHall = SavePrefab<TownHallView>(MakeTownHall(), ScreenDir, "TownHall", true);
        reg.coinMine = SavePrefab<CoinMineView>(MakeCoinMine(), ScreenDir, "CoinMine", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Buildings rebuilt (parchment).");
    }

    /// <summary>An icon sprite placed at a spot (no raycast).</summary>
    static Image PIcon(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pos, float size, Color color)
    {
        var go = NewUI(name, parent);
        Pin((RectTransform)go.transform, anchor, pos, new Vector2(size, size));
        var img = AddImage(go, sprite, false);
        img.color = color;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    // ================================================================ items

    static GameObject MakeBenefitRow()
    {
        const float W = 824f, H = 60f;
        var go = NewUI("BenefitRow");
        Size(go, W, H);
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = H;
        var v = go.AddComponent<BenefitRowView>();
        var line = PImage(go.transform, "Line", "Card");
        var lr = line.rectTransform;
        lr.anchorMin = new Vector2(0f, 1f);
        lr.anchorMax = Vector2.one;
        lr.pivot = new Vector2(0.5f, 1f);
        lr.sizeDelta = new Vector2(0f, 2f);
        line.type = Image.Type.Simple;
        line.sprite = null;
        line.color = ParchmentKit.Line;
        v.label = PText(go.transform, "Label", "Benefit", 28, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, ML, Vector2.zero, new Vector2(390f, 56f));
        v.label.enableAutoSizing = true;
        v.label.fontSizeMin = 18;
        v.label.fontSizeMax = 28;
        v.now = PText(go.transform, "Now", "0", 30, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, ML, new Vector2(400f, 0f), new Vector2(170f, 56f));
        v.arrow = PArrow(go.transform, "Arrow", BGreen, 180f, ML, new Vector2(592f, 0f), new Vector2(30f, 30f)).gameObject;
        v.next = PText(go.transform, "Next", "0", 30, BGreen, TextAlignmentOptions.Right, PFont.Title, MR, Vector2.zero, new Vector2(196f, 56f));
        foreach (var t in new[] { v.now, v.next }) { t.enableAutoSizing = true; t.fontSizeMin = 18; t.fontSizeMax = 30; }
        return go;
    }

    static GameObject MakeFeatureRow()
    {
        const float H = 104f;
        var go = NewUI("FeatureRow");
        Size(go, 1100f, H);
        Flex(go, -1f, H);
        var v = go.AddComponent<FeatureRowView>();
        v.background = AddImage(go, ParchmentKit.S("Card_Outlined"), true);
        v.background.raycastTarget = false;
        var badge = PChip(go.transform, "Level", "TH I", 26, ML, new Vector2(20f, 0f), new Vector2(116f, 56f));
        v.badge = badge.chip;
        v.badge.color = ParchmentKit.Teal;
        v.badgeText = badge.text;
        v.featureName = PText(go.transform, "Name", "Feature", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(160f, -12f), new Vector2(620f, 44f));
        v.description = PText(go.transform, "Description", "", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(160f, -56f), new Vector2(640f, 34f));
        v.description.enableAutoSizing = true;
        v.description.fontSizeMin = 14;
        v.description.fontSizeMax = 22;
        // canvas (TownHall): gem +10 in front of a Claim button; "Claimed" or the lock's level in the button's place
        PIcon(go.transform, "RewardIcon", UiTheme.Instance.gemIcon, MR, new Vector2(-342f, 0f), 40f, Color.white);
        v.reward = PText(go.transform, "Reward", "+10", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, MR, new Vector2(-242f, 0f), new Vector2(92f, 44f));
        (v.claim, _) = PButton(go.transform, "Claim", "Button_Gold", "Claim", 32, MR, new Vector2(-22f, 0f), new Vector2(200f, 64f));
        v.icon = PIcon(go.transform, "Icon", Baked("Hud_Check", HudIcons.Check), MR, new Vector2(-186f, 0f), 30f, BGreen);
        v.status = PText(go.transform, "Status", "Claimed", 24, BGreen, TextAlignmentOptions.Center, PFont.Black, MR, new Vector2(-22f, 0f), new Vector2(146f, 64f));
        v.status.enableAutoSizing = true;
        v.status.fontSizeMin = 14;
        v.status.fontSizeMax = 24;
        return go;
    }

    // ================================================================ the menu over a building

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
        v.openSprite = ParchmentKit.S("Button_Teal");
        v.upgradeSprite = ParchmentKit.S("Button_Gold");
        v.offSprite = ParchmentKit.S("Button_Grey");

        const float size = 112f, spacing = 160f, labelW = 156f;
        var group = NewUI("Buttons", root.transform);
        v.group = (RectTransform)group.transform;
        v.group.anchorMin = v.group.anchorMax = Vector2.zero;
        v.group.pivot = new Vector2(0.5f, 0f);
        v.group.sizeDelta = new Vector2(spacing + labelW, size + 50f);

        (Button, Image, TMP_Text) MenuButton(string sprite, string name, float x, Sprite icon)
        {
            var img = PImage(group.transform, name, sprite, TC, new Vector2(x, 0f), new Vector2(size, size), true);
            float shadow = img.sprite != null ? img.sprite.border.y - img.sprite.border.w : 0f;
            var ic = PIcon(img.transform, "Icon", icon, MC, new Vector2(0f, shadow * 0.5f), 58f, Color.white);
            ic.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var b = PTap(img.gameObject, img, null, 1.06f);
            var pill = PImage(group.transform, name + "Label", "Pill_Dark", TC, new Vector2(x, -size - 6f), new Vector2(labelW, 44f));
            var t = PText(pill.transform, "Text", name, 22, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(t.rectTransform, 8, 0, 8, 2);
            t.enableAutoSizing = true;
            t.fontSizeMin = 12;
            t.fontSizeMax = 22;
            return (b, ic, t);
        }
        (v.open, v.openIcon, v.openLabel) = MenuButton("Button_Teal", "Open", -spacing * 0.5f, Baked("Hud_Enter", HudIcons.Enter));
        (v.upgrade, v.upgradeIcon, v.upgradeLabel) = MenuButton("Button_Gold", "Upgrade", spacing * 0.5f, Baked("Hud_Up", HudIcons.Up));
        var dot = PImage(v.upgrade.transform, "Ready", "Circle", TR, new Vector2(8f, 8f), new Vector2(32f, 32f));
        dot.color = ParchmentKit.Alert;
        v.readyDot = dot.gameObject;
        return root;
    }

    // ================================================================ the upgrade panel

    static GameObject MakeBuildingPanel()
    {
        const float W = 1600f, H = 900f, P = 24f, ArtW = 600f, Gap = 40f;
        const float RightW = W - 32f - P * 2f - ArtW - Gap;   // the panel is 16 in from each side of the window
        var root = NewUI("BuildingPanel");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<BuildingPanelView>();
        var panel = PModal(root, new Vector2(W, H), "Building", out v.dim, out v.close, out var title);
        v.title = title;
        float innerH = H - 96f - 16f;

        // ---------------------------------------------------------------- left: the next look
        var left = PImage(panel, "NextLook", "Card_Outlined", TL, new Vector2(P, -P), new Vector2(ArtW, innerH - P * 2f));
        left.color = ParchmentKit.Hex("F6EAD3");
        left.gameObject.AddComponent<RectMask2D>();
        var lt = left.transform;
        var haze = PIcon(lt, "Haze", Baked("Fx_Glow", SummonArt.Glow), MC, new Vector2(0f, -30f), ArtW * 1.3f, new Color(0.18f, 0.71f, 0.75f, 0.35f));
        haze.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.glow = PIcon(lt, "Glow", Baked("Fx_Glow", SummonArt.Glow), MC, new Vector2(0f, -10f), 500f, new Color(1f, 0.84f, 0.47f, 0.6f));
        v.glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        var art = NewUI("Building", lt);
        v.art = (RectTransform)art.transform;
        Pin(v.art, MC, new Vector2(0f, 10f), new Vector2(500f, 500f));
        v.artImage = AddImage(art, null, false);
        v.artImage.preserveAspect = true;
        v.artImage.raycastTarget = false;
        var tag = PChip(lt, "Tag", "Next look", 24, TL, new Vector2(20f, -20f), new Vector2(190f, 48f));
        tag.chip.color = ParchmentKit.Hex("5B4636");
        v.artTag = tag.text;

        var badges = NewUI("Levels", lt);
        Pin((RectTransform)badges.transform, BC, new Vector2(0f, 26f), new Vector2(330f, 66f));
        var from = PChip(badges.transform, "From", "I", 36, ML, Vector2.zero, new Vector2(120f, 66f));
        from.chip.color = ParchmentKit.Hex("8A6E55");
        v.fromLevel = from.text;
        v.levelArrow = PArrow(badges.transform, "Arrow", BGreen, 180f, MC, Vector2.zero, new Vector2(48f, 48f)).gameObject;
        var to = PChip(badges.transform, "To", "II", 36, MR, Vector2.zero, new Vector2(120f, 66f));
        to.chip.color = BGreen;
        v.toBadge = to.chip.gameObject;
        v.toLevel = to.text;

        // ---------------------------------------------------------------- right: the details
        var right = NewUI("Details", panel);
        var rr = (RectTransform)right.transform;
        Pin(rr, TL, new Vector2(P + ArtW + Gap, -P), new Vector2(RightW, innerH - P * 2f));
        var r = right.transform;
        var lvl = PChip(r, "Level", "Level I", 28, TL, Vector2.zero, new Vector2(190f, 54f));
        lvl.chip.color = ParchmentKit.Teal;
        v.levelPill = lvl.text;
        v.description = PText(r, "Description", "", 28, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black, TL, new Vector2(0f, -70f), new Vector2(RightW, 84f));
        v.description.textWrappingMode = TextWrappingModes.Normal;
        v.description.enableAutoSizing = true;
        v.description.fontSizeMin = 18;
        v.description.fontSizeMax = 28;

        var box = PImage(r, "Benefits", "Card_Outlined", TL, new Vector2(0f, -166f), new Vector2(RightW, 254f));
        v.benefitBox = box.rectTransform;
        var b = box.transform;
        float x0 = 28f;
        PText(b, "BenefitHead", "Benefit", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(x0, -16f), new Vector2(300f, 32f));
        PText(b, "NowHead", "Now", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Title, TL, new Vector2(x0 + 400f, -16f), new Vector2(170f, 32f));
        v.nextHead = PText(b, "NextHead", "Level II", 22, BGreen, TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(-x0, -16f), new Vector2(196f, 32f));
        var rows = NewUI("Rows", b);
        v.benefitRows = (RectTransform)rows.transform;
        v.benefitRows.anchorMin = new Vector2(0f, 1f);
        v.benefitRows.anchorMax = Vector2.one;
        v.benefitRows.pivot = new Vector2(0.5f, 1f);
        v.benefitRows.offsetMin = new Vector2(x0, -56f - 400f);
        v.benefitRows.offsetMax = new Vector2(-x0, -56f);
        var vl = VList(rows, 0f);
        vl.childAlignment = TextAnchor.UpperCenter;

        var chips = NewUI("Chips", r);
        v.chips = (RectTransform)chips.transform;
        Pin(v.chips, TL, new Vector2(0f, -(166f + 254f + 22f)), new Vector2(RightW, 80f));
        float cw = (RightW - 20f) / 2f;
        Image ChipBox(string name, float x)
        {
            var c = PImage(chips.transform, name, "Card_Outlined", TL, new Vector2(x, 0f), new Vector2(cw, 80f));
            return c;
        }
        var req = ChipBox("Requirement", 0f);
        v.reqIcon = PIcon(req.transform, "Icon", Baked("Hud_Check", HudIcons.Check), ML, new Vector2(22f, 0f), 38f, BGreen);
        v.reqText = PText(req.transform, "Text", "Town Hall II", 28, BGreen, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(74f, 0f), new Vector2(cw - 90f, 60f));
        v.reqText.enableAutoSizing = true;
        v.reqText.fontSizeMin = 16;
        v.reqText.fontSizeMax = 28;
        var time = ChipBox("Time", cw + 20f);
        PIcon(time.transform, "Clock", Baked("Hud_Clock", HudIcons.Clock), ML, new Vector2(22f, 0f), 40f, ParchmentKit.InkSoft);
        v.timeText = PText(time.transform, "Text", "1m", 28, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(76f, 0f), new Vector2(cw - 92f, 60f));
        v.timeTag = PText(time.transform, "Workshop", "Workshop -14%", 20, BGreen, TextAlignmentOptions.Right, PFont.Title, MR, new Vector2(-18f, 0f), new Vector2(cw * 0.5f, 50f));

        // bottom: gold Upgrade with its cost, or the build's progress
        v.upgrade = PUpgradeButton(r, BC, Vector2.zero, new Vector2(RightW, 124f), out v.upgradeImage, out var upLabel, out v.costRow, out var cost);
        EnsureResourceIcons();
        v.costChips = ResourceCostChips(v.costRow);   // Food / Wood / Stone (Docs/TownResources.md)
        cost = null;
        v.upgradeLabel = upLabel;
        v.costText = cost;
        v.upgradeSprite = ParchmentKit.S("Button_Gold");
        v.disabledSprite = ParchmentKit.S("Button_Disabled");
        var build = NewUI("Building", r);
        Pin((RectTransform)build.transform, BL, Vector2.zero, new Vector2(RightW, 124f));
        v.buildGroup = build;
        const float speedW = 250f, BW = RightW - speedW - 16f;   // bar side, left of Speed up (as Research)
        v.buildLabel = PText(build.transform, "Label", "Upgrading", 30, BGreen, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(0f, -6f), new Vector2(BW * 0.6f, 44f));
        v.buildLabel.enableAutoSizing = true;
        v.buildLabel.fontSizeMin = 18;
        v.buildLabel.fontSizeMax = 30;
        v.buildLeft = PText(build.transform, "Left", "", 30, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, TL, new Vector2(BW * 0.6f, -6f), new Vector2(BW * 0.4f, 44f));
        v.buildLeft.enableAutoSizing = true;
        v.buildLeft.fontSizeMin = 18;
        v.buildLeft.fontSizeMax = 30;
        v.buildBar = PBar(build.transform, "Bar", "Bar_Fill_Green", 6f);
        Pin((RectTransform)v.buildBar.transform, BL, new Vector2(0f, 14f), new Vector2(BW, 46f));
        (v.speedUp, v.speedUpText) = PButton(build.transform, "SpeedUp", "Button_Teal", "Speed up\n0 gems", 28, BR, Vector2.zero, new Vector2(speedW, 124f));
        v.speedUpText.enableAutoSizing = true;
        v.speedUpText.fontSizeMin = 18;
        v.speedUpText.fontSizeMax = 28;
        build.SetActive(false);

        v.callout = PCallout(root.transform);
        return root;
    }

    // ================================================================ the buildings' own screens

    /// <summary>A parchment popup with a title, a level line under it and the speech bubble (BuildingWindowView's parts).</summary>
    static T BuildingWindow<T>(string name, Vector2 size, string title, out GameObject root) where T : BuildingWindowView
    {
        root = NewUI(name);
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<T>();
        v.window = PModal(root, size, title, out v.dim, out v.close, out var titleText);
        v.title = titleText;
        v.subtitle = PText(v.window, "Subtitle", "", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        TopStrip(v.subtitle.rectTransform, 30, 22, 30, 40);
        v.subtitle.enableAutoSizing = true;
        v.subtitle.fontSizeMin = 16;
        v.subtitle.fontSizeMax = 28;
        v.callout = PCallout(root.transform);
        return v;
    }

    static GameObject MakeTownHall()
    {
        var v = BuildingWindow<TownHallView>("TownHall", new Vector2(1300f, 940f), "Town Hall", out var root);
        v.list = VerticalScroll(v.window, "Features", 24f, 80f, 24f, 20f, out _);
        var vl = VList(v.list.gameObject, 12f);
        vl.padding = new RectOffset(4, 14, 4, 8);
        return root;
    }

    static GameObject MakeCoinMine()
    {
        const float W = 1100f;
        var v = BuildingWindow<CoinMineView>("CoinMine", new Vector2(W, 720f), "Coin Mine", out var root);
        var w = v.window;
        float iw = W - 32f - 80f;   // panel width minus 40 each side

        var rate = PImage(w, "Rate", "Card_Outlined", TC, new Vector2(0f, -84f), new Vector2(iw, 120f));
        v.icon = PIcon(rate.transform, "Coin", UiTheme.Instance.coinIcon, ML, new Vector2(26f, 0f), 72f, Color.white);
        v.rate = PText(rate.transform, "Text", "0 coins / hour", 44, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(118f, 0f), new Vector2(iw - 140f, 64f));

        PText(w, "StoredLabel", "Stored", 30, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(40f, -232f), new Vector2(300f, 44f));
        v.stored = PText(w, "Stored", "0 / 0", 34, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(-40f, -228f), new Vector2(500f, 48f));
        v.bar = PBar(w, "Bar", "Bar_Fill_Gold", 6f);
        Pin((RectTransform)v.bar.transform, TL, new Vector2(40f, -284f), new Vector2(iw, 52f));
        v.fullIn = PText(w, "FullIn", "", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(40f, -350f), new Vector2(iw, 40f));

        (v.collect, v.collectLabel) = PButton(w, "Collect", "Button_Gold", "Collect", 44, BC, new Vector2(0f, 36f), new Vector2(iw, 124f));
        return root;
    }
}
