using UnityEngine;
using UnityEngine.UI;

/// <summary>"Your team": the campaign lineup's faces and a Change button, on the screens that fight with it.</summary>
public class TeamStripView : MonoBehaviour
{
    public AvatarIconView[] faces;
    public Button change;

    public static PlayerLineup Lineup()
    {
        var lineup = PlayerLineup.Load();
        return lineup.entries.Count > 0 ? lineup : PlayerLineup.Default();
    }

    public void Show()
    {
        var team = Lineup().entries;
        for (int i = 0; i < faces.Length; i++)
        {
            faces[i].gameObject.SetActive(i < team.Count);
            if (i < team.Count) faces[i].Show(GameCatalog.Instance.Hero(team[i].hero));
        }
    }
}
