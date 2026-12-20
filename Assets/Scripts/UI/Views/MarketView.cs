using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kubera's Market (prefab built by Tools > UI > Parchment > Rebuild Market; approved boards "Kubera's Market: Trade /
/// Buy with gems"): Trade and Buy-with-gems tabs. Driven by MarketScreen.
/// </summary>
public class MarketView : MonoBehaviour
{
    public Button back;
    public TMP_Text food, wood, stone, gems;
    public GameObject gemPill;

    [Header("Tabs")]
    public Button[] tabs;
    public Image[] tabImages;
    public TMP_Text[] tabLabels;
    public Sprite tabOn, tabOff;
    public Color tabOnText = new Color(0.29f, 0.21f, 0.15f), tabOffText = Color.white;
    public GameObject tradePage, gemsPage;

    [Header("Trade: the Market card")]
    public TMP_Text levelPill, rate, limit, next;
    public Image picture;

    [Header("Trade: give / get (Food, Wood, Stone each)")]
    public MarketPickView[] gives, gets;
    public TMP_Text haveGive, haveGet, give, get, rateArrow;
    public Image giveIcon, getIcon;
    public Slider amount;
    public Button less, more, max;
    public TMP_Text received, resets;
    [Tooltip("Today's received so far (orange) and this trade's part (green): anchors set by MarketScreen.")]
    public RectTransform usedFill, addFill;
    public Button trade;
    public Image tradeImage;
    public Sprite goldSprite, disabledSprite;

    [Header("Buy with gems: a column per resource, three packs each")]
    public MarketColumnView[] columns;

    [Header("Look")]
    public Sprite[] resourceIcons, packIcons;
    public Color pickOn = Color.white, pickOff = Color.white, pickEdgeOn = Color.white, pickEdgeOff = Color.white;

    public CalloutView callout;
}
