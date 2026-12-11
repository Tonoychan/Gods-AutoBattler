using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The skill chooser for an equip slot (Heroes / Lineup), parchment look. Built by HyperCasualKit.MakeSkillPicker.</summary>
public class SkillPickerView : MonoBehaviour
{
    [Tooltip("Null in the parchment popup: only the X closes it.")] public Button dim;
    public Button close;
    public TMP_Text title, subtitle;
    [Tooltip("All, Assault, Active, Passive, Command (in that order).")]
    public Button[] tabs;
    public Image[] tabImages;
    public TMP_Text[] tabLabels;
    public Sprite chipOn, chipOff;
    public ScrollRect listScroll;
    public RectTransform listContent;
    public GameObject detailRoot, emptyHint;
    public Image detailIcon, typeChip;
    public TMP_Text detailName, typeText, trigger, detailDesc, detailHow, detailOwner;
    public Button equip, remove;
    public TMP_Text equipLabel;
}
