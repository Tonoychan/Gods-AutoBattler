using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Backpack screen and its shard card, parchment look (no design board: follows the Skills screen).
///   Tools > UI > Parchment > Rebuild Backpack. Writes Items/ShardCard and Screens/Backpack.
/// </summary>
public static partial class HyperCasualKit
{
    const float ShardCardW = 230f, ShardCardH = 312f;

    [MenuItem("Tools/UI/Parchment/Rebuild Backpack", priority = 52)]
    public static void RebuildBackpack()
    {
        var reg = Screens();
        BuildBackpack(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Backpack rebuilt (parchment).");
    }

    static void BuildBackpack(UiScreens reg, bool overwrite)
    {
        reg.shardCard = SavePrefab<ShardCardView>(MakeShardCard(), ItemDir, "ShardCard", overwrite);
        reg.backpack = SavePrefab<BackpackView>(MakeBackpackScreen(), ScreenDir, "Backpack", overwrite);
    }

    /// <summary>The coin counter pill (dark pill, coin, amount), top-right of a parchment screen.</summary>
    static TMP_Text PCoinPill(Transform parent, Vector2 anchor, Vector2 pos, float width = 300f)
    {
        var pill = PImage(parent, "Coins", "Pill_Dark", anchor, pos, new Vector2(width, 64f));
        var coin = NewUI("Coin", pill.transform);
        Pin((RectTransform)coin.transform, ML, new Vector2(12f, 0f), new Vector2(46f, 46f));
        AddImage(coin, UiTheme.Instance.coinIcon, false).raycastTarget = false;
        var value = PText(pill.transform, "Value", "0", 32, Color.white, TextAlignmentOptions.Right, PFont.TitleOutlined);
        Stretch(value.rectTransform, 66, 0, 66, 2);
        PStorePlus(pill.transform, true);
        return value;
    }

    static GameObject MakeShardCard()
    {
        var go = NewUI("ShardCard");
        Size(go, ShardCardW, ShardCardH);
        var v = go.AddComponent<ShardCardView>();
        v.background = AddImage(go, ParchmentKit.S("Card_Outlined"), true);
        v.button = PTap(go, v.background, null, 1.03f);

        const float pic = 150f;
        var icon = NestItem(AvatarIconPrefab(), go.transform, "Avatar");
        Pin((RectTransform)icon.transform, TC, new Vector2(0f, -16f), new Vector2(pic, pic));
        v.avatar = icon.GetComponent<AvatarIconView>();
        v.icon = PIconSquare(go.transform, "IconHolder", 18f, out var holder);
        Pin(holder, TC, new Vector2(0f, -16f), new Vector2(pic, pic));
        v.iconRoot = holder.gameObject;

        // no shard mark: the "Hero shards" / "skill shards" line already says what it is

        v.cardName = PText(go.transform, "Name", "Name", 26, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title, TC, new Vector2(0f, -172f), new Vector2(ShardCardW - 16f, 36f));
        v.cardName.enableAutoSizing = true;
        v.cardName.fontSizeMin = 16;
        v.cardName.fontSizeMax = 26;
        v.sub = PText(go.transform, "Sub", "Hero shards", 20, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, TC, new Vector2(0f, -208f), new Vector2(ShardCardW - 16f, 28f));
        v.sub.enableAutoSizing = true;
        v.sub.fontSizeMin = 13;
        v.sub.fontSizeMax = 20;

        // the bottom slot: one of shard bar / Combine / count
        var barRoot = NewUI("ShardBar", go.transform);
        Pin((RectTransform)barRoot.transform, BC, new Vector2(0f, 22f), new Vector2(ShardCardW - 36f, 44f));
        v.barRoot = barRoot;
        v.bar = PBar(barRoot.transform, "Bar", "Bar_Fill_Green", 4f);
        ((RectTransform)v.bar.transform).Fill();
        v.barCount = PText(v.bar.transform, "Count", "0/10", 24, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.barCount.rectTransform, 0, 0, 0, 3);

        (v.combine, _) = PButton(go.transform, "Combine", "Button_Gold", "Combine", 30, BC, new Vector2(0f, 14f), new Vector2(ShardCardW - 28f, 64f));

        var count = PImage(go.transform, "Count", "Chip", BC, new Vector2(0f, 20f), new Vector2(ShardCardW - 60f, 48f));
        CornerRadius(count, 14f);
        count.color = ParchmentKit.Hex("2E8540");
        v.countRoot = count.gameObject;
        v.countText = PText(count.transform, "Text", "x2 spare", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.countText.rectTransform, 6, 0, 6, 2);
        v.countText.enableAutoSizing = true;
        v.countText.fontSizeMin = 14;
        v.countText.fontSizeMax = 24;
        return go;
    }

    /// <summary>A row of parchment chips (Card_Highlight when on, dark Bar_Track when off).</summary>
    static void PChipRow(Transform parent, string name, string[] labels, float[] widths, Vector2 anchor, Vector2 pos, TextAnchor align,
                         out GameObject row, out Button[] buttons, out Image[] images, out TMP_Text[] texts)
    {
        row = NewUI(name, parent);
        float total = 0f;
        foreach (var w in widths) total += w + 12f;
        Pin((RectTransform)row.transform, anchor, pos, new Vector2(total, 64f));
        var h = HRow(row, 12f, align);
        h.childControlWidth = h.childControlHeight = false;
        buttons = new Button[labels.Length];
        images = new Image[labels.Length];
        texts = new TMP_Text[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            var chip = PImage(row.transform, labels[i].Replace(" ", ""), i == 0 ? "Card_Highlight" : "Bar_Track", true);
            chip.rectTransform.sizeDelta = new Vector2(widths[i], 64f);
            var label = PText(chip.transform, "Label", labels[i], 26, i == 0 ? ParchmentKit.Ink : PCream, TextAlignmentOptions.Center, PFont.Black);
            label.rectTransform.Fill();
            images[i] = chip;
            texts[i] = label;
            buttons[i] = PTap(chip.gameObject, chip);
        }
    }

    static GameObject MakeBackpackScreen()
    {
        var root = PRoot("Backpack");
        var v = root.AddComponent<BackpackView>();
        v.chipOn = ParchmentKit.S("Card_Highlight");
        v.chipOff = ParchmentKit.S("Bar_Track");
        v.cardNormal = ParchmentKit.S("Card_Outlined");
        v.cardReady = ParchmentKit.S("Card_Highlight");
        (v.back, _) = PHeader(root.transform, "Backpack");

        PChipRow(root.transform, "Tabs", new[] { "Resources", "Hero shards", "Skill shards" }, new[] { 220f, 240f, 240f },
                 TL, new Vector2(400f, -26f), TextAnchor.MiddleLeft, out _, out v.tabs, out v.tabImages, out v.tabLabels);
        v.tabDots = new GameObject[v.tabs.Length];
        for (int i = 0; i < v.tabs.Length; i++)
        {
            var dot = PImage(v.tabs[i].transform, "ReadyDot", "Badge", TR, new Vector2(10f, 10f), new Vector2(30f, 30f));
            v.tabDots[i] = dot.gameObject;
        }
        // every resource beside the coins (canvas), short amounts; narrow so they clear the tabs at 1920 wide
        v.coins = PCoinPill(root.transform, TR, new Vector2(-28f, -26f), 200f);
        float x = -28f - 200f - 8f;
        TMP_Text Res(string name, Sprite icon, float w)
        {
            var pill = PImage(root.transform, name, "Pill_Dark", TR, new Vector2(x, -26f), new Vector2(w, 64f));
            x -= w + 8f;
            var ic = NewUI("Icon", pill.transform);
            Pin((RectTransform)ic.transform, ML, new Vector2(8f, 0f), new Vector2(40f, 40f));
            var img = AddImage(ic, icon, false);
            img.preserveAspect = true;
            img.raycastTarget = false;
            var t = PText(pill.transform, "Value", "0", 28, Color.white, TextAlignmentOptions.Right, PFont.TitleOutlined);
            Stretch(t.rectTransform, 50, 0, 14, 2);
            return t;
        }
        v.gems = Res("Gems", UiTheme.Instance.gemIcon, 140f);
        v.stone = Res("Stone", GameIcon("Stone"), 124f);
        v.wood = Res("Wood", GameIcon("Wood"), 124f);
        v.food = Res("Food", GameIcon("Food"), 124f);

        var panel = PImage(root.transform, "Panel", "Panel");
        Stretch(panel.rectTransform, 24, 116, 24, 24);
        PChipRow(panel.transform, "Filters", new[] { "All", "Collecting", "Ready", "Spare" }, new[] { 110f, 190f, 150f, 150f },
                 TL, new Vector2(28f, -24f), TextAnchor.MiddleLeft, out v.filterRow, out v.filters, out v.filterImages, out v.filterLabels);
        v.caption = PText(panel.transform, "Caption", "", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-32f, -34f), new Vector2(900f, 44f));
        v.caption.enableAutoSizing = true;
        v.caption.fontSizeMin = 14;
        v.caption.fontSizeMax = 24;

        v.content = VerticalScroll(panel.transform, "Items", 28, 108, 28, 28, out v.scroll);
        var g = v.content.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(ShardCardW, ShardCardH);
        g.spacing = new Vector2(20f, 20f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 7;
        g.childAlignment = TextAnchor.UpperCenter;   // whole columns centred
        g.padding = new RectOffset(6, 6, 6, 12);
        v.empty = PText(panel.transform, "Empty", "", 30, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.empty.rectTransform, 60, 140, 60, 140);

        v.callout = PCallout(root.transform);
        v.callout.gameObject.SetActive(false);
        return root;
    }
}
