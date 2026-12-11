using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One limited bundle card on the Deals > Bundles page.</summary>
public class DealBundleView : MonoBehaviour
{
    public Image background, edge, art;
    public TMP_Text kicker, title, timer, limit, value;
    public Image[] lineIcons;
    public TMP_Text[] lineTexts;
    public Button buy;
    public TMP_Text buyLabel;
    public Image buyImage;
}
