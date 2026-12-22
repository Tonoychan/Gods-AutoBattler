using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A player in a Samudra Manthan list: who joined a battle, or the leaderboard on the battlefield (with rank, side and a tap).</summary>
public class ManthanMemberView : MonoBehaviour
{
    public AvatarIconView face;
    public TMP_Text who, power, rank;
    public Image back, edge;
    public Button button;
}
