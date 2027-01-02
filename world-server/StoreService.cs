using System.Text.Json;
using Result = GachaService.GachaResultWire;

/// <summary>
/// The Store and Deals on the server (Docs/ServerRewards.md step 6): the server sells from its own price list and pays,
/// so the game never asks for a grant. Same offers and numbers as Unity PlayerStore / PlayerDeals (keep them in step):
/// Store gem / coin / resource packs (a first buy x2 on some) and the builder; Deals bundles (a few per period), growth
/// packs (once, from a Town Hall or player level), hero / skill packs (owned ones only), monthly cards (coins now, then
/// a daily payout for 30 days) and the free daily gift with its 7-day streak. Purchases are MOCKED (GameRules
/// MockPurchases: on for testers, refused when off). shortcut: no store receipt yet; check one here once billing is real.
/// Days are the player's (the device's offset), counted from 2000-01-01 as the game does.
/// </summary>
sealed class StoreService(GameDatabase db, ILogger<StoreService> log)
{
    public sealed record Item(string kind, int amount, string id = "");
    static Item Coins(int n) => new("coins", n);
    static Item Gems(int n) => new("gems", n);
    static Item HeroShards(string id, int n) => new("heroShards", n, id);
    static Item SkillShards(string id, int n) => new("skillShards", n, id);

    /// <param name="doubled">How many of the first items a first buy doubles (not the gift that follows them).</param>
    sealed record Pack(string id, List<Item> items, bool firstX2 = false, bool builder = false, int doubled = 1);
    sealed record Bundle(string id, int periodDays, int periodOffset, int limit, List<Item> items);
    sealed record Growth(string id, int townHall, int playerLevel, List<Item> items);
    sealed record Card(string id, int nowCoins, int nowGems, int dailyCoins, int dailyGems, int dailySkillShards, int weeklyGems);

    static Pack Res(string id, int food, int wood, int stone, int coins, int gems, bool first = false) =>
        new(id, [new("food", food), new("wood", wood), new("stone", stone), Coins(coins), Gems(gems)], first, doubled: 3);

    // Unity PlayerStore.GemPacks, CoinPacks, ResourcePacks
    static readonly Dictionary<string, Pack> Packs = new Pack[]
    {
        new("g1", [Gems(60)], true), new("g2", [Gems(330)], true), new("g3", [Gems(720)]), new("g4", [Gems(1560)], true), new("g5", [Gems(4200)]), new("g6", [Gems(9000)], true),
        new("c1", [Coins(1000)], true), new("c2", [Coins(5500)], true), new("c3", [Coins(12000)]), new("c4", [Coins(26000)], true), new("c5", [Coins(70000)]), new("c6", [Coins(150000)], true),
        Res("r_food_s", 10000, 0, 0, 500, 10, true), Res("r_food_m", 55000, 0, 0, 3000, 60), Res("r_food_l", 120000, 0, 0, 7000, 150),
        Res("r_stone_s", 0, 0, 8000, 500, 10, true), Res("r_stone_m", 0, 0, 44000, 3000, 60), Res("r_stone_l", 0, 0, 96000, 7000, 150),
        Res("r_wood_s", 0, 10000, 0, 500, 10, true), Res("r_wood_m", 0, 55000, 0, 3000, 60), Res("r_wood_l", 0, 120000, 0, 7000, 150),
        Res("r_bundle", 130000, 130000, 104000, 15000, 400),
        new("builder", [Gems(100)], builder: true),
    }.ToDictionary(p => p.id);

    // Unity PlayerDeals.Bundles, Growth, Cards
    static readonly Dictionary<string, Bundle> Bundles = new Bundle[]
    {
        new("durga", 3, 0, 1, [HeroShards("Durga", 10), Coins(20000), SkillShards("30_MeteorFall", 15), Gems(300)]),
        new("warrior", 7, 3, 2, [HeroShards("Hanuman", 5), Coins(8000), Gems(100)]),
        new("arena", 7, 3, 1, [HeroShards("Ares", 10), Coins(40000), SkillShards("31_Assassinate", 20), Gems(800)]),
        new("scholar", 7, 3, 3, [SkillShards("18_HuntersMark", 15), SkillShards("30_MeteorFall", 10), Coins(10000), Gems(150)]),
    }.ToDictionary(b => b.id);

