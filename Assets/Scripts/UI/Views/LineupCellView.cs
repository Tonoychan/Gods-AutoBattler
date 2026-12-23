using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One cell of the Lineup formation grid: its name (A1..D4), and the placed hero's face and name.</summary>
public class LineupCellView : MonoBehaviour
{
    public Button button;
    public Image background;
    public AvatarIconView avatar;
    public RoleBadgeView role;
    [Tooltip("Level and stars over the face.")] public FaceRankView rank;
    [Tooltip("Over the face: the hero is training, on a pilgrimage or in another squad.")]
    public GameObject dutyTag;
    public TMP_Text dutyText;
    public TMP_Text heroName, cellLabel;
}
