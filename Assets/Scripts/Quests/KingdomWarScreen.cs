using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using Wire = WorldServer;

/// <summary>The Kingdom War's screen (event 36), opened from its card on the Live tab: the week with its seven scores, today's event, the election of the King, the King's fighters and the
/// result. The last battle opens on Samudra Manthan's battlefield.</summary>
public class KingdomWarScreen
{
    public const string Type = "kingdomWar";
    const float RefreshSeconds = 15f;
    static readonly CultureInfo En = CultureInfo.InvariantCulture;

    enum Page { Main, Day, Vote, Pick }

    /// <summary>Back from the Lineup, where a squad of the battle was changed: straight to the battlefield again.</summary>
    public static bool BackToField;

    readonly KingdomWarView v;
    readonly SamudraManthanScreen battlefield;
    readonly RewardTiles winTiles, loseTiles, bestTiles, endTiles;
    readonly RewardTiles[] chestTiles;
    readonly List<BoardRowView> dayRows = new List<BoardRowView>(), endRows = new List<BoardRowView>();
    readonly List<WarSignView> signs = new List<WarSignView>();
    readonly Dictionary<string, int> picks = new Dictionary<string, int>();   // the King's choice before it is confirmed
    Wire.WarState s;
    Page page;
    int hour = -1;
    bool busy, picking;
    float asked;

    public bool IsOpen => v.gameObject.activeSelf;

