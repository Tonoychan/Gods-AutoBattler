using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>The Divine Path pass (event 25), from its card on the Live tab. Points come from quests and event chests; the server
/// keeps them, the claims and the purchase.</summary>
public class DivinePathScreen
{
    readonly DivinePathView v;
    readonly List<DivinePathLevelView> levels = new List<DivinePathLevelView>();
    readonly RewardTiles now, later;
    WorldServer.PassState s;
    bool busy, placed;
    float asked;

    public bool IsOpen => v.gameObject.activeSelf;
    public bool PopupOpen => v.buyPanel.activeSelf || v.choicePanel.activeSelf;

    public DivinePathScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.divinePath, canvasRoot, false);
        v.name = "DivinePath";
        UiKit.Stretch((RectTransform)v.transform);
        now = new RewardTiles(v.nowTiles, v.tilePrefab, 92f);      // nine kinds fit in a row
        later = new RewardTiles(v.laterTiles, v.tilePrefab, 92f);
        v.levelTemplate.gameObject.SetActive(false);
        v.back.onClick.AddListener(Close);
        v.claimAll.onClick.AddListener(() => Claim(0, false, null, v.claimAll.transform));
        v.unlock.onClick.AddListener(OpenBuy);
        v.buyClose.onClick.AddListener(ClosePopup);
        v.choiceClose.onClick.AddListener(ClosePopup);
        v.buy.onClick.AddListener(Buy);
        for (int i = 0; i < v.heroes.Length; i++)
        {
            int n = i;
            v.heroes[i].onClick.AddListener(() =>
            {
                if (s == null || n >= s.choice.Length) return;
                int at = Array.FindIndex(s.divine, x => x.reward.kind == "heroChoice" && !x.claimed);
                if (at >= 0) Claim(at + 1, true, s.choice[n].id, v.heroes[n].transform);
            });
        }
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        ClosePopup();
        placed = false;
        if (s != null) Fill(); else v.levelText.text = "Asking the server...";
        Load();
    }

    public void ClosePopup()
    {
        v.buyPanel.SetActive(false);
        v.choicePanel.SetActive(false);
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
            var (reply, error) = await WorldServer.DivinePathAsync();
            if (v == null || !IsOpen) return;
            if (reply?.state == null) { if (s == null) v.levelText.text = error; return; }
            s = reply.state;
            Fill();
        }
        finally { busy = false; }
    }

    async void Claim(int level, bool divine, string hero, Transform at)
    {
        if (busy || s == null) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.ClaimDivinePathAsync(level, divine, hero);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)at); return; }
            s = reply.state;
            ClosePopup();
            Fill();
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), level > 0 ? $"Level {level}" : "Divine Path");
            LiveEvents.TakeRewards();
            LiveEvents.Refresh(true);
        }
        finally { busy = false; }
    }

    async void Buy()
    {
        if (!GameEnvironment.MockPurchases) { v.callout.Say(GameEnvironment.NoPurchases, (RectTransform)v.buy.transform); return; }
        if (busy) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.BuyDivinePathAsync();
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.buy.transform); return; }
            s = reply.state;
            ClosePopup();
            Fill();
            v.callout.Say("The Divine row is yours!", (RectTransform)v.claimAll.transform);
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- drawing

    static HeroDefinition Hero(string id) => GameCatalog.Instance != null ? GameCatalog.Instance.Hero(id) : null;

    void Tick()
    {
        if (s == null) return;
        var end = new DateTime(WorldMarchMapper.Ticks(s.endsUtc), DateTimeKind.Utc);
        v.timer.text = "Season ends in " + LiveEvents.Left(end);
        if (end <= LiveEvents.Now && Time.unscaledTime - asked > 2f) Load();
    }

    void Fill()
    {
        v.title.text = s.name;
        v.season.text = s.season;
        bool max = s.level >= s.levels;
        v.level.text = s.level.ToString();
        v.levelText.text = $"Level {s.level} of {s.levels}";
        int into = max ? s.points % s.pointsPerLevel : s.points;
        v.toNext.text = max ? $"{s.pointsPerLevel - into} points to the next chest" : $"{s.pointsPerLevel - into} points to level {s.level + 1}";
        v.bar.Value = into / (float)s.pointsPerLevel;
        v.barText.text = $"{into} / {s.pointsPerLevel}";
        v.questDaily.text = $"+{s.questDaily}";
        v.questWeekly.text = $"+{s.questWeekly}";
        v.eventChest.text = $"+{s.eventChestPoints}";
        v.unlock.gameObject.SetActive(!s.owned);
        v.owned.SetActive(s.owned);
        v.choiceArt.sprite = HeroMenuArt.Portrait(Hero(s.choice[0].id));
        v.frameFace.Show(PlayerAvatar.Current());
        v.frameFace.SetOrnate("golden");

        while (levels.Count < s.levels + 1)
        {
            var made = UnityEngine.Object.Instantiate(v.levelTemplate, v.row, false);
            int n = levels.Count + 1;
            made.lockIcon.sprite = HudIcons.Lock;
            made.free.claim.onClick.AddListener(() => Claim(n > s.levels ? 0 : n, false, null, made.free.claim.transform));   // past the last: all the extra chests
            made.divine.claim.onClick.AddListener(() =>
            {
                if (s.divine[n - 1].reward.kind == "heroChoice") OpenChoice(); else Claim(n, true, null, made.divine.claim.transform);
            });
            levels.Add(made);
        }
        bool ready = s.extraReady > 0;
        for (int i = 0; i < s.levels; i++)
        {
            var l = levels[i];
            bool open = i < s.level;
            l.gameObject.SetActive(true);
            l.ShowNumber((i + 1).ToString(), open, i + 1 < s.level, i == 0, false);
            var f = i < s.free.Length ? s.free[i] : null;
            var d = i < s.divine.Length ? s.divine[i] : null;
            l.ShowReward(false, v.tilePrefab, f?.reward.Item());
            l.ShowReward(true, v.tilePrefab, d?.reward.Item());
            long need = (long)(i + 1) * s.pointsPerLevel - ((long)s.level * s.pointsPerLevel + s.points);
            string more = need > 0 ? $"{need:N0} more pts" : null;
            l.ShowState(false, open && f != null, f != null && f.claimed, false, more);
            l.ShowState(true, open && d != null, d != null && d.claimed, !s.owned, more);
            ready |= open && (f != null && !f.claimed || s.owned && d != null && !d.claimed && d.reward.kind != "heroChoice");
        }
        // after the last level: a chest for every level's worth of points
        var extra = levels[s.levels];
        extra.gameObject.SetActive(true);
        extra.ShowNumber("+", max, false, false, true);
        extra.ShowReward(false, v.tilePrefab, new WorldServer.EventRewardWire { kind = s.extra.kind, id = s.extra.id, amount = Mathf.Max(1, s.extraReady) }.Item());
        extra.ShowState(false, s.extraReady > 0, false, false);
        extra.divine.line.gameObject.SetActive(false);
        v.claimAll.interactable = ready;
        Tick();
        if (!placed)   // the current level in view
        {
            placed = true;
            Canvas.ForceUpdateCanvases();
            v.scroll.horizontalNormalizedPosition = Mathf.Clamp01((s.level - 3f) / Mathf.Max(1f, s.levels - 7f));
        }
    }

    void OpenBuy()
    {
        if (s == null) return;
        List<RewardItem> Sum(IEnumerable<WorldServer.PassLevel> list) => RewardItem.Merge(WorldServer.EventRewardWire.Items(list.Select(x => x.reward)));
        v.buyArt.sprite = HeroMenuArt.Portrait(Hero(s.choice[0].id));
        v.buyIntro.text = $"A second reward on every level, until the season ends in {LiveEvents.Left(new DateTime(WorldMarchMapper.Ticks(s.endsUtc), DateTimeKind.Utc))}.";
        v.nowTitle.text = s.level > 0 ? $"Yours at once: levels 1 to {s.level}" : "Yours at once: from level 1 on";
        v.laterTitle.text = s.level >= s.levels ? "" : $"Still to come: levels {s.level + 1} to {s.levels}";
        now.Show(Sum(s.divine.Take(s.level)));
        later.Show(Sum(s.divine.Skip(s.level)));
        v.buyLabel.text = s.price;
        v.buyPanel.SetActive(true);
    }

    void OpenChoice()
    {
        for (int i = 0; i < v.heroes.Length; i++)
        {
            bool on = i < s.choice.Length;
            v.heroes[i].gameObject.SetActive(on);
            if (!on) continue;
            v.heroArt[i].sprite = HeroMenuArt.Portrait(Hero(s.choice[i].id));
            v.heroNames[i].text = s.choice[i].name;
            v.heroOwned[i].text = s.choice[i].owned ? "You have this hero: 30 shards" : "New hero";
        }
        v.choicePanel.SetActive(true);
    }
}
