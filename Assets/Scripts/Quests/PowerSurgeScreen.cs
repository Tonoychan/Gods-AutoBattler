using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The Power Surge event's screen (event 23), opened from its card on the Live tab. Everything on it comes from the
/// server; it is asked again every 20 s while open, after a claim, and when the day ends.
/// </summary>
public class PowerSurgeScreen
{
    const float RefreshSeconds = 20f;
    const int SeenRows = 6;   // rows of the board that show without scrolling

    readonly PowerSurgeView v;
    readonly Action<QuestGo> go;
    readonly List<BoardRowView> rows = new List<BoardRowView>();
    readonly List<RewardTileView> tiles = new List<RewardTileView>();
    WorldServer.SurgeState s;
    bool total, busy;
    int looking = -1;   // the chest whose contents show
    float asked;

    public bool IsOpen => v.gameObject.activeSelf;

    public PowerSurgeScreen(RectTransform canvasRoot, Action<QuestGo> go)
    {
        this.go = go;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.powerSurge, canvasRoot, false);
        v.name = "PowerSurge";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        v.rowTemplate.gameObject.SetActive(false);
        v.todayTab.onClick.AddListener(() => ShowBoard(false));
        v.totalTab.onClick.AddListener(() => ShowBoard(true));
        v.rankRewards.onClick.AddListener(ShowRanks);
        for (int i = 0; i < v.chests.Length; i++)
        {
            int n = i;
            v.chests[i].tap.onClick.AddListener(() => { looking = n; FillChests(); });
            v.chests[i].claim.onClick.AddListener(() => Claim(n));
        }
        for (int i = 0; i < v.items.Length; i++)
        {
            int n = i;
            v.items[i].go.onClick.AddListener(() => { if (Today is { } d && n < d.items.Length) go(Where(d.items[n].kind)); });
        }
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    WorldServer.SurgeDay Today => s != null && !s.results && s.day < s.days.Length ? s.days[s.day] : null;

