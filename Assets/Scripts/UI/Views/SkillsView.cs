using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Skills screen prefab (Assets/UI/Prefabs/Screens/Skills). SkillsScreen fills it in.</summary>
public class SkillsView : MonoBehaviour
{
    public Button back;
    public TMP_Text count, message;
    [Tooltip("All, Assault, Active, Passive, Command (in that order).")]
    public Button[] filters;
    public ScrollRect gridScroll;
    public RectTransform gridContent;

    [Header("Detail")]
    public GameObject detailRoot, emptyHint;
    public Image detailIcon;
    public TMP_Text detailName, detailInfo, detailEffect, ownerText;
    public Button equip, unequip, upgrade;
    public TMP_Text equipLabel, upgradeLabel;

    [Header("Hero chooser")]
    public GameObject chooser;
    public Button chooserClose, chooserDim;
    public TMP_Text chooserTitle;
    public ScrollRect chooserScroll;
    public RectTransform chooserContent;
}
