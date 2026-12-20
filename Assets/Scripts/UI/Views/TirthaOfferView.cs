using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One pilgrimage card in Tirtha Hall: open (Choose heroes), on the road (bar and time) or returned (Claim).</summary>
public class TirthaOfferView : MonoBehaviour
{
    public Image edge, background;
    public TMP_Text title, hours;
    public GameObject chip;
    public TMP_Text chipText;
    public GameObject[] faces;
    public Image[] faceFrames, faceImages;
    public TMP_Text status;
    public GameObject[] rewards;
    public Image[] rewardIcons;
    public TMP_Text[] rewardAmounts;
    public Button choose, claim;
    public GameObject barRow;
    public UiProgressBar bar;
    public TMP_Text left;
}
