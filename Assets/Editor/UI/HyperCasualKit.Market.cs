using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kubera's Market (approved boards "Kubera's Market: Trade tab" and "Buy with gems tab"): Trade = the Market card on
/// the left, You give / You get pickers, an amount slider with - / + / Max, today's received bar and the gold Trade
/// button; Buy with gems = a column per resource with three gem packs.
/// Tools > UI > Parchment > Rebuild Market
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Market", priority = 54)]
    public static void RebuildMarket()
    {
        var reg = Screens();
        reg.market = SavePrefab<MarketView>(MakeMarket(), ScreenDir, "Market", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static readonly Color PickBack = ParchmentKit.Hex("F3E7D2"), CardWarm = ParchmentKit.Hex("F6EAD3"), MGreen = ParchmentKit.Hex("2C7440");

    /// <summary>A rounded card: the Card sprite tinted, with an outline under it.</summary>
    static Image MCard(Transform parent, string name, Color fill, float radius = 26f)
    {
        var edge = PImage(parent, name, "Card");
        CornerRadius(edge, radius);
        edge.color = ParchmentKit.Line;
        var face = PImage(edge.transform, "Face", "Card");
        CornerRadius(face, radius - 3f);
        face.color = fill;
        Stretch(face.rectTransform, 4, 4, 4, 4);
        return edge;
    }

    static Image MIcon(Transform parent, string name, Sprite s, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = NewUI(name, parent);
        Pin((RectTransform)go.transform, anchor, pos, size);
        var img = AddImage(go, s, false);
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    static GameObject MakeMarket()
    {
        const float head = 116f, side = 24f, P = 24f;
        EnsureResourceIcons();
        var theme = UiTheme.Instance;
        var root = PRoot("Market");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<MarketView>();
        v.resourceIcons = new[] { theme.foodIcon, theme.woodIcon, theme.stoneIcon };
        v.packIcons = new[] { GameIcon("FoodPack"), GameIcon("WoodPack"), GameIcon("StonePack") };
        var gemIcon = theme.gemIcon != null ? theme.gemIcon : GameIcon("GemPile");
        v.pickOn = ParchmentKit.Hex("FFE9B0");
        v.pickOff = PickBack;
        v.pickEdgeOn = ParchmentKit.Hex("E08A12");
        v.pickEdgeOff = ParchmentKit.Line;
        v.goldSprite = ParchmentKit.S("Button_Gold");
        v.disabledSprite = ParchmentKit.S("Button_Disabled");

        var header = PHeader(root.transform, "Kubera's Market");
        v.back = header.back;
        header.title.rectTransform.sizeDelta = new Vector2(440f, 76f);

        string[] names = { "Trade", "Buy with gems" };
        v.tabs = new Button[2];
        v.tabImages = new Image[2];
        v.tabLabels = new TMP_Text[2];
        v.tabOn = ParchmentKit.S("Tab_Active");
        v.tabOff = ParchmentKit.S("Tab_Inactive");
        for (int i = 0; i < 2; i++)
        {
            var t = PImage(root.transform, "Tab" + i, i == 0 ? "Tab_Active" : "Tab_Inactive", TL, new Vector2(610f + i * 280f, -(head - 84f)), new Vector2(270f, 84f), true);
            v.tabImages[i] = t;
            v.tabLabels[i] = PText(t.transform, "Label", names[i], 30, i == 0 ? v.tabOnText : v.tabOffText, TextAlignmentOptions.Center, PFont.Title);
            Stretch(v.tabLabels[i].rectTransform, 6, 0, 6, 6);
            v.tabs[i] = PTap(t.gameObject, t, null, 1.03f);
        }

        // four narrower pills so they clear the tabs on a 1920-wide (16:9) screen
        TMP_Text Pill(string n, Sprite icon, int k)
        {
            var t = ResourcePill(root.transform, n, icon, -24f - k * 180f);
            ((RectTransform)t.transform.parent).sizeDelta = new Vector2(170f, 62f);
            return t;
        }
        v.gems = Pill("Gems", gemIcon, 0);
        v.gemPill = v.gems.transform.parent.gameObject;
        v.stone = Pill("Stone", theme.stoneIcon, 1);
        v.wood = Pill("Wood", theme.woodIcon, 2);
        v.food = Pill("Food", theme.foodIcon, 3);

        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 30f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ================================================================ Trade
        var trade = NewUI("Trade", panel.transform);
        Stretch((RectTransform)trade.transform, P, P, P, P);
        v.tradePage = trade;

        // ---------------------------------------------------------------- the Market card (left)
        const float cardW = 472f;
        var info = MCard(trade.transform, "Market", CardWarm);
        var irt = info.rectTransform;
        irt.anchorMin = Vector2.zero; irt.anchorMax = new Vector2(0f, 1f); irt.pivot = new Vector2(0f, 0.5f);
        irt.offsetMin = Vector2.zero; irt.offsetMax = new Vector2(cardW, 0f);
        var pill = PImage(info.transform, "Level", "Card", TL, new Vector2(28f, -26f), new Vector2(170f, 50f));
        CornerRadius(pill, 14f);
        pill.color = ParchmentKit.Hex("1F7A6E");
        v.levelPill = PText(pill.transform, "Text", "Level I", 28, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.levelPill.rectTransform, 6, 0, 6, 2);
        v.picture = MIcon(info.transform, "Picture", null, TL, new Vector2(28f, -90f), new Vector2(cardW - 56f, 360f));
        var desc = PText(info.transform, "Description", "Trade one resource for another, or buy them with gems.", 27, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black);
        TopStrip(desc.rectTransform, 28, 462, 28, 80);
        desc.textWrappingMode = TextWrappingModes.Normal;
        var line = PSolid(info.transform, "Line", ParchmentKit.Line);
        BottomStrip(line.rectTransform, 28, 158, 28, 4);
        TMP_Text InfoRow(string label, float bottom)
        {
            var l = PText(info.transform, label, label, 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
            BottomStrip(l.rectTransform, 28, bottom, 28, 40);
            var val = PText(info.transform, label + "Value", "0", 28, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black);
            BottomStrip(val.rectTransform, 28, bottom, 28, 40);
            return val;
        }
        v.rate = InfoRow("Trade rate", 108);
        v.limit = InfoRow("Daily limit", 64);
        v.next = PText(info.transform, "Next", "Level II: 51% rate, 8,958 a day", 25, MGreen, TextAlignmentOptions.Left, PFont.Black);
        BottomStrip(v.next.rectTransform, 28, 20, 28, 38);
        v.next.enableAutoSizing = true; v.next.fontSizeMin = 16; v.next.fontSizeMax = 25;

        // ---------------------------------------------------------------- right side
        var right = NewUI("Right", trade.transform);
        Stretch((RectTransform)right.transform, cardW + 24f, 0, 0, 0);

        // give / get cards with the rate arrow between them
        const float pickH = 470f, arrowW = 184f;
        var pickRow = NewUI("Pickers", right.transform);
        TopStrip((RectTransform)pickRow.transform, 0, 0, 0, pickH);
        (MarketPickView[] picks, TMP_Text have, Image icon, TMP_Text amount) Side(string name, string title, float l, float r, bool getSide)
        {
            var card = MCard(pickRow.transform, name, ParchmentKit.Card);
            var rt = card.rectTransform;
            rt.anchorMin = new Vector2(getSide ? 0.5f : 0f, 0f); rt.anchorMax = new Vector2(getSide ? 1f : 0.5f, 1f);
            rt.offsetMin = new Vector2(l, 0f); rt.offsetMax = new Vector2(-r, 0f);
            var h = PText(card.transform, "Title", title, 40, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
            TopStrip(h.rectTransform, 28, 20, 28, 52);
            var have = PText(card.transform, "Have", "You have 0", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black);
            TopStrip(have.rectTransform, 28, 26, 28, 44);
            var row = NewUI("Picks", card.transform);
            TopStrip((RectTransform)row.transform, 28, 92, 28, 236);
            var picks = new MarketPickView[3];
            for (int i = 0; i < 3; i++)
            {
                var col = DealColumn(row.transform, "Pick" + i, i, 3, 16f);
                var pv = col.gameObject.AddComponent<MarketPickView>();
                pv.edge = PImage(col, "Edge", "Card", true);
                CornerRadius(pv.edge, 22f);
                Stretch(pv.edge.rectTransform, 0, 0, 0, 0);
                pv.edge.color = v.pickEdgeOff;
                pv.background = PImage(col, "Back", "Card");
                CornerRadius(pv.background, 17f);
                Stretch(pv.background.rectTransform, 6, 6, 6, 6);
                pv.background.color = v.pickOff;
                pv.icon = MIcon(col, "Icon", v.resourceIcons[i], MC, new Vector2(0f, 16f), new Vector2(128f, 120f));
                pv.label = PText(col, "Label", new[] { "Food", "Wood", "Stone" }[i], 30, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
                BottomStrip(pv.label.rectTransform, 6, 18, 6, 40);
                pv.button = PTap(col.gameObject, pv.edge, null, 1.03f);
                picks[i] = pv;
            }
            var amountRow = NewUI("Amount", card.transform);
            BottomStrip((RectTransform)amountRow.transform, 28, 24, 28, 96);
            var amt = PText(amountRow.transform, "Value", "0", 72, getSide ? MGreen : ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            Stretch(amt.rectTransform, 90, 0, 0, 0);
            var ic = MIcon(amountRow.transform, "Icon", v.resourceIcons[0], ML, new Vector2(0f, 0f), new Vector2(72f, 72f));
            return (picks, have, ic, amt);
        }
        (v.gives, v.haveGive, v.giveIcon, v.give) = Side("Give", "You give", 0f, arrowW * 0.5f, false);
        (v.gets, v.haveGet, v.getIcon, v.get) = Side("Get", "You get", arrowW * 0.5f, 0f, true);
        PArrow(pickRow.transform, "Arrow", ParchmentKit.Hex("4CAF63"), 180f, MC, new Vector2(0f, 14f), new Vector2(104f, 72f));
        v.rateArrow = PText(pickRow.transform, "Rate", "50%", 30, MGreen, TextAlignmentOptions.Center, PFont.Black, MC, new Vector2(0f, -50f), new Vector2(160f, 40f));

        // the amount slider with - / + / Max
        var sliderCard = MCard(right.transform, "Slider", ParchmentKit.Card);
        TopStrip(sliderCard.rectTransform, 0, pickH + 24f, 0, 112f);
        (Button, TMP_Text) Small(string name, string text, Vector2 anchor, Vector2 pos, float w) =>
            PButton(sliderCard.transform, name, "Button_Teal", text, 40, anchor, pos, new Vector2(w, 88f));
        (v.less, _) = Small("Less", "-", ML, new Vector2(16f, 0f), 92f);
        (v.max, _) = Small("Max", "Max", MR, new Vector2(-16f, 0f), 168f);
        (v.more, _) = Small("More", "+", MR, new Vector2(-200f, 0f), 92f);
        v.amount = PSlider(sliderCard.transform, "Amount", ML, Vector2.zero, new Vector2(100f, 60f));
        var srt = (RectTransform)v.amount.transform;
        srt.anchorMin = new Vector2(0f, 0.5f); srt.anchorMax = new Vector2(1f, 0.5f);
        srt.offsetMin = new Vector2(132f, -30f); srt.offsetMax = new Vector2(-316f, 30f);
        v.amount.wholeNumbers = true;

        // today's received bar and the Trade button
        var bottom = NewUI("Bottom", right.transform);
        BottomStrip((RectTransform)bottom.transform, 0, 0, 0, 150f);
        var recL = PText(bottom.transform, "ReceivedLabel", "Received today", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        Stretch(recL.rectTransform, 0, 10, 596, 100);
        v.received = PText(bottom.transform, "Received", "0 / 0", 28, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black);
        Stretch(v.received.rectTransform, 0, 10, 596, 100);
        var track = PImage(bottom.transform, "Bar", "Bar_Track");
        Stretch(track.rectTransform, 0, 60, 596, 50);
        FillPart(track.transform, "Used", "Bar_Fill_Gold", out v.usedFill);
        FillPart(track.transform, "Add", "Bar_Fill_Green", out v.addFill);
        v.resets = PText(bottom.transform, "Resets", "Limit resets in 0h", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.resets.rectTransform, 0, 108, 596, 2);
        var (tb, _) = PButton(bottom.transform, "TradeButton", "Button_Gold", "Trade", 52, MR, Vector2.zero, new Vector2(540f, 128f));
        v.trade = tb;
        v.tradeImage = tb.GetComponent<Image>();

        // ================================================================ Buy with gems
        var gems = NewUI("Gems", panel.transform);
        Stretch((RectTransform)gems.transform, P, P, P, P);
        v.gemsPage = gems;
        v.columns = new MarketColumnView[3];
        string[] titles = { "Food", "Wood", "Stone" };
        for (int c = 0; c < 3; c++)
        {
            var col = DealColumn(gems.transform, titles[c], c, 3, 24f);
            var card = MCard(col, "Card", ParchmentKit.Card);
            Stretch(card.rectTransform, 0, 0, 0, 0);
            var cv = col.gameObject.AddComponent<MarketColumnView>();
            cv.pack = MIcon(card.transform, "Pack", v.packIcons[c], TL, new Vector2(28f, -20f), new Vector2(224f, 200f));
            cv.title = PText(card.transform, "Title", titles[c], 52, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(280f, -56f), new Vector2(300f, 64f));
            cv.own = PText(card.transform, "Own", "You have 0", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(280f, -122f), new Vector2(360f, 40f));
            var rows = NewUI("Rows", card.transform);
            Stretch((RectTransform)rows.transform, 28, 240, 28, 28);
            var vl = rows.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 20f;
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = vl.childForceExpandHeight = true;
            cv.rowIcons = new Image[3]; cv.amounts = new TMP_Text[3]; cv.prices = new TMP_Text[3]; cv.buys = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                var row = PImage(rows.transform, "Pack" + i, "Card");
                CornerRadius(row, 22f);
                row.color = PickBack;
                cv.rowIcons[i] = MIcon(row.transform, "Icon", v.resourceIcons[c], ML, new Vector2(20f, 0f), new Vector2(80f, 80f));
                cv.amounts[i] = PText(row.transform, "Amount", "1,000", 48, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
                Stretch(cv.amounts[i].rectTransform, 120, 0, 270, 0);
                cv.amounts[i].enableAutoSizing = true; cv.amounts[i].fontSizeMin = 24; cv.amounts[i].fontSizeMax = 48;
                var (b, label) = PButton(row.transform, "Buy", "Button_Gold", "10", 42, MR, new Vector2(-16f, 0f), new Vector2(248f, 104f));
                label.alignment = TextAlignmentOptions.Right;
                label.rectTransform.offsetMax = new Vector2(-40f, label.rectTransform.offsetMax.y);
                MIcon(b.transform, "Gem", gemIcon, ML, new Vector2(34f, 4f), new Vector2(60f, 56f));
                cv.buys[i] = b;
                cv.prices[i] = label;
            }
            v.columns[c] = cv;
        }
        gems.SetActive(false);

        v.callout = PCallout(root.transform);
        return root;
    }

    /// <summary>A fill inside a bar track whose anchors (0..1 across) MarketScreen sets.</summary>
    static void FillPart(Transform track, string name, string sprite, out RectTransform rt)
    {
        var f = PImage(track, name, sprite);
        rt = f.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = new Vector2(0.3f, 1f);
        rt.offsetMin = new Vector2(4f, 4f);
        rt.offsetMax = new Vector2(-4f, -4f);
    }
}
