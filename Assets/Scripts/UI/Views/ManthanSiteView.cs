using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A place on the Samudra Manthan battlefield: a base, building, temple or depot. SamudraManthanScreen fills it in.</summary>
public class ManthanSiteView : MonoBehaviour
{
    public Button button;
    public Image land, art, labelBack;
    public TMP_Text label, sub;
    [Tooltip("Shown while its card is open.")] public GameObject ring;
}
