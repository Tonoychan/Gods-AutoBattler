using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One hero row in the Skills screen's "equip on hero" chooser: face, name, and the hero's two equip slots.</summary>
public class ChooserRowView : MonoBehaviour
{
    public AvatarIconView face;
    public TMP_Text heroName;
    public GameObject inTeam;
    [Tooltip("Equip slots 2 and 3.")]
    public Button[] slots;
    public Image[] slotImages;
    public Image[] slotIcons;
    public TMP_Text[] slotLabels;
    public GameObject[] slotHere;
    public Sprite slotEmpty, slotUsed, slotThis;
}
