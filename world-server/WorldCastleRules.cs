/// <summary>Castle PvP tuning — match Unity WorldRules (Assets/Scripts/WorldMap).</summary>
static class WorldCastleRules
{
    public const float CastleCoinSlice = 0.03f;
    public const int CastleCoinCap = 15000;
    public const int BotCoinsPerPower = 5;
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

    public static float SquadShare(int squadPower, int accountPower)
    {
        if (accountPower <= 0 || squadPower <= 0) return 0.1f;
        return Math.Clamp((float)squadPower / accountPower, 0.02f, 1f);
    }

    public static int UnitPower(HeroStats s, int hp) =>
        hp + HeroStatWeight * (s.attack + s.defense + s.speed + s.armour + s.intelligence + s.luck);
}