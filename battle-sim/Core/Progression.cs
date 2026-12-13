// Ported from Assets/Scripts/Progression/Progression.cs — combat stat growth only (step 1b.6).

namespace BattleSim;

public enum Rarity
{
    Common,
    Uncommon,
    Rare,
    Epic,
    Legendary,
    Mythic,
}

public static class Progression
{
    public const int MaxLevel = 60;
    public const int LevelsPerRarity = 10;
    public static readonly Rarity TopRarity = Rarity.Mythic;

    public static int LevelCap(Rarity r) => Math.Min(MaxLevel, ((int)r + 1) * LevelsPerRarity);

    /// <summary>Stat growth: each level +4%, each rarity step +15%.</summary>
    public const float PerLevel = 0.04f;
    public const float PerRarity = 0.15f;

    public static float StatFactor(int level, Rarity r) =>
        (1f + PerLevel * (Math.Max(1, level) - 1)) * (1f + PerRarity * (int)r);

    public static HeroStats Stats(HeroStats b, int level, Rarity r)
    {
        float f = StatFactor(level, r);
        static int S(int v, float factor) => (int)MathF.Round(v * factor);
        return new HeroStats(
            S(b.attack, f),
            S(b.defense, f),
            S(b.speed, f),
            S(b.armour, f),
            S(b.intelligence, f),
            S(b.luck, f));
    }

    public static int MaxHealth(int baseHp, int level, Rarity r) =>
        (int)MathF.Round(baseHp * StatFactor(level, r));
}