using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Quests screen (Design board "Daily Quests"): brown frame, Daily / Weekly / Story tabs on the header, reset timer,
/// parchment panel with the activity bar and its five chests, and the quests in two columns.
/// Tools > UI > Parchment > Rebuild Quests Screen
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Quests Screen", priority = 44)]
    public static void RebuildQuests()
    {
        var reg = Screens();
        BuildQuests(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildQuests(UiScreens reg, bool overwrite)
    {
        var row = SavePrefab<QuestRowView>(MakeQuestRow(), ItemDir, "QuestRow", overwrite);
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.quests = SavePrefab<QuestsView>(MakeQuestsScreen(row, reg.rewardTile), ScreenDir, "Quests", overwrite);
    }

    const float QuestRowH = 150f;

    /// <summary>A quest row as wide as the list: icon, name over a progress bar, count, reward, button.</summary>
    static GameObject MakeQuestRow()
    {
        var go = NewUI("QuestRow");
        Size(go, 1800f, QuestRowH);
        go.AddComponent<LayoutElement>().preferredHeight = QuestRowH;
        var v = go.AddComponent<QuestRowView>();
        v.background = AddImage(go, ParchmentKit.S("Card_Outlined"), true);
        v.background.raycastTarget = false;
        v.rowNormal = Color.white;
        v.rowClaim = ParchmentKit.Hex("FFF1CC");
        v.rowDone = ParchmentKit.Hex("E6DCCB");

        v.iconBack = PImage(go.transform, "IconBack", "Card", ML, new Vector2(18f, 0f), new Vector2(108f, 108f));
        CornerRadius(v.iconBack, 22f);
        var ic = NewUI("Icon", v.iconBack.transform);
        Stretch((RectTransform)ic.transform, 10, 10, 10, 10);
        v.icon = AddImage(ic, null, false);
        v.icon.preserveAspect = true;
        v.icon.raycastTarget = false;

        v.title = PText(go.transform, "Title", "Quest", 34, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Black);
        Stretch(v.title.rectTransform, 150, 24, 500, 70);
        v.title.overflowMode = TextOverflowModes.Ellipsis;

        v.bar = PBar(go.transform, "Bar", "Bar_Fill_Green", 3f);
        var brt = (RectTransform)v.bar.transform;
        brt.anchorMin = Vector2.zero;
        brt.anchorMax = new Vector2(1f, 0f);
        brt.pivot = new Vector2(0.5f, 0f);
        brt.offsetMin = new Vector2(150f, 30f);
        brt.offsetMax = new Vector2(-500f, 60f);
        v.progress = PText(go.transform, "Progress", "0/1", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black,
                           BR, new Vector2(-370f, 24f), new Vector2(116f, 40f));

        var coin = NewUI("Coin", go.transform);
        Pin((RectTransform)coin.transform, MR, new Vector2(-320f, 0f), new Vector2(44f, 44f));
        AddImage(coin, UiTheme.Instance.coinIcon, false).raycastTarget = false;
        v.coin = coin;
        coin.SetActive(false);
        v.points = PText(go.transform, "Points", "+10", 34, ParchmentKit.Hex("E0862A"), TextAlignmentOptions.Left, PFont.Black,
                         MR, new Vector2(-196f, 0f), new Vector2(122f, 48f));

        var btn = PImage(go.transform, "Button", "Button_Teal", MR, new Vector2(-18f, 0f), new Vector2(172f, 88f), true);
        v.buttonImage = btn;
        v.buttonLabel = PText(btn.transform, "Label", "Go", 36, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.buttonLabel.rectTransform, 6, 0, 6, 10);
        v.button = PTap(btn.gameObject, btn, null, 1.05f);
        v.goSprite = ParchmentKit.S("Button_Teal");
        v.claimSprite = ParchmentKit.S("Button_Gold");
        v.doneSprite = ParchmentKit.S("Button_Grey");
        return go;
    }

    static GameObject MakeQuestsScreen(QuestRowView rowPrefab, RewardTileView tile)
    {
        const float head = 116f, side = 20f;
        var root = NewUI("Quests");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        root.AddComponent<Image>().color = ParchmentKit.Frame;
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<QuestsView>();
        v.rowPrefab = rowPrefab;

        // header: back, title, tabs sitting on the panel's top edge, reset timer
        var header = PHeader(root.transform, "Quests");
        v.back = header.back;
        var title = header.title;
        title.rectTransform.sizeDelta = new Vector2(240f, 76f);
        string[] names = { "Daily", "Weekly", "Story" };
        v.tabs = new Button[3];
        v.tabImages = new Image[3];
        v.tabLabels = new TMP_Text[3];
        v.tabBadges = new GameObject[3];
        v.tabBadgeTexts = new TMP_Text[3];
        v.tabOn = ParchmentKit.S("Tab_Active");
        v.tabOff = ParchmentKit.S("Tab_Inactive");
        for (int i = 0; i < 3; i++)
        {
            var tab = PImage(root.transform, names[i] + "Tab", i == 0 ? "Tab_Active" : "Tab_Inactive", TL, new Vector2(420f + i * 256f, -(head - 84f)), new Vector2(240f, 84f), true);
            v.tabImages[i] = tab;
            v.tabLabels[i] = PText(tab.transform, "Label", names[i], 34, i == 0 ? v.tabOnText : v.tabOffText, TextAlignmentOptions.Center, PFont.Title);
            Stretch(v.tabLabels[i].rectTransform, 6, 0, 6, 6);
            v.tabs[i] = PTap(tab.gameObject, tab, null, 1.03f);
            var dot = PDot(tab.transform, TR, new Vector2(10f, 12f), 42f);
            v.tabBadgeTexts[i] = PText(dot.transform, "Count", "1", 22, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(v.tabBadgeTexts[i].rectTransform, 0, 0, 0, 3);
            v.tabBadges[i] = dot;
            dot.SetActive(false);
        }

        var timer = PImage(root.transform, "ResetTimer", "Pill_Dark", TR, new Vector2(-28f, -30f), new Vector2(400f, 58f));
        v.resetTimer = PText(timer.transform, "Text", "Resets in 00:00:00", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.resetTimer.rectTransform, 10, 0, 10, 3);

        // the season pass: quests fill it, so stars fly here too
        var pass = PImage(root.transform, "DivinePath", "Card", TR, new Vector2(-442f, -24f), new Vector2(262f, 72f));
        CornerRadius(pass, 24f);
        pass.color = ParchmentKit.Hex("8A5410");
        v.passPill = pass.gameObject;
        v.passLevel = PText(pass.transform, "Level", "Level 14", 26, Color.white, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(18f, -5f), new Vector2(140f, 34f));
        v.passName = PText(pass.transform, "Name", "Pass", 21, ParchmentKit.Hex("FFD877"), TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-18f, -7f), new Vector2(90f, 30f));
        v.passBar = PBar(pass.transform, "Bar", "Bar_Fill_Gold", 3f);
        BottomStrip((RectTransform)v.passBar.transform, 16, 9, 16, 20);
        v.passGain = PText(pass.transform, "Gain", "+20", 30, ParchmentKit.Hex("FFD877"), TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(-18f, -4f), new Vector2(110f, 36f));   // in the name's place
        v.passGain.alpha = 0f;
        pass.gameObject.SetActive(false);

        // the parchment panel (square top-left corner under the active tab, as in the design)
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        var content = NewUI("Content", panel.transform);
        Stretch((RectTransform)content.transform, 0, 0, 0, 0);

        // ---------------------------------------------------------------- activity track
        var act = PImage(content.transform, "Activity", "Card");
        CornerRadius(act, 22f);
        act.color = ParchmentKit.Card;
        TopStrip(act.rectTransform, 24, 24, 24, 150);
        v.activityPanel = act.gameObject;
        PText(act.transform, "Label", "ACTIVITY", 22, ParchmentKit.Hex("8A6A4C"), TextAlignmentOptions.Center, PFont.Black,
              ML, new Vector2(20f, 34f), new Vector2(160f, 30f));
        v.activity = PText(act.transform, "Value", "0", 72, ParchmentKit.Hex("E0862A"), TextAlignmentOptions.Center, PFont.Title,
                           ML, new Vector2(20f, -16f), new Vector2(160f, 80f));

        var track = NewUI("Track", act.transform);
        var trt = (RectTransform)track.transform;
        Stretch(trt, 210, 12, 70, 14);
        v.activityBar = PBar(track.transform, "Bar", "Bar_Fill_Gold", 4f);
        BottomStrip((RectTransform)v.activityBar.transform, 0, 22, 0, 30);

        int n = Quests.ChestPoints.Length;
        v.chests = new Button[n];
        v.chestIcons = new Image[n];
        v.chestPoints = new TMP_Text[n];
        v.chestClosed = new[] { GameIcon("Chest_Common"), GameIcon("Chest_Rare"), GameIcon("Chest_Epic"), GameIcon("Chest_Divine") };
        v.chestOpen = new[] { GameIcon("Chest_Common_Open"), GameIcon("Chest_Rare_Open"), GameIcon("Chest_Epic_Open"), GameIcon("Chest_Divine_Open") };
        v.mirroredChests = new Sprite[0];   // every chest PNG now faces right (the left-facing ones were flipped on disk)
        for (int i = 0; i < n; i++)
        {
            float x = Quests.ChestPoints[i] / (float)Quests.MaxPoints(QuestTab.Daily);
            var holder = NewUI("Chest" + i, track.transform);
            var hrt = (RectTransform)holder.transform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(x, 1f);
            hrt.pivot = new Vector2(0.5f, 0f);   // rocks on its base when it shakes
            hrt.sizeDelta = new Vector2(92f, 84f);
            hrt.anchoredPosition = new Vector2(0f, 4f - 84f);
            // the button (grows on hover) holds the picture as a child, so the picture can be mirrored on its own
            var pic = NewUI("Button", holder.transform);
            Stretch((RectTransform)pic.transform, 0, 0, 0, 0);
            var hit = pic.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            var art = NewUI("Art", pic.transform);
            Stretch((RectTransform)art.transform, 0, 0, 0, 0);
            v.chestIcons[i] = AddImage(art, v.chestClosed[Mathf.Min(i * 4 / n, 3)], false);
            v.chestIcons[i].preserveAspect = true;
            v.chestIcons[i].raycastTarget = false;
            v.chests[i] = PTap(pic, hit, null, 1.08f);
            // the chest's points, on the bar under it
            var pts = PText(track.transform, "Points" + i, Quests.ChestPoints[i].ToString(), 26, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
            var prt = pts.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(x, 0f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = new Vector2(0f, 37f);
            prt.sizeDelta = new Vector2(90f, 34f);
            v.chestPoints[i] = pts;
        }

        // ---------------------------------------------------------------- quest list (one column, scrolls)
        v.list = VerticalScroll(content.transform, "Quests", 24, v.listTopWithActivity, 24, 20, out v.scroll);
        v.listArea = (RectTransform)v.list.parent.parent;
        var vl = v.list.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 16f;
        vl.padding = new RectOffset(0, 0, 0, 16);
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;

        (string kind, Sprite icon)[] icons =
        {
            (Quests.Win, GameIcon("Tile_War")), (Quests.Battle, GameIcon("Nav_Campaign")), (Quests.Summon, GameIcon("Nav_Summon")),
            (Quests.HeroLevel, GameIcon("XpScroll")), (Quests.Mine, GameIcon("CoinPouch")), (Quests.Upgrade, GameIcon("UpgradeStone")),
            (Quests.Research, GameIcon("Tile_Research")), (Quests.Help, GameIcon("Nav_Alliance")), (Quests.Spend, UiTheme.Instance.coinIcon),
            (Quests.Clear, GameIcon("Tile_Expedition")),
        };
        v.kindNames = new string[icons.Length];
        v.kindIcons = new Sprite[icons.Length];
        for (int i = 0; i < icons.Length; i++) (v.kindNames[i], v.kindIcons[i]) = icons[i];

        // ---------------------------------------------------------------- chest preview (Speech Bubble pack)
        var tip = NewUI("ChestTip", root.transform);
        Stretch((RectTransform)tip.transform, 0, 0, 0, 0);
        var catcher = tip.AddComponent<Image>();
        catcher.color = new Color(0f, 0f, 0f, 0f);   // invisible: a tap anywhere closes the preview
        v.chestTip = tip.AddComponent<Button>();
        v.chestTip.transition = Selectable.Transition.None;
        v.chestTip.targetGraphic = catcher;
        var box = Bubble(tip.transform, "Box", new Vector2(300f, 160f), ParchmentKit.Card, ParchmentKit.Hex("8A6A4C"), 24f);
        box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
        box.pivot = new Vector2(0.5f, 1f);
        // the pack's tail sits under the bubble: move it to the top so it points up at the chest
        var pointer = NewUI("Pointer", box);
        var ptr = (RectTransform)pointer.transform;
        ptr.anchorMin = ptr.anchorMax = new Vector2(0.5f, 1f);
        ptr.sizeDelta = Vector2.zero;
        foreach (var part0 in new[] { "TailEdge", "Tail" })
        {
            var part = (RectTransform)box.Find(part0);
            part.SetParent(ptr, false);
            part.anchorMin = part.anchorMax = new Vector2(0.5f, 0.5f);
            part.anchoredPosition = new Vector2(0f, part0 == "Tail" ? -4f : -2f);
        }
        ptr.SetAsFirstSibling();
        v.chestTipBox = box;
        var items = NewUI("Items", box);
        v.chestTipItems = (RectTransform)items.transform;
        Stretch(v.chestTipItems, 0, 0, 0, 0);
        v.tipTilePrefab = tile;
        tip.SetActive(false);

        // ---------------------------------------------------------------- claim animation layer (on top)
        var fly = NewUI("FlyLayer", root.transform);
        Stretch((RectTransform)fly.transform, 0, 0, 0, 0);
        v.flyLayer = (RectTransform)fly.transform;
        v.flySprite = ParchmentKit.S("Star");

        v.callout = PCallout(root.transform);
        return root;
    }
}