    static readonly Dictionary<string, Growth> GrowthPacks = new Growth[]
    {
        new("th3", 3, 0, [Coins(5000), HeroShards("Ra", 10), Gems(100)]),
        new("th5", 5, 0, [Coins(12000), HeroShards("Kali", 10), Gems(200)]),
        new("lv20", 0, 20, [Coins(20000), SkillShards("18_HuntersMark", 20), Gems(300)]),
        new("th7", 7, 0, [Coins(40000), HeroShards("Shiva", 10), Gems(500)]),
        new("lv40", 0, 40, [Coins(80000), SkillShards("30_MeteorFall", 10), Gems(800)]),
    }.ToDictionary(g => g.id);

    static readonly Dictionary<string, Card> Cards = new Card[]
    {
        new("small", 300, 0, 100, 5, 0, 0),
        new("medium", 2500, 100, 1000, 0, 0, 100),
        new("big", 6000, 300, 2500, 20, 2, 0),
    }.ToDictionary(c => c.id);

    public const int CardDays = 30, StreakDays = 7;

    // ---- the player's state: Unity PlayerDeals' field names (and PlayerStore's firstBought), so the game takes it as is
    public sealed class Count { public string key { get; set; } = ""; public int n { get; set; } }
    public sealed class CardState { public string id { get; set; } = ""; public int startDay { get; set; } = -1; public int lastCollect { get; set; } = -1; }
    public sealed class State
    {
        public List<string> firstBought { get; set; } = [];
        public List<Count> bought { get; set; } = [];
        public List<CardState> cards { get; set; } = [];
        public int streak { get; set; }
        public int lastGift { get; set; } = -1;
        public string giftHero { get; set; } = "";
        public int today { get; set; }   // the server's day for this answer
    }

    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    // shortcut: one server process; a lock per player is enough until there are several
    static readonly object Gate = new();

    State Load(string playerId) => db.StoreGet(playerId) is { } j ? JsonSerializer.Deserialize<State>(j, Json) ?? new() : new();
    void Save(string playerId, State s) => db.StorePut(playerId, JsonSerializer.Serialize(s));

    public static int Today(int tzMinutes) => (int)(SignInRewards.LocalNow(tzMinutes).Date - new DateTime(2000, 1, 1)).TotalDays;
    static int Bought(State s, string key) => s.bought.FirstOrDefault(c => c.key == key)?.n ?? 0;
    static void AddBought(State s, string key)
    {
        var c = s.bought.FirstOrDefault(x => x.key == key);
        if (c == null) s.bought.Add(c = new Count { key = key });
        c.n++;
    }
    static string BundleKey(Bundle b, int today) => $"{b.id}@{(today + b.periodOffset) / b.periodDays}";
    static int CardDay(State s, Card c, int today) =>
        s.cards.FirstOrDefault(x => x.id == c.id) is { startDay: >= 0 } cs && today - cs.startDay + 1 is var d and >= 1 and <= CardDays ? d : 0;

    public State Get(string playerId, int tzMinutes)
    {
        var s = Load(playerId);
        s.today = Today(tzMinutes);
        return s;
    }

