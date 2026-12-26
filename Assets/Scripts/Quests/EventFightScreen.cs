using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Boss Rush and Tandava (events 3 and 6), from their cards on the Live tab. Fight sends the campaign lineup; the server
/// fights and answers with the match, which the Battle scene plays. Coming back opens this screen again.</summary>
public class EventFightScreen
{
    const float RefreshSeconds = 30f;
    const int SeenRows = 7;

    /// <summary>The event to open when the Town loads (after its fight, or after setting the team).</summary>
    public static string Reopen;
    static string lastResult;   // of the fight just watched

    readonly EventFightView v;
    readonly RewardTiles tiles;
    readonly List<BoardRowView> rows = new List<BoardRowView>();
    WorldServer.FightState s;
    string type = "";
    bool busy;
    int looking = -1;
    float asked;

    public Action OpenShop;
    public bool IsOpen => v.gameObject.activeSelf;

    public EventFightScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.eventFight, canvasRoot, false);
        v.name = "EventFight";
        UiKit.Stretch((RectTransform)v.transform);
        tiles = new RewardTiles(v.inside, v.tilePrefab, 80f);
        v.rowTemplate.gameObject.SetActive(false);
        v.back.onClick.AddListener(Close);
        v.fight.onClick.AddListener(Fight);
        v.tokens.onClick.AddListener(() => OpenShop?.Invoke());
        v.team.change.onClick.AddListener(() => { Reopen = type; SceneTransition.Load(GameScenes.Lineup); });
        v.rankRewards.onClick.AddListener(() => { if (s != null) EventRanks.Show(v.transform.parent, "Rank prizes", s.ranks, s.board.rank); });
        for (int i = 0; i < v.chests.Length; i++)
        {
            int n = i;
            v.chests[i].tap.onClick.AddListener(() => { looking = n; if (s != null) FillChests(); });
            v.chests[i].claim.onClick.AddListener(() => Claim(n));
        }
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open(string eventType)
    {
        if (type != eventType) s = null;
        type = eventType;
        looking = -1;
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        v.last.text = lastResult ?? "";
        lastResult = null;
        v.tint.color = EventLook.Of(type).color;
        v.team.Show();
        if (s != null) Fill();
        else { v.title.text = LiveEvents.List.FirstOrDefault(e => e.type == type)?.name ?? ""; v.fight.interactable = false; v.toNext.text = "Asking the server..."; }
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);   // the card follows
    }

    async void Load()
    {
        if (busy) return;
        busy = true;
        asked = Time.unscaledTime;
        string of = type;
        try
        {
            var (reply, error) = await WorldServer.EventFightAsync(of);
            if (v == null || !IsOpen || of != type) return;
            if (reply?.state == null) { if (s == null) v.toNext.text = error; v.callout.Say(error, (RectTransform)v.timer.transform); return; }
            s = reply.state;
            Fill();
        }
        finally { busy = false; }
    }

    async void Fight()
    {
        if (busy || s == null) return;
        if (s.tries == 0) { v.callout.Say("No tries left today. A new boss comes tomorrow.", (RectTransform)v.fight.transform); return; }
        var lineup = TeamStripView.Lineup();
        busy = true;
        v.fight.interactable = false;
        try
        {
            var (reply, error) = await WorldServer.FightEventAsync(type, SquadLoadoutWrap.Json(lineup.entries));
            if (v == null) return;
            v.fight.interactable = true;
            if (reply?.fight?.record == null) { v.callout.Say(error ?? "The fight didn't start", (RectTransform)v.fight.transform); return; }
            s = reply.state;
            lastResult = reply.fight.text;
            Quests.Report(Quests.Battle);
            var cant = Replays.Watch(reply.fight.record, false, reply.fight.head, reply.fight.text);
            if (cant == null) { Reopen = type; return; }
            v.last.text = lastResult;   // it counted, only the show is missing
            lastResult = null;
            Fill();
            v.callout.Say("This fight can't be shown, but it counted.", (RectTransform)v.fight.transform);
        }
        finally { busy = false; }
    }

    async void Claim(int i)
    {
        if (busy || s == null || i >= s.tiers.Length) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.ClaimEventFightAsync(type, s.tiers[i].points);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.chests[i].claim.transform); return; }
            string label = s.tiers[i].label;
            s = reply.state;
            looking = -1;
            Fill();
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), $"{label} chest");
            LiveEvents.TakeRewards();
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- drawing

    static DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);

    void Tick()
    {
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (s == null || SceneTransition.Busy) return;   // not while a fight loads: a reload would show its result
        var reset = Utc(s.resetUtc);
        v.timer.text = (s.resetUtc == s.endsUtc ? "Ends in " : "New boss in ") + LiveEvents.Left(reset);
        if (Time.unscaledTime - asked > (reset <= LiveEvents.Now ? 2f : RefreshSeconds)) Load();
    }

    void Fill()
    {
        v.title.text = s.name;
        v.foeName.text = s.title;
        var cat = GameCatalog.Instance;
        bool one = s.enemies.Length == 1;
        Sprite Art(int i) => cat != null && i < s.enemies.Length && cat.Hero(s.enemies[i].hero) is HeroDefinition h ? HeroMenuArt.Portrait(h) : null;
        void Put(Image img, Sprite art) { img.sprite = art; img.enabled = art != null; }
        Put(v.boss, one ? Art(0) : null);
        for (int i = 0; i < v.foes.Length; i++) Put(v.foes[i], one ? null : Art(i));
        v.ruleBox.SetActive(!string.IsNullOrEmpty(s.rule));
        v.rule.text = s.rule;
        v.about.text = s.about;
        bool boss = s.tries >= 0;
        v.next.text = boss ? "" : "New enemies every Monday";
        var coming = s.coming ?? new WorldServer.FightDay[0];
        v.coming.SetActive(coming.Length > 0);
        for (int i = 0; i < v.comingFaces.Length; i++)
        {
            v.comingFaces[i].gameObject.SetActive(i < coming.Length);
            if (i >= coming.Length) continue;
            v.comingFaces[i].Show(cat.Hero(coming[i].hero));
            v.comingDays[i].text = coming[i].day;
        }
        v.tryBox.SetActive(boss);
        v.roundBox.SetActive(!boss);
        if (boss) FillTries();
        else
        {
            v.rounds.text = s.rounds > 0 ? s.rounds.ToString() : "–";
            v.best.text = s.bestText;
            v.sub.text = s.sub;
        }
        v.boardTitle.text = boss ? "This week" : "Fastest this week";
        v.boardSub.text = boss ? "Best try of each day, added up" : "Rounds, then HP left";
        v.fight.interactable = true;
        v.fightLabel.text = s.tries < 0 ? "Fight" : s.tries == 0 ? "No tries left" : $"Fight ({s.tries} left)";
        FillChests();
        var list = s.board.rows ?? new WorldServer.BoardRowWire[0];
        while (rows.Count < list.Length) rows.Add(UnityEngine.Object.Instantiate(v.rowTemplate, v.rows, false));
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].gameObject.SetActive(i < list.Length);
            if (i < list.Length) rows[i].Show(list[i].rank, list[i].name, list[i].score, list[i].me, list[i].text);
        }
        v.emptyBoard.gameObject.SetActive(list.Length == 0);
        v.mine.gameObject.SetActive(s.board.rank == 0 || s.board.rank > SeenRows);   // else the list already shows it
        v.mine.Show(s.board.rank, "You", s.board.score, true, s.board.rank == 0 ? "–" : s.board.text);
        Tick();
    }

    /// <summary>Boss Rush: a box for each try: its damage, the best one gold, the ones left dashed out.</summary>
    void FillTries()
    {
        var done = s.trials ?? new long[0];
        for (int i = 0; i < v.tryNames.Length; i++)
        {
            bool on = i < s.triesPerDay, used = i < done.Length, best = used && done[i] == s.best;
            v.tryLines[i].gameObject.SetActive(on);
            if (!on) continue;
            v.tryNames[i].text = $"Try {i + 1}" + (best ? ", best" : "");
            v.tryValues[i].text = used ? done[i].ToString("N0") : "Not used";
            v.tryBacks[i].color = best ? v.tryBest : used ? v.tryUsed : v.tryFree;
            v.tryLines[i].color = best ? v.tryBestLine : v.tryLine;
        }
    }

    void FillChests()
    {
        v.toNext.text = s.toNext;
        int reachedCount = s.tiers.Count(t => t.points <= s.best);
        v.bar.Value = s.tiers.Length == 0 || reachedCount == 0 ? 0f : reachedCount == s.tiers.Length ? 1f : (reachedCount - 0.5f) / s.tiers.Length;   // up to the last chest reached
        if (looking < 0) looking = Mathf.Max(0, Array.FindIndex(s.tiers, t => !t.claimed));
        for (int i = 0; i < v.chests.Length; i++)
        {
            var c = v.chests[i];
            c.root.SetActive(i < s.tiers.Length);
            if (i >= s.tiers.Length) continue;
            var t = s.tiers[i];
            bool reached = s.best >= t.points;
            c.art.sprite = t.claimed ? v.openChest : v.chestArt[Mathf.Min(i, v.chestArt.Length - 1)];
            c.art.color = reached ? Color.white : new Color(1f, 1f, 1f, 0.6f);
            c.points.text = t.label;
            c.claim.gameObject.SetActive(reached && !t.claimed);
            c.state.text = t.claimed ? "Claimed" : "";
        }
        var shown = looking < s.tiers.Length ? s.tiers[looking] : null;
        v.insideLabel.text = shown != null ? $"In the {shown.label} chest" : "";
        tiles.Show(shown != null ? WorldServer.EventRewardWire.Items(shown.rewards) : new List<RewardItem>());
    }
}

/// <summary>An event's prizes by rank, in the shared tier popup.</summary>
public static class EventRanks
{
    public static void Show(Transform parent, string title, WorldServer.RankBandWire[] bands, int rank, string sub = "For the whole event.")
    {
        bands ??= new WorldServer.RankBandWire[0];
        int from = 1, me = -1;
        var list = new List<TierRewards.Tier>();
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
        TierRewards.Show(parent, title, sub, "Prizes come by Mail when it ends.", list, me, "You");
    }
}
