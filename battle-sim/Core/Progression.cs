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

    // Same explicit double maths as Unity's Progression (Mono does float maths in double; .NET doesn't).
    public static float StatFactor(int level, Rarity r) =>
        (float)((1.0 + (double)PerLevel * (Math.Max(1, level) - 1)) * (1.0 + (double)PerRarity * (int)r));

    public static HeroStats Stats(HeroStats b, int level, Rarity r)
    {
        float f = StatFactor(level, r);
        static int S(int v, float factor) => (int)MathF.Round((float)(v * (double)factor));
        return new HeroStats(
            S(b.attack, f),
            S(b.defense, f),
            S(b.speed, f),
            S(b.armour, f),
            S(b.intelligence, f),
            S(b.luck, f));
    }

    public static int MaxHealth(int baseHp, int level, Rarity r) =>
        (int)MathF.Round((float)(baseHp * (double)StatFactor(level, r)));

    public const int MaxSkillLevel = 11;


    /// <summary>A hero's signature skill level: 1 + level / 6, up to 11 (Unity Progression.SignatureLevel).</summary>

    public static int SignatureLevel(int heroLevel) => Math.Clamp(1 + heroLevel / 6, 1, MaxSkillLevel);

    /// <summary>Chances scale by +4% per skill level (Unity Progression.SkillChanceFactor).</summary>
    public static float SkillChanceFactor(int level) => 1f + 0.04f * (Math.Clamp(level, 1, MaxSkillLevel) - 1);

    /// <summary>Effect values scale by +6% per skill level (Unity Progression.SkillPowerFactor).</summary>
    public static float SkillPowerFactor(int level) => 1f + 0.06f * (Math.Clamp(level, 1, MaxSkillLevel) - 1);
}