    /// <summary>Buys an offer: kind store (a pack id), bundle, growth, pack ("hero:Durga" / "skill:30_MeteorFall") or card.</summary>
    public (List<Result>? paid, string? error) Buy(string playerId, string kind, string id, int tzMinutes, int playerLevel)
    {
        if (!GameRules.MockPurchases) return (null, "purchases_off");
        lock (Gate)
        {
            var s = Load(playerId);
            int today = Today(tzMinutes);
            List<Item> items;
            switch (kind)
            {
                case "store":
                    if (!Packs.TryGetValue(id, out var p)) return (null, "invalid_offer");
                    if (p.builder && Town.AddBuilder(db, playerId) is { } no) return (null, no);
                    bool twice = p.firstX2 && !s.firstBought.Contains(id);
                    if (twice) s.firstBought.Add(id);
                    items = p.items.Select((x, i) => twice && i < p.doubled ? x with { amount = x.amount * 2 } : x).ToList();
                    break;
                case "bundle":
                    if (!Bundles.TryGetValue(id, out var b)) return (null, "invalid_offer");
                    if (Bought(s, BundleKey(b, today)) >= b.limit) return (null, "sold_out");
                    AddBought(s, BundleKey(b, today));
                    items = b.items;
                    break;
                case "growth":
                    if (!GrowthPacks.TryGetValue(id, out var g)) return (null, "invalid_offer");
                    if (Bought(s, g.id) > 0) return (null, "already_bought");
                    if (g.townHall > 0 && Town.BuildingLevel(db, playerId, "TownHall") < g.townHall) return (null, "locked");
                    // shortcut: the account level lives on the device; trust it for this gate until the server keeps it
                    if (g.playerLevel > 0 && playerLevel < g.playerLevel) return (null, "locked");
                    AddBought(s, g.id);
                    items = g.items;
                    break;
                case "pack":
                    if (id.StartsWith("hero:") && id[5..] is var hero && InDeals("heroes", hero, live: true) && db.OwnsHero(playerId, hero))
                        items = [HeroShards(hero, 20), Coins(5000), Gems(50)];
                    else if (id.StartsWith("skill:") && id[6..] is var skill && InDeals("skills", skill, live: false) && db.OwnsSkill(playerId, skill))
                        items = [SkillShards(skill, 15), Coins(3000)];
                    else return (null, "invalid_offer");
                    AddBought(s, id);
                    break;
                case "card":
                    if (!Cards.TryGetValue(id, out var c)) return (null, "invalid_offer");
                    if (CardDay(s, c, today) > 0) return (null, "already_active");
                    var cs = s.cards.FirstOrDefault(x => x.id == c.id);
                    if (cs == null) s.cards.Add(cs = new CardState { id = c.id });
                    (cs.startDay, cs.lastCollect) = (today, -1);
                    items = [Coins(c.nowCoins), Gems(c.nowGems)];
                    break;
                default: return (null, "invalid_offer");
            }
            Save(playerId, s);
            log.LogInformation("Purchase (mock) {Player} {Kind} {Id}", playerId, kind, id);
            return (Pay(playerId, items), null);
        }
    }

    /// <summary>A monthly card's payout of the day.</summary>
    public (List<Result>? paid, string? error) Collect(string playerId, string id, int tzMinutes)
    {
        lock (Gate)
        {
            var s = Load(playerId);
            int today = Today(tzMinutes);
            if (!Cards.TryGetValue(id, out var c)) return (null, "invalid_offer");
            int day = CardDay(s, c, today);
            var cs = s.cards.FirstOrDefault(x => x.id == c.id);
            if (day == 0 || cs == null) return (null, "not_active");
            if (cs.lastCollect == today) return (null, "already_collected");
            cs.lastCollect = today;
            var items = new List<Item> { Coins(c.dailyCoins), Gems(c.dailyGems) };
            if (c.weeklyGems > 0 && (day - 1) % 7 == 0) items.Add(Gems(c.weeklyGems));
            if (c.dailySkillShards > 0 && Pick(ServerRewards.Skills()) is { Length: > 0 } sk) items.Add(SkillShards(sk, c.dailySkillShards));
            Save(playerId, s);
            return (Pay(playerId, items), null);
        }
    }

