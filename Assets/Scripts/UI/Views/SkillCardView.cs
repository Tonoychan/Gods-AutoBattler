using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One skill tile in the Skills grid: the icon fills the top, the name sits under it.</summary>
public class SkillCardView : MonoBehaviour
{
    public Button button;
    public Image background, icon;
    public TMP_Text skillName;
    [Tooltip("The type chip on the icon's top-left corner.")] public Image typeChip;
    public TMP_Text type;
    [Tooltip("Level (owned) or shards / Locked (not summoned).")] public TMP_Text sub;
    [Tooltip("Face of the hero carrying it (bottom-right of the icon).")] public AvatarIconView owner;
    public GameObject locked;
    [Tooltip("Green arrow: can upgrade now (shards and coins in hand).")] public GameObject upBadge;
    public GameObject selection;
}
