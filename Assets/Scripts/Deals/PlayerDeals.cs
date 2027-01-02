using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>A limited-time bundle: buyable a few times per period (the period restarts its stock and its countdown).</summary>
public class DealBundle
{
    public string id, name, kicker, hero, price, value;
    public Color color, edge;
    public int periodDays, periodOffset, limit;
    public Func<List<RewardItem>> items;
}

/// <summary>A growth pack: unlocks at a Town Hall or player level, bought once ever.</summary>
public class DealGrowth
{
    public string id, price, value;
    public int townHall, playerLevel;
    public Func<List<RewardItem>> items;
}

/// <summary>A hero or skill pack: one per hero / equip skill in the catalog, bought any number of times.</summary>
public class DealPack
{
    public string id, price, value;
    public HeroDefinition hero;
    public SkillDefinition skill;
    public Func<List<RewardItem>> items;
}

/// <summary>A monthly card: some coins at once, then a daily payout to collect for 30 days.</summary>
public class DealCard
{
    public string id, size, name, hero, price;
    public Color color;
    public int nowCoins, nowGems, dailyCoins, dailyGems, dailySkillShards, weeklyGems;
    public string extra;
    public int TotalCoins => nowCoins + dailyCoins * PlayerDeals.CardDays;
}

/// <summary>
/// Deals (Town HUD > Deals): limited bundles, the free daily gift with its 7-day streak, growth packs and monthly cards.
/// Real-money purchases are MOCKED: Buy gives the contents at once (wire to Google Play / App Store billing later).
/// Saved in PlayerPrefs "player.deals". All amounts and prices are placeholders.
/// </summary>
[Serializable]
public class PlayerDeals
{
    const string Key = "player.deals";
    public const int CardDays = 30;
    public const int StreakDays = 7;

    [Serializable] public class Count { public string key; public int n; }
    [Serializable] public class CardState { public string id; public int startDay = -1, lastCollect = -1; }

    public List<Count> bought = new List<Count>();       // bundle id + period, and growth ids
    public List<CardState> cards = new List<CardState>();
    public int streak;            // days claimed in the current streak (0..7)
    public int lastGift = -1;     // the day the gift was last claimed
    public string giftHero = "";  // hero whose shards the streak pays (Day 5 and 7); empty = a random one

    public static event Action Changed;

    static PlayerDeals current;
    public static PlayerDeals Current => current ??= Load();

    // ================================================================ offers (placeholders)

    static HeroDefinition Hero(string id) => GameCatalog.Instance != null ? GameCatalog.Instance.Hero(id) : null;
    static SkillDefinition Skill(string id) => GameCatalog.Instance != null ? GameCatalog.Instance.Skill(id) : null;

    static List<RewardItem> Items(params RewardItem[] items) => items.Where(i => i != null && (i.hero != null || i.skill != null || i.kind is RewardKind.Coins or RewardKind.Gems)).ToList();
    static RewardItem HeroShards(string id, int n) { var h = Hero(id); return h != null ? RewardItem.HeroShards(h, n) : null; }
    static RewardItem SkillShards(string id, int n) { var s = Skill(id); return s != null ? RewardItem.SkillShards(s, n) : null; }

