using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tirtha Hall (prefab built by Tools > UI > Parchment > Rebuild Tirtha Hall; approved boards "Tirtha Hall:
/// pilgrimages" and "Tirtha Hall: choose heroes"): the list of pilgrimages and the choose-heroes page.
/// Driven by TirthaScreen.
/// </summary>
public class TirthaView : MonoBehaviour
{
    public Button back;
    public TMP_Text title, food, wood, stone;

    [Header("List page")]
    public GameObject listPage;
    public TMP_Text levelPill, perDay, newList, next;
    public Image picture;
    [Tooltip("The offers' grid (2 columns; TirthaScreen sizes the rows).")] public GridLayoutGroup offerGrid;
    public TirthaOfferView[] offers;

    [Header("Send page")]
    public GameObject sendPage;
    public TMP_Text travel, hint;
    public GameObject[] slots;
    public Image[] slotEdges, slotBacks, slotFrames, slotFaces;
    public GameObject[] slotPlus, slotHeroes;
    public Button[] slotButtons;
    public TMP_Text[] slotWho;
    public GameObject[] sendRewards;
    public Image[] sendRewardIcons;
    public TMP_Text[] sendRewardAmounts;
    public Button send;
    public Image sendImage;
    [Tooltip("Hero tiles (HeroTile prefab) go here at runtime.")] public RectTransform grid;

    [Header("Look")]
    public Sprite goldSprite, disabledSprite, coinIcon, shardIcon;
    public Color cardColor = Color.white, readyBack = Color.white, readyEdge = Color.white, edgeColor = Color.white;
    public Color slotOn = Color.white, slotOnEdge = Color.white, slotEmpty = Color.white, slotEmptyEdge = Color.white, slotFullEdge = Color.white;
    public Color greenInk = Color.green, mutedInk = Color.gray;

    public CalloutView callout;
}
