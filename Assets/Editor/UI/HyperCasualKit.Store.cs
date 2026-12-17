using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Store screen (Design board "Store"): Gems / Coins tabs, each six pack cards with a FIRST BUY x2 ribbon, a +% tag
/// and a gold price button; the test-price note and Restore purchases at the bottom.
/// Tools > UI > Parchment > Rebuild Store
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Store", priority = 48)]
    public static void RebuildStore()
    {
        var reg = Screens();
        reg.store = SavePrefab<StoreView>(MakeStore(), ScreenDir, "Store", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static GameObject MakeStore()
    {
        const float head = 116f, side = 20f, P = 24f;
        var root = PRoot("Store");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<StoreView>();
        var theme = UiTheme.Instance;
        v.coinIcon = GameIcon("CoinStack");
        v.gemIcon = theme != null && theme.gemIcon != null ? theme.gemIcon : GameIcon("GemPile");
        var townArt = TownBuildingArt.Instance;
        v.resourceIcons = new[] { GameIcon("FoodPack"), GameIcon("WoodPack"), GameIcon("StonePack"),
            townArt != null ? townArt.For(Buildings.Storehouse, 1)?.sprite : null,      // the bundle: a full storehouse
            townArt != null ? townArt.For(Buildings.Workshop, 1)?.sprite : null };      // the builder: Vishvakarma's Workshop
        v.cardColor = ParchmentKit.Hex("FBF6EC");
        v.edgeColor = ParchmentKit.Hex("D8C4A4");
        v.bestColor = ParchmentKit.Hex("FFF1CF");
        v.bestEdgeColor = ParchmentKit.Hex("F5A623");
        v.firstInk = DealRed;
        v.extraInk = DealGreen;

        var header = PHeader(root.transform, "Store");
        v.back = header.back;
        header.title.rectTransform.sizeDelta = new Vector2(220f, 76f);

        // ---------------------------------------------------------------- tabs
        string[] names = { "Gems", "Coins", "Resources" };
        v.tabs = new Button[3];
        v.tabImages = new Image[3];
        v.tabLabels = new TMP_Text[3];
        v.tabOn = ParchmentKit.S("Tab_Active");
        v.tabOff = ParchmentKit.S("Tab_Inactive");
        for (int i = 0; i < names.Length; i++)
        {
            var t = PImage(root.transform, "Tab" + i, i == 0 ? "Tab_Active" : "Tab_Inactive", TL, new Vector2(296f + i * 240f, -(head - 84f)), new Vector2(230f, 84f), true);
            v.tabImages[i] = t;
            v.tabLabels[i] = PText(t.transform, "Label", names[i], 32, i == 0 ? v.tabOnText : v.tabOffText, TextAlignmentOptions.Center, PFont.Title);
            Stretch(v.tabLabels[i].rectTransform, 6, 0, 6, 6);
            v.tabs[i] = PTap(t.gameObject, t, null, 1.03f);
        }

        v.gems = CurrencyPill(root.transform, "Gems", v.gemIcon, -24f);
        v.coins = CurrencyPill(root.transform, "Coins", GameIcon("Coin"), -320f);

        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);
        var page = NewUI("Page", panel.transform).transform;
        Stretch((RectTransform)page, P, P, P, P);

        v.heading = PText(page, "Heading", "Gem packs", 40, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(0f, -6f), new Vector2(280f, 56f));
        v.subtitle = PText(page, "Sub", "Your first buy of each red-ribbon pack gives double gems", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(270f, -18f), new Vector2(1100f, 40f));

        // ---------------------------------------------------------------- pack cards
        // 3 x 2 grid of wide cards: icon on the left, amount / bonus / price on the right
        const float gap = 24f;
        var grid = NewUI("Packs", page);
        Stretch((RectTransform)grid.transform, 0, 82, 0, 92);
        var rows = new Transform[2];
        for (int r = 0; r < 2; r++)
        {
            var rt = (RectTransform)NewUI("Row" + r, grid.transform).transform;
            rt.anchorMin = new Vector2(0f, r == 0 ? 0.5f : 0f);
            rt.anchorMax = new Vector2(1f, r == 0 ? 1f : 0.5f);
            rt.offsetMin = new Vector2(0f, r == 0 ? gap * 0.5f : 0f);
            rt.offsetMax = new Vector2(0f, r == 0 ? 0f : -gap * 0.5f);
            rows[r] = rt;
        }
        v.packs = new StorePackView[6];
        for (int i = 0; i < 6; i++)
        {
            var col = DealColumn(rows[i / 3], "Pack" + i, i % 3, 3, gap);
            var pv = col.gameObject.AddComponent<StorePackView>();
            pv.edge = PImage(col, "Edge", "Card");
            CornerRadius(pv.edge, 22f);
            Stretch(pv.edge.rectTransform, 0, 0, 0, 0);
            pv.background = PImage(col, "Back", "Card");
            CornerRadius(pv.background, 19f);
            Stretch(pv.background.rectTransform, 4, 4, 4, 4);

            var clip = PClip(col, "Clip", 4f, 19f);
            var ribbon = NewUI("Ribbon", clip);
            TopStrip((RectTransform)ribbon.transform, 0, 0, 0, 46);
            var ri = AddImage(ribbon, null, false);
            ri.color = DealRed;
            ri.raycastTarget = false;
            var rt = PText(ribbon.transform, "Text", "FIRST BUY x2", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(rt.rectTransform, 4, 0, 4, 2);
            pv.ribbon = ribbon;

            var tag = PImage(col, "Tag", "Card", TL, new Vector2(14f, -58f), new Vector2(96f, 40f));
            CornerRadius(tag, 12f);
            tag.color = DealGreen;
            pv.tag = tag.gameObject;
            pv.tagText = PText(tag.transform, "Text", "+10%", 22, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(pv.tagText.rectTransform, 4, 0, 4, 2);

            // the icon grows with the pack (StoreScreen scales it from its bottom)
            const float iconBox = 230f, right = iconBox + 40f;
            // centred in the space under the ribbon; StoreScreen scales it from its centre
            pv.icon = PImage(col, "Icon", "Card", ML, new Vector2(20f, -23f), new Vector2(iconBox, iconBox));
            pv.icon.type = Image.Type.Simple;
            pv.icon.preserveAspect = true;
            pv.icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            pv.icon.rectTransform.anchoredPosition = new Vector2(20f + iconBox * 0.5f, -23f);

            pv.amount = PText(col, "Amount", "1,000", 56, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            BottomStrip(pv.amount.rectTransform, right, 196, 20, 76);
            pv.bonus = PText(col, "Bonus", "+1,000 on first buy", 24, DealRed, TextAlignmentOptions.Center, PFont.Black);
            BottomStrip(pv.bonus.rectTransform, right, 152, 20, 38);
            pv.bonus.overflowMode = TextOverflowModes.Ellipsis;

            var (b, label) = PButton(col, "Buy", "Button_Gold", "$0.99", 40, BC, Vector2.zero, new Vector2(240f, 104f));
            BottomStrip((RectTransform)b.transform, right, 24, 20, 104);
            pv.buy = b;
            pv.buyLabel = label;
            v.packs[i] = pv;
        }

        // ---------------------------------------------------------------- footer
        var note = PImage(page, "Note", "Card", BL, new Vector2(0f, 6f), new Vector2(1060f, 56f));
        CornerRadius(note, 14f);
        note.color = ParchmentKit.Hex("E9DCC6");
        var nt = PText(note.transform, "Text", "Test prices · in the editor a purchase is faked and simply adds what you bought", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(nt.rectTransform, 14, 0, 14, 2);

        var restore = PImage(page, "Restore", "Card", BR, new Vector2(0f, 6f), new Vector2(300f, 56f), true);
        CornerRadius(restore, 14f);
        restore.color = ParchmentKit.Hex("E9DCC6");
        var rl = PText(restore.transform, "Label", "Restore purchases", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(rl.rectTransform, 10, 0, 10, 2);
        v.restore = PTap(restore.gameObject, restore, null, 1.03f);

        v.callout = PCallout(root.transform);
        return root;
    }
}
