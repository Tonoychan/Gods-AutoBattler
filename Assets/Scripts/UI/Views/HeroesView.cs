using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// References into Assets/UI/Prefabs/Screens/Heroes.prefab, filled in by HeroesScreen. Two pages: the roster (a grid
/// of rarity cards with filters, Lineup and Summon buttons) and the details page of the hero you tapped.
/// </summary>
public class HeroesView : MonoBehaviour
{
    [Header("Roster page")]
    public Button back;
    [Tooltip("Text of the callout bubble.")] public TMP_Text message;
    [Tooltip("Callout bubble shown next to the button that caused the message.")] public RectTransform callout;
    [Tooltip("The callout's pointer (points down at the button; flipped when the bubble sits below).")] public RectTransform calloutTail;
    public TMP_Text count;
    [Tooltip("Filter chips: All, Owned, In team, Locked.")] public Button[] filters;
    public Button sort;
    public TMP_Text sortLabel;
    public ScrollRect rosterScroll;
    public RectTransform rosterContent;
    public Button lineup;
    public Button summon;

    [Header("Details page")]
    public GameObject details;
    public Button detailsBack;
    public Button prev;
    public Button next;
    public Image stageFrame;
    public Image hero;
    public TMP_Text heroName;
    public TMP_Text rarity;
    [Tooltip("Role, attack style and damage type.")] public RoleBadgeView role;
    public RectTransform stars;
    public GameObject lockedBanner;
    public TMP_Text lockedText;

    [Header("Details")]
    public TMP_Text level;
    public TMP_Text exp;
    public UiProgressBar expBar;
    public RectTransform statsGrid;
    public RectTransform skillsList;
    public TMP_Text shardLabel;
    public UiProgressBar shardBar;
    public TMP_Text shardText;
    public Button starUp;
    public TMP_Text starUpLabel;

    [Header("Art")]
    [Tooltip("Card / stage frames by rarity, Common to Mythic.")] public Sprite[] rarityFrames;
    public Sprite chipOn;
    public Sprite chipOff;
    public Sprite buttonOn;
    public Sprite buttonOff;
    public Sprite star;
    public Sprite starOff;
}
