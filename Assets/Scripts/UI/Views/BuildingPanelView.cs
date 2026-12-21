using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The building upgrade panel (parchment popup). BuildingPanel fills it in.</summary>
public class BuildingPanelView : MonoBehaviour
{
    [Tooltip("Null in the parchment popup: only the X closes it.")] public Button dim;
    public Button close;
    [Header("Left: the next look")]
    public RectTransform art;
    public Image artImage, glow;
    public TMP_Text artTag, fromLevel, toLevel;
    public GameObject toBadge, levelArrow;
    [Header("Right: details")]
    public TMP_Text title, levelPill, description, nextHead;
    [Tooltip("The benefit box (its height follows its rows) and the rows inside it (pooled).")]
    public RectTransform benefitBox, benefitRows, chips;
    public Image reqIcon;
    public TMP_Text reqText, timeText;
    [Tooltip("\"Workshop -14%\" at the time chip's right end (empty without a Workshop cut).")] public TMP_Text timeTag;
    [Tooltip("Gold Upgrade button with its coin cost.")] public Button upgrade;
    public Image upgradeImage;
    public TMP_Text upgradeLabel, costText;
    public GameObject costRow;
    [Tooltip("Food / Wood / Stone chips in the cost row.")] public ResourceCostView costChips;
    public Sprite upgradeSprite, disabledSprite;
    public GameObject buildGroup;
    public TMP_Text buildLabel, buildLeft;
    public UiProgressBar buildBar;
    [Tooltip("Finishes the build now for gems, right of the bar.")] public Button speedUp;
    public TMP_Text speedUpText;
    public CalloutView callout;
}
