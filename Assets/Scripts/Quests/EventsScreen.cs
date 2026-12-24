using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Which Events tab is showing.</summary>
public enum EventsTab { Live, Calendar, Arena, Unranked, Ranked }

/// <summary>
/// The Events screen in the Town (EventsView prefab), opened from the Events button. Live tab: the running events
/// (LiveEventsPage). Calendar tab: the Daily
/// Sign-in; tap today to claim it, or a missed day to buy it back for coins; the reward shows in the Rewards popup.
/// Arena tab: the weekly board. Unranked and Ranked: PvpBoard fills those pages at runtime.
/// </summary>
public class EventsScreen
{
    readonly EventsView v;
    readonly List<CalendarDayView> days = new List<CalendarDayView>();
    readonly LiveEventsPage live;
    readonly ArenaBoard board;
    readonly PvpBoard unranked;
    readonly PvpBoard ranked;
    readonly PvpBracket bracket;
    EventsTab tab = EventsTab.Calendar;

    public bool IsOpen => v.gameObject.activeSelf;
    /// <summary>The token pill: opens the token shop.</summary>
    public Action OpenShop;
    /// <summary>Opens a card of the Live tab where the Town's screens aren't there (the World Map).</summary>
    public Action<LiveEvent> OpenEvent { set => live.OpenEvent = value; }

