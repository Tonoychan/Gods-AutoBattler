using TMPro;
using UnityEngine;

/// <summary>The Asura Invasion on the World Map HUD: a banner with the camps cleared and the clock, and the alliance's best at the side.
/// Built with the HUD (HyperCasualKit.AsuraInvasion.cs).</summary>
public class InvasionBannerView : MonoBehaviour
{
    public TMP_Text title, clock;
    public UiProgressBar bar;
    public GameObject topBox;
    public GameObject[] rows;
    public AvatarIconView[] faces;
    public TMP_Text[] names, scores;

    /// <summary>left: until it starts, until the Demon Lord's time, or until the end.</summary>
    public void Show(WorldServer.InvasionWire w, string left, bool lord)
    {
        bool on = !string.IsNullOrEmpty(w.endsUtc);
        bar.gameObject.SetActive(on);
        title.text = !on ? "Asura Invasion" : w.lordBeaten ? "The Demon Lord is beaten!" : lord ? "The Demon Lord is here!" : w.late ? $"{w.cleared} camps cleared" : $"{Mathf.Min(w.cleared, w.needed)} of {w.needed} camps cleared";
        int more = w.needed - w.cleared;
        clock.text = !on ? $"Starts in {left}" : w.late ? $"Ends in {left}" : more > 0 ? $"Demon Lord: {more} more in {left}" : $"Demon Lord in {left}";
        if (on) bar.Value = Mathf.Clamp01(w.cleared / (float)Mathf.Max(1, w.needed));
        var top = on && w.top != null ? w.top : new WorldServer.InvasionTopWire[0];
        topBox.SetActive(top.Length > 0);
        var box = (RectTransform)topBox.transform;
        box.sizeDelta = new Vector2(box.sizeDelta.x, 64f + 62f * Mathf.Min(top.Length, rows.Length));
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i].SetActive(i < top.Length);
            if (i >= top.Length) continue;
            faces[i].Show(GameCatalog.Instance != null ? GameCatalog.Instance.Hero(top[i].hero) : null);
            names[i].text = top[i].me ? "You" : top[i].name;
            scores[i].text = top[i].score.ToString("N0");
        }
    }
}
