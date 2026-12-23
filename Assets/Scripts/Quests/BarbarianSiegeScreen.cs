using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>The Barbarian Siege event's screen (event 38), opened from its card on the Live tab or the World Map. The leader and officers pick the
/// start; while it runs the screen shows the next wave, the own Castle Defence and who still stands.</summary>
public class BarbarianSiegeScreen
{
    public const string Type = "barbarianSiege";
    const float RefreshSeconds = 20f, LiveSeconds = 6f;
    const int SeenRows = 7, UsualHour = 20;

    readonly BarbarianSiegeView v;
    readonly List<BoardRowView> rows = new List<BoardRowView>();
    readonly List<SiegeMemberView> members = new List<SiegeMemberView>();
    readonly RewardTiles[] tiles;
    WorldServer.SiegeState s;
    List<DateTime> times = new List<DateTime>();   // UTC, on the hour of the player's clock
    DateTime picked;
    bool busy, away;   // away: looks at the chests while the siege runs
    float asked;

    public Action OpenShop;
    public bool IsOpen => v.gameObject.activeSelf;

    public BarbarianSiegeScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.barbarianSiege, canvasRoot, false);
        v.name = "BarbarianSiege";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        v.tokens.onClick.AddListener(() => OpenShop?.Invoke());
        v.switchPage.onClick.AddListener(() => { away = !away; Fill(); });
        v.rowTemplate.gameObject.SetActive(false);
        v.memberTemplate.gameObject.SetActive(false);
        v.rankRewards.onClick.AddListener(() => { if (s != null) EventRanks.Show(v.transform.parent, "Kingdom prizes", s.ranks, s.board.rank, "For the last wave you held."); });
        v.start.onClick.AddListener(Choose);
        v.change.onClick.AddListener(() =>
        {
            World.EditingSquad = WorldRules.CastleDefence;
            EventFightScreen.Reopen = Type;   // back to this screen
            SceneTransition.Load(GameScenes.Lineup);
        });
        for (int i = 0; i < v.slots.Length; i++) { int n = i; v.slots[i].button.onClick.AddListener(() => { if (n < times.Count) { picked = times[n]; Fill(); } }); }
        tiles = v.chests.Select(c => new RewardTiles(c.tiles, v.tilePrefab, 70f)).ToArray();
        for (int i = 0; i < v.chests.Length; i++) { int n = i; v.chests[i].claim.onClick.AddListener(() => Claim(n)); }
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        away = false;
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
            var (reply, error) = await WorldServer.BarbarianSiegeAsync();
            if (v == null || !IsOpen) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.timer.transform); return; }
            s = reply.state;
            Fill();
        }
        finally { busy = false; }
    }

    async void Choose()
    {
        if (busy || !Choosing || picked == default) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.ChooseSiegeAsync(Day.key, picked.ToString("yyyy-MM-ddTHH:mm:ssZ"));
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
            int wave = s.tiers[i].points;
            var (reply, error) = await WorldServer.ClaimSiegeAsync(wave);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.chests[i].claim.transform); return; }
            s = reply.state;
            Fill();
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), $"Wave {wave} chest");
            LiveEvents.TakeRewards();
            LiveEvents.Refresh(true);   // the tokens on the pill
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- drawing

    static DateTime Utc(string iso) => Siege.Utc(iso);
    WorldServer.AsuraDay Day => s != null && s.days.Length > 0 ? s.days[0] : null;
    bool Chosen => Day != null && !string.IsNullOrEmpty(Day.chosenUtc);
    bool Live => s?.live != null && s.live.waves > 0;   // JsonUtility makes an empty one of a missing one
    bool Choosing => s != null && s.canChoose && Day != null && !Chosen && times.Count > 0;

    static string When(DateTime utc)
    {
        int n = (utc.ToLocalTime().Date - LiveEvents.Now.ToLocalTime().Date).Days;
        return n == 0 ? "today" : n == 1 ? "tomorrow" : utc.ToLocalTime().ToString("dddd", System.Globalization.CultureInfo.InvariantCulture);
    }
    static string Hour(DateTime utc) => utc.ToLocalTime().ToString("HH:mm");

    /// <summary>The full hours it can still start at.</summary>
    List<DateTime> Times()
    {
        var list = new List<DateTime>();
        if (Day == null) return list;
        DateTime from = Utc(Day.startUtc), soon = LiveEvents.Now.AddMinutes(s.aheadMinutes + 1), last = Utc(Day.endUtc).AddMinutes(-s.minutes);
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
        bool due = Live && Utc(s.live.nextUtc) < LiveEvents.Now && s.live.wave < s.live.waves;   // the wave has hit: how did it go?
        if (Time.unscaledTime - asked > (due ? 1f : Live ? LiveSeconds : RefreshSeconds)) Load();
    }

    void FillClock()
    {
        v.timer.text = Live ? $"Wave {s.live.wave} of {s.live.waves}" : Day == null ? "" : Utc(Day.startUtc) > LiveEvents.Now ? "Opens in " + LiveEvents.Left(Utc(Day.startUtc)) : "Ends in " + LiveEvents.Left(Utc(Day.endUtc));
        v.bigSub.text = Chosen && !Day.over && !Live ? "Starts in " + LiveEvents.Left(Utc(Day.chosenUtc)) : "";
        if (Live) v.clock.text = s.live.wave >= s.live.waves ? "" : Siege.Until(s.live.nextUtc);
    }

    void Fill()
    {
        v.transform.Ready();
        times = Times();
        if (!times.Contains(picked)) picked = times.FirstOrDefault(t => t.ToLocalTime().Hour == UsualHour) is var usual && usual != default ? usual : times.FirstOrDefault();
        v.title.text = s.name;
        bool live = Live && !away;
        v.mainPage.SetActive(!live);
        v.livePage.SetActive(live);
        v.switchPage.gameObject.SetActive(Live);
        v.switchLabel.text = live ? "Chests" : "The siege";
        if (live) FillLive(); else FillMain();
        FillClock();
    }

    void FillMain()
    {
        bool choosing = Choosing;
        v.whenTitle.text = choosing ? "When do they come?" : "Your alliance's siege";
        v.whenSub.text = choosing ? $"Your own time, {(times.Count > 0 ? When(times[0]) : "")}. The leader and officers choose." : !string.IsNullOrEmpty(s.note) ? s.note : Chosen && Day.over ? "Open your chests. The ranks are paid by Mail when the day ends." : Chosen ? "Make your Castle Defence as strong as you can." : "The leader and officers choose the time.";
        v.times.SetActive(choosing);
        v.big.text = choosing ? "" : Live ? "The siege is on!" : !s.inAlliance ? "No alliance" : Day == null ? "" : Day.over ? "It is over" : Chosen ? $"{Hour(Utc(Day.chosenUtc))} {When(Utc(Day.chosenUtc))}" : times.Count == 0 ? "No time left" : "Not chosen yet";
        for (int i = 0; i < v.slots.Length; i++)
        {
            v.slots[i].button.gameObject.SetActive(i < times.Count);
            if (i >= times.Count) continue;
            v.slots[i].text.text = Hour(times[i]);
            v.slots[i].back.color = times[i] == picked ? v.slotOn : v.slotOff;
        }
        v.start.gameObject.SetActive(choosing);
        v.startLabel.text = choosing ? $"Set {Hour(picked)} for everyone" : "";
        string[] rules =
        {
            $"{s.waves} waves, one {(s.seconds == 60 ? "a minute" : $"every {s.seconds} seconds")}. Each one hits every member at the same moment.", "Your Castle Defence fights by itself, also when you are away.",
            "Hold the wave and you stay in. Fall and you are out.", "Change your defence between two waves. Heroes always start healthy.", "You lose nothing: no loot, no burning, no resting heroes.",
        };
        for (int i = 0; i < v.rules.Length; i++) v.rules[i].text = rules[i];

        v.chestsSub.text = s.held > 0 ? $"Today: wave {s.held}" : s.last >= 0 ? $"Last siege: wave {s.last}" : "";
        v.coins.text = $"Every member gets {s.coinsPerWave} alliance coin{(s.coinsPerWave == 1 ? "" : "s")} for each wave anyone holds";
        for (int i = 0; i < v.chests.Length; i++)
        {
            var c = v.chests[i];
            c.root.SetActive(i < s.tiers.Length);
            if (i >= s.tiers.Length) continue;
            var t = s.tiers[i];
            bool reached = s.held >= t.points;
            c.wave.text = $"Wave {t.points}";
            c.back.color = reached ? v.chestReached : v.chestOff;
            c.state.text = t.claimed ? "Claimed" : "";
            c.claim.gameObject.SetActive(reached && !t.claimed);
            tiles[i].Show(WorldServer.EventRewardWire.Items(t.rewards));
        }
        var list = s.board.rows ?? new WorldServer.BoardRowWire[0];
        while (rows.Count < list.Length) rows.Add(UnityEngine.Object.Instantiate(v.rowTemplate, v.rows, false));
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].gameObject.SetActive(i < list.Length);
            if (i < list.Length) rows[i].Show(list[i].rank, list[i].name, list[i].score, list[i].me, list[i].text);
        }
        v.emptyBoard.gameObject.SetActive(list.Length == 0);
        v.mine.gameObject.SetActive(s.board.rank == 0 || s.board.rank > SeenRows);
        v.mine.Show(s.board.rank, "You", s.board.score, true, s.board.rank > 0 ? s.board.text : "–");
    }

    static void Faces(AvatarIconView[] icons, string[] heroes)
    {
        for (int i = 0; i < icons.Length; i++)
        {
            bool on = heroes != null && i < heroes.Length;
            icons[i].gameObject.SetActive(on);
            if (on) icons[i].Show(GameCatalog.Instance != null ? GameCatalog.Instance.Hero(heroes[i]) : null);
        }
    }

    void FillLive()
    {
        var w = s.live;
        int next = Mathf.Min(w.waves, w.wave + 1);
        v.wave.text = $"Wave {next}";
        v.progress.text = !w.on ? "The first wave is coming" : $"{w.wave} of {w.waves} waves have hit";
        v.bar.Value = w.wave / (float)Mathf.Max(1, w.waves);
        Faces(v.foes, w.nextHeroes);
        v.foePower.text = w.nextPower > 0 ? $"Power {w.nextPower:N0}" : "";
        Faces(v.team, w.defence);
        v.teamPower.text = $"Power {w.defencePower:N0}";
        v.last.text = !w.on || w.held == 0 ? "" : $"Wave {w.held}: held with {w.hp}% health left";
        v.fallen.text = w.fallen ? $"Your castle fell at wave {w.held + 1}. Your chests are ready!" : !w.inIt && w.on ? "You joined too late for this siege." : "";
        v.change.gameObject.SetActive(!w.fallen && (w.inIt || !w.on));

        var list = w.members ?? new WorldServer.SiegeMemberWire[0];
        v.standing.text = $"{w.standing} of {list.Length} still stand{(w.standing == 1 ? "s" : "")}";
        v.total.text = $"Waves held together: {w.total:N0}";
        v.totalCoins.text = $"{RewardItem.Short(w.coins)} each so far";
        while (members.Count < list.Length) members.Add(UnityEngine.Object.Instantiate(v.memberTemplate, v.members, false));
        for (int i = 0; i < members.Count; i++)
        {
            members[i].gameObject.SetActive(i < list.Length);
            if (i < list.Length) members[i].Show(list[i]);
        }
    }
}
