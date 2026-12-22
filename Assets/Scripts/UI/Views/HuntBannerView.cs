using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Treasure Hunt on the World Map HUD: the time left, today's digs, the sites left, and a button that goes to the next one.
/// Built with the HUD (HyperCasualKit.TreasureHunt.cs).</summary>
public class HuntBannerView : MonoBehaviour
{
    public TMP_Text title, timer, sites, left;
    [Tooltip("One a dig: full = still to use.")] public Image[] digs;
    public Color digFull, digUsed;
    public Button next;

    public void Show(WorldServer.HuntWire w, UnityEngine.Events.UnityAction goNext)
    {
        DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);
        title.text = w.name;
        timer.text = LiveEvents.Left(Utc(w.endsUtc));
        sites.text = $"{w.left} site{(w.left == 1 ? "" : "s")} left" + (string.IsNullOrEmpty(w.nextUtc) ? "" : $", {w.nextSites} new ones in {LiveEvents.Left(Utc(w.nextUtc))}");
        int have = Mathf.Max(0, w.perDay - w.used);
        left.text = $"{have} left";
        for (int i = 0; i < digs.Length; i++)
        {
            digs[i].gameObject.SetActive(i < w.perDay);
            digs[i].color = i < have ? digFull : digUsed;
        }
        next.onClick.RemoveAllListeners();
        next.onClick.AddListener(goNext);
    }
}
