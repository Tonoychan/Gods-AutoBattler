using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One member in the Barbarian Siege: still standing, or the wave they fell at.</summary>
public class SiegeMemberView : MonoBehaviour
{
    public Image back;
    public AvatarIconView face;
    public CanvasGroup faceFade;
    public TMP_Text who, state, held;
    public Color standing, me, fallen, good, bad;

    public void Show(WorldServer.SiegeMemberWire m)
    {
        back.color = m.fallen ? fallen : m.me ? me : standing;
        face.Show(GameCatalog.Instance != null ? GameCatalog.Instance.Hero(m.hero) : null);
        faceFade.alpha = m.fallen ? 0.45f : 1f;
        who.text = m.me ? "You" : m.name;
        state.text = m.fallen ? $"Fell at wave {m.held + 1}" : "Still standing";
        state.color = m.fallen ? bad : good;
        held.text = m.held.ToString();
    }
}