    static QuestGo Where(string kind) => kind switch
    {
        "build" => QuestGo.Buildings, "research" => QuestGo.Academy, "summon" => QuestGo.Summon,
        "trainHours" => QuestGo.Gurukul, "pilgrimage" => QuestGo.Tirtha, "campaignWin" => QuestGo.Campaign, "skillUpgrade" => QuestGo.Skills,
        "heroLevel" or "heroStar" => QuestGo.Heroes, _ => QuestGo.World,
    };

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        total = s != null && s.results;
        looking = -1;
        if (s != null) Fill();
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
            var (reply, error) = await WorldServer.PowerSurgeAsync();
            if (v == null || !IsOpen) return;
            if (reply?.state == null)
            {
                if (s == null) v.theme.text = error;
                v.callout.Say(error, (RectTransform)v.timer.transform);
                return;
            }
            bool first = s == null;
            s = reply.state;
            if (first) total = s.results;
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
            var (reply, error) = await WorldServer.ClaimPowerSurgeAsync(s.tiers[i].points);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.chests[i].claim.transform); return; }
            s = reply.state;
            looking = -1;
            Fill();
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), $"{s.tiers[i].points:N0} point chest");
            LiveEvents.TakeRewards();
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- drawing

    static DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);

    void Tick()
    {
        if (s == null) return;
        var end = Utc(s.results ? s.endsUtc : s.dayEndsUtc);
        v.timer.text = (s.results ? "Ends in " : "Day ends in ") + LiveEvents.Left(end);
        if (Time.unscaledTime - asked > (end <= LiveEvents.Now ? 2f : RefreshSeconds)) Load();
    }

    void Fill()
    {
        v.title.text = s.name;
        for (int i = 0; i < v.days.Length; i++)
        {
            var d = v.days[i];
            bool results = i == s.days.Length, on = i == Mathf.Min(s.day, s.days.Length);
            d.back.gameObject.SetActive(i <= s.days.Length);
            if (i > s.days.Length) continue;
            d.back.color = on ? v.dayNow : i < s.day ? v.dayDone : v.dayLater;
            d.title.color = d.sub.color = on ? v.dayNowText : v.dayText;
            d.title.text = results ? "Results" : s.days[i].tab;
            d.sub.text = on ? "Today" : i == s.day + 1 ? "Tomorrow" : i < s.day ? $"{s.days[i].score:N0} points" : $"Day {i + 1}";
        }

        var today = Today;
        v.theme.text = today != null ? "Today: " + today.name : "The week is over";
        for (int i = 0; i < v.items.Length; i++)
        {
            var it = today != null && i < today.items.Length ? today.items[i] : null;
            v.items[i].root.SetActive(it != null);
            if (it == null) continue;
            v.items[i].text.text = it.text;
            v.items[i].points.text = $"+{it.points:N0}" + (string.IsNullOrEmpty(it.unit) ? "" : $"\n<size=62%><color=#6B5240>{it.unit}</color></size>");
            var icon = v.icons.FirstOrDefault(x => x.kind == it.kind)?.icon;
            v.items[i].icon.sprite = icon;
            v.items[i].icon.enabled = icon != null;
        }
        v.nextTheme.text = today == null ? "Prizes for the whole week come by Mail."
            : s.day + 1 < s.days.Length ? $"Tomorrow: {s.days[s.day + 1].name}" : "Tomorrow: the results of the week";
        FillChests();
        FillBoard();
        Tick();
    }

    void FillChests()
    {
        long have = s.results ? s.total.score : s.today.score;
        v.points.text = s.results ? $"{have:N0} points this week" : $"{have:N0} points today";
        var next = s.results ? null : s.tiers.FirstOrDefault(t => t.points > have);
        v.toNext.text = s.results ? "" : next != null ? $"{next.points - have:N0} to the next chest" : "Every chest is reached!";
        v.bar.Value = s.results ? 1f : BarAt(have);
        if (looking < 0) looking = Mathf.Max(0, Array.FindIndex(s.tiers, t => !t.claimed));   // the next one to open
        for (int i = 0; i < v.chests.Length; i++)
        {
            var c = v.chests[i];
            bool on = i < s.tiers.Length && !s.results;
            c.root.SetActive(on);
            if (!on) continue;
            var t = s.tiers[i];
            bool reached = have >= t.points;
            c.art.sprite = t.claimed ? v.openChest : v.chestArt[Mathf.Min(i, v.chestArt.Length - 1)];
            c.art.color = reached ? Color.white : new Color(1f, 1f, 1f, 0.6f);
            c.points.text = t.points.ToString("N0");
            c.claim.gameObject.SetActive(reached && !t.claimed);
            c.state.text = t.claimed ? "Claimed" : "";
        }
        var shown = !s.results && looking < s.tiers.Length ? s.tiers[looking] : null;
        v.insideLabel.text = shown != null ? $"Inside the {shown.points:N0} point chest" : "";
        FillTiles(shown != null ? WorldServer.EventRewardWire.Items(shown.rewards) : new List<RewardItem>());
    }

    /// <summary>The chests stand evenly under the bar: between two of them the bar grows with the points between them.</summary>
    float BarAt(long have)
    {
        int n = s.tiers.Length;
        float before = 0f;
        long from = 0;
        for (int i = 0; i < n; i++)
        {
            float at = (i + 0.5f) / n;
            if (have < s.tiers[i].points) return Mathf.Lerp(before, at, (have - from) / (float)(s.tiers[i].points - from));
            (before, from) = (at, s.tiers[i].points);
        }
        return 1f;
    }

    void FillTiles(List<RewardItem> items)
    {
        while (tiles.Count < items.Count)
        {
            const float size = 100f;
            var slot = new GameObject("Slot", typeof(RectTransform));
            slot.transform.SetParent(v.inside, false);
            ((RectTransform)slot.transform).sizeDelta = new Vector2(size, size);
            var t = UnityEngine.Object.Instantiate(v.tilePrefab, slot.transform, false);
            var rt = (RectTransform)t.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);   // its picture sits at the top, the name under it
            rt.anchoredPosition = Vector2.zero;
            rt.localScale = Vector3.one * (size / t.background.rectTransform.rect.width);
            if (t.label != null) t.label.gameObject.SetActive(false);
            tiles.Add(t);
        }
        for (int i = 0; i < tiles.Count; i++)
        {
            tiles[i].transform.parent.gameObject.SetActive(i < items.Count);
            if (i < items.Count) tiles[i].Show(items[i]);
        }
    }

    void ShowBoard(bool whole)
    {
        total = whole;
        if (s != null) FillBoard();
    }

    void FillBoard()
    {
        v.todayBack.color = total ? v.tabOff : v.tabOn;
        v.totalBack.color = total ? v.tabOn : v.tabOff;
        v.todayLabel.color = total ? v.tabOffText : v.tabOnText;
        v.totalLabel.color = total ? v.tabOnText : v.tabOffText;
        v.todayLabel.text = s.results ? "Last day" : "Today";
        var b = total ? s.total : s.today;
        var list = b.rows ?? new WorldServer.BoardRowWire[0];
        while (rows.Count < list.Length) rows.Add(UnityEngine.Object.Instantiate(v.rowTemplate, v.rows, false));
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].gameObject.SetActive(i < list.Length);
            if (i < list.Length) rows[i].Show(list[i].rank, list[i].name, list[i].score, list[i].me);
        }
        v.emptyBoard.gameObject.SetActive(list.Length == 0);
        v.mine.gameObject.SetActive(b.rank == 0 || b.rank > SeenRows);   // else the list already shows it
        v.mine.Show(b.rank, "You", b.score, true);
    }

    void ShowRanks()
    {
        if (s == null) return;
        var bands = (total ? s.totalRanks : s.dailyRanks) ?? new WorldServer.RankBandWire[0];
        int rank = (total ? s.total : s.today).rank, from = 1;
        var list = new List<TierRewards.Tier>();
        int me = -1;
        for (int i = 0; i < bands.Length; i++)
        {
            if (me < 0 && rank > 0 && rank <= bands[i].rankUpTo) me = i;
            list.Add(new TierRewards.Tier
            {
                rank = from == bands[i].rankUpTo ? $"#{from}" : $"#{from} – {bands[i].rankUpTo}", chest = Mathf.Max(0, TierRewards.Divine - i),
                dim = i == bands.Length - 1, items = WorldServer.EventRewardWire.Items(bands[i].rewards),
            });
            from = bands[i].rankUpTo + 1;
        }
        TierRewards.Show(v.transform.parent, total ? "Whole week prizes" : "Today's prizes", total ? "For the points of all days together." : "A new board starts every day.",
            "Prizes come by Mail when it ends.", list, me, "You");
    }
}
