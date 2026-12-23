using System;
using System.Linq;
using UnityEngine;

/// <summary>The Alliance Duel event's screen (event 20), opened from its card on the Live tab. Everything on it comes from the server,
/// asked again every 20 s while open and after a claim.</summary>
public class AllianceDuelScreen
{
    const float RefreshSeconds = 20f;

    readonly AllianceDuelView v;
    readonly RewardTiles dayTiles, wonTiles, lostTiles;
    WorldServer.DuelState s;
    bool busy;
    float asked;

    public Action OpenShop;
    public bool IsOpen => v.gameObject.activeSelf;

    public AllianceDuelScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.allianceDuel, canvasRoot, false);
        v.name = "AllianceDuel";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        v.tokens.onClick.AddListener(() => OpenShop?.Invoke());
        dayTiles = new RewardTiles(v.dayTiles, v.tilePrefab, 84f);
        wonTiles = new RewardTiles(v.wonTiles, v.tilePrefab, 84f);
        lostTiles = new RewardTiles(v.lostTiles, v.tilePrefab, 84f);
        for (int i = 0; i < v.days.Length; i++) { int n = i; v.days[i].button.onClick.AddListener(() => TellDay(n)); }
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
        if (s != null) Fill(); else v.transform.Wait(v.timer);
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);   // the card and the red dots follow
    }

    async void Load()
    {
        if (busy) return;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            var (reply, error) = await WorldServer.AllianceDuelAsync();
            if (v == null || !IsOpen) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.timer.transform); return; }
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
            var (reply, error) = await WorldServer.ClaimAllianceDuelAsync(s.tiers[i].points);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.chests[i].claim.transform); return; }
            string chest = $"{s.tiers[i].points:N0} point chest";
            s = reply.state;
            Fill();
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), chest);
            LiveEvents.TakeRewards();
            LiveEvents.Refresh(true);   // the tokens on the pill
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- drawing

    void Tick()
    {
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (s == null) return;
        var end = new DateTime(WorldMarchMapper.Ticks(s.results ? s.endsUtc : s.dayEndsUtc), DateTimeKind.Utc);
        v.timer.text = (s.results ? "Next duel in " : "Day ends in ") + LiveEvents.Left(end);
        if (Time.unscaledTime - asked > (end <= LiveEvents.Now ? 2f : RefreshSeconds)) Load();
    }

    static string Result(WorldServer.DuelDay d) => d.mine > d.foe ? "Won" : d.foe > d.mine ? "Lost" : "Draw";

    void TellDay(int i)
    {
        if (s == null) return;
        var at = (RectTransform)v.days[i].button.transform;
        if (i >= s.days.Length) v.callout.Say(s.results ? "The duel is decided." : "The seventh day shows who won the week.", at);
        else if (i > s.day) v.callout.Say($"{s.days[i].weekday}: {s.days[i].name}", at);
        else v.callout.Say($"{s.days[i].name}\nYou {s.days[i].mine:N0}, they {s.days[i].foe:N0}", at);
    }

    void Fill()
    {
        v.transform.Ready();
        v.title.text = s.name;
        FillSide(v.mine, s.inAlliance ? s.mine : null, "No alliance");
        FillSide(v.foe, s.inAlliance ? s.foe : null, "No rival yet");
        long both = s.inAlliance ? s.mine.score + s.foe.score : 0;
        v.share.Value = both > 0 ? s.mine.score / (float)both : 0.5f;
        v.daysWon.text = $"{s.wins} : {s.foeWins}";
        v.daysWonLabel.text = !s.results || !s.inAlliance ? "days won" : s.weekWon ? "You won the week!" : "They won the week";

        for (int i = 0; i < v.days.Length; i++)
        {
            var c = v.days[i];
            bool result = i == s.days.Length, today = i == s.day;
            c.button.gameObject.SetActive(i <= s.days.Length);
            if (i > s.days.Length) continue;
            c.today.SetActive(today);
            c.weekday.text = result ? new DateTime(WorldMarchMapper.Ticks(s.endsUtc), DateTimeKind.Utc).AddMinutes(-1).ToString("ddd", System.Globalization.CultureInfo.InvariantCulture) : s.days[i].weekday;
            c.text.text = result ? "Result" : today ? "Today" : i < s.day ? Result(s.days[i]) : s.days[i].tab;
            c.back.color = today ? v.todayColor : result || i > s.day || s.days[i].mine == s.days[i].foe ? v.otherColor : s.days[i].mine > s.days[i].foe ? v.wonColor : v.lostColor;
        }

        v.theme.text = s.results ? "The week is over" : $"Today: {s.days[s.day].name}";
        var last = s.day > 0 && s.day - 1 < s.days.Length && s.inAlliance ? s.days[s.day - 1] : null;
        v.yesterday.text = last != null ? $"Yesterday: {Result(last).ToLowerInvariant()}, {last.mine:N0} to {last.foe:N0}" : "The same as in Power Surge: your actions count for both.";
        var items = s.items ?? new WorldServer.SurgeItem[0];
        for (int i = 0; i < v.items.Length; i++)
        {
            var it = i < items.Length ? items[i] : null;
            v.items[i].root.SetActive(it != null);
            if (it == null) continue;
            v.items[i].text.text = string.IsNullOrEmpty(it.unit) ? it.text : $"{it.text} <size=75%>({it.unit})</size>";
            v.items[i].points.text = $"+{it.points:N0}";
            var icon = v.icons.FirstOrDefault(x => x.kind == it.kind)?.icon;
            v.items[i].icon.sprite = icon;
            v.items[i].icon.enabled = icon != null;
        }

        v.part.text = s.results ? "No points today" : $"Your part: {s.score:N0}";
        v.cap.text = s.results ? "Unopened chests came by Mail. The next duel starts tomorrow." : $"at most {s.cap:N0} a day";
        v.bar.Value = PowerSurgeScreen.BarAt(s.tiers, s.score);
        for (int i = 0; i < v.chests.Length; i++)
        {
            var c = v.chests[i];
            c.root.SetActive(i < s.tiers.Length);
            if (i >= s.tiers.Length) continue;
            var t = s.tiers[i];
            bool reached = !s.results && s.score >= t.points;
            c.art.sprite = t.claimed ? v.openChest : v.chestArt[Mathf.Min(i, v.chestArt.Length - 1)];
            c.art.color = reached ? Color.white : new Color(1f, 1f, 1f, 0.6f);
            c.points.text = t.points.ToString("N0");
            c.claim.gameObject.SetActive(reached && !t.claimed);
            c.state.text = t.claimed ? "Claimed" : "";
        }
        v.noteBox.SetActive(!string.IsNullOrEmpty(s.note));
        v.note.text = s.note;

        dayTiles.Show(WorldServer.EventRewardWire.Items(s.dayWon));
        wonTiles.Show(WorldServer.EventRewardWire.Items(s.weekWonPays));
        lostTiles.Show(WorldServer.EventRewardWire.Items(s.weekLostPays));
        Tick();
    }

    static void FillSide(AllianceDuelView.Side v, WorldServer.DuelSide side, string none)
    {
        v.emblem.gameObject.SetActive(side != null);
        if (side != null) v.emblem.Set(side.emblem, side.color);
        v.name.text = side != null ? $"[{side.tag}] {side.name}" : none;
        v.score.text = side != null ? side.score.ToString("N0") : "";
    }
}
