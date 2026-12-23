using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The token shop (design board "Token shop"): two rows of four items, tokens at the top right, and a warning strip on
/// the last day of the week. Prefab: Screens/TokenShop.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Token Shop", priority = 46)]
    public static void RebuildTokenShop()
    {
        var reg = Screens();
        BuildTokenShop(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildTokenShop(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        UiTheme.Instance.eventTokenIcon = GameIcon("EventToken");
        EditorUtility.SetDirty(UiTheme.Instance);
        reg.tokenShop = SavePrefab<TokenShopView>(MakeTokenShop(reg.rewardTile), ScreenDir, "TokenShop", overwrite);
    }

    /// <summary>The player's tokens at the top right, and into the token shop.</summary>
    static (Button, TextMeshProUGUI) TokenPill(Transform root)
    {
        var tokens = PImage(root, "Tokens", "Pill_Dark", TR, new Vector2(-28f, -24f), new Vector2(330f, 70f), true);
        TokenIcon(tokens.transform, ML, new Vector2(12f, 0f), 50f);
        var count = PText(tokens.transform, "Count", "340", 30, Color.white, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(74f, 1f), new Vector2(120f, 50f));
        var shop = PImage(tokens.transform, "Shop", "Card", MR, new Vector2(-10f, 0f), new Vector2(116f, 50f));
        CornerRadius(shop, 25f);
        shop.color = ParchmentKit.Gold;
        Stretch(PText(shop.transform, "Text", "Shop", 27, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title).rectTransform, 0, 0, 0, 2);
        return (PTap(tokens.gameObject, tokens, null, 1.03f), count);
    }

    static Image TokenIcon(Transform parent, Vector2 anchor, Vector2 pos, float size)
    {
        var img = PImage(parent, "Token", "Card", anchor, pos, new Vector2(size, size));
        img.sprite = GameIcon("EventToken");
        img.type = Image.Type.Simple;
        img.preserveAspect = true;
        return img;
    }

    static GameObject MakeTokenShop(RewardTileView tile)
    {
        const float head = 116f, side = 20f, P = 24f, gap = 10f;
        var root = PRoot("TokenShop");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<TokenShopView>();
        v.tilePrefab = tile;
        v.buyOn = ParchmentKit.S("Button_Gold");
        v.buyOff = ParchmentKit.S("Button_Grey");

        var header = PHeader(root.transform, "Token Shop");
        v.back = header.back;
        header.title.rectTransform.sizeDelta = new Vector2(420f, 76f);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TL, new Vector2(600f, -30f), new Vector2(430f, 58f));
        v.timer = PText(timer.transform, "Text", "New items in 09:41:20", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);
        var pill = PImage(root.transform, "Tokens", "Pill_Dark", TR, new Vector2(-28f, -24f), new Vector2(240f, 70f));
        TokenIcon(pill.transform, ML, new Vector2(12f, 0f), 50f);
        v.tokens = PText(pill.transform, "Count", "340", 32, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.tokens.rectTransform, 78, 0, 14, 3);

        (v.laurels, _) = PButton(root.transform, "Laurels", "Button_Teal", "Laurel shop", 28, TR, new Vector2(-288f, -22f), new Vector2(250f, 74f));

        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        var warn = PImage(panel.transform, "Warning", "Card");
        CornerRadius(warn, 22f);
        warn.color = ParchmentKit.Hex("F9D9A8");
        TopStrip(warn.rectTransform, P, P, P, 78);
        v.warningRoot = warn.gameObject;
        TokenIcon(warn.transform, ML, new Vector2(18f, 0f), 48f);
        v.warning = PText(warn.transform, "Text", "Last day", 28, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.warning.rectTransform, 84, 2, 20, 4);
        v.warning.enableAutoSizing = true;
        v.warning.fontSizeMin = 20f;
        v.warning.fontSizeMax = 28f;
        warn.gameObject.SetActive(false);

        var grid = NewUI("Items", panel.transform);
        v.grid = (RectTransform)grid.transform;
        Stretch(v.grid, P, P, P, P);
        v.items = new TokenShopView.Item[8];
        for (int i = 0; i < 8; i++)
        {
            int col = i % 4, row = i / 4;
            var card = PImage(grid.transform, "Item" + (i + 1), "Card_Outlined");
            var rt = card.rectTransform;
            rt.anchorMin = new Vector2(col / 4f, row == 0 ? 0.5f : 0f);
            rt.anchorMax = new Vector2((col + 1) / 4f, row == 0 ? 1f : 0.5f);
            rt.offsetMin = new Vector2(col == 0 ? 0f : gap, row == 0 ? gap : 0f);
            rt.offsetMax = new Vector2(col == 3 ? 0f : -gap, row == 0 ? 0f : -gap);
            var it = new TokenShopView.Item { root = card.gameObject, group = card.gameObject.AddComponent<CanvasGroup>() };
            it.title = PText(card.transform, "Name", "Hero shards", 30, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            TopStrip(it.title.rectTransform, 12, 14, 12, 42);
            var slot = NewUI("Slot", card.transform);
            it.slot = (RectTransform)slot.transform;
            Pin(it.slot, TC, new Vector2(0f, -62f), new Vector2(195f, 195f));
            var chest = PImage(slot.transform, "Chest", "Card");
            chest.sprite = GameIcon("Chest_Epic");
            chest.type = Image.Type.Simple;
            chest.preserveAspect = true;
            Stretch(chest.rectTransform, 0, 0, 0, 0);
            it.chest = chest.gameObject;
            it.stock = PText(card.transform, "Stock", "3 of 3 left", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
            BottomStrip(it.stock.rectTransform, 12, 100, 12, 34);
            TextMeshProUGUI price;
            (it.buy, price) = PButton(card.transform, "Buy", "Button_Gold", "120", 33, BC, new Vector2(0f, 18f), new Vector2(250f, 80f));
            it.price = price;
            it.buyImage = it.buy.GetComponent<Image>();
            it.token = TokenIcon(it.buy.transform, ML, new Vector2(30f, 4f), 46f).gameObject;
            v.items[i] = it;
        }

        v.message = PText(panel.transform, "Message", "Asking the server...", 34, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.message.rectTransform, P, P, P, P);
        v.message.textWrappingMode = TextWrappingModes.Normal;
        v.callout = PCallout(root.transform);
        return root;
    }
}
