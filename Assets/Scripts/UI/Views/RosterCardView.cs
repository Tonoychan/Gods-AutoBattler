using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One owned hero in the Lineup roster strip, with the cell it stands on (if placed).</summary>
public class RosterCardView : MonoBehaviour
{
    public Button button;
    public Image background;
    public AvatarIconView avatar;
    public TMP_Text heroName;
    public GameObject cellTag;
    public TMP_Text cellText;
}
