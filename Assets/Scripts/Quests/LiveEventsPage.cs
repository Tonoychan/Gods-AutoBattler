using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Fills the Live tab from <see cref="LiveEvents"/>. Cards are kept and refilled, never remade.</summary>
public class LiveEventsPage
{
    readonly LiveEventsView v;
    readonly CalloutView callout;
    readonly List<EventCardView> rows = new List<EventCardView>();
    readonly Dictionary<EventCardView, LiveEvent> shown = new Dictionary<EventCardView, LiveEvent>();

    /// <summary>Opens a card's event; null = as its <see cref="EventLook.open"/> says (in the Town, which has the screens).</summary>
    public System.Action<LiveEvent> OpenEvent;

    public LiveEventsPage(LiveEventsView view, CalloutView callout)
    {
        v = view;
        this.callout = callout;
        v.rowTemplate.gameObject.SetActive(false);
        Wire(v.headline);
    }

    void Wire(EventCardView c) => c.open.onClick.AddListener(() =>
    {
        if (!shown.TryGetValue(c, out var e)) return;
        if (e.Locked) callout.Say($"{e.name} opens at Town Hall {e.townHall}.", (RectTransform)c.open.transform);
        else if (!e.Active) callout.Say($"{e.name} starts in {LiveEvents.Left(e.start)}.", (RectTransform)c.open.transform);
        else if (e.Look.open == null) callout.Say($"{e.name} is coming soon.", (RectTransform)c.open.transform);
        else (OpenEvent ?? e.Look.open)(e);
    });

    public void Refresh()
    {
        var list = LiveEvents.List.OrderBy(e => e.Locked ? 1 + e.townHall : e.Active ? 0 : 1).ThenBy(e => e.start).ToList();
        var head = list.FirstOrDefault(e => e.Look.headline && !e.Locked) ?? list.FirstOrDefault();
        v.headline.gameObject.SetActive(head != null);
        v.empty.gameObject.SetActive(head == null);
        v.empty.text = LiveEvents.Loaded ? "No events right now.\nNew ones start soon." : "Events need a connection to the server.";
        shown.Clear();
        if (head != null) Fill(v.headline, head);
        var others = list.Where(e => e != head).ToList();
        while (rows.Count < others.Count)
        {
            var r = Object.Instantiate(v.rowTemplate, v.rows, false);
            Wire(r);
            rows.Add(r);
        }
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].gameObject.SetActive(i < others.Count);
            if (i < others.Count) Fill(rows[i], others[i]);
        }
        Tick();
    }

    void Fill(EventCardView c, LiveEvent e)
    {
        shown[c] = e;
        var look = e.Look;
        var hero = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(e.hero.Length > 0 ? e.hero : look.hero) : null;
        c.tint.color = look.color;
        c.art.sprite = hero != null ? HeroMenuArt.Portrait(hero) : null;
        c.art.enabled = c.art.sprite != null;
        c.art.color = e.Locked ? new Color(0.35f, 0.35f, 0.35f) : Color.white;
        c.title.text = e.name;
        c.sub.text = e.note.Length > 0 ? e.note : look.sub;
        bool progress = e.Active && e.goal > 0;
        c.bar.gameObject.SetActive(progress);
        if (progress)
        {
            c.bar.Value = e.score / (float)e.goal;
            c.barText.text = $"{e.score:N0} / {e.goal:N0}";
        }
        c.badge.SetActive(e.claimable > 0);
        c.badgeText.text = e.claimable.ToString();
    }

    /// <summary>Every second: the countdowns. An ended event goes off the list.</summary>
    public void Tick()
    {
        bool turned = false;
        foreach (var (c, e) in shown)
        {
            bool on = e.Active, ready = on && e.Look.open != null;
            c.timer.text = e.Locked ? $"Town Hall {e.townHall}" : LiveEvents.Left(on ? e.end : e.start);
            c.status.text = c.bar.gameObject.activeSelf && c != v.headline ? "" : e.Locked ? "Coming soon" : e.claimable > 0 ? $"{e.claimable} to claim" : on ? "On now" : $"Starts on {e.start.ToLocalTime():dddd}";
            c.openLabel.text = ready ? "Open" : "Soon";
            c.openImage.sprite = ready ? v.openButton : v.soonButton;
            turned |= e.end <= LiveEvents.Now;
        }
        if (turned) { LiveEvents.Drop(); return; }   // comes back through Changed
        LiveEvents.Refresh();
    }
}
