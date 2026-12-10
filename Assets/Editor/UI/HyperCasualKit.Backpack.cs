using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Backpack screen and its shard card.</summary>
public static partial class HyperCasualKit
{
    static void BuildBackpack(UiScreens reg, bool overwrite)
    {
        reg.shardCard = SavePrefab<ShardCardView>(MakeShardCard(), ItemDir, "ShardCard", overwrite);
        reg.backpack = SavePrefab<BackpackView>(MakeBackpackScreen(), ScreenDir, "Backpack", overwrite);
    }

    /// <summary>The coin counter pill, top-right.</summary>
    static TMP_Text CoinPill(Transform parent)
    {
        var coins = Kit("Pill", parent);
        coins.name = "Coins";
        Pin((RectTransform)coins.transform, TR, new Vector2(-36f, -30f), new Vector2(330f, 88f));
        coins.transform.Find("Icon").GetComponent<Image>().sprite = UiTheme.Instance.coinIcon;
        var value = coins.transform.Find("Value").GetComponent<TMP_Text>();
        value.text = "0";
        return value;
    }

    static GameObject MakeShardCard()
    {
        var go = NewUI("ShardCard");
        Size(go, 230f, 300f);
        var v = go.AddComponent<ShardCardView>();
        v.background = AddImage(go, Baked("Fx_Pill", SummonArt.SoftPill), true);
        v.background.pixelsPerUnitMultiplier = 0.8f;
        v.background.color = new Color(0.16f, 0.42f, 0.46f);
        var frame = NewUI("Frame", go.transform);
        Stretch((RectTransform)frame.transform, 0, 0, 0, 0);
        v.frame = AddImage(frame, Baked("Fx_Frame", SummonArt.SoftFrame), true);
        v.frame.pixelsPerUnitMultiplier = 0.8f;
        v.frame.raycastTarget = false;
        var pic = NewUI("Picture", go.transform);
        Stretch((RectTransform)pic.transform, 22, 20, 22, 122);
        v.picture = AddImage(pic, null, false);
        v.picture.preserveAspect = true;
        v.picture.raycastTarget = false;
        var mark = NewUI("ShardMark", go.transform);
        Pin((RectTransform)mark.transform, TL, new Vector2(10f, -10f), new Vector2(40f, 40f));
        AddImage(mark, Baked("Fx_ShardMark", GachaCards.ShardSprite), false).raycastTarget = false;
        v.shardMark = mark;

        v.cardName = Label(go.transform, "Name", "Name", 22, true, TextAlignmentOptions.Center, Ink, BC, new Vector2(0f, 84f), new Vector2(212f, 32f));
        v.cardName.enableAutoSizing = true;
        v.cardName.fontSizeMin = 13;
        v.cardName.fontSizeMax = 22;
        v.sub = Label(go.transform, "Sub", "", 17, false, TextAlignmentOptions.Center, HyperColors.Muted, BC, new Vector2(0f, 56f), new Vector2(212f, 26f));
        v.sub.enableAutoSizing = true;
        v.sub.fontSizeMin = 12;
        v.sub.fontSizeMax = 17;
        v.bigCount = Label(go.transform, "Count", "", 34, true, TextAlignmentOptions.Center, TitleInk, BC, new Vector2(0f, 10f), new Vector2(212f, 46f));

        var barRoot = NewUI("ShardBar", go.transform);
        Pin((RectTransform)barRoot.transform, BC, new Vector2(0f, 18f), new Vector2(198f, 30f));
        v.barRoot = barRoot;
        var bar = Kit("ProgressBar", barRoot.transform);
        bar.name = "Bar";
        Pin((RectTransform)bar.transform, ML, Vector2.zero, new Vector2(128f, 22f));
        v.bar = bar.GetComponent<UiProgressBar>();
        v.barCount = Label(barRoot.transform, "Count", "0/10", 20, true, TextAlignmentOptions.Right, Ink, MR, Vector2.zero, new Vector2(66f, 30f));

        (v.combine, _) = KitButton(go.transform, "Button_Orange", "Combine", "COMBINE", 24, BC, new Vector2(0f, 10f), new Vector2(204f, 54f));
        return go;
    }

    static GameObject MakeBackpackScreen()
    {
        var root = ScreenRoot("Backpack", new Color(0.3f, 0.75f, 0.78f, 0.35f));
        var v = root.AddComponent<BackpackView>();
        (v.back, _) = Header(root.transform, "BACKPACK");

        var tabs = NewUI("Tabs", root.transform);
        Pin((RectTransform)tabs.transform, TL, new Vector2(520f, -32f), new Vector2(840f, 84f));
        HRow(tabs, 12f, TextAnchor.MiddleLeft);
        string[] tabNames = { "Resources", "Hero Shards", "Skill Shards" };
        float[] tabWidths = { 250f, 280f, 280f };
        v.tabs = new Button[3];
        v.tabDots = new GameObject[3];
        for (int i = 0; i < 3; i++)
        {
            (v.tabs[i], _) = LayoutButton(tabs.transform, "Button_Blue", tabNames[i].Replace(" ", ""), tabNames[i], 28, tabWidths[i]);
            var dot = Kit("Dot", v.tabs[i].transform);
            dot.name = "ReadyDot";
            Pin((RectTransform)dot.transform, TR, new Vector2(4f, 6f), new Vector2(30f, 30f));
            v.tabDots[i] = dot;
        }
        v.coins = CoinPill(root.transform);

        var panel = Kit("Panel", root.transform);
        panel.name = "Panel";
        var p = (RectTransform)panel.transform;
        p.anchorMin = Vector2.zero;
        p.anchorMax = Vector2.one;
        p.offsetMin = new Vector2(36f, 70f);
        p.offsetMax = new Vector2(-36f, -134f);

        var filters = NewUI("Filters", panel.transform);
        Pin((RectTransform)filters.transform, TL, new Vector2(26f, -22f), new Vector2(900f, 66f));
        HRow(filters, 10f, TextAnchor.MiddleLeft);
        v.filterRow = filters;
        string[] fNames = { "All", "Collecting", "Ready to combine", "Spare (star-up)" };
        float[] fWidths = { 120f, 200f, 290f, 270f };
        v.filters = new Button[4];
        for (int i = 0; i < 4; i++) (v.filters[i], _) = LayoutButton(filters.transform, "Button_Blue", "Filter" + i, fNames[i], 24, fWidths[i]);
        v.caption = Label(panel.transform, "Caption", "", 20, false, TextAlignmentOptions.Right, HyperColors.Muted, TR, new Vector2(-30f, -36f), new Vector2(760f, 40f));
        v.caption.enableAutoSizing = true;
        v.caption.fontSizeMin = 13;
        v.caption.fontSizeMax = 20;

        v.content = VerticalScroll(panel.transform, "Items", 24, 104, 24, 24, out v.scroll);
        var g = v.content.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(230f, 300f);
        g.spacing = new Vector2(18f, 18f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 7;
        g.childAlignment = TextAnchor.UpperCenter;
        g.padding = new RectOffset(6, 6, 8, 8);
        v.empty = Label(panel.transform, "Empty", "", 28, false, TextAlignmentOptions.TopLeft, HyperColors.Muted, TL, new Vector2(40f, -120f), new Vector2(1300f, 100f));

        v.message = Label(root.transform, "Message", "", 28, true, TextAlignmentOptions.Center, new Color(0.55f, 1f, 0.6f), BC, new Vector2(0f, 18f), new Vector2(1400f, 40f));
        return root;
    }
}
