using UnityEngine;

/// <summary>Hero rarity ladder: each star-up moves a hero one step up.</summary>
public enum Rarity { Common, Uncommon, Rare, Epic, Legendary, Mythic }

/// <summary>
/// The progression rules in one place (placeholder numbers, tune here):
/// hero levels / XP / rarity star-ups and their stat growth, level rewards, and equip skill levels.
/// </summary>
public static class Progression
{
    // ---------------------------------------------------------------- heroes

    public const int MaxLevel = 60;
    public const int LevelsPerRarity = 10;
    public static readonly Rarity TopRarity = Rarity.Mythic;

    /// <summary>Highest level a hero of this rarity can reach: Common 10, Uncommon 20 ... Mythic 60.</summary>
    public static int LevelCap(Rarity r) => Mathf.Min(MaxLevel, ((int)r + 1) * LevelsPerRarity);

    /// <summary>XP needed to go from this level to the next.</summary>
    public static int XpToNext(int level) => 50 + 25 * (Mathf.Max(1, level) - 1);

    /// <summary>Spare shards a star-up from this rarity costs: 25, 50, 75, 100, 125 (user 2027-01-02: 2.5x the old 10 a
    /// step). The server's HeroProgression.StarUpCost must give the same.</summary>
    public static int StarUpCost(Rarity from) => ShardStep * ((int)from + 1);
    /// <summary>Shards per step of a star-up or a skill level (was 10).</summary>
    public const int ShardStep = 25;

    /// <summary>Stat growth: each level +4%, each rarity step +15% (a star-up is worth about four levels).</summary>
    public const float PerLevel = 0.04f, PerRarity = 0.15f;

    // Explicit double maths, rounded to float once: Mono (editor) does float maths in double, IL2CPP (phones) and the
    // .NET server in float, so without the casts a stat like 10 x 3.15 = 31.5 rounds to 32 in one and 31 in another.
    public static float StatFactor(int level, Rarity r) =>
        (float)((1.0 + (double)PerLevel * (Mathf.Max(1, level) - 1)) * (1.0 + (double)PerRarity * (int)r));

    public static HeroStats Stats(HeroStats b, int level, Rarity r)
    {
        float f = StatFactor(level, r);
        int S(int v) => Mathf.RoundToInt((float)(v * (double)f));
        return new HeroStats(S(b.attack), S(b.defense), S(b.speed), S(b.armour), S(b.intelligence), S(b.luck));
    }

    public static int MaxHealth(int baseHp, int level, Rarity r) => Mathf.RoundToInt((float)(baseHp * (double)StatFactor(level, r)));

    public static string RarityName(Rarity r) => r.ToString();

    public static Color RarityColor(Rarity r) => r switch
    {
        Rarity.Common => new Color(0.78f, 0.78f, 0.82f),
        Rarity.Uncommon => new Color(0.45f, 0.9f, 0.5f),
        Rarity.Rare => new Color(0.4f, 0.7f, 1f),
        Rarity.Epic => new Color(0.78f, 0.5f, 1f),
        Rarity.Legendary => new Color(1f, 0.78f, 0.3f),
        _ => new Color(1f, 0.42f, 0.42f),
    };

    // ---------------------------------------------------------------- level rewards

    /// <summary>Coins for the first clear of a level (level index 0 = 1-1).</summary>
    public static int FirstClearCoins(int levelIndex) => 100 + 25 * levelIndex;

    /// <summary>Replays of a cleared level give half.</summary>
    public const float ReplayCoinFactor = 0.5f;

    /// <summary>XP each hero in the team gets for winning the level.</summary>
    public static int LevelXp(int levelIndex) => BlueprintLiveOps.CampaignWinXp;   // the same for every stage (user 2027-01-02)

    /// <summary>A lost battle still gives half the XP (no coins).</summary>
    public const float LossXpFactor = 0.5f;

    // ---------------------------------------------------------------- equip skills

    public const int MaxSkillLevel = 11;

    /// <summary>A hero's signature skill levels with the hero: 1 + level / 6, so a level 60 (Mythic) hero has it at 11.
    /// The rarity caps the hero's level, so it caps this too. Same rule on the server (battle-sim Progression).</summary>
    public static int SignatureLevel(int heroLevel) => Mathf.Clamp(1 + heroLevel / 6, 1, MaxSkillLevel);

    /// <summary>Coins to go from this skill level to the next (100, 200 ... 1000). One level per upgrade.</summary>
    public static int SkillUpgradeCost(int level) => 100 * Mathf.Max(1, level);

    /// <summary>
    /// Spare shards for that same one-level step. Same curve as a hero star-up
    /// (<see cref="StarUpCost"/> is <see cref="ShardStep"/> × the step): level 1 costs 25, level 2 costs 50, and so on.
    /// The server's GameDatabase.SkillShardCost must give the same.
    /// </summary>
    public static int SkillShardCost(int level) => ShardStep * Mathf.Max(1, level);

    /// <summary>Chances scale by +4% per level (relative: 30% at level 1 is 42% at level 11).</summary>
    public static float SkillChanceFactor(int level) => 1f + 0.04f * (Mathf.Clamp(level, 1, MaxSkillLevel) - 1);

    /// <summary>Effect values (damage, heals, buff and debuff sizes) scale by +6% per level.</summary>
    public static float SkillPowerFactor(int level) => 1f + 0.06f * (Mathf.Clamp(level, 1, MaxSkillLevel) - 1);
}