    public static readonly DealBundle[] Bundles =
    {
        new DealBundle { id = "durga", name = "Durga Starter", kicker = "LIMITED · MYTHIC", hero = "Durga", price = "$4.99", value = "500% value",
            color = ParchmentColor("A63A6E"), edge = ParchmentColor("F5A623"), periodDays = 3, limit = 1,
            items = () => Items(HeroShards("Durga", 10), RewardItem.Coins(20000), SkillShards("30_MeteorFall", 15), RewardItem.Gems(300)) },
        new DealBundle { id = "warrior", name = "Warrior Pack", kicker = "WEEKLY", hero = "Hanuman", price = "$1.99", value = "300% value",
            color = ParchmentColor("C2672C"), edge = ParchmentColor("FFE3A8"), periodDays = 7, periodOffset = 3, limit = 2,
            items = () => Items(HeroShards("Hanuman", 5), RewardItem.Coins(8000), RewardItem.Gems(100)) },
        new DealBundle { id = "arena", name = "Arena Champion", kicker = "SEASON", hero = "Ares", price = "$9.99", value = "400% value",
            color = ParchmentColor("2F67A8"), edge = ParchmentColor("FFE3A8"), periodDays = 7, periodOffset = 3, limit = 1,
            items = () => Items(HeroShards("Ares", 10), RewardItem.Coins(40000), SkillShards("31_Assassinate", 20), RewardItem.Gems(800)) },
        new DealBundle { id = "scholar", name = "Scholar's Chest", kicker = "WEEKLY · SKILLS", hero = "Thoth", price = "$2.99", value = "350% value",
            color = ParchmentColor("2E7D5B"), edge = ParchmentColor("FFE3A8"), periodDays = 7, periodOffset = 3, limit = 3,
            items = () => Items(SkillShards("18_HuntersMark", 15), SkillShards("30_MeteorFall", 10), RewardItem.Coins(10000), RewardItem.Gems(150)) },
    };

    public static readonly DealGrowth[] Growth =
    {
        new DealGrowth { id = "th3", townHall = 3, price = "$0.99", value = "600%", items = () => Items(RewardItem.Coins(5000), HeroShards("Ra", 10), RewardItem.Gems(100)) },
        new DealGrowth { id = "th5", townHall = 5, price = "$2.99", value = "500%", items = () => Items(RewardItem.Coins(12000), HeroShards("Kali", 10), RewardItem.Gems(200)) },
        new DealGrowth { id = "lv20", playerLevel = 20, price = "$4.99", value = "500%", items = () => Items(RewardItem.Coins(20000), SkillShards("18_HuntersMark", 20), RewardItem.Gems(300)) },
        new DealGrowth { id = "th7", townHall = 7, price = "$7.99", value = "450%", items = () => Items(RewardItem.Coins(40000), HeroShards("Shiva", 10), RewardItem.Gems(500)) },
        new DealGrowth { id = "lv40", playerLevel = 40, price = "$9.99", value = "400%", items = () => Items(RewardItem.Coins(80000), SkillShards("30_MeteorFall", 10), RewardItem.Gems(800)) },
    };

    public static readonly DealCard[] Cards =
    {
        new DealCard { id = "small", size = "Small", name = "Blessing of Hanuman", hero = "Hanuman", price = "$0.99", color = ParchmentColor("B4592A"),
            nowCoins = 300, dailyCoins = 100, dailyGems = 5, extra = "+ 5 gems a day" },
        new DealCard { id = "medium", size = "Medium", name = "Blessing of Lakshmi", hero = "Lakshmi", price = "$4.99", color = ParchmentColor("553C9E"),
            nowCoins = 2500, nowGems = 100, dailyCoins = 1000, weeklyGems = 100, extra = "+ 100 gems every week" },
        new DealCard { id = "big", size = "Big", name = "Blessing of Vishnu", hero = "Vishnu", price = "$9.99", color = ParchmentColor("236AA6"),
            nowCoins = 6000, nowGems = 300, dailyCoins = 2500, dailyGems = 20, dailySkillShards = 2, extra = "+ 20 gems and 2 skill shards a day" },
    };

    // one pack per hero and per equip skill, built from the catalog, so new heroes and skills get one automatically
    static List<DealPack> heroPacks, skillPacks;

    /// <summary>Clears cached pack lists when server blueprint changes.</summary>
    public static void InvalidateCatalogCaches()
    {
        heroPacks = null;
        skillPacks = null;
    }

    public static List<DealPack> HeroPacks => GameCatalog.Instance == null ? new List<DealPack>() : heroPacks ??=
        LiveGameData.FilterRoster(GameCatalog.Instance.heroes.Where(h => h != null))
            .Where(h => LiveGameData.InDeals(h.name)).Select(h => new DealPack
        {
            id = "hero:" + h.name, hero = h, price = "$4.99", value = "400% value",
            items = () => Items(RewardItem.HeroShards(h, 20), RewardItem.Coins(5000), RewardItem.Gems(50)),
        }).ToList();

