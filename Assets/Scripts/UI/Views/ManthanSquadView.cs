using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A squad marching over the Samudra Manthan battlefield, with its dotted way. SamudraManthanScreen moves it.</summary>
public class ManthanSquadView : MonoBehaviour
{
    public Button button;
    public Image ring;
    public AvatarIconView face;
    public TMP_Text who;
    public GameObject pot;
    [Tooltip("Lies under the places, not in this object.")] public Image way;
}
