using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Barbarian Siege on the World Map HUD: the wave, the clock to the next one, who still stands. Built with the HUD
/// (HyperCasualKit.BarbarianSiege.cs).</summary>
public class SiegeBannerView : MonoBehaviour
{
    public TMP_Text title, clock, left, right;
    public UiProgressBar bar;
    public Button who, defence;

    public void Show(WorldServer.SiegeWire w)
    {
        bool on = w.on, camp = Siege.Stands;
        bar.gameObject.SetActive(camp);
        who.gameObject.SetActive(camp);
        defence.gameObject.SetActive(camp && !w.fallen);
        title.text = !camp ? "Barbarian Siege" : on ? $"Wave {w.wave} of {w.waves}" : "The barbarians are here!";
        clock.text = !camp ? $"Starts in {Siege.Until(w.startsUtc)}" : w.wave >= w.waves ? "The last wave" : $"{(on ? "Next wave" : "First wave")} {Siege.Until(w.nextUtc)}";
        left.text = !camp ? "" : $"{w.standing} of {w.members.Length} still stand{(w.standing == 1 ? "s" : "")}";
        right.text = !on ? "" : w.fallen ? $"You fell at wave {w.held + 1}" : w.inIt ? $"You held {w.held}" : "";
        if (camp) bar.Value = w.wave / (float)Mathf.Max(1, w.waves);
    }
}
