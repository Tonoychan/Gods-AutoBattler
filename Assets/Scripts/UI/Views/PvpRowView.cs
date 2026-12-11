using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One leaderboard row (Arena ranking, Ranked ladder): rank, face, name, then up to three numbers.</summary>
public class PvpRowView : MonoBehaviour
{
    public Image background;
    public TMP_Text rank;
    public AvatarIconView face;
    public TMP_Text title;
    [Tooltip("Ladder only: power and wins columns.")] public TMP_Text power, wins;
    public TMP_Text value;
}
