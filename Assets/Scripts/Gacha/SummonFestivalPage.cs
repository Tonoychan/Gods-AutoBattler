using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>The summon festival (event 26): the Summon screen's second banner. The server has its chances, its price, the count to the sure
/// hero and the rewards; GachaScreen plays the summon itself.</summary>
public class SummonFestivalPage
{
    public const string Type = "summonFestival";

    readonly SummonFestivalView v;
    readonly RewardTiles[] tiles;
    WorldServer.FestivalState s;
    bool busy;

    /// <summary>The festival's banner is in front, not the normal one.</summary>
    public bool Showing { get; private set; }
    public string HeroId => s?.hero;
    HeroDefinition Hero => s != null && GameCatalog.Instance != null ? GameCatalog.Instance.Hero(s.hero) : null;
    static LiveEvent Running => LiveEvents.List.FirstOrDefault(e => e.type == Type && e.Active);

    public SummonFestivalPage(SummonFestivalView view, Action<int> summon, Action done, Action again)
    {
        v = view;
        v.festivalTab.onClick.AddListener(() => Show(true));
        v.normalTab.onClick.AddListener(() => Show(false));
        v.pullOne.onClick.AddListener(() => summon(1));
        v.pullTen.onClick.AddListener(() => summon(10));
        v.done.onClick.AddListener(() => done());
        v.again.onClick.AddListener(() => again());
        v.allChances.onClick.AddListener(OpenOdds);
        v.oddsClose.onClick.AddListener(() => v.odds.SetActive(false));
        tiles = v.rewards.Select(r => new RewardTiles(r.tiles, v.tilePrefab, 74f)).ToArray();
        for (int i = 0; i < v.rewards.Length; i++)
        {
            int n = i;
            v.rewards[i].claim.onClick.AddListener(() => Claim(n));
        }
        Show(false);
    }

    // ---------------------------------------------------------------- open, tabs

    /// <summary>The Summon screen opens: the festival is in front while one runs. The tutorial points at the normal banner's buttons.</summary>
    public void Open()
    {
        v.odds.SetActive(false);
        s = null;   // another festival may have begun
        Show(false);
        if (Onboarding.IsDone && Running != null) Load(true);
    }

    public void Close() => v.callout.Hide();

    void Show(bool festival)
    {
        Showing = festival && s != null;
        v.tabs.SetActive(s != null);
        v.page.SetActive(Showing);
        foreach (var go in v.normalOnly) go.SetActive(!Showing);
        v.festivalBack.color = Showing ? v.tabOn : v.tabOff;
        v.normalBack.color = Showing ? v.tabOff : v.tabOn;
        v.odds.SetActive(false);
    }

    async void Load(bool show)
    {
        if (busy) return;
        busy = true;
        try
        {
            var (reply, _) = await WorldServer.SummonFestivalAsync();
            if (v == null) return;
            s = reply?.state;
            Show(show && s != null);
            if (s != null) Fill();
        }
        finally { busy = false; }
    }

    static DateTime End(WorldServer.FestivalState s) => new DateTime(WorldMarchMapper.Ticks(s.endsUtc), DateTimeKind.Utc);

    /// <summary>Every frame while the screen is open.</summary>
    public void Tick()
    {
        if (s == null) return;
        if (End(s) > LiveEvents.Now) { v.festivalEnds.text = "Ends in " + LiveEvents.Left(End(s)); return; }
        s = null;   // over: only the normal banner is left
        Show(false);
        LiveEvents.Refresh(true);
    }

    // ---------------------------------------------------------------- summon, claim

    /// <summary>Null when it didn't go through; Error says why.</summary>
    public async Task<List<GachaReward>> SummonAsync(int pulls, int cost)
    {
        Error = null;
        await SaveSync.DrainAsync();   // the reply replaces the inventory: it must already include earlier changes
        var (reply, error) = await WorldServer.SummonAtFestivalAsync(pulls);
        if (reply?.summon?.results == null) { Error = error; Load(true); return null; }   // it may be over: shows how it is now
        SaveSync.ApplyGachaSummon(reply.summon);
        Quests.Report(Quests.Spend, cost);   // the server took the coins, so SpendCoins never ran
        Quests.Report(Quests.Summon, pulls);
        if (reply.state != null) s = reply.state;   // drawn when the results close
        return GachaSummonWire.ToRewards(reply.summon, GameCatalog.Instance);
    }
    public string Error { get; private set; }

