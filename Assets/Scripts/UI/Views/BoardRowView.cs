using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One line of an event's leaderboard: rank, name, points.</summary>
public class BoardRowView : MonoBehaviour
{
    public Image back;
    public TMP_Text rank, title, score;
    public Color normal = Color.white, mine = Color.white;
    [Tooltip("Rank text: 1st, 2nd, 3rd, others.")] public Color[] rankColors;

    public void Show(int place, string who, long points, bool me, string text = null, string you = "You")
    {
        back.color = me ? mine : normal;
        rank.text = place > 0 ? "#" + place : "–";
        rank.color = rankColors[Mathf.Clamp(place - 1, 0, rankColors.Length - 1)];
        if (place <= 0) rank.color = rankColors[rankColors.Length - 1];
        title.text = me ? you : who;
        score.text = string.IsNullOrEmpty(text) ? points.ToString("N0") : text;
    }
}
