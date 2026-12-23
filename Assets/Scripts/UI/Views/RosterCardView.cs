using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One owned hero in the Lineup roster strip, with the cell it stands on (if placed).</summary>
public class RosterCardView : MonoBehaviour
{
    public Button button;
    public Image background;
    public AvatarIconView avatar;
    public RoleBadgeView role;
    [Tooltip("Level and stars over the face.")] public FaceRankView rank;
    [Tooltip("Over the face: the hero is training, on a pilgrimage or in another squad.")]
    public GameObject dutyTag;
    public TMP_Text dutyText;
    public TMP_Text heroName;
    public GameObject cellTag;
    public TMP_Text cellText;
}
