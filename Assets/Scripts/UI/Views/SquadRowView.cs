using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One World Map squad in the HUD's Squads panel: name, heroes, power, what it is doing, Edit and March.</summary>
public class SquadRowView : MonoBehaviour
{
    public TMP_Text title, power, status;
    public AvatarIconView[] faces;
    public Button edit, march;
    public TMP_Text marchLabel;
    [Tooltip("Covers the row while the march slot is locked.")]
    public GameObject locked;
    public TMP_Text lockedText;
}
