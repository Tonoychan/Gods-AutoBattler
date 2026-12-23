using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>The Asura Invasion event's screen (event 15), opened from its card on the Live tab. The leader and officers pick the start here,
/// in their own time; everybody sees when it is, their chests and the week's alliances. The camps themselves are on the World Map.</summary>
public class AsuraInvasionScreen
{
    const float RefreshSeconds = 20f;
    const int SeenRows = 4, UsualHour = 21;

    readonly AsuraInvasionView v;
    readonly List<BoardRowView> rows = new List<BoardRowView>();
    WorldServer.AsuraState s;
    List<DateTime> times = new List<DateTime>();   // UTC, on the hour of the player's clock
    DateTime picked;
    int day;
    bool busy;
    float asked;

    public Action OpenShop;
    public bool IsOpen => v.gameObject.activeSelf;

    public AsuraInvasionScreen(RectTransform canvasRoot, Action<QuestGo> go)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.asuraInvasion, canvasRoot, false);
        v.name = "AsuraInvasion";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        v.tokens.onClick.AddListener(() => OpenShop?.Invoke());
        v.rowTemplate.gameObject.SetActive(false);
        v.rankRewards.onClick.AddListener(() =>
        {
            if (s != null) EventRanks.Show(v.transform.parent, "Alliance prizes", s.ranks, s.alliances.rank, "For the points of both invasions of the week.");
        });
        v.start.onClick.AddListener(() => { if (Choosing) Choose(); else go(QuestGo.World); });
        for (int i = 0; i < v.days.Length; i++) { int n = i; v.days[i].button.onClick.AddListener(() => { day = n; Fill(); }); }
        for (int i = 0; i < v.slots.Length; i++) { int n = i; v.slots[i].button.onClick.AddListener(() => { if (n < times.Count) { picked = times[n]; Fill(); } }); }
        for (int i = 0; i < v.chests.Length; i++)
        {
            int n = i;
            v.chests[i].tap.onClick.AddListener(() =>
            {
                if (s != null && n < s.tiers.Length) v.callout.Say($"In the {s.tiers[n].points:N0} point chest", (RectTransform)v.chests[n].art.transform, WorldServer.EventRewardWire.Items(s.tiers[n].rewards));
            });
            v.chests[i].claim.onClick.AddListener(() => Claim(n));
        }
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        day = 0;
        if (s != null) Fill(); else v.transform.Wait(v.timer);
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);
    }

    async void Load()
    {
        if (busy) return;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            var (reply, error) = await WorldServer.AsuraInvasionAsync();
            if (v == null || !IsOpen) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.timer.transform); return; }
            s = reply.state;
            Fill();
        }
        finally { busy = false; }
    }

    async void Choose()
    {
        if (busy || Day == null || picked == default) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.ChooseInvasionAsync(Day.key, picked.ToString("yyyy-MM-ddTHH:mm:ssZ"));
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.start.transform); return; }
            s = reply.state;
            Fill();
        }
        finally { busy = false; }
    }

    async void Claim(int i)
    {
        if (busy || s == null || i >= s.tiers.Length) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.ClaimInvasionAsync(s.tiers[i].points);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.chests[i].claim.transform); return; }
            s = reply.state;
            Fill();
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), $"{s.tiers[i].points:N0} point chest");
            LiveEvents.TakeRewards();
            LiveEvents.Refresh(true);   // the tokens on the pill
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- drawing

    static DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);
    WorldServer.AsuraDay Day => s != null && day < s.days.Length ? s.days[day] : null;
    bool Chosen => Day != null && !string.IsNullOrEmpty(Day.chosenUtc);
    bool Live => s != null && !string.IsNullOrEmpty(s.liveEndsUtc);
    /// <summary>The live invasion is the first day's.</summary>
    bool LiveShown => Live && day == 0;
    bool Choosing => s != null && s.canChoose && Day != null && !Chosen && times.Count > 0;

    /// <summary>"today", "tomorrow" or the day's name, on the player's calendar.</summary>
    static string When(DateTime utc)
    {
        int n = (utc.ToLocalTime().Date - LiveEvents.Now.ToLocalTime().Date).Days;
        return n == 0 ? "today" : n == 1 ? "tomorrow" : utc.ToLocalTime().ToString("dddd", System.Globalization.CultureInfo.InvariantCulture);
    }
    static string Hour(DateTime utc) => utc.ToLocalTime().ToString("HH:mm");

    /// <summary>The full hours the invasion can still start at on the shown day.</summary>
    List<DateTime> Times()
    {
        var list = new List<DateTime>();
        if (Day == null) return list;
        DateTime from = Utc(Day.startUtc), soon = LiveEvents.Now.AddMinutes(s.aheadMinutes + 1), last = Utc(Day.endUtc).AddHours(-s.hours);
        if (soon > from) from = soon;
        var local = from.ToLocalTime();
        var t = new DateTime(local.Year, local.Month, local.Day, local.Hour, 0, 0, DateTimeKind.Local);
        if (t < local) t = t.AddHours(1);
        for (; t.ToUniversalTime() <= last && list.Count < v.slots.Length; t = t.AddHours(1)) list.Add(t.ToUniversalTime());
        return list;
    }

    void Tick()
    {
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (s == null) return;
        FillClock();
        if (Time.unscaledTime - asked > RefreshSeconds) Load();
    }

    void FillClock()
    {
        v.timer.text = Live ? "Ends in " + LiveEvents.Left(Utc(s.liveEndsUtc)) : "Twice a week";
        v.bigSub.text = LiveShown ? $"{Mathf.Min(s.cleared, s.needed)} of {s.needed} camps cleared" : Chosen && !Day.over ? "Starts in " + LiveEvents.Left(Utc(Day.chosenUtc)) : "";
    }

    void Fill()
    {
        v.transform.Ready();
        day = Mathf.Clamp(day, 0, Mathf.Max(0, s.days.Length - 1));
        times = Times();
        if (!times.Contains(picked)) picked = times.FirstOrDefault(t => t.ToLocalTime().Hour == UsualHour) is var usual && usual != default ? usual : times.FirstOrDefault();
        v.title.text = s.name;
        string[] art = { "Mahishasura", "Kumbhakarna", "Ravana" };
        for (int i = 0; i < v.demons.Length; i++)
        {
            var def = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(art[i]) : null;
            v.demons[i].sprite = def != null ? HeroMenuArt.Portrait(def) : null;
            v.demons[i].enabled = v.demons[i].sprite != null;
        }
        v.steps[0].text = $"{s.smallCamps + s.bigCamps} camps rise around your castles";
        v.stepSubs[0].text = $"{s.smallCamps} small ones, {s.bigCamps} big ones for rallies";
        v.steps[1].text = $"Clear {s.needed} in the first {s.hours * 60 - s.lordMinutes} minutes";
        v.stepSubs[1].text = "Only your alliance sees them";
        v.steps[2].text = "The Demon Lord comes";
        v.stepSubs[2].text = $"A rally boss for the last {s.lordMinutes} minutes";

        for (int i = 0; i < v.days.Length; i++)
        {
            var d = i < s.days.Length ? s.days[i] : null;
            v.days[i].button.gameObject.SetActive(d != null);
            if (d == null) continue;
            var starts = Utc(d.startUtc);
            v.days[i].back.color = i == day ? v.dayOn : v.dayOff;
            v.days[i].text.text = starts.ToString("dddd", System.Globalization.CultureInfo.InvariantCulture);
            v.days[i].sub.text = d.over ? "over" : !string.IsNullOrEmpty(d.chosenUtc) ? $"{Hour(Utc(d.chosenUtc))} {When(Utc(d.chosenUtc))}" : "not chosen yet";
        }

        bool choosing = Choosing;
        v.times.SetActive(choosing);
        v.big.text = LiveShown ? "The demons are here!" : Day == null ? "" : Day.over ? "Your invasion is over" : Chosen ? $"{Hour(Utc(Day.chosenUtc))} {When(Utc(Day.chosenUtc))}"
            : !s.inAlliance ? "Join an alliance" : choosing ? "" : times.Count == 0 ? "No time left on this day" : "Not chosen yet";
        v.midTitle.text = choosing ? "Choose when it starts" : Chosen && !LiveShown && !Day.over ? "It starts at" : "Your alliance's invasion";
        v.midSub.text = choosing ? "The leader and officers choose, at least one hour ahead." : LiveShown ? "Go to the map and clear camps together!" : Chosen ? "Be on the World Map then." : "The leader and officers choose the time.";
        for (int i = 0; i < v.slots.Length; i++)
        {
            v.slots[i].button.gameObject.SetActive(i < times.Count);
            if (i >= times.Count) continue;
            v.slots[i].text.text = Hour(times[i]);
            v.slots[i].back.color = times[i] == picked ? v.slotOn : v.slotOff;
        }
        v.ownTime.text = choosing && picked != default ? $"Your own time: {Hour(picked)} to {Hour(picked.AddHours(s.hours))}, {When(picked)}." : "";
        v.noteBox.SetActive(!string.IsNullOrEmpty(s.note));
        v.note.text = s.note;
        v.start.gameObject.SetActive(choosing || LiveShown);
        v.startLabel.text = choosing ? $"Start at {Hour(picked)} {When(picked)}" : "Go to the map";
        v.footer.text = choosing ? "Everyone gets a Mail now and when it starts. The time can't be changed after." : "";

        v.score.text = $"Your points today: {s.score:N0}";
        for (int i = 0; i < v.chests.Length; i++)
        {
            var c = v.chests[i];
            c.root.SetActive(i < s.tiers.Length);
            if (i >= s.tiers.Length) continue;
            var t = s.tiers[i];
            bool reached = s.score >= t.points;
            c.art.sprite = t.claimed ? v.openChest : v.chestArt[Mathf.Min(i, v.chestArt.Length - 1)];
            c.art.color = reached ? Color.white : new Color(1f, 1f, 1f, 0.6f);
            c.points.text = t.points.ToString("N0");
            c.claim.gameObject.SetActive(reached && !t.claimed);
            c.state.text = t.claimed ? "Claimed" : "";
        }
        var list = s.alliances.rows ?? new WorldServer.BoardRowWire[0];
        while (rows.Count < list.Length) rows.Add(UnityEngine.Object.Instantiate(v.rowTemplate, v.rows, false));
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].gameObject.SetActive(i < list.Length);
            if (i < list.Length) rows[i].Show(list[i].rank, list[i].name, list[i].score, list[i].me, null, "Your alliance");
        }
        v.emptyBoard.gameObject.SetActive(list.Length == 0);
        v.mine.gameObject.SetActive(s.inAlliance && (s.alliances.rank == 0 || s.alliances.rank > SeenRows));
        v.mine.Show(s.alliances.rank, "Your alliance", s.alliances.score, true, null, "Your alliance");
        FillClock();
    }
}
