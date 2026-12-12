using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One defence slot in the HUD's Neutral-Building panel: who set it, its power, beaten or not, and Remove.</summary>
public class BuildingRowView : MonoBehaviour
{
    public Image back;
    public TMP_Text title, power, status;
    public Button remove;
}
