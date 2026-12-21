/// <summary>Same rules as Assets/Scripts/Progression/Progression.cs (keep in sync).</summary>
static class HeroProgression
{
    public const int MaxLevel = 60;
    public const int LevelsPerRarity = 10;
    public const int TopRarity = 5; // Mythic
    /// <summary>Shards that unlock a hero or skill (the blueprint's, as Unity PlayerInventory.ShardsPerUnit).</summary>
    public static int ShardsPerUnit => (int)Blueprint.Number(10, "progression", "shardsPerUnit");

    public static int LevelCap(int rarity) => Math.Min(MaxLevel, (rarity + 1) * LevelsPerRarity);

    public static int XpToNext(int level) => 50 + 25 * (Math.Max(1, level) - 1);

    public static int StarUpCost(int rarity) => 10 * (rarity + 1);
}