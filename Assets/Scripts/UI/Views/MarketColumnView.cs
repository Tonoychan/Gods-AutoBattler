using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One resource's column on Kubera's Market "Buy with gems" tab: its pack picture and three gem packs.</summary>
public class MarketColumnView : MonoBehaviour
{
    public Image pack;
    public TMP_Text title, own;
    public Image[] rowIcons;
    public TMP_Text[] amounts, prices;
    public Button[] buys;
}