    public EventsScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.events, canvasRoot, false);
        v.name = "EventsScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        for (int i = 0; i < v.tabs.Length; i++)
        {
            var k = (EventsTab)i;
            v.tabs[i].onClick.AddListener(() => PickTab(k));
        }
        for (int i = 0; i < SignIn.Days; i++)
        {
            int n = i + 1;
            var d = UnityEngine.Object.Instantiate(v.dayPrefab, v.grid.transform, false);
            d.name = "Day" + n;
            d.tile = UnityEngine.Object.Instantiate(v.tilePrefab, d.rewardSlot, false);
            var trt = (RectTransform)d.tile.transform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, ((RectTransform)d.tile.background.transform).rect.height * v.tileScale * 0.5f);
            trt.localScale = Vector3.one * v.tileScale;
            if (d.tile.label != null) d.tile.label.gameObject.SetActive(false);
            foreach (var g in d.tile.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) g.raycastTarget = false;
            d.button.onClick.AddListener(() => Tap(n, d));
            days.Add(d);
        }
        live = new LiveEventsPage(v.live, v.callout);
        v.tokens.onClick.AddListener(() => OpenShop?.Invoke());
        if (v.arena != null) board = new ArenaBoard(v.arena, v.transform, v.callout);
        bracket = new PvpBracket((RectTransform)v.transform);
        if (v.unranked != null) unranked = new PvpBoard(v.unranked, false, v.callout, () => bracket.Show());
        if (v.ranked != null) ranked = new PvpBoard(v.ranked, true, v.callout, () => bracket.Show(), v.transform);
        v.tick = UpdateTimer;
        PlayerSignIn.Changed += Refresh;
        LiveEvents.Changed += Refresh;
        v.gameObject.SetActive(false);
    }

    public void Dispose()
    {
        PlayerSignIn.Changed -= Refresh;
        LiveEvents.Changed -= Refresh;
    }

    /// <summary>The screen shows one group (canvas design, 2026-12-23): Events = Live, PvP = Arena, Unranked and Ranked,
    /// Calendar = the Daily Sign-in, each opened from its own HUD button.</summary>
    static EventsTab[] Group(EventsTab t) => t switch
    {
        EventsTab.Calendar => new[] { EventsTab.Calendar },
        EventsTab.Arena or EventsTab.Unranked or EventsTab.Ranked => new[] { EventsTab.Arena, EventsTab.Unranked, EventsTab.Ranked },
        _ => new[] { EventsTab.Live },
    };
    static string GroupTitle(EventsTab t) => t switch
    {
        EventsTab.Calendar => "Calendar",
        EventsTab.Arena or EventsTab.Unranked or EventsTab.Ranked => "PvP",
        _ => "Events",
    };

    /// <summary>Opens a tab and its group; without one, the Events group (Live).</summary>
    public void Open(EventsTab? which = null)
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        tab = which ?? EventsTab.Live;
        if (tab == EventsTab.Live) live.ShowCalendar();   // opening Events always lands on its Calendar tab (user)
        LiveEvents.Refresh(true);   // the screen opens: the server's events now (no timer while it's open)
        Opened();
        Refresh();
        SyncSignIn();
    }

    /// <summary>The server's claimed days (another device may have claimed one), then the calendar again.</summary>
    async void SyncSignIn()
    {
        await PlayerSignIn.Current.SyncAsync();
        Refresh();
    }

    void Opened()
    {
        Arena.RefreshServer();   // the screen opens: the server's Arena and PvP now (no timer while it's open)
        Pvp.RefreshServer();
        board?.Opened();
        unranked?.Opened();
        ranked?.Opened();
    }

    public RectTransform TabRect(EventsTab t) => (RectTransform)v.tabs[(int)t].transform;
    public void ShowTab(EventsTab t) => PickTab(t);
    public RectTransform ArenaLineupButton => (RectTransform)v.arena.setLineup.transform;
    public void PressArenaLineup() => v.arena.setLineup.onClick.Invoke();

    void PickTab(EventsTab t)
    {
        if (t == tab) return;
        tab = t;
        Opened();
        Refresh();
    }

    public void ShowBracket()
    {
        if (!IsOpen) return;
        bracket?.Show();
    }

    public void Close()
    {
        bracket?.Hide();
        v.StopAllCoroutines();
        v.gameObject.SetActive(false);
    }

    void Refresh()
    {
        if (!IsOpen) return;
        var s = PlayerSignIn.Current;
        var now = PlayerSignIn.Now;
        var group = Group(tab);
        if (v.title != null) v.title.text = GroupTitle(tab);
        // a group of one needs no tab; the others line up from the first tab's place (HyperCasualKit.MakeEventsScreen)
        for (int i = 0, k = 0; i < v.tabs.Length; i++)
        {
            bool shown = group.Length > 1 && System.Array.IndexOf(group, (EventsTab)i) >= 0;
            v.tabs[i].gameObject.SetActive(shown);
            if (shown)
            {
                var trt = (RectTransform)v.tabs[i].transform;
                trt.anchoredPosition = new Vector2(400f + k++ * 212f, trt.anchoredPosition.y);
            }
        }
        for (int i = 0; i < v.tabs.Length; i++)
        {
            bool on = i == (int)tab;
            v.tabImages[i].sprite = on ? v.tabOn : v.tabOff;
            v.tabLabels[i].color = on ? v.tabOnText : v.tabOffText;
            if (i < v.pages.Length) v.pages[i].SetActive(on);
        }
        v.tabBadges[(int)EventsTab.Live].SetActive(LiveEvents.Claimable > 0);
        v.tabBadges[(int)EventsTab.Calendar].SetActive(s.CanClaimToday);
        v.timerPill.SetActive(tab != EventsTab.Live);   // its cards have their own
        v.tokens.gameObject.SetActive(tab == EventsTab.Live && LiveEvents.Loaded);
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (tab == EventsTab.Live) live.Refresh();
        if (tab == EventsTab.Arena) board?.Refresh();
        if (tab == EventsTab.Unranked) unranked?.Refresh();
        if (tab == EventsTab.Ranked) ranked?.Refresh();
        if (v.tabBadges != null && v.tabBadges.Length > (int)EventsTab.Arena && v.tabBadges[(int)EventsTab.Arena] != null)
            v.tabBadges[(int)EventsTab.Arena].SetActive(TownFeatures.IsUnlocked(TownFeatures.Arena) && Arena.HasBadge());
        if (v.tabBadges != null && v.tabBadges.Length > (int)EventsTab.Unranked && v.tabBadges[(int)EventsTab.Unranked] != null)
            v.tabBadges[(int)EventsTab.Unranked].SetActive(Pvp.TournamentOpen(false));
        if (v.tabBadges != null && v.tabBadges.Length > (int)EventsTab.Ranked && v.tabBadges[(int)EventsTab.Ranked] != null)
            v.tabBadges[(int)EventsTab.Ranked].SetActive(Pvp.TournamentOpen(true));
        if (tab != EventsTab.Calendar) { UpdateTimer(); return; }
        FitGrid();

        v.heroTag.text = $"{now:MMMM} · Day {SignIn.Days} reward".ToUpperInvariant();
        var hero = SignIn.MonthHero(now);
        bool owned = hero != null && PlayerInventory.Current.OwnsHero(hero.name);
        v.heroArt.sprite = hero != null ? HeroMenuArt.Portrait(hero) : null;
        v.heroArt.enabled = v.heroArt.sprite != null;
        v.heroName.text = hero != null ? hero.displayName : "";
        v.heroNote.text = owned
            ? $"Already yours! Day {SignIn.Days} gives {SignIn.OwnedHeroShards} {hero.displayName} shards instead."
            : $"Sign in every day this month to claim {hero?.displayName ?? "the hero"}.";
        v.progressText.text = $"{s.ClaimedCount} / {SignIn.Days}";
        v.progress.Value = s.ClaimedCount / (float)SignIn.Days;
        v.makeUpNote.text = $"Missed a day? Make it up for {RewardItem.Short(SignIn.MakeUpCost)} coins.";

        for (int i = 0; i < days.Count; i++)
        {
            int n = i + 1;
            var d = days[i];
            d.Set(n, SignIn.IsBig(n), s.State(n));
            d.tile.Show(SignIn.Preview(n, now));
            d.missedPrice.text = RewardItem.Short(SignIn.MakeUpCost);
        }
        UpdateTimer();
    }

    /// <summary>The grid fills its panel: 7 columns, as many rows as the calendar has days.</summary>
    void FitGrid()
    {
        Canvas.ForceUpdateCanvases();
        var g = v.grid;
        var r = ((RectTransform)g.transform).rect;
        const int cols = 7;
        int rows = Mathf.Max(1, Mathf.CeilToInt(days.Count / (float)cols));
        float w = (r.width - g.padding.horizontal - g.spacing.x * (cols - 1)) / cols;
        float h = (r.height - g.padding.vertical - g.spacing.y * (rows - 1)) / rows;
        if (w > 0f && h > 0f) g.cellSize = new Vector2(Mathf.Floor(w), Mathf.Floor(h));
        // up to 31 days means 5 rows of shorter cells: shrink each reward to fit between the day label and the strip
        Canvas.ForceUpdateCanvases();
        for (int i = 0; i < days.Count; i++)
        {
            var d = days[i];
            var bg = ((RectTransform)d.tile.background.transform).rect.size;
            var slot = d.rewardSlot.rect.size;
            if (bg.y <= 0f || slot.y <= 0f) continue;
            float scale = Mathf.Min(v.tileScale, slot.y / bg.y, slot.x / bg.x);
            var trt = (RectTransform)d.tile.transform;
            trt.localScale = Vector3.one * scale;
            trt.anchoredPosition = new Vector2(0f, bg.y * scale * 0.5f);
        }
    }

    bool claiming;

    async void Tap(int n, CalendarDayView d)
    {
        var s = PlayerSignIn.Current;
        switch (s.State(n))
        {
            case PlayerSignIn.DayState.Today:
            case PlayerSignIn.DayState.Missed:
                if (claiming) return;   // the server is answering the last tap
                claiming = true;
                var (got, why) = await s.ClaimAsync(n);
                claiming = false;
                if (d == null || !IsOpen) return;
                if (why == "insufficient_coins")
                {
                    Say($"You need {RewardItem.Short(SignIn.MakeUpCost)} coins to make up day {n}.", (RectTransform)d.transform);
                    return;
                }
                if (got == null)
                {
                    Say(why == "offline" ? "The server can't be reached. Try again in a moment." : "That day was already claimed.", (RectTransform)d.transform);
                    Refresh();
                    return;
                }
                v.StartCoroutine(Stamp(d));
                RewardsPopup.Show(v.transform, got, $"Day {n} Reward");
                break;
            case PlayerSignIn.DayState.Future:
                Say(n == SignIn.Days ? $"Come back on the {Ordinal(n)} for the month's hero." : $"Opens on the {Ordinal(n)}.", (RectTransform)d.transform);
                break;
        }
    }

    /// <summary>The tick lands on the claimed day with a little thump.</summary>
    IEnumerator Stamp(CalendarDayView d)
    {
        float t = 0f;
        while (t < 0.35f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.35f);
            d.tick.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, 1f - (1f - k) * (1f - k));
            d.transform.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(k * Mathf.PI));
            yield return null;
        }
        d.tick.localScale = Vector3.one;
        d.transform.localScale = Vector3.one;
    }

    static string Ordinal(int n) => n + (n % 10 == 1 && n != 11 ? "st" : n % 10 == 2 && n != 12 ? "nd" : n % 10 == 3 && n != 13 ? "rd" : "th");

    void Say(string msg, RectTransform at)
    {
        if (v.callout != null) v.callout.Say(msg, at);
    }

    void UpdateTimer()
    {
        if (!IsOpen) return;
        if (bracket != null && bracket.IsOpen) bracket.Refresh();   // tournament countdown
        if (tab == EventsTab.Live) live.Tick();
        if (tab == EventsTab.Arena) v.timer.text = "Week ends in " + Arena.Countdown();
        if (tab == EventsTab.Unranked) v.timer.text = "Season ends in " + Pvp.MonthLeft();
        if (tab == EventsTab.Ranked) v.timer.text = "ELO resets in " + Pvp.MonthLeft();
        if (tab == EventsTab.Arena)
        {
            board?.Refresh();
            if (v.tabBadges != null && v.tabBadges.Length > (int)EventsTab.Arena && v.tabBadges[(int)EventsTab.Arena] != null)
                v.tabBadges[(int)EventsTab.Arena].SetActive(TownFeatures.IsUnlocked(TownFeatures.Arena) && Arena.HasBadge());
            return;
        }
        if (tab == EventsTab.Unranked || tab == EventsTab.Ranked)
        {
            if (tab == EventsTab.Unranked) unranked?.Refresh();
            else ranked?.Refresh();
            return;
        }
        if (tab != EventsTab.Calendar) return;
        var left = PlayerSignIn.NextDayAt - PlayerSignIn.Now;
        if (left.TotalSeconds <= 0) { Refresh(); return; }
        string what = PlayerSignIn.Today >= SignIn.Days ? "New calendar in" : "Next day in";
        v.timer.text = left.TotalDays >= 1
            ? $"{what} {(int)left.TotalDays}d {left.Hours:00}h"
            : $"{what} {left.Hours:00}:{left.Minutes:00}:{left.Seconds:00}";
    }
}
