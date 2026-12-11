using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Gem refill popup. Tools > UI > Parchment > Rebuild Currency Refill</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Currency Refill", priority = 44)]
    public static void RebuildCurrencyRefill()
    {
        var reg = Screens();
        reg.currencyRefill = SavePrefab<CurrencyRefillView>(MakeCurrencyRefill(), ScreenDir, "CurrencyRefill", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static GameObject MakeCurrencyRefill()
    {
        var t = UiTheme.Instance;
        var root = NewUI("CurrencyRefill");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<CurrencyRefillView>();
        var p = PModal(root, new Vector2(960f, 520f), "Need more coins?", out v.dim, out v.close, out var title);
        v.title = title;
        v.body = PText(p, "Body", "Spend gems to get coins.", 30, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
        TopStrip(v.body.rectTransform, 40, 44, 40, 120);
        v.body.textWrappingMode = TextWrappingModes.Normal;

        var bal = PImage(p, "Gems", "Pill_Dark", TC, new Vector2(0f, -40f), new Vector2(360f, 56f));
        var gem = NewUI("Icon", bal.transform);
        Pin((RectTransform)gem.transform, ML, new Vector2(12f, 0f), new Vector2(40f, 40f));
        v.gemIcon = AddImage(gem, t != null && t.gemIcon != null ? t.gemIcon : GameIcon("GemPile"), false);
        v.gemIcon.raycastTarget = false;
        var balLbl = PText(bal.transform, "Label", "Your gems", 22, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(balLbl.rectTransform, 64, 0, 140, 4);
        v.gemBalance = PText(bal.transform, "Value", "0", 28, Color.white, TextAlignmentOptions.Right, PFont.Black);
        Stretch(v.gemBalance.rectTransform, 200, 0, 16, 4);

        v.shortfall = PText(p, "Short", "", 24, ParchmentKit.Hex("C07A1A"), TextAlignmentOptions.Center, PFont.Black);
        TopStrip(v.shortfall.rectTransform, 40, 200, 40, 34);

        v.confirm = PUpgradeButton(p, BC, new Vector2(120f, 36f), new Vector2(420f, 100f), out _, out var confirmLabel, out _, out _);
        v.confirmLabel = confirmLabel;
        confirmLabel.text = "Get coins";
        (v.cancel, _) = PButton(p, "Cancel", "Button_Brown", "Not now", 32, BC, new Vector2(-220f, 36f), new Vector2(300f, 100f));

        v.callout = PCallout(root.transform);
        v.callout.gameObject.SetActive(false);
        return root;
    }
}