using TMPro;
using UnityEngine;

/// <summary>
/// The game's UI look (sprites and fonts). Screens that still build their UI in code read it through UiKit; the
/// prefab kit (Assets/UI/Prefabs/Kit) is built from the same sprites by Tools > UI > Build Kit Prefabs.
/// </summary>
[CreateAssetMenu(fileName = "UiTheme", menuName = "Heroes/UI Theme")]
public class UiTheme : ScriptableObject
{
    public const string ResourcePath = "UiTheme";

    [Header("Panels and main buttons (used by code-built screens)")]
    public Sprite panelSprite;
    [Tooltip("Secondary button.")] public Sprite violetSprite;
    [Tooltip("Primary / call-to-action button.")] public Sprite orangeSprite;
    [Tooltip("Confirm / positive button.")] public Sprite greenSprite;

    [Header("More buttons")]
    public Sprite blueSprite;
    public Sprite yellowSprite, redSprite, greySprite;

    [Header("Surfaces")]
    [Tooltip("Light panel for cards on top of a panel.")] public Sprite softPanelSprite;
    [Tooltip("List row / small card.")] public Sprite rowSprite;
    [Tooltip("Square slot behind an icon or face.")] public Sprite slotSprite;
    [Tooltip("Pill behind a counter (coins, profile).")] public Sprite pillSprite;
    public Sprite barSprite, barFillSprite;

    [Header("Icons")]
    public Sprite coinIcon;
    public Sprite gemIcon;
    [Tooltip("Town resources (placeholders drawn by HyperCasualKit until the art arrives).")]
    public Sprite foodIcon, woodIcon, stoneIcon;
    public Sprite eventTokenIcon, laurelIcon;
    [Tooltip("Moksha Patam's dice (a reward the token shop sells)")]
    public Sprite diceIcon;
    [Tooltip("The Speech Bubble pack's rounded bubble, fill and outline (9-sliced): the YOU tags (YouTag)")]
    public Sprite bubbleFill, bubbleOutline;
    [Tooltip("Ready bubbles over the Gurukul (training done) and Tirtha Hall (pilgrims back).")]
    public Sprite trainingIcon, pilgrimageIcon;

    public Sprite ResourceIcon(SaveSync.Currency c) => c switch
    {
        SaveSync.Currency.Food => foodIcon, SaveSync.Currency.Wood => woodIcon, SaveSync.Currency.Stone => stoneIcon,
        SaveSync.Currency.Gems => gemIcon, _ => coinIcon,
    };
    [Tooltip("As HeroRole: Attacker, Tank, Healer, Support.")] public Sprite[] roleIcons;
    public Sprite settingsIcon, storeIcon, backIcon, closeIcon, lockIcon, starIcon, infoIcon;

    [Header("Fonts")]
    public TMP_FontAsset titleFont;
    public TMP_FontAsset bodyFont;
    public Material titleMaterial, bodyMaterial;

    [Header("Town map labels (parchment look)")]
    [Tooltip("Font of the building names, level plaques and build timers on the town map.")] public TMP_FontAsset labelFont;
    [Tooltip("Outlined material for labelFont.")] public Material labelMaterial;
    [Tooltip("Plate behind a building's name.")] public Sprite labelPlate;
    [Tooltip("Solid dark pill behind the Town's short messages: they also show over open panels.")] public Sprite messagePill;

    static UiTheme instance;
    public static UiTheme Instance => instance != null ? instance : instance = Resources.Load<UiTheme>(ResourcePath);
}
