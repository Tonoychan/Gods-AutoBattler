/// <summary>Rally boss tuning — match Unity RallyRules.</summary>
static class WorldRallyRules
{
    public const int GatherSeconds = 60;
    public const int StayHours = 6;
    public const int RespawnMinutes = 60;
    public const int CoinsPerTier = 3000;
    public const int GemsPerTier = 10;
    public const int ShardsPerTier = 2;
    public const int XpPerTier = 150;
    public const int DownMinutes = 15;

    public static long Hp(int tier) => (long)(20000 * Math.Pow(1.45, tier - 1));
}