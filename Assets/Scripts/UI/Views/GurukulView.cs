using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Gurukul (prefab built by Tools > UI > Parchment > Rebuild Gurukul; approved boards "Gurukul: training slots" and
/// "Gurukul: choose a hero and time"): the slots page and the Train-a-hero page. Driven by GurukulScreen.
/// </summary>
public class GurukulView : MonoBehaviour
{
    public Button back;
    public TMP_Text title, food, wood, stone;

    [Header("Slots page")]
    public GameObject slotsPage;
    public TMP_Text levelPill, slotCount, bonus, next;
    public Image picture;
    public GurukulSlotView[] slots;

    [Header("Train page")]
    public GameObject pickPage;
    [Tooltip("Hero tiles (HeroTile prefab) go here at runtime.")] public RectTransform grid;
    public Image selFrame, selFace;
    public TMP_Text selName, selCap, selLevel, selXp, cost;
    public RectTransform barNow, barAdd;
    public Button[] times;
    public Image[] timeEdges, timeBacks;
    public Button start;
    public Image startImage;

    [Header("Look")]
    public Sprite goldSprite, tealSprite, disabledSprite;
    public Color pickOn = Color.white, pickOff = Color.white, pickEdgeOn = Color.white, pickEdgeOff = Color.white;
    public Color cardColor = Color.white, readyBack = Color.white, readyEdge = Color.white, lockedBack = Color.white;
    public Color inkColor = Color.black, mutedInk = Color.gray, greenInk = Color.green, badInk = Color.red;
    public Sprite goldFill, greenFill;

    public CalloutView callout;
}