    public KingdomWarScreen(RectTransform canvasRoot, SamudraManthanScreen field)
    {
        battlefield = field;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.kingdomWar, canvasRoot, false);
        v.name = "KingdomWar";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Back);
        v.today.onClick.AddListener(() => { if (s != null && s.day <= s.days.Length) Go(Page.Day); else Battle(); });
        v.us.tap.onClick.AddListener(() => Go(Page.Vote));
        for (int i = 0; i < v.days.Length; i++) { int n = i; v.days[i].action.onClick.AddListener(() => { if (n == v.days.Length - 1) LastDay(); }); }
        v.open.onClick.AddListener(() => { if (!string.IsNullOrEmpty(s?.today)) EventLook.Of(s.today).open?.Invoke(null); });
        v.claim.onClick.AddListener(Claim);
        for (int i = 0; i < v.candidates.Length; i++)
        {
            int n = i;
            v.candidates[i].vote.onClick.AddListener(() => { if (n < s.candidates.Length) Ask("/vote", new Wire.WarWire { candidate = s.candidates[n].id }, v.candidates[n].vote); });
        }
        for (int i = 0; i < v.hours.Length; i++) { int n = i; v.hours[i].tap.onClick.AddListener(() => PickHour(n)); }
        v.fill.onClick.AddListener(FillUp);
        v.confirm.onClick.AddListener(Confirm);
        v.fightToo.onClick.AddListener(() => Ask("/sign", new Wire.WarWire { join = !s.signed }, v.fightToo, s.signed ? "You don't fight this time" : "You are on the list: pick yourself"));
        v.take.onClick.AddListener(Take);
        v.rowTemplate.gameObject.SetActive(false);
        v.signTemplate.gameObject.SetActive(false);
        winTiles = new RewardTiles(v.winTiles, v.tilePrefab, 72f);
        loseTiles = new RewardTiles(v.loseTiles, v.tilePrefab, 72f);
        bestTiles = new RewardTiles(v.bestTiles, v.tilePrefab, 72f);
        endTiles = new RewardTiles(v.endTiles, v.tilePrefab, 84f);
        chestTiles = v.chests.Select(c => new RewardTiles(c.tiles, v.tilePrefab, 78f)).ToArray();
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        page = Page.Main;
        Fill();
        Load();
    }

    public void Back()
    {
        v.callout.Hide();
        if (page == Page.Main) Close(); else Go(Page.Main);
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);
    }

    void Go(Page to)
    {
        if (s == null) return;
        page = to;
        picking = false;
        Fill();
    }

    // ---------------------------------------------------------------- the server

    async void Load()
    {
        if (busy) return;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            var (reply, error) = await Wire.KingdomWarAsync("");
            if (v == null || !IsOpen) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.timer.transform); return; }
            s = reply.state;
            Fill();
        }
        finally { busy = false; }
        if (BackToField) { BackToField = false; if (Fights) Battle(); }
    }

    async void Ask(string step, Wire.WarWire body, Component at, string said = null)
    {
        if (busy) return;
        busy = true;
        try
        {
            var (reply, error) = await Wire.KingdomWarAsync(step, body);
            if (v == null || !IsOpen) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)at.transform); return; }
            s = reply.state;
            picking = false;
            Fill();
            if (said != null) v.callout.Say(said, (RectTransform)at.transform);
        }
        finally { busy = false; }
    }

    async void Claim()
    {
        if (busy || s?.tiers == null) return;
        var due = s.tiers.Where(t => !t.claimed && t.points <= (s.best?.score ?? 0)).ToList();
        if (due.Count == 0) return;
        busy = true;
        try
        {
            var got = new List<RewardItem>();
            foreach (var t in due)
            {
                var (reply, error) = await Wire.KingdomWarAsync("/claim", new Wire.WarWire { points = t.points });
                if (v == null) return;
                if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.claim.transform); break; }
                s = reply.state;
                got.AddRange(Wire.EventRewardWire.Items(reply.rewards));
            }
            Fill();
            if (got.Count == 0) return;
            RewardsPopup.Show(v.transform, RewardItem.Merge(got), "Chests of the day");
            LiveEvents.TakeRewards();
        }
        finally { busy = false; }
    }

    async void Take()
    {
        if (busy) return;
        if (s != null && s.paid) { Close(); return; }
        busy = true;
        try
        {
            var (reply, error) = await Wire.KingdomWarAsync("/reward");
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.take.transform); return; }
            s = reply.state;
            Fill();
            RewardsPopup.Show(v.transform, Wire.EventRewardWire.Items(reply.rewards), "Kingdom War");
            LiveEvents.TakeRewards();
            LiveEvents.Refresh(true);
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- the last day

    static bool Is(Wire.WarBattleWire b) => b != null && !string.IsNullOrEmpty(b.id);   // JsonUtility makes an empty one of a missing one
    bool Fights => s != null && Is(s.battle) && s.battle.mine && !s.battle.over;

    /// <summary>The button on the battle's row: sign up, pick the fighters, or enter.</summary>
    void LastDay()
    {
        var at = v.days[v.days.Length - 1].action;
        if (Is(s.battle)) { Battle(); return; }
        if (s.isKing && s.choosing) { Go(Page.Pick); return; }
        if (!s.signed && !s.canSign) { v.callout.Say($"Fighters need Town Hall {s.townHall}", (RectTransform)at.transform); return; }
        Ask("/sign", new Wire.WarWire { join = !s.signed }, at, s.signed ? "You are not signed up any more" : "You are signed up. The King picks the fighters.");
    }

    async void Battle()
    {
        if (busy || !Is(s?.battle)) return;
        var at = (RectTransform)v.today.transform;
        if (!s.battle.mine) { v.callout.Say("You were not picked for this battle. Your days still count!", at); return; }
        if (LiveEvents.Now < Utc(s.battle.opensUtc)) { v.callout.Say($"The battlefield opens at {Hour(s.battle.opensUtc)}", at); return; }
        busy = true;
        try
        {
            var why = await battlefield.OpenWar(s.battle, s.points - s.battle.points, s.foePoints - s.battle.foePoints, s.battlePoints, () => { if (v != null && IsOpen) { busy = false; Load(); } });
            if (why != null && v != null) v.callout.Say(why, at);
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- the King picks

    void PickHour(int n)
    {
        if (!s.hourOpen) { v.callout.Say("The hour is set on day 6", (RectTransform)v.hours[n].root.transform); return; }
        if (!s.setsHour) { v.callout.Say($"The King of {s.foe} sets the hour", (RectTransform)v.hours[n].root.transform); return; }
        hour = n;
        FillPick();
    }

    void Turn(Wire.WarSign who)
    {
        int now = picks.GetValueOrDefault(who.id), next = (now + 1) % 3;
        if (next == 1 && picks.Values.Count(p => p == 1) >= s.seats) next = 2;
        if (next == 2 && picks.Values.Count(p => p == 2) >= s.substitutes) next = 0;
        picks[who.id] = next;
        FillPick();
    }

    void FillUp()
    {
        foreach (var who in s.signups.OrderByDescending(x => x.power).Where(x => picks.GetValueOrDefault(x.id) == 0))
            picks[who.id] = picks.Values.Count(p => p == 1) < s.seats ? 1 : picks.Values.Count(p => p == 2) < s.substitutes ? 2 : 0;
        FillPick();
    }

    void Confirm() => Ask("/pick", new Wire.WarWire
    {
        fighters = picks.Where(p => p.Value == 1).Select(p => p.Key).ToArray(), subs = picks.Where(p => p.Value == 2).Select(p => p.Key).ToArray(), slot = s.setsHour && s.hourOpen ? hour : -1,
    }, v.confirm, "Your choice is set. Everybody new in it gets a Mail.");

    // ---------------------------------------------------------------- drawing

    static DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);
    static string Hour(string iso) => Utc(iso).ToLocalTime().ToString("HH:mm", En);
    static string When(string iso) => Utc(iso).ToLocalTime().ToString("HH:mm 'on' dddd", En);
    static string Sub(string type) => type switch
    {
        "powerSurge" => "Build, research, summon, grow heroes", "bossRush" => "Damage to the villain of the day", "battleHonors" => "Fights won on the World Map", BarbarianSiegeScreen.Type => "Waves your castles hold",
        "asuraInvasion" => "Demon camps beaten with your alliance", DragonFeastScreen.Type => "Damage to the dragon", _ => "",
    };

    void Tick()
    {
        if (s == null) return;
        FillClock();
        bool due = Utc(s.dayEndsUtc) <= LiveEvents.Now;
        if (!picking && Time.unscaledTime - asked > (due ? 2f : RefreshSeconds)) Load();
    }

    void FillClock()
    {
        if (s == null) { v.timer.text = busy ? "Asking the server..." : "No war now"; return; }
        v.timer.text = s.over ? "The war is over" : page == Page.Vote && s.electing ? "Ends in " + LiveEvents.Left(Utc(s.electionUtc))
            : Is(s.battle) ? LiveEvents.Now < Utc(s.battle.startsUtc) ? "The battle starts in " + LiveEvents.Left(Utc(s.battle.startsUtc)) : "The battle is on!" : $"Day {s.day} of {s.days.Length + 1}, ends in {LiveEvents.Left(Utc(s.dayEndsUtc))}";
    }

    void Fill()
    {
        bool have = s != null, end = have && s.over && page == Page.Main;
        if (have && page == Page.Day && s.day > s.days.Length || have && page == Page.Pick && !(s.isKing && s.choosing)) page = Page.Main;
        v.weekPage.SetActive(have && page == Page.Main && !end);
        v.endPage.SetActive(end);
        v.dayPage.SetActive(have && page == Page.Day);
        v.votePage.SetActive(have && page == Page.Vote);
        v.pickPage.SetActive(have && page == Page.Pick);
        v.title.text = !have ? "Kingdom War" : page == Page.Day ? $"Day {s.day}: {s.days[s.day - 1].name}" : page == Page.Vote ? "Elect the King" : page == Page.Pick ? "The King picks" : s.name;
        FillClock();
        if (!have) return;
        if (v.weekPage.activeSelf) FillWeek();
        if (end) FillEnd();
        if (page == Page.Day) FillDay();
        if (page == Page.Vote) FillVote();
        if (page == Page.Pick) FillPick();
    }

    static string King(Wire.WarWho who) => string.IsNullOrEmpty(who?.name) ? "No King yet" : $"King {who.name}";

    void FillWeek()
    {
        v.us.kingdom.text = s.kingdom;
        v.us.king.text = King(s.king) + (s.electing ? ". Tap: the election" : "");
        v.us.points.text = s.points.ToString();
        v.them.kingdom.text = s.foe;
        v.them.king.text = King(s.foeKing);
        v.them.points.text = s.foePoints.ToString();
        for (int i = 0; i < v.days.Length; i++)
        {
            var c = v.days[i];
            bool last = i == v.days.Length - 1;
            c.root.SetActive(last || i < s.days.Length);
            if (!c.root.activeSelf) continue;
            int n = last ? s.days.Length : i, mine = last ? s.battle?.points ?? 0 : s.days[i].points, foe = last ? s.battle?.foePoints ?? 0 : s.days[i].foePoints, worth = last ? s.battlePoints : s.dayPoints;
            bool shown = last ? Is(s.battle) : mine >= 0, today = s.day == n + 1;
            c.day.text = $"Day {n + 1}";
            c.title.text = last ? "Samudra Manthan" : s.days[i].name + (today ? ", today" : "");
            c.sub.text = last ? $"{s.seats} against {s.seats}, the last battle" : Sub(s.days[i].type);
            c.share.SetActive(shown);
            if (shown) { c.mine.text = mine.ToString(); c.foe.text = foe.ToString(); c.bar.SetInstant(mine / (float)Mathf.Max(1, worth)); }
            c.note.text = shown ? "" : $"Worth {worth}";
            if (!last) c.back.color = today ? v.gold : v.card;
            c.action.gameObject.SetActive(last && (!Is(s.battle) || s.battle.mine));
            if (last)
            {
                c.actionLabel.text = Is(s.battle) ? "Enter" : s.isKing && s.choosing ? "Pick fighters" : s.picked == 1 ? "You fight!" : s.picked == 2 ? "Substitute" : s.signed ? "Signed up" : "Sign up";
                if (Is(s.battle) && !s.battle.mine) c.note.text = "";
            }
        }
        v.rule.text = $"A day is worth {s.dayPoints} war points, the battle {s.battlePoints}. The two kingdoms share them by their scores.";
        winTiles.Show(Wire.EventRewardWire.Items(s.win));
        loseTiles.Show(Wire.EventRewardWire.Items(s.lose));
        bestTiles.Show(Wire.EventRewardWire.Items(s.bestRewards));
        v.blessing.text = $"The winner's blessing, until the next war: +{s.blessing}% production and +{s.blessing}% march speed for the whole kingdom";
        v.todayLabel.text = s.day <= s.days.Length ? $"Today: {s.days[s.day - 1].name}" : "To the battle";
        v.today.gameObject.SetActive(s.day <= s.days.Length || Is(s.battle) && s.battle.mine);
    }

    void FillDay()
    {
        var d = s.days[s.day - 1];
        v.dayUs.text = s.kingdom;
        v.dayThem.text = s.foe;
        v.dayMine.text = d.mine.ToString("N0");
        v.dayFoe.text = d.foe.ToString("N0");
        v.dayCount.text = $"The best {s.top} players of each kingdom count";
        v.dayPoints.text = $"{d.points} war points now";
        v.dayFoePoints.text = $"{d.foePoints} war points now";
        v.dayBar.Value = d.points / (float)Mathf.Max(1, s.dayPoints);
        v.how.text = $"Play {d.name} as always: every point you make in it today counts for your kingdom too. Its own chests and ranks stay as they are.";
        v.openLabel.text = $"Open {d.name}";
        v.soFar.text = $"{s.points} : {s.foePoints}";
        int more = (s.days.Length - s.day) * s.dayPoints;
        v.soFarText.text = (more > 0 ? $"The days to come are worth {more} more, and the battle {s.battlePoints}" : $"The battle tomorrow is worth {s.battlePoints}") + ": nothing is decided yet.";
        Rows(dayRows, v.dayRows, s.best?.rows, false);
        v.dayEmpty.text = s.best?.rows == null || s.best.rows.Length == 0 ? "Nobody has points today yet. Be the first!" : "";
        long mine = s.best?.score ?? 0;
        v.chestsTitle.text = $"Your chests today: {mine:N0} points";
        int due = 0;
        for (int i = 0; i < v.chests.Length; i++)
        {
            var c = v.chests[i];
            bool on = s.tiers != null && i < s.tiers.Length;
            c.root.SetActive(on);
            if (!on) continue;
            var t = s.tiers[i];
            bool reached = mine >= t.points;
            if (reached && !t.claimed) due++;
            c.need.text = t.claimed ? "Claimed" : t.points.ToString("N0");
            c.back.color = reached && !t.claimed ? v.gold : t.claimed ? v.good : v.card;
            chestTiles[i].Show(Wire.EventRewardWire.Items(t.rewards));
        }
        v.claim.interactable = due > 0;
        v.claimLabel.text = due == 0 ? "No chest to claim" : due == 1 ? "Claim a chest" : $"Claim {due} chests";
    }

    void Rows(List<BoardRowView> rows, RectTransform parent, Wire.BoardRowWire[] list, bool plain)
    {
        list ??= new Wire.BoardRowWire[0];
        while (rows.Count < list.Length) rows.Add(UnityEngine.Object.Instantiate(v.rowTemplate, parent, false));
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].gameObject.SetActive(i < list.Length);
            if (i < list.Length) rows[i].Show(list[i].rank, list[i].name, list[i].score, list[i].me);
        }
    }

    void FillVote()
    {
        v.voteTitle.text = $"Who leads {s.kingdom}?";
        int most = Mathf.Max(1, s.candidates.Select(c => c.votes).DefaultIfEmpty(0).Max());
        for (int i = 0; i < v.candidates.Length; i++)
        {
            var c = v.candidates[i];
            c.root.SetActive(i < s.candidates.Length);
            if (i >= s.candidates.Length) continue;
            var x = s.candidates[i];
            bool mine = s.myVote == x.id;
            c.back.color = mine ? v.gold : v.card;
            c.face.Show(GameCatalog.Instance != null ? GameCatalog.Instance.Hero(x.who.avatar) : null, true, x.who.name.Length > 0 ? x.who.name.Substring(0, 1) : "?");
            c.who.text = x.who.name;
            c.alliance.text = $"Leads {x.alliance}, {x.power:N0} power";
            c.votes.text = $"{x.votes} vote{(x.votes == 1 ? "" : "s")}";
            c.bar.SetInstant(x.votes / (float)most);
            c.vote.gameObject.SetActive(s.electing && s.canVote);
            c.voteBack.sprite = mine ? v.buttonTeal : v.buttonGold;
            c.voteLabel.text = mine ? "Your vote" : "Vote";
        }
        v.noCandidates.text = s.candidates.Length == 0 ? "No alliance of this kingdom is led by a player yet." : "";
        v.voteNote.text = !s.electing ? $"{King(s.king)} was elected. The next election is in the next war." : s.canVote ? $"Your vote counts {s.voteCounts}: that many of your members played this week." : "The leaders of the alliances vote. Tell yours who should be King!";
        string[] rules = { "Only alliance leaders vote, one vote each. It can be changed until the end.", "A vote counts as much as the alliance has members who played in the last 7 days.", "Equal votes: the stronger alliance. No votes at all: the strongest one." };
        string[] king = { $"picks the {s.seats} fighters and {s.substitutes} substitutes", "picks the hour, if the kingdom leads after day 5", "stays King until the next election", "wears a frame of their own" };
        for (int i = 0; i < v.voteRules.Length; i++) v.voteRules[i].text = rules[i];
        for (int i = 0; i < v.kingRules.Length; i++) v.kingRules[i].text = king[i];
    }

    void FillPick()
    {
        if (!picking)
        {
            picking = true;   // from here on the page shows the King's choice, not the server's
            picks.Clear();
            foreach (var x in s.signups) picks[x.id] = x.pick;
            hour = Array.FindIndex(s.slots, x => x.set);
        }
        int first = picks.Values.Count(p => p == 1), second = picks.Values.Count(p => p == 2);
        v.pickCount.text = $"Fighters {first} of {s.seats}";
        v.subCount.text = $"Substitutes {second} of {s.substitutes}. They get in when a fighter is not there 5 minutes after the start.";
        v.pickSigned.text = $"{s.signCount} signed up. Tap: fighter, substitute, nobody";
        v.fightTooLabel.text = s.signed ? "I don't fight" : "I fight too";
        v.noSigned.text = s.signups.Length == 0 ? "Nobody has signed up yet." : "";
        while (signs.Count < s.signups.Length)
        {
            var row = UnityEngine.Object.Instantiate(v.signTemplate, v.signs, false);
            int n = signs.Count;
            row.tap.onClick.AddListener(() => { if (n < s.signups.Length) Turn(s.signups[n]); });
            signs.Add(row);
        }
        for (int i = 0; i < signs.Count; i++)
        {
            signs[i].gameObject.SetActive(i < s.signups.Length);
            if (i < s.signups.Length) signs[i].Show(s.signups[i], picks.GetValueOrDefault(s.signups[i].id));
        }
        v.hourText.text = !s.hourOpen ? "The King of the kingdom that leads after day 5 chooses it for both, on day 6." : s.setsHour ? $"{s.kingdom} leads: you choose for both kingdoms." : $"{s.foe} leads: its King chooses for both.";
        for (int i = 0; i < v.hours.Length; i++)
        {
            v.hours[i].root.SetActive(i < s.slots.Length);
            if (i >= s.slots.Length) continue;
            v.hours[i].text.text = When(s.slots[i].startsUtc);
            v.hours[i].back.color = i == hour || hour < 0 && s.slots[i].set ? v.gold : v.card;
        }
    }

    void FillEnd()
    {
        v.endTitle.text = s.won ? $"{s.kingdom} wins the war!" : $"{s.foe} wins the war";
        v.endMine.text = s.points.ToString();
        v.endFoe.text = s.foePoints.ToString();
        v.endBar.SetInstant(s.points / (float)Mathf.Max(1, s.points + s.foePoints));
        for (int i = 0; i < v.endDays.Length; i++)
        {
            bool last = i == s.days.Length;
            if (i > s.days.Length) continue;
            int mine = last ? s.battle.points : s.days[i].points, foe = last ? s.battle.foePoints : s.days[i].foePoints;
            v.endDays[i].title.text = last ? "Samudra Manthan" : s.days[i].name;
            v.endDays[i].mine.text = mine.ToString();
            v.endDays[i].foe.text = foe.ToString();
            v.endDays[i].bar.SetInstant(mine / (float)Mathf.Max(1, mine + foe));
        }
        v.endYou.text = s.myPlace > 0 ? $"Place {s.myPlace} in {s.kingdom}" : "You had no points this week";
        v.endPlace.text = s.myPlace > 0 ? $"{s.myWeek:N0} points in the week" + (s.myPlace <= s.bestPlaces ? $", one of the best {s.bestPlaces}!" : "") : "Next month is another war.";
        var got = Wire.EventRewardWire.Items(s.won ? s.win : s.lose);
        if (s.myPlace > 0 && s.myPlace <= s.bestPlaces) got.AddRange(Wire.EventRewardWire.Items(s.bestRewards));
        endTiles.Show(RewardItem.Merge(got));
        v.endBlessing.text = s.won ? $"+{s.blessing}% production and +{s.blessing}% march speed for everyone in {s.kingdom}, until the next war." : $"The winners' blessing is on {s.foe} until the next war.";
        Rows(endRows, v.endRows, s.week, true);
        v.takeLabel.text = s.paid ? "Close" : "Take the rewards";
    }
}
