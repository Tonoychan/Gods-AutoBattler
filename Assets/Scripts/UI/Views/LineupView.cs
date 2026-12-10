using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Lineup scene screen. LineupController fills it in.</summary>
public class LineupView : MonoBehaviour
{
    public Button back;
    public TMP_Text count, toast;

    [Tooltip("The 4x4 formation cells are placed here.")]
    public RectTransform grid;

    [Header("Details")]
    public Image detailsPortrait;
    public TMP_Text detailsTitle, detailsBody;
    public GameObject slotsRoot;
    public Button[] slotButtons;
    public Image[] slotIcons;
    public TMP_Text[] slotLabels;
    public Button[] slotClear;
    public Button remove;

    [Header("Roster")]
    public RectTransform rosterContent;
    public GameObject rosterEmpty;
}
