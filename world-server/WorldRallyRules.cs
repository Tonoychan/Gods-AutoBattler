/// <summary>Rally boss tuning — match Unity RallyRules.</summary>
static class WorldRallyRules
{
    /// <summary>Squads in a rally at most, its leader's included.</summary>
    public const int MaxSquads = 5;
    /// <summary>Development only (Program.cs): bots of the leader's game fill the places no real member took, and the gather is short.
    /// Everywhere else a rally needs real members, who get five minutes to see it.</summary>
    public static bool Bots;
    public static int GatherSeconds => Bots ? 60 : 300;
    public const int RespawnMinutes = 60;
    public const int CoinsPerTier = 3000;
    public const int GemsPerTier = 10;
    public const int ShardsPerTier = 2;
    public const int XpPerTier = 150;
    public const int DownMinutes = 15;

    /// <summary>T1 2,800 (a new alliance's rally or two), T5 about 104,000 as before.</summary>
    public static long Hp(int tier) => (long)(2800 * Math.Pow(2.47, tier - 1));
}