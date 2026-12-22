/// <summary>Rally boss tuning — match Unity RallyRules.</summary>
static class WorldRallyRules
{
    /// <summary>Squads in a rally at most, its leader's included.</summary>
    public const int MaxSquads = 5;
    public const int GatherSeconds = 60;
    public const int RespawnMinutes = 60;
    public const int CoinsPerTier = 3000;
    public const int GemsPerTier = 10;
    public const int ShardsPerTier = 2;
    public const int XpPerTier = 150;
    public const int DownMinutes = 15;

    /// <summary>T1 3,700 (a new alliance's rally or two), T5 about 104,000 as before.</summary>
    public static long Hp(int tier) => (long)(3700 * Math.Pow(2.303, tier - 1));
}