    /// <summary>The free daily gift: day 1..7 of the streak (a missed day starts again at 1), Unity PlayerDeals.StreakPrize.</summary>
    public (List<Result>? paid, string? error) Gift(string playerId, int tzMinutes)
    {
        lock (Gate)
        {
            var s = Load(playerId);
            int today = Today(tzMinutes);
            if (s.lastGift >= today) return (null, "already_claimed");   // past the last one too: a changed time zone claims no day twice
            int day = s.lastGift < today - 1 || s.streak >= StreakDays ? 1 : s.streak + 1;
            string hero = s.giftHero.Length > 0 ? s.giftHero : Pick(ServerRewards.LiveHeroes()), skill = Pick(ServerRewards.Skills());
            List<Item> items = day switch
            {
                1 => [Coins(500)], 2 => [Coins(800)],
                3 => skill.Length > 0 ? [SkillShards(skill, 2)] : [Coins(800)],
                4 => [Coins(1200), Gems(10)],
                5 => hero.Length > 0 ? [HeroShards(hero, 3)] : [Coins(1500)],
                6 => [Coins(2000)],
                _ => hero.Length > 0 ? [Gems(50), HeroShards(hero, 5)] : [Gems(50)],
            };
            (s.streak, s.lastGift) = (day, today);
            Save(playerId, s);
            return (Pay(playerId, items), null);
        }
    }

    /// <summary>Store > Free: one rewarded ad watched for coins, gems or shards (a random live hero), capped per day.
    /// shortcut: the game says the ad was watched; trust it until LevelPlay's server-to-server reward callback is wired.</summary>
    public (List<Result>? paid, string? error) Ad(string playerId, string id, int tzMinutes)
    {
        if (!GameRules.RewardedAds) return (null, "ads_off");
        var (amount, perDay) = GameRules.AdOffer(id);
        if (amount <= 0) return (null, "invalid_offer");
        lock (Gate)
        {
            var s = Load(playerId);
            string key = $"ad_{id}@{Today(tzMinutes)}";
            if (Bought(s, key) >= perDay) return (null, "sold_out");
            string hero = id == "shards" ? Pick(ServerRewards.LiveHeroes()) : "";
            if (id == "shards" && hero.Length == 0) return (null, "invalid_offer");
            AddBought(s, key);
            Save(playerId, s);
            return (Pay(playerId, [id == "coins" ? Coins(amount) : id == "gems" ? Gems(amount) : HeroShards(hero, amount)]), null);
        }
    }

    /// <summary>The hero whose shards the streak pays (empty: a random one each time).</summary>
    public string? SetGiftHero(string playerId, string hero)
    {
        if (hero.Length > 0 && !ServerRewards.LiveHeroes().Contains(hero)) return "invalid_hero";
        lock (Gate)
        {
            var s = Load(playerId);
            s.giftHero = hero;
            Save(playerId, s);
        }
        return null;
    }

    static string Pick(List<string> from) => from.Count > 0 ? from[Random.Shared.Next(from.Count)] : "";

    /// <summary>A hero or skill sold in Deals (the blueprint's live and inDeals; Unity LiveGameData.InDeals).</summary>
    static bool InDeals(string list, string id, bool live)
    {
        if (Blueprint.Root is not { } root || !root.TryGetProperty(list, out var arr) || arr.ValueKind != JsonValueKind.Array) return false;
        foreach (var e in arr.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("id", out var i) || i.GetString() != id) continue;
            bool Flag(string name) => !e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.False;
            return Flag("live") && Flag("inDeals");
        }
        return false;
    }

    List<Result> Pay(string playerId, List<Item> items)
    {
        var paid = new List<Result>();
        foreach (var x in items.Where(x => x.amount > 0))
        {
            switch (x.kind)
            {
                case "heroShards": db.GrantShards(playerId, x.id, x.amount); paid.Add(new("HeroShards", x.id, null, x.amount, false, false)); break;
                case "skillShards": db.GrantSkillShards(playerId, x.id, x.amount); paid.Add(new("SkillShards", null, x.id, x.amount, false, false)); break;
                default: db.Grant(playerId, x.kind, x.amount); paid.Add(new(char.ToUpperInvariant(x.kind[0]) + x.kind[1..], null, null, x.amount, false, false)); break;
            }
        }
        return paid;
    }
}

sealed record StoreBody(string? kind, string? id, int tzMinutes, int playerLevel);
