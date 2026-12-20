using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One blessing card at the Yagna Altar: icon disc, name, effect, and either its cost + Offer or the time left.</summary>
public class YagnaCardView : MonoBehaviour
{
    public Image edge, background, rim, disc, icon;
    public TMP_Text title, big, text;
    public GameObject offerGroup, activeGroup;
    public TMP_Text[] costs;
    public Button offer;
    public TMP_Text left;
    public UiProgressBar bar;
}
