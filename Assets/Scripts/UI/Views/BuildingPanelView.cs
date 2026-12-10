using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The building upgrade panel. BuildingPanel fills it in.</summary>
public class BuildingPanelView : MonoBehaviour
{
    public Button dim, close;

    [Header("Left: the next look")]
    public RectTransform art;
    public Image artImage, glow;
    public TMP_Text artTag, fromLevel, toLevel;
    public GameObject toBadge, levelArrow;

    [Header("Right: details")]
    public TMP_Text title, levelPill, description, nextHead;
    [Tooltip("The benefit box (its height follows its rows) and the rows inside it.")]
    public RectTransform benefitBox, benefitRows, chips;
    public Image reqBg, reqIcon;
    public TMP_Text reqText, costText, timeText;
    public Button upgrade;
    public TMP_Text upgradeLabel;
    public GameObject buildGroup;
    public TMP_Text buildLabel, buildLeft;
    public UiProgressBar buildBar;
}
