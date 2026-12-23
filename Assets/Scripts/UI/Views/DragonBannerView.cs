using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Dragon Feast on the World Map HUD: how long the dragon stays, the attacks left, and a button that goes to it. Built with the HUD
/// (HyperCasualKit.DragonFeast.cs).</summary>
public class DragonBannerView : MonoBehaviour
{
    public TMP_Text title, clock, left;
    public Button go;

    public void Show(WorldServer.DragonWire w)
    {
        title.text = w.on ? $"{w.name} is here!" : $"{w.name} is coming";
        clock.text = w.on ? $"Flies away in {Siege.Until(w.endsUtc)}" : $"Lands in {Siege.Until(w.startsUtc)}";
        left.text = $"{w.left} of {w.attacks} attacks left" + (w.best > 0 ? $", your best: {w.best:N0}" : "");
        go.gameObject.SetActive(w.on);
    }
}
