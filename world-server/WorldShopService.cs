/// <summary>The Honor shop, same items and order as Unity HonorShop.Items (the client sends the index).</summary>
static class WorldShopRules
{
    public enum Kind { Shield, Teleport, Shards, Coins }
    public sealed record ShopItem(Kind Kind, int Honor, int Gems);

    public const int ShieldHours = 8, ShardCount = 5, CoinAmount = 10000;

    static readonly ShopItem[] Items =
    {
        new(Kind.Shield, 60, 0),
        new(Kind.Shield, 0, 200),
        new(Kind.Teleport, 40, 0),
        new(Kind.Teleport, 0, 120),
        new(Kind.Shards, 30, 0),
        new(Kind.Coins, 25, 0),
    };

    public static ShopItem? Item(int index) => index >= 0 && index < Items.Length ? Items[index] : null;

    /// <summary>Gems to get a down hero back now: 1 per minute left, rounded up (Unity HonorShop.HealGems).</summary>
    public static int HealGems(TimeSpan left) => left <= TimeSpan.Zero ? 0 : (int)Math.Ceiling(left.TotalMinutes);
}

/// <summary>Honor shop purchases and the gem heal, paid and applied on the server.</summary>
sealed class WorldShopService
{
    readonly GameDatabase db;
    public WorldShopService(GameDatabase db) => this.db = db;

    public sealed class BuyResult
    {
        public string? error { get; set; }
        public int honor { get; set; }
        public string shieldUntilUtc { get; set; } = "";
        public string heroId { get; set; } = "";
        public int shards { get; set; }
        public int coins { get; set; }
    }

    public BuyResult Buy(string playerId, int index)
    {
        var item = WorldShopRules.Item(index);
        if (item == null) return new BuyResult { error = "not_for_sale" };
        if (item.Kind == WorldShopRules.Kind.Teleport) return new BuyResult { error = "use_teleport" };

        string hero = "";
        if (item.Kind == WorldShopRules.Kind.Shards)
        {
            var owned = db.GetHeroes(playerId)?.Owned ?? [];
            if (owned.Count == 0) return new BuyResult { error = "no_heroes" };
            hero = owned[Random.Shared.Next(owned.Count)];
        }
        bool paid = item.Honor > 0 ? db.SpendPlayerHonor(playerId, item.Honor) : db.Spend(playerId, "gems", ResearchBonus.Gems(db, playerId, "shield", item.Gems)).ok;
        if (!paid) return new BuyResult { error = item.Honor > 0 ? "not_enough_honor" : "not_enough_gems" };

        var res = new BuyResult();
        switch (item.Kind)
        {
            case WorldShopRules.Kind.Shield:
                var now = DateTime.UtcNow;
                var from = db.CastleShieldUntil(playerId) is { } s && s > now ? s : now; // stacks on a running shield
                var until = from.AddHours(WorldShopRules.ShieldHours);
                db.SetCastleShield(playerId, until);
                res.shieldUntilUtc = until.ToString("O");
                break;
            case WorldShopRules.Kind.Shards:
                db.GrantShards(playerId, hero, WorldShopRules.ShardCount);
                res.heroId = hero;
                res.shards = WorldShopRules.ShardCount;
                break;
            case WorldShopRules.Kind.Coins:
                db.Grant(playerId, "coins", WorldShopRules.CoinAmount);
                res.coins = WorldShopRules.CoinAmount;
                break;
        }
        res.honor = db.GetWorldCastle(playerId)?.Honor ?? 0;
        return res;
    }

    public int HealCost(string playerId)
    {
        var now = DateTime.UtcNow;
        return db.HeroesDown(playerId, now).Values.Sum(u => WorldShopRules.HealGems(u - now));
    }

    /// <summary>Brings every down hero back for gems, or only <paramref name="hero"/>; returns an error code or null.</summary>
    public string? HealAll(string playerId, string? hero = null)
    {
        var now = DateTime.UtcNow;
        int cost = db.HeroesDown(playerId, now)
            .Where(d => hero == null || string.Equals(d.Key, hero, StringComparison.OrdinalIgnoreCase))
            .Sum(d => ResearchBonus.Gems(db, playerId, "healer", WorldShopRules.HealGems(d.Value - now)));
        if (cost == 0) return "none_down";
        if (!db.Spend(playerId, "gems", cost).ok) return "not_enough_gems";
        db.ClearHeroesDown(playerId, hero);
        return null;
    }
}
