using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Yagna Altar (approved board "Yagna Altar: blessings"): the Altar card and five blessing cards (Harvest, Builder,
/// Scholar, Teacher, Fortune), each with its cost and Offer, or its time left while active.
/// Tools > UI > Parchment > Rebuild Yagna Altar
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Yagna Altar", priority = 56)]
    public static void RebuildYagna()
    {
        var reg = Screens();
        reg.yagna = SavePrefab<YagnaView>(MakeYagna(), ScreenDir, "YagnaAltar", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static GameObject MakeYagna()
    {
        const float head = 116f, side = 24f, P = 24f, cardW = 472f;
        EnsureResourceIcons();
        var theme = UiTheme.Instance;
        var root = PRoot("YagnaAltar");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<YagnaView>();
        v.cardColor = ParchmentKit.Card;
        v.activeColor = ParchmentKit.Hex("FFE9B0");
        v.edgeColor = ParchmentKit.Line;
        v.activeEdge = ParchmentKit.Hex("E08A12");
        v.discColor = ParchmentKit.Hex("ECDCBF");
        v.activeDisc = ParchmentKit.Hex("FFC94D");
        v.rimColor = ParchmentKit.Hex("CDB48D");
        v.activeRim = ParchmentKit.Hex("E08A12");
        v.inkColor = ParchmentKit.Ink;
        v.badInk = ParchmentKit.Hex("D1453B");

        var header = PHeader(root.transform, "Yagna Altar");
        v.back = header.back;
        v.stone = ResourcePill(root.transform, "Stone", theme.stoneIcon, -24f);
        v.wood = ResourcePill(root.transform, "Wood", theme.woodIcon, -250f);
        v.food = ResourcePill(root.transform, "Food", theme.foodIcon, -476f);

        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 30f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);
        var page = NewUI("Page", panel.transform);
        Stretch((RectTransform)page.transform, P, P, P, P);
        BuildingInfoCard(page.transform, cardW, "Offer resources to the sacred fire for a timed blessing.",
            new[] { "Blessing length", "Strength" }, out v.levelPill, out v.picture, out var vals, out v.next);
        v.length = vals[0];
        v.strength = vals[1];

        var row = NewUI("Blessings", page.transform);
        Stretch((RectTransform)row.transform, cardW + 24f, 0, 0, 0);
        Sprite[] icons = { theme.foodIcon, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Fx/Hammer.png"), GameIcon("Tile_Research"), GameIcon("XpScroll"), GameIcon("CoinPouch") };
        Sprite[] res = { theme.foodIcon, theme.woodIcon, theme.stoneIcon };
        v.cards = new YagnaCardView[YagnaBlessings.All.Length];
        for (int i = 0; i < v.cards.Length; i++)
        {
            var col = DealColumn(row.transform, YagnaBlessings.All[i].ToString(), i, v.cards.Length, 20f);
            var cv = col.gameObject.AddComponent<YagnaCardView>();
            cv.edge = PImage(col, "Edge", "Card");
            CornerRadius(cv.edge, 26f);
            Stretch(cv.edge.rectTransform, 0, 0, 0, 0);
            cv.background = PImage(col, "Back", "Card");
            CornerRadius(cv.background, 21f);
            Stretch(cv.background.rectTransform, 6, 6, 6, 6);

            cv.rim = PImage(col, "Rim", "Circle", TC, new Vector2(0f, -24f), new Vector2(192f, 192f));
            cv.disc = PImage(cv.rim.transform, "Disc", "Circle", MC, Vector2.zero, new Vector2(176f, 176f));
            cv.icon = MIcon(cv.rim.transform, "Icon", icons[i], MC, Vector2.zero, new Vector2(124f, 124f));
            cv.title = PText(col, "Title", YagnaBlessings.All[i].ToString(), 44, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            TopStrip(cv.title.rectTransform, 10, 228, 10, 54);
            cv.big = PText(col, "Big", "+25%", 60, MGreen, TextAlignmentOptions.Center, PFont.Title);
            TopStrip(cv.big.rectTransform, 10, 282, 10, 66);
            cv.text = PText(col, "Text", YagnaBlessings.Text(YagnaBlessings.All[i]), 27, ParchmentKit.InkSoft, TextAlignmentOptions.Top, PFont.Black);
            TopStrip(cv.text.rectTransform, 20, 352, 20, 100);
            cv.text.textWrappingMode = TextWrappingModes.Normal;

            // cost rows + Offer
            var offer = NewUI("Offer", col);
            BottomStrip((RectTransform)offer.transform, 20, 20, 20, 304);
            cv.offerGroup = offer;
            var costBox = PImage(offer.transform, "Cost", "Card");
            CornerRadius(costBox, 20f);
            costBox.color = PickBack;
            TopStrip(costBox.rectTransform, 0, 0, 0, 176);
            cv.costs = new TMP_Text[3];
            for (int r = 0; r < 3; r++)
            {
                MIcon(costBox.transform, "Icon" + r, res[r], TL, new Vector2(24f, -12f - 52f * r), new Vector2(52f, 48f));
                cv.costs[r] = PText(costBox.transform, "Cost" + r, "6,000", 30, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-24f, -12f - 52f * r), new Vector2(200f, 48f));
            }
            var (ob, _) = PButton(offer.transform, "OfferButton", "Button_Gold", "Offer", 42, BC, Vector2.zero, new Vector2(100f, 104f));
            BottomStrip((RectTransform)ob.transform, 0, 0, 0, 104);
            cv.offer = ob;

            // time left while active
            var act = NewUI("Active", col);
            BottomStrip((RectTransform)act.transform, 20, 20, 20, 220);
            cv.activeGroup = act;
            cv.left = PText(act.transform, "Left", "3h 12m", 44, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            TopStrip(cv.left.rectTransform, 0, 0, 0, 56);
            cv.bar = PBar(act.transform, "Bar", "Bar_Fill_Gold", 4f);
            TopStrip((RectTransform)cv.bar.transform, 0, 72, 0, 40);
            var now = PText(act.transform, "Now", "Active now", 30, ParchmentKit.Hex("9A4A08"), TextAlignmentOptions.Center, PFont.Black);
            BottomStrip(now.rectTransform, 0, 20, 0, 60);
            act.SetActive(false);
            v.cards[i] = cv;
        }

        v.goldSprite = ParchmentKit.S("Button_Gold");
        v.disabledSprite = ParchmentKit.S("Button_Disabled");
        v.callout = PCallout(root.transform);
        return root;
    }
}
