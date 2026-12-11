using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Skills screen prefab (Assets/UI/Prefabs/Screens/Skills), parchment look: header with type filter chips, a grid
/// of skill tiles on the left, the picked skill's details on the right, and the "equip on hero" chooser popup.
/// Built by Tools > UI > Parchment > Rebuild Skills Screen; SkillsScreen fills it in.
/// </summary>
public class SkillsView : MonoBehaviour
{
    public Button back;
    public TMP_Text count;
    [Tooltip("All, Assault, Active, Passive, Command (in that order).")]
    public Button[] filters;
    public Image[] filterImages;
    public TMP_Text[] filterLabels;
    public Sprite chipOn, chipOff;
    public ScrollRect gridScroll;
    public RectTransform gridContent;

    [Header("Detail")]
    public GameObject detailRoot, emptyHint;
    public Image detailIcon;
    public TMP_Text detailName;
    public Image typeChip;
    public TMP_Text typeText, trigger;
    public TMP_Text levelText, bonusText;
    public UiProgressBar levelBar;
    public TMP_Text detailEffect;
    public AvatarIconView ownerFace;
    public GameObject ownerNone;
    public TMP_Text ownerText;
    public Button equip, unequip, upgrade;
    public TMP_Text equipLabel, upgradeLabel;
    public GameObject upgradeCoin;
    public Image upgradeImage;
    public Sprite upgradeOn, upgradeOff;

    [Header("Hero chooser")]
    public GameObject chooser;
    public Button chooserClose;
    public TMP_Text chooserTitle;
    public ScrollRect chooserScroll;
    public RectTransform chooserContent;

    [Header("Messages")]
    public CalloutView callout;
}
