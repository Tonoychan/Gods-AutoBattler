using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Academy research screen (parchment). ResearchScreen lays the tree out inside <see cref="treeContent"/> and fills the details.</summary>
public class ResearchView : MonoBehaviour
{
    public Button back;
    public TMP_Text subtitle, coins, slotText, food, wood, stone;
    public ScrollRect treeScroll;
    public RectTransform treeContent;
    [Tooltip("Hidden templates for each Academy row's name and its note (copied once per row).")]
    public TMP_Text rowLabelTemplate, rowSubTemplate;
    [Header("Details")]
    public Image iconBg, icon, tagBg;
    public TMP_Text researchName, what, tagText, stat, now, next, nextHead, time;
    [Tooltip("One pip per level (pooled: the screen adds more when a research has more levels).")]
    public RectTransform pips;
    public Image pipTemplate;
    [Tooltip("Requirement rows (pooled), each an icon and a text.")]
    public RectTransform requirements;
    public ReqRowView reqTemplate;
    [Tooltip("Gold Research button with its coin cost; grey face when it can't start.")]
    public Button research;
    public Image researchImage;
    public TMP_Text researchLabel, cost;
    public GameObject costRow;
    [Tooltip("Food / Wood / Stone chips in the cost row.")] public ResourceCostView costChips;
    public Sprite researchSprite, disabledSprite;
    public GameObject busy;
    public TMP_Text busyLabel, busyLeft;
    public UiProgressBar busyBar;
    public CalloutView callout;
    [Header("Tabs (Combat, Development, Technical)")]
    public Button[] tabs;
    public Image[] tabBgs, tabIcons;
    public TMP_Text[] tabLabels, tabCounts;
    [Tooltip("Strip over the tree with each line's name and total; the screen copies the hidden templates.")]
    public RectTransform laneHeader;
    public TMP_Text laneNameTemplate, laneTotalTemplate;
    [Tooltip("Arrow at the tree's right edge, moved to the picked research's row.")]
    public RectTransform selectedPointer;
    [Tooltip("The painted research icons (Assets/UI/Icons/Game/Research_*).")]
    public Sprite[] icons;
    [Tooltip("Finishes the running research for gems.")]
    public Button speedUp;
    public TMP_Text speedUpText;
}
