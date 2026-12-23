using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>The Battle Honors event's screen (event 17), opened from its card on the Live tab. Everything on it comes from the server,
/// asked again every 20 s while open and after a claim.</summary>
public class BattleHonorsScreen
{
    const float RefreshSeconds = 20f;
    const int SeenRows = 6;   // rows of the board that show without scrolling

    readonly BattleHonorsView v;
    readonly List<BoardRowView> rows = new List<BoardRowView>();
    readonly RewardTiles tiles;
    WorldServer.HonorsState s;
    bool alliances, busy;
    int looking = -1;   // the chest whose contents show
    float asked;

    public Action OpenShop;
    public bool IsOpen => v.gameObject.activeSelf;

    public BattleHonorsScreen(RectTransform canvasRoot, Action<QuestGo> go)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.battleHonors, canvasRoot, false);
        v.name = "BattleHonors";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        v.tokens.onClick.AddListener(() => OpenShop?.Invoke());
        v.toMap.onClick.AddListener(() => go(QuestGo.World));
        v.rowTemplate.gameObject.SetActive(false);
        tiles = new RewardTiles(v.inside, v.tilePrefab, 90f);
        v.playersTab.onClick.AddListener(() => ShowBoard(false));
        v.alliancesTab.onClick.AddListener(() => ShowBoard(true));
        v.rankRewards.onClick.AddListener(ShowRanks);
        for (int i = 0; i < v.chests.Length; i++)
        {
            int n = i;
            v.chests[i].tap.onClick.AddListener(() => { looking = n; FillChests(); });
            v.chests[i].claim.onClick.AddListener(() => Claim(n));
        }
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        looking = -1;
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
            var (reply, error) = await WorldServer.BattleHonorsAsync();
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
            var (reply, error) = await WorldServer.ClaimBattleHonorsAsync(s.tiers[i].points);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.chests[i].claim.transform); return; }
            s = reply.state;
            looking = -1;
            Fill();
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), $"{s.tiers[i].points:N0} point chest");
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
        var end = new DateTime(WorldMarchMapper.Ticks(s.endsUtc), DateTimeKind.Utc);
        v.timer.text = "Ends in " + LiveEvents.Left(end);
        if (Time.unscaledTime - asked > (end <= LiveEvents.Now ? 2f : RefreshSeconds)) Load();
    }

    void Fill()
    {
        v.transform.Ready();
        v.title.text = s.name;
        for (int i = 0; i < v.items.Length; i++)
        {
            var it = i < s.items.Length ? s.items[i] : null;
            v.items[i].root.SetActive(it != null);
            if (it == null) continue;
            v.items[i].text.text = it.text;
            v.items[i].sub.text = it.sub;
            v.items[i].points.text = $"+{it.points:N0}";
            var icon = v.icons.FirstOrDefault(x => x.kind == it.kind)?.icon;
            v.items[i].icon.sprite = icon;
            v.items[i].icon.enabled = icon != null;
        }
        v.weak.text = s.weak;
        var fights = s.fights ?? new WorldServer.HonorFight[0];
        for (int i = 0; i < v.fights.Length; i++)
        {
            v.fights[i].text = i < fights.Length ? fights[i].text : "";
            v.fightPoints[i].text = i < fights.Length ? $"+{fights[i].points:N0}" : "";
        }
        v.noFights.text = fights.Length == 0 ? "Your last fights show here." : "";
        FillChests();
        FillBoard();
        Tick();
    }

    void FillChests()
    {
        long have = s.players.score;
        v.points.text = $"{have:N0} points";
        v.place.text = s.players.rank > 0 ? $"Your place: #{s.players.rank}" : "Not on the board yet";
        var next = s.tiers.FirstOrDefault(t => t.points > have);
        v.toNext.text = next != null ? $"{next.points - have:N0} to the next chest" : "Every chest is reached!";
        v.bar.Value = PowerSurgeScreen.BarAt(s.tiers, have);
        if (looking < 0) looking = Mathf.Max(0, Array.FindIndex(s.tiers, t => !t.claimed));   // the next one to open
        for (int i = 0; i < v.chests.Length; i++)
        {
            var c = v.chests[i];
            c.root.SetActive(i < s.tiers.Length);
            if (i >= s.tiers.Length) continue;
            var t = s.tiers[i];
            bool reached = have >= t.points;
            c.art.sprite = t.claimed ? v.openChest : v.chestArt[Mathf.Min(i, v.chestArt.Length - 1)];
            c.art.color = reached ? Color.white : new Color(1f, 1f, 1f, 0.6f);
            c.points.text = t.points.ToString("N0");
            c.claim.gameObject.SetActive(reached && !t.claimed);
            c.state.text = t.claimed ? "Claimed" : "";
        }
        var shown = looking < s.tiers.Length ? s.tiers[looking] : null;
        v.insideLabel.text = shown != null ? $"In the {shown.points:N0} chest" : "";
        tiles.Show(shown != null ? WorldServer.EventRewardWire.Items(shown.rewards) : new List<RewardItem>());
    }

    void ShowBoard(bool ofAlliances)
    {
        alliances = ofAlliances;
        if (s != null) FillBoard();
    }

    void FillBoard()
    {
        v.playersBack.color = alliances ? v.tabOff : v.tabOn;
        v.alliancesBack.color = alliances ? v.tabOn : v.tabOff;
        v.playersLabel.color = alliances ? v.tabOffText : v.tabOnText;
        v.alliancesLabel.color = alliances ? v.tabOnText : v.tabOffText;
        var b = alliances ? s.alliances : s.players;
        string me = alliances ? "Your alliance" : "You";
        var list = b.rows ?? new WorldServer.BoardRowWire[0];
        while (rows.Count < list.Length) rows.Add(UnityEngine.Object.Instantiate(v.rowTemplate, v.rows, false));
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].gameObject.SetActive(i < list.Length);
            if (i < list.Length) rows[i].Show(list[i].rank, list[i].name, list[i].score, list[i].me, null, me);
        }
        v.emptyBoard.gameObject.SetActive(list.Length == 0);
        bool note = alliances && !string.IsNullOrEmpty(s.note);
        v.noteBox.SetActive(note);
        v.note.text = s.note;
        v.mine.gameObject.SetActive(!note && (b.rank == 0 || b.rank > SeenRows));   // else the list already shows it
        v.mine.Show(b.rank, me, b.score, true, null, me);
    }

    void ShowRanks()
    {
        if (s == null) return;
        EventRanks.Show(v.transform.parent, alliances ? "Alliance prizes" : "Player prizes", alliances ? s.allianceRanks : s.ranks, (alliances ? s.alliances : s.players).rank,
            alliances ? "For every player who scored for the alliance." : "For the whole event.");
    }
}
