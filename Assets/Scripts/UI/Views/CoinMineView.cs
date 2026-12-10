using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Coin Mine screen: rate, how full it is, COLLECT.</summary>
public class CoinMineView : BuildingWindowView
{
    public TMP_Text rate, stored, fullIn;
    public UiProgressBar bar;
    public Button collect;
    public TMP_Text collectLabel;
}
