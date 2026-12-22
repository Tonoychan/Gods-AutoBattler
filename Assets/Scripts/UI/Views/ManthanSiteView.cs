using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Something that stands on the Samudra Manthan battlefield: a castle, a temple or an Amrit pot. SamudraManthanScreen fills it in.</summary>
public class ManthanSiteView : MonoBehaviour
{
    public Button button;
    public Image art, labelBack;
    public TMP_Text label, sub;
    [Tooltip("Shown while its card is open.")] public GameObject ring;
    [Tooltip("A temple's shield until it opens.")] public GameObject shield;
    public TMP_Text opens;
    [Tooltip("The names, hidden when the map is far away.")] public CanvasGroup names;
}
