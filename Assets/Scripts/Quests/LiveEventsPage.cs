using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>
/// Fills the Events group from <see cref="LiveEvents"/> (canvas "Events: tabs + calendar"): a strip of tabs, Calendar first
/// (open whenever the screen opens), then one tab per event, running ones first. Calendar: the next <see cref="Days"/> days
/// with a bar from each event's first day to its last; a bar opens its tab. An event's tab: its card in its look, On now,
/// Coming or Locked. Tabs, rows and day headers are kept and refilled, never remade.
/// </summary>
public class LiveEventsPage
{
    /// <summary>Days on the calendar (user: 9, a month is too much).</summary>
    public const int Days = 9;

    static readonly Color OnBar = new Color(0.18f, 0.49f, 0.31f), TabOnText = new Color(0.29f, 0.21f, 0.15f);
    static readonly Color OnTag = new Color(1f, 0.85f, 0.47f), ComingTag = new Color(0.62f, 0.83f, 0.88f), LockedTag = new Color(0.85f, 0.8f, 0.71f);

    readonly LiveEventsView v;
    readonly CalloutView callout;
    readonly List<EventTabView> tabs = new List<EventTabView>();
    readonly List<CalendarRowView> rows = new List<CalendarRowView>();
    readonly List<TMP_Text> dayCells = new List<TMP_Text>(), weekCells = new List<TMP_Text>();
    List<LiveEvent> list = new List<LiveEvent>();
    string selected;   // null = Calendar
    LiveEvent shown;   // the event on the card

    /// <summary>Opens a card's event; null = as its <see cref="EventLook.open"/> says (in the Town, which has the screens).</summary>
    public Action<LiveEvent> OpenEvent;

    public LiveEventsPage(LiveEventsView view, CalloutView callout)
    {
        v = view;
        this.callout = callout;
        v.tabTemplate.gameObject.SetActive(false);
        v.rowTemplate.gameObject.SetActive(false);
        v.dayTemplate.gameObject.SetActive(false);
        v.weekTemplate.gameObject.SetActive(false);
        v.headline.open.onClick.AddListener(() =>
        {
            var e = shown;
            if (e == null) return;
            var at = (RectTransform)v.headline.open.transform;
            if (e.Locked) callout.Say($"{e.name} opens at Town Hall {e.townHall}.", at);
            else if (!e.Active) callout.Say($"{e.name} starts in {LiveEvents.Left(e.start)}.", at);
            else if (e.Look.open == null) callout.Say($"{e.name} is coming soon.", at);
            else (OpenEvent ?? e.Look.open)(e);
        });
        v.nextTab.onClick.AddListener(() =>
        {
            int i = selected == null ? -1 : list.FindIndex(e => e.id == selected);
            Select(i + 1 < list.Count ? list[i + 1].id : null);
        });
    }

    /// <summary>The screen opened: back to the Calendar tab, the strip at its start.</summary>
    public void ShowCalendar()
    {
        selected = null;
        v.tabScroll.horizontalNormalizedPosition = 0f;
    }

    void Select(string id)
    {
        selected = id;
        Refresh();
        ScrollTo(id == null ? 0 : list.FindIndex(e => e.id == id) + 1);
    }

    public void Refresh()
    {
        // running first, then by start; one entry per event (LiveEvents keeps the next run of each)
        list = LiveEvents.List.Where(e => !LiveEvents.OnTownHud.Contains(e.type)).OrderBy(e => e.Active ? 0 : 1).ThenBy(e => e.start).ToList();
        if (selected != null && list.All(e => e.id != selected)) selected = null;   // it ended
        shown = selected == null ? null : list.First(e => e.id == selected);
        FillTabs();
        v.calendar.SetActive(shown == null);
        v.eventPage.SetActive(shown != null);
        if (shown == null) FillCalendar();
        else FillCard(v.headline, shown);
        Tick();
    }

    // ---------------------------------------------------------------- tabs

    void FillTabs()
    {
        int n = list.Count + 1;
        while (tabs.Count < n)
        {
            var t = UnityEngine.Object.Instantiate(v.tabTemplate, v.tabContent, false);
            int index = tabs.Count;
            t.button.onClick.AddListener(() => Select(index == 0 ? null : index - 1 < list.Count ? list[index - 1].id : null));
            tabs.Add(t);
        }
        for (int i = 0; i < tabs.Count; i++)
        {
            var t = tabs[i];
            t.gameObject.SetActive(i < n);
            if (i >= n) continue;
            var e = i == 0 ? null : list[i - 1];
            string name = e == null ? "Calendar" : e.name;
            bool on = e == null ? selected == null : e.id == selected;
            t.label.text = name;
            t.label.fontSize = name.Length <= 12 ? 34 : name.Length <= 17 ? 30 : 26;
            t.layout.preferredWidth = name.Length <= 10 ? 200 : 300;
            t.image.sprite = on ? v.tabOn : v.tabOff;
            t.label.color = on ? TabOnText : Color.white;
            t.dot.SetActive(e != null && e.claimable > 0);
            if (e != null) t.dotText.text = e.claimable.ToString();
        }
    }