    public static List<DealPack> SkillPacks => GameCatalog.Instance == null ? new List<DealPack>() : skillPacks ??=
        LiveGameData.FilterSkills(GameCatalog.Instance.equipSkills.Where(k => k != null))
            .Where(k => LiveGameData.SkillInDeals(k.name)).Select(k => new DealPack
        {
            id = "skill:" + k.name, skill = k, price = "$2.99", value = "350% value",
            items = () => Items(RewardItem.SkillShards(k, 15), RewardItem.Coins(3000)),
        }).ToList();

    /// <summary>Packs on sale: only for heroes and skills you already have (packs don't unlock them).</summary>
    public static List<DealPack> OwnedHeroPacks => HeroPacks.Where(p => PlayerInventory.Current.OwnsHero(p.hero.name)).ToList();
    public static List<DealPack> OwnedSkillPacks => SkillPacks.Where(p => PlayerInventory.Current.OwnsSkill(p.skill.name)).ToList();

    // ================================================================ on the server (signed in; Docs/ServerRewards.md step 6)

    static bool ServerMode => Account.SignedIn;

    /// <summary>Takes the server's Store and Deals state (bought counts, cards, streak, first buys).</summary>
    public static void TakeServer(WorldServer.StoreState s)
    {
        if (s == null || s.today == 0) return;   // JsonUtility makes an empty one when the reply had none
        var d = Current;
        d.bought = s.bought ?? new List<Count>();
        d.cards = s.cards ?? new List<CardState>();
        (d.streak, d.lastGift, d.giftHero) = (s.streak, s.lastGift, s.giftHero ?? "");
        d.Save();
        PlayerStore.Current.firstBought = s.firstBought ?? new List<string>();
        PlayerStore.Current.Save();
    }

    public static async void RefreshFromServer()
    {
        if (!ServerMode) return;
        try { TakeServer((await WorldServer.StoreStateAsync())?.state); }
        catch (Exception e) { Debug.LogWarning("Deals refresh: " + e.Message); }
    }

    /// <summary>A sale or a free payout on the server: what it paid, or null when refused / unreachable.</summary>
    public static async System.Threading.Tasks.Task<List<RewardItem>> ServerAsync(string path, string kind, string id)
    {
        await SaveSync.DrainAsync();   // the reply replaces the inventory: it must already include earlier changes
        var (reply, error) = await WorldServer.StoreCallAsync(path, kind, id);
        TakeServer(reply?.state);
        if (error != null || reply?.claim == null || !reply.claim.wallet.seeded) { Debug.LogWarning($"{path} {kind} {id}: {error}"); return null; }
        SaveSync.ApplyGachaSummon(reply.claim);
        return WorldServer.ToRewardItems(reply.claim.results);
    }

    static System.Threading.Tasks.Task<List<RewardItem>> Local(List<RewardItem> got) => System.Threading.Tasks.Task.FromResult(got);
    public System.Threading.Tasks.Task<List<RewardItem>> BuyPackAsync(DealPack p) => ServerMode ? ServerAsync("/store/buy", "pack", p.id) : Local(BuyPack(p));
    public System.Threading.Tasks.Task<List<RewardItem>> BuyBundleAsync(DealBundle b) =>
        BundleLeft(b) <= 0 ? Local(null) : ServerMode ? ServerAsync("/store/buy", "bundle", b.id) : Local(BuyBundle(b));
    public System.Threading.Tasks.Task<List<RewardItem>> BuyGrowthAsync(DealGrowth g) =>
        GrowthBought(g) || !GrowthUnlocked(g) ? Local(null) : ServerMode ? ServerAsync("/store/buy", "growth", g.id) : Local(BuyGrowth(g));
    public System.Threading.Tasks.Task<List<RewardItem>> BuyCardAsync(DealCard c) =>
        CardActive(c) ? Local(null) : ServerMode ? ServerAsync("/store/buy", "card", c.id) : Local(BuyCard(c));
    public System.Threading.Tasks.Task<List<RewardItem>> CollectCardAsync(DealCard c) =>
        !CardCollectable(c) ? Local(null) : ServerMode ? ServerAsync("/store/collect", "", c.id) : Local(CollectCard(c));
    public System.Threading.Tasks.Task<List<RewardItem>> ClaimGiftAsync() =>
        !GiftReady ? Local(null) : ServerMode ? ServerAsync("/store/gift", "", "") : Local(ClaimGift());

