using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One hero row in the Skills screen's "equip on hero" chooser.</summary>
public class ChooserRowView : MonoBehaviour
{
    public Image face;
    public TMP_Text heroName;
    public GameObject inTeam;
    [Tooltip("Equip slots 2 and 3.")]
    public Button[] slots;
    public TMP_Text[] slotLabels;
    public GameObject[] slotHere;
}