    /// <summary>Scrolls the strip so tab <paramref name="index"/> is in view.</summary>
    void ScrollTo(int index)
    {
        if (index < 0 || index >= tabs.Count) return;
        Canvas.ForceUpdateCanvases();
        var content = v.tabContent;
        var view = (RectTransform)v.tabScroll.transform;
        float extra = content.rect.width - view.rect.width;
        if (extra <= 0f) return;
        // the layout anchors each tab top-left, so its x is its centre: put that in the middle of the strip
        var t = (RectTransform)tabs[index].transform;
        v.tabScroll.horizontalNormalizedPosition = Mathf.Clamp01((t.anchoredPosition.x - view.rect.width * 0.5f) / extra);
    }

    // ---------------------------------------------------------------- calendar

    static DateTime Today => LiveEvents.Now.ToLocalTime().Date;
    static DateTime LastDay(LiveEvent e) => e.end.ToLocalTime().AddSeconds(-1).Date;   // end is the moment it stops

    void FillCalendar()
    {
        var today = Today;
        var last = today.AddDays(Days - 1);
        v.calendarSub.text = $"Today, {today:ddd d MMM}, to {last:ddd d MMM}: what is coming and how many days each one runs. Tap a bar to open that event.";

        // day headers and week labels: their x anchors are the days they cover
        while (dayCells.Count < Days) dayCells.Add(UnityEngine.Object.Instantiate(v.dayTemplate, v.days, false));
        for (int d = 0; d < Days; d++)
        {
            var day = today.AddDays(d);
            var c = dayCells[d];
            c.gameObject.SetActive(true);
            Span(c.rectTransform, d, d + 1);
            c.text = $"{(d == 0 ? "Today" : day.ToString("ddd"))}\n<size=118%>{day:d MMM}</size>";
            c.color = d == 0 ? new Color(0.12f, 0.44f, 0.46f) : new Color(0.23f, 0.16f, 0.12f);
        }
        Span(v.todayColumn, 0, 1);
        var bands = new List<(int week, int from, int to)>();
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        for (int d = 0; d < Days; d++)
        {
            int w = (today.AddDays(d) - monday).Days / 7;
            if (bands.Count == 0 || bands[^1].week != w) bands.Add((w, d, d));
            else bands[^1] = (w, bands[^1].from, d);
        }
        while (weekCells.Count < bands.Count) weekCells.Add(UnityEngine.Object.Instantiate(v.weekTemplate, v.weeks, false));
        for (int i = 0; i < weekCells.Count; i++)
        {
            weekCells[i].gameObject.SetActive(i < bands.Count);
            if (i >= bands.Count) continue;
            var (w, from, to) = bands[i];
            Span(weekCells[i].rectTransform, from, to + 1);
            weekCells[i].text = w == 0 ? "THIS WEEK" : w == 1 ? "NEXT WEEK" : $"IN {w} WEEKS";
        }

        // one row per event that runs in these days
        var inView = list.Where(e => LastDay(e) >= today && e.start.ToLocalTime().Date <= last).ToList();
        while (rows.Count < inView.Count)
        {
            var r = UnityEngine.Object.Instantiate(v.rowTemplate, v.rows, false);
            int index = rows.Count;
            r.barButton.onClick.AddListener(() => { if (index < rowEvents.Count) Select(rowEvents[index].id); });
            rows.Add(r);
        }
        rowEvents = inView;
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            r.gameObject.SetActive(i < inView.Count);
            if (i >= inView.Count) continue;
            var e = inView[i];
            var look = e.Look;
            r.stripe.enabled = i % 2 == 0;
            r.tint.color = look.color;
            var hero = Hero(e);
            r.art.sprite = hero != null ? HeroMenuArt.Portrait(hero) : null;
            r.art.enabled = r.art.sprite != null;
            r.title.text = e.name;

            var first = e.start.ToLocalTime().Date;
            var end = LastDay(e);
            int a = Mathf.Max(0, (first - today).Days), b = Mathf.Min(Days, (end - today).Days + 1);
            Span(r.bar, a, b);
            int total = (end - first).Days + 1;
            r.barImage.color = e.Active ? OnBar : look.color;
            int cols = b - a;
            if (first <= today)   // running (green), or running but not open to this player yet (its own colour)
            {
                int left = (end - today).Days + 1;
                r.barText.text = left > 1 ? (cols >= 2 ? $"{left} days left" : $"{left}d") : "Last day";
            }
            else
            {
                int inDays = (first - today).Days;
                string when = inDays == 1 ? "starts tomorrow" : $"starts in {inDays} days";
                r.barText.text = cols >= 3 ? $"{total} day{(total == 1 ? "" : "s")} · {when}" : $"{total} day{(total == 1 ? "" : "s")}";
            }
        }
        v.empty.gameObject.SetActive(inView.Count == 0);
        v.empty.text = LiveEvents.Loaded ? "No events in the coming days." : "Events need a connection to the server.";
    }

    List<LiveEvent> rowEvents = new List<LiveEvent>();

    /// <summary>Puts a cell over days [from, to) of the shown days.</summary>
    static void Span(RectTransform rt, int from, int to)
    {
        rt.anchorMin = new Vector2(from / (float)Days, rt.anchorMin.y);
        rt.anchorMax = new Vector2(to / (float)Days, rt.anchorMax.y);
    }

    static HeroDefinition Hero(LiveEvent e) =>
        GameCatalog.Instance != null ? GameCatalog.Instance.Hero(e.hero.Length > 0 ? e.hero : e.Look.hero) : null;

    // ---------------------------------------------------------------- an event's card

    void FillCard(EventCardView c, LiveEvent e)
    {
        var look = e.Look;
        var hero = Hero(e);
        c.tint.color = look.color;
        c.art.sprite = hero != null ? HeroMenuArt.Portrait(hero) : null;
        c.art.enabled = c.art.sprite != null;
        // canvas: Coming dims the picture a little, Locked greys it under a lock
        c.art.color = e.Locked ? new Color(0.3f, 0.3f, 0.32f) : e.Active ? Color.white : new Color(0.8f, 0.8f, 0.8f);
        if (c.lockIcon != null) c.lockIcon.SetActive(e.Locked);
        c.title.text = e.name;
        c.sub.text = e.note.Length > 0 ? e.note : look.sub;
        bool progress = e.Active && !e.Locked && e.goal > 0;
        c.bar.gameObject.SetActive(progress);
        if (progress)
        {
            c.bar.Value = e.score / (float)e.goal;
            c.barText.text = $"{e.score:N0} / {e.goal:N0}";
        }
        c.badge.SetActive(e.claimable > 0);
        c.badgeText.text = e.claimable.ToString();
        FillInfo(e);
        if (c.tagBg != null) c.tagBg.color = e.Locked ? LockedTag : e.Active ? OnTag : ComingTag;
        if (c.tagText != null) c.tagText.text = e.Locked ? "LOCKED" : e.Active ? "ON NOW" : "COMING";
    }

    /// <summary>Beside the card: when it runs, who takes part, from which Town Hall, how it works, what it pays.</summary>
    void FillInfo(LiveEvent e)
    {
        if (v.infoTitle == null) return;
        var info = EventInfo.Of(e.type);
        var first = e.start.ToLocalTime().Date;
        var last = LastDay(e);
        int total = (last - first).Days + 1;
        v.infoTitle.text = $"About {e.name}";
        v.whenText.text = first == last ? $"{first:ddd d MMM}, 1 day" : $"{first:ddd d MMM} to {last:ddd d MMM}, {total} days";
        v.whoText.text = info.who;
        v.levelText.text = e.townHall > 1 ? $"Town Hall {e.townHall}" : "Everyone";
        v.howText.text = string.Join("\n", System.Array.ConvertAll(info.how, l => "<color=#B9781C>•</color>  " + l));
        v.rewardsText.text = info.rewards;
    }

    /// <summary>Every second: the card's countdown. An ended event goes off the list.</summary>
    public void Tick()
    {
        var e = shown;
        if (e != null)
        {
            var c = v.headline;
            bool on = e.Active && !e.Locked, ready = on && e.Look.open != null;
            if (c.timerPill != null) c.timerPill.SetActive(!e.Locked);
            c.timer.text = on ? $"{LiveEvents.Left(e.end)} left" : $"Opens in {LiveEvents.Left(e.start)}";
            c.status.text = c.bar.gameObject.activeSelf ? "" : e.Locked ? $"Unlocks at Town Hall {e.townHall}"
                          : e.claimable > 0 ? $"{e.claimable} to claim" : on ? "On now" : $"Opens {e.start.ToLocalTime():ddd d MMM}";
            c.openLabel.text = e.Locked ? "Locked" : ready ? "Open" : "Soon";
            c.openImage.sprite = ready ? v.openButton : v.soonButton;
        }
        if (list.Any(x => x.end <= LiveEvents.Now)) LiveEvents.Drop();   // an event ended: the list again (comes back through Changed)
    }
}
