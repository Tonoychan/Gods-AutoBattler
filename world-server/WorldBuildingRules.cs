/// <summary>Neutral-Building tuning — match Unity BuildingRules / WorldRules.</summary>
static class WorldBuildingRules
{
    public const int Slots = 5;
    public const int LockHours = 2;
    public const int ShieldHours = 24;
    public const int MaxDefeatsPerLock = 2;
    public static readonly float[] GarrisonPower = { 0.6f, 0.85f, 1.1f, 1.5f };
    public static readonly int[] FightCoins = { 300, 600, 1000, 2000 };
    public static readonly int[] ExclusiveGems = { 10, 20, 40, 100 };
    public static readonly int[] MemberCoins = { 1000, 2000, 4000, 10000 };
}