    /// <summary>MOCK purchase of a hero / skill pack: gives the contents at once.</summary>
    public List<RewardItem> BuyPack(DealPack p)
    {
        var items = p.items();
        AddBought(p.id);
        Give(items, Gems.Purchase("deal"));
        Save();
        return items;
    }

    /// <summary>The chosen gift hero, or null for a random one.</summary>
    public HeroDefinition GiftHero => string.IsNullOrEmpty(giftHero) ? null : Hero(giftHero);

    public void SetGiftHero(HeroDefinition h)
    {
        giftHero = h != null ? h.name : "";
        Save();
        if (ServerMode) _ = SendGiftHero(giftHero);
    }

    static async System.Threading.Tasks.Task SendGiftHero(string hero)
    {
        var (reply, error) = await WorldServer.StoreCallAsync("/store/gift-hero", "", hero);
        if (error != null) Debug.LogWarning("Gift hero: " + error);
        TakeServer(reply?.state);
    }

    /// <summary>Day 1..7 of the login streak.</summary>
    static List<RewardItem> StreakPrize(int day, bool preview)
    {
        var cat = GameCatalog.Instance;
        HeroDefinition hero = null;
        SkillDefinition skill = null;
        if (cat != null)
        {
            // a fixed pick per day for the preview, a fresh random one on the real claim
            var rng = preview ? new System.Random(Today * 7 + day) : new System.Random();
            var heroes = cat.heroes.Where(h => h != null).ToList();
            var skills = cat.equipSkills.Where(s => s != null).ToList();
            if (heroes.Count > 0) hero = heroes[rng.Next(heroes.Count)];
            hero = Current.GiftHero ?? hero;
            if (skills.Count > 0) skill = skills[rng.Next(skills.Count)];
        }
        var list = new List<RewardItem>();
        switch (day)
        {
            case 1: list.Add(RewardItem.Coins(500)); break;
            case 2: list.Add(RewardItem.Coins(800)); break;
            case 3: if (skill != null) list.Add(RewardItem.SkillShards(skill, 2)); else list.Add(RewardItem.Coins(800)); break;
            case 4: list.Add(RewardItem.Coins(1200)); list.Add(RewardItem.Gems(10)); break;
            case 5: if (hero != null) list.Add(RewardItem.HeroShards(hero, 3)); else list.Add(RewardItem.Coins(1500)); break;
            case 6: list.Add(RewardItem.Coins(2000)); break;
            default: list.Add(RewardItem.Gems(50)); if (hero != null) list.Add(RewardItem.HeroShards(hero, 5)); break;
        }
        return list;
    }

    /// <summary>Short text for a streak day's card.</summary>
    public static string StreakLabel(int day)
    {
        var h = Current.GiftHero;
        string shards = h != null ? h.displayName + " shards" : "Hero shards";
        return day switch
        {
            1 => "500 coins", 2 => "800 coins", 3 => "Skill shards x2", 4 => "1,200 coins\n+10 gems",
            5 => shards + " x3", 6 => "2,000 coins", _ => "50 gems\n+" + (h != null ? shards : "hero shards") + " x5",
        };
    }