    async void Claim(int i)
    {
        if (busy || s == null || i >= s.tiers.Length) return;
        busy = true;
        try
        {
            var tier = s.tiers[i];
            var (reply, error) = await WorldServer.ClaimFestivalAsync(tier.points);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.rewards[i].claim.transform); return; }
            s = reply.state;
            Fill();
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), $"{tier.points:N0} summons");
            LiveEvents.TakeRewards();
            LiveEvents.Refresh(true);
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- drawing

    static string Pct(float p) => p.ToString(p >= 10f ? "0.#" : p >= 0.1f ? "0.###" : "0.####") + "%";
    WorldServer.FestivalChance Chance(string kind) => s.chances.First(c => c.kind == kind);
    /// <summary>"every 2nd is Shiva's", or the share when it isn't a half.</summary>
    string OwnShards => Chance("heroShards").count == 50 ? $"every 2nd is {s.heroName}'s" : $"{Chance("heroShards").count}% are {s.heroName}'s";

    public void Fill()
    {
        if (s == null) return;
        var h = Hero;
        v.festivalName.text = s.name;
        v.hero.sprite = HeroMenuArt.Portrait(h);
        v.hero.enabled = v.hero.sprite != null;
        v.heroName.text = s.heroName;
        v.calling.text = $"{s.heroName} is calling";
        var skill = h != null ? h.skills.unique : null;
        v.about.text = h == null ? "" : skill == null ? $"{h.role}" : $"{h.role}. {skill.description}";
        WorldServer.FestivalChance hero = Chance("hero"), others = Chance("others"), shards = Chance("heroShards");
        Row(0, s.heroName, hero.festival, $"usually {Pct(hero.normal)}");
        Row(1, "Any other hero", others.festival, $"usually {Pct(others.normal)}");
        Row(2, "Hero shards", shards.festival, OwnShards);
        v.sureLabel.text = $"{s.heroName} for sure in";
        v.left.text = $"{s.left:N0} summon{(s.left == 1 ? "" : "s")}";
        v.bar.Value = 1f - s.left / (float)Mathf.Max(1, s.guarantee);
        v.pullOneLabel.text = $"Summon x1\n<size=58%>{RewardItem.Short(s.price)} coins</size>";
        v.pullTenLabel.text = $"Summon x10\n<size=58%>{RewardItem.Short(s.price * 10)} coins</size>";

        v.count.text = $"{s.count:N0} summon{(s.count == 1 ? "" : "s")}";
        for (int i = 0; i < v.rewards.Length; i++)
        {
            var r = v.rewards[i];
            r.root.SetActive(i < s.tiers.Length);
            if (i >= s.tiers.Length) continue;
            var t = s.tiers[i];
            bool ready = !t.claimed && s.count >= t.points;
            r.summons.text = t.points.ToString("N0");
            r.back.color = t.claimed ? v.rowTaken : ready ? v.rowReady : v.rowLocked;
            r.taken.SetActive(t.claimed);
            r.claim.gameObject.SetActive(ready);
            tiles[i].Show(WorldServer.EventRewardWire.Items(t.rewards));
        }
    }

    void Row(int i, string label, float chance, string sub)
    {
        v.chances[i].label.text = label;
        v.chances[i].value.text = Pct(chance);
        v.chances[i].sub.text = sub;
    }

    void OpenOdds()
    {
        if (s == null) return;
        var shards = $"{BlueprintLiveOps.ShardsMin} to {BlueprintLiveOps.ShardsMax}";
        for (int i = 0; i < v.oddsRows.Length && i < s.chances.Length; i++)
        {
            var c = s.chances[i];
            var (label, sub) = c.kind switch
            {
                "hero" => (s.heroName, $"For sure at the latest with summon {s.guarantee:N0}"),
                "others" => ($"Any of the other {c.count} heroes", $"About {Pct(c.festival / Mathf.Max(1, c.count))} each"),
                "skill" => ("An equip skill", "Every skill is equally likely"),
                "heroShards" => ("Hero shards", $"{shards} of one hero; {OwnShards}"),
                _ => ("Skill shards", $"{shards} of one skill"),
            };
            v.oddsRows[i].label.text = label;
            v.oddsRows[i].sub.text = sub;
            v.oddsRows[i].festival.text = Pct(c.festival);
            v.oddsRows[i].normal.text = Pct(c.normal);
        }
        v.oddsNote.text = $"You already own {s.heroName}? Then you get {PlayerInventory.ShardsPerUnit} {s.heroName} shards instead.\n" +
                          $"The count to {s.guarantee:N0} starts again when {s.heroName} comes. It is kept until the next festival.";
        v.odds.SetActive(true);
    }

    /// <summary>The page for the festival hero's arrival instead of the usual cards (null: the usual ones).</summary>
    public void ShowWin(GachaReward hero, int pulls, int cost)
    {
        v.win.SetActive(hero != null);
        v.cards.SetActive(hero == null);
        if (hero == null) return;
        v.winTitle.text = hero.duplicate ? $"+{hero.amount} shards!" : "New hero!";
        v.winHero.sprite = HeroMenuArt.Portrait(hero.hero);
        v.winName.text = hero.Name;
        v.alsoLabel.SetActive(pulls > 1);
        v.again.GetComponentInChildren<TMPro.TMP_Text>().text = $"Summon x{pulls}\n<size=58%>{RewardItem.Short(cost)} coins</size>";
    }

    public RectTransform Also => v.also;
    public void SetButtons(bool on) => v.done.interactable = v.again.interactable = on;
}
