using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Store screen (prefab built by Tools > UI > Parchment > Rebuild Store): Gems / Coins tabs, six pack cards
/// reused by both tabs, the test-price note and Restore purchases. Driven by StoreScreen.
/// </summary>
public class StoreView : MonoBehaviour
{
    public Button back;
    public TMP_Text coins, gems;

    [Header("Tabs")]
    public Button[] tabs;
    public Image[] tabImages;
    public TMP_Text[] tabLabels;
    public Sprite tabOn, tabOff;
    public Color tabOnText = new Color(0.29f, 0.21f, 0.15f), tabOffText = Color.white;

    public TMP_Text heading, subtitle;
    public StorePackView[] packs;
    public Button restore;

    [Header("Look")]
    public Sprite coinIcon, gemIcon;
    [Tooltip("Resources tab pictures: Food, Wood, Stone, bundle, builder (StorePack.icon).")] public Sprite[] resourceIcons;
    public Color cardColor = Color.white, bestColor = Color.white, edgeColor = Color.white, bestEdgeColor = Color.white;
    public Color firstInk = Color.red, extraInk = Color.green;

    public CalloutView callout;
}
