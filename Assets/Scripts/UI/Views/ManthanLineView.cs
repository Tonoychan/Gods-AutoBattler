using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A line of the fight chat; place: the coordinates somebody shared, a tap goes there.</summary>
public class ManthanLineView : MonoBehaviour
{
    public Image back;
    public AvatarIconView face;
    public TMP_Text who, time, text, placeText;
    public Button place;
}
