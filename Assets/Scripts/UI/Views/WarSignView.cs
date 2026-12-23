using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A player who signed up for the kingdom war's battle, for the King to pick: a tap goes from fighter to substitute to nothing.</summary>
public class WarSignView : MonoBehaviour
{
    public Button tap;
    public Image back, mark;
    public AvatarIconView face;
    public TMP_Text who, power, role;
    public Color none, fighter, substitute;

    public void Show(WorldServer.WarSign s, int pick)
    {
        back.color = pick == 1 ? fighter : pick == 2 ? substitute : none;
        face.Show(GameCatalog.Instance != null ? GameCatalog.Instance.Hero(s.avatar) : null, true, string.IsNullOrEmpty(s.name) ? "?" : s.name.Substring(0, 1));
        who.text = s.name;
        power.text = $"{s.power:N0} power" + (string.IsNullOrEmpty(s.tag) ? "" : $", {s.tag}");
        role.text = pick == 1 ? "Fights" : pick == 2 ? "Substitute" : "";
        mark.gameObject.SetActive(pick > 0);
    }
}