    static Color ParchmentColor(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.gray;

    // ================================================================ time

    public static int Today => (int)(GameClock.Now.Date - new DateTime(2000, 1, 1)).TotalDays;
    public static TimeSpan UntilTomorrow => GameClock.Now.Date.AddDays(1) - GameClock.Now;

    static int Period(DealBundle b) => (Today + b.periodOffset) / b.periodDays;

    public static TimeSpan BundleEndsIn(DealBundle b)
    {
        int endDay = (Period(b) + 1) * b.periodDays - b.periodOffset;
        return new DateTime(2000, 1, 1).AddDays(endDay) - GameClock.Now;
    }

    public static string Span(TimeSpan t)
    {
        if (t.TotalSeconds < 0) t = TimeSpan.Zero;
        if (t.TotalDays >= 1) return $"{(int)t.TotalDays}d {t.Hours:00}h";
        if (t.TotalHours >= 1) return $"{(int)t.TotalHours}h {t.Minutes:00}m";
        return $"{t.Minutes}m {t.Seconds:00}s";
    }

    // ================================================================ bundles

    int Bought(string key) => bought.FirstOrDefault(c => c.key == key)?.n ?? 0;
    void AddBought(string key)
    {
        var c = bought.FirstOrDefault(x => x.key == key);
        if (c == null) bought.Add(c = new Count { key = key });
        c.n++;
    }

    string BundleKey(DealBundle b) => $"{b.id}@{Period(b)}";
    public int BundleLeft(DealBundle b) => Mathf.Max(0, b.limit - Bought(BundleKey(b)));

    public List<RewardItem> BuyBundle(DealBundle b)
    {
        if (BundleLeft(b) <= 0) return null;
        var items = b.items();
        AddBought(BundleKey(b));
        Give(items, Gems.Purchase("deal"));
        Save();
        return items;
    }

    // ================================================================ daily gift

    public bool GiftReady => lastGift != Today;
    /// <summary>The streak day the next claim pays (a missed day starts again at 1).</summary>
    public int NextStreakDay => lastGift < Today - 1 || streak >= StreakDays ? 1 : streak + 1;
    /// <summary>Claimed days shown on the streak row (today's claim included).</summary>
    public int ShownStreak => lastGift >= Today - 1 ? streak : 0;
    public List<RewardItem> PreviewStreak(int day) => StreakPrize(day, true);

    public List<RewardItem> ClaimGift()
    {
        if (!GiftReady) return null;
        int day = NextStreakDay;
        var items = StreakPrize(day, false);
        streak = day;
        lastGift = Today;
        Give(items);
        Save();
        return items;
    }

    // ================================================================ rewarded ads (Store > Free)

    /// <summary>Store > Free: watch an ad for coins, gems or hero shards (world-server GameRules.AdOffer; the server's numbers win when signed in).</summary>
    public static readonly (string id, int amount, int perDay)[] AdOffers = { ("coins", 1000, 5), ("gems", 10, 3), ("shards", 3, 3) };
    static string AdKey(string id) => $"ad_{id}@{Today}";   // the server's key: its counts arrive with TakeServer
    public int AdsLeft(int i) => Math.Max(0, AdOffers[i].perDay - Bought(AdKey(AdOffers[i].id)));

    public List<RewardItem> ClaimAd(int i)
    {
        if (AdsLeft(i) <= 0) return null;
        var (id, amount, _) = AdOffers[i];
        var heroes = GameCatalog.Instance != null ? GameCatalog.Instance.heroes.Where(h => h != null).ToList() : new List<HeroDefinition>();
        var item = id == "coins" ? RewardItem.Coins(amount) : id == "gems" ? RewardItem.Gems(amount)
                 : heroes.Count > 0 ? RewardItem.HeroShards(heroes[new System.Random().Next(heroes.Count)], amount) : null;
        if (item == null) return null;
        var items = new List<RewardItem> { item };
        AddBought(AdKey(id));
        Give(items, "ad_reward");
        Save();
        return items;
    }

    public System.Threading.Tasks.Task<List<RewardItem>> ClaimAdAsync(int i) =>
        AdsLeft(i) <= 0 ? Local(null) : ServerMode ? ServerAsync("/store/ad", "", AdOffers[i].id) : Local(ClaimAd(i));

    // ================================================================ growth

    public bool GrowthBought(DealGrowth g) => Bought(g.id) > 0;

    public static bool GrowthUnlocked(DealGrowth g) =>
        (g.townHall <= 0 || PlayerBuildings.Current.Level(Buildings.TownHall) >= g.townHall) &&
        (g.playerLevel <= 0 || global::PlayerXp.Level >= g.playerLevel);

    public static string GrowthNeed(DealGrowth g) => g.townHall > 0 ? $"TH {g.townHall}" : $"Lv {g.playerLevel}";

    public List<RewardItem> BuyGrowth(DealGrowth g)
    {
        if (GrowthBought(g) || !GrowthUnlocked(g)) return null;
        var items = g.items();
        AddBought(g.id);
        Give(items, Gems.Purchase("deal"));
        Save();
        return items;
    }

    public int GrowthReady => Growth.Count(g => GrowthUnlocked(g) && !GrowthBought(g));

    // ================================================================ monthly cards

    CardState State(DealCard c) => cards.FirstOrDefault(s => s.id == c.id);

    /// <summary>Day 1..30 of an active card, or 0 when it isn't active.</summary>
    public int CardDay(DealCard c)
    {
        var s = State(c);
        if (s == null || s.startDay < 0) return 0;
        int d = Today - s.startDay + 1;
        return d >= 1 && d <= CardDays ? d : 0;
    }

    public bool CardActive(DealCard c) => CardDay(c) > 0;
    public bool CardCollectable(DealCard c) => CardActive(c) && State(c).lastCollect != Today;
    public int CardsReady => Cards.Count(CardCollectable);

    public List<RewardItem> BuyCard(DealCard c)
    {
        if (CardActive(c)) return null;
        var s = State(c);
        if (s == null) cards.Add(s = new CardState { id = c.id });
        s.startDay = Today;
        s.lastCollect = -1;
        var items = new List<RewardItem>();
        if (c.nowCoins > 0) items.Add(RewardItem.Coins(c.nowCoins));
        if (c.nowGems > 0) items.Add(RewardItem.Gems(c.nowGems));
        Give(items, Gems.Purchase("deal"));
        Save();
        return items;
    }

    public List<RewardItem> CollectCard(DealCard c)
    {
        if (!CardCollectable(c)) return null;
        int day = CardDay(c);
        var items = new List<RewardItem> { RewardItem.Coins(c.dailyCoins) };
        if (c.dailyGems > 0) items.Add(RewardItem.Gems(c.dailyGems));
        if (c.weeklyGems > 0 && (day - 1) % 7 == 0) items.Add(RewardItem.Gems(c.weeklyGems));
        if (c.dailySkillShards > 0 && GameCatalog.Instance != null)
        {
            var skills = GameCatalog.Instance.equipSkills.Where(s => s != null).ToList();
            if (skills.Count > 0) items.Add(RewardItem.SkillShards(skills[UnityEngine.Random.Range(0, skills.Count)], c.dailySkillShards));
        }
        State(c).lastCollect = Today;
        Give(items);
        Save();
        return items;
    }

    // ================================================================ badges

    /// <summary>Something free to take today: the gift, a monthly payout, or a growth pack that just unlocked.</summary>
    public bool AnythingReady => GiftReady || CardsReady > 0;

    // ================================================================ giving and saving

    /// <param name="reason">"mock_purchase:deal" for a bought one (the server can refuse those), "deal" for a free one.</param>
    static void Give(List<RewardItem> items, string reason = "deal")
    {
        var inv = PlayerInventory.Current;
        foreach (var r in items)
        {
            switch (r.kind)
            {
                case RewardKind.Coins: inv.AddCoins(r.amount, reason); break;
                case RewardKind.Gems: inv.AddGems(r.amount, reason); break;
                case RewardKind.HeroShards: if (r.hero != null) inv.AddHeroShards(r.hero.name, r.amount); break;
                case RewardKind.SkillShards: if (r.skill != null) inv.AddSkillShards(r.skill.name, r.amount); break;
            }
        }
    }

    static PlayerDeals Load()
    {
        var json = PlayerPrefs.GetString(Key, "");
        if (string.IsNullOrEmpty(json)) return new PlayerDeals();
        try { return JsonUtility.FromJson<PlayerDeals>(json) ?? new PlayerDeals(); }
        catch { return new PlayerDeals(); }
    }

    public void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        current = new PlayerDeals();
        Changed?.Invoke();
    }
}
