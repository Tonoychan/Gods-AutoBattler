using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The full-screen skill chooser for an equip slot.</summary>
public class SkillPickerView : MonoBehaviour
{
    public Button dim, close;
    public TMP_Text title, subtitle;
    [Tooltip("All, Assault, Active, Passive, Command (in that order).")]
    public Button[] tabs;
    public ScrollRect listScroll;
    public RectTransform listContent;
    public GameObject detailRoot, emptyHint;
    public Image detailIcon;
    public TMP_Text detailName, detailType, detailDesc, detailHow, detailOwner;
    public Button equip, remove;
    public TMP_Text equipLabel;
}
