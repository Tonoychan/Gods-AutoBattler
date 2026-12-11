using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Gem refill popup (parchment). Built by HyperCasualKit.MakeCurrencyRefill.</summary>
public class CurrencyRefillView : MonoBehaviour
{
    public Button dim, close, cancel, confirm;
    public TMP_Text title, body, confirmLabel, shortfall, gemBalance;
    public Image gemIcon;
    public CalloutView callout;
}