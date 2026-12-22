/// <summary>Castle PvP tuning — match Unity WorldRules (Assets/Scripts/WorldMap).</summary>
static class WorldCastleRules
{
    public const float CastleCoinSlice = 0.03f;
    public const int CastleCoinCap = 15000;
    public const int BotCoinsPerPower = 5;
    /// <summary>A bot's Food and Wood (Stone: BotStonePerPower) above its raid-safe amount, per point of power.</summary>
    public const int BotResourcePerPower = 10, BotStonePerPower = 8;
    public const int CastleXp = 300;
    public const float LossXp = 0.25f;
    public const int HonorPerWin = 10;
    /// <summary>The Honor a bot castle holds (shown on its card; Unity WorldRules.BotHonor).</summary>
    public static int BotHonor(int power) => power / 10;
    public const int PowerPerExtraHonor = 1000;
    public const int DownMinutes = 15;
    public const int HitsToTeleport = 3;
    public const int ShieldHours = 8;
    public const int DefencePointsPerWin = 5;  // Unity WorldRules.DefencePointsPerHold
    public const int HeroStatWeight = 4;
    public const int MaxSimHeroes = 5;

    /// <summary>How strong a bot castle is next to the player looking at it: 0.7 to 1.3 of them, from its rank on the map
    /// (its stored power, 300..2500).</summary>
    public static float BotStrength(int stored) => 0.7f + 0.6f * Math.Clamp((stored - 300) / 2200f, 0f, 1f);

    /// <summary>No bot castle goes past this: a player with everything maxed has about 525,000 (Unity WorldRules.MaxBotPower).</summary>
    public const int MaxBotPower = 500000;

    /// <summary>A bot castle's power for one player: it grows with them.</summary>
    // shortcut: the player's power is the one their game reports; loot is capped. Compute it here when the server owns it.
    public static int BotPower(GameDatabase db, string playerId, int stored) =>
        BotPower(db.GetPlayerCastle(playerId)?.Power ?? 0, stored);
    public static int BotPower(int playerPower, int stored) => (int)MathF.Min(MaxBotPower, MathF.Round(Math.Max(1000, playerPower) * BotStrength(stored)));

    /// <summary>The player's five strongest heroes, without equipped skills: what a bot castle's defenders are measured by
    /// (not the squad sent, or one weak hero would meet a weak defence).</summary>
    public static int BestFivePower(GameDatabase db, BattleSim.HeroCombatCatalog catalog, string playerId) =>
        (db.GetHeroes(playerId)?.Progress ?? []).Select(p => p.Hero).Where(h => db.OwnsHero(playerId, h))
            .Chunk(MaxSimHeroes).SelectMany(five => WorldMarchFightTeams.BuildAttackers(db, catalog, playerId, five.ToList()))   // a squad at a time: the grid has 16 cells
            .Select(u => UnitPower(u.Stats, u.MaxHp)).OrderByDescending(p => p).Take(MaxSimHeroes).Sum();

    /// <summary>Raid-safe amount of a resource at a Storehouse level (Unity Buildings.RaidSafe): never raided.</summary>
    public static int RaidSafe(string kind, int storehouseLevel)
    {
        int l = Math.Max(1, storehouseLevel);
        (float from, float to) = kind == "stone" ? (8000f, 480000f) : (10000f, 600000f);
        return (int)MathF.Round(from + (to - from) * (l - 1) / 24f);
    }
    public const float RaidSlice = 0.05f;
    public const int RaidCap = 50000;

    static int CoinLoot(int coins) => Math.Min(CastleCoinCap, (int)MathF.Round(coins * CastleCoinSlice));
    static int ResourceLoot(int unsafeAmount) => Math.Min(RaidCap, (int)MathF.Round(Math.Max(0, unsafeAmount) * RaidSlice));

    /// <summary>What beating a bot castle gives (Unity WorldRules.BotLoot).</summary>
    public static (string kind, int amount)[] BotLoot(int power) =>
    [
        ("coins", CoinLoot(power * BotCoinsPerPower)), ("food", ResourceLoot(power * BotResourcePerPower)),
        ("wood", ResourceLoot(power * BotResourcePerPower)), ("stone", ResourceLoot(power * BotStonePerPower)),
    ];

    /// <summary>What beating this player's castle would take now: a slice of the coins, and of each resource above the
    /// Storehouse's raid-safe amount. The fight takes it and a scout report shows it.</summary>
    public static (string kind, int amount)[] PlayerLoot(GameDatabase db, string playerId)
    {
        var w = db.GetWallet(playerId);
        int storehouse = BuildingLevel(db.GetProgress(playerId)?.BuildingsJson, "Storehouse");
        int Take(string kind, int have) => ResourceLoot(have - RaidSafe(kind, storehouse));
        return [("coins", CoinLoot(w?.Coins ?? 0)), ("food", Take("food", w?.Food ?? 0)), ("wood", Take("wood", w?.Wood ?? 0)), ("stone", Take("stone", w?.Stone ?? 0))];
    }

    /// <summary>A building's level in the player's progress copy (Unity PlayerBuildings JSON); 1 when missing or ruined.</summary>
    public static int BuildingLevel(string? buildingsJson, string id)
    {
        if (string.IsNullOrEmpty(buildingsJson)) return 1;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(buildingsJson);
            if (!doc.RootElement.TryGetProperty("entries", out var entries)) return 1;
            foreach (var e in entries.EnumerateArray())
                if (e.TryGetProperty("id", out var eid) && eid.GetString() == id)
                {
                    if (e.TryGetProperty("ruined", out var r) && r.ValueKind == System.Text.Json.JsonValueKind.True) return 1;
                    return e.TryGetProperty("level", out var lv) ? lv.GetInt32() : 1;
                }
        }
        catch (System.Text.Json.JsonException) { }
        return 1;
    }

    public static int UnitPower(HeroStats s, int hp) =>
        hp + HeroStatWeight * (s.attack + s.defense + s.speed + s.armour + s.intelligence + s.luck);
}