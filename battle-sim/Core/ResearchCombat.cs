using System;
using System.Collections.Generic;

namespace BattleSim;

/// <summary>
/// The Academy's Combat research as the server applies it (Unity Research.cs + PlayerResearch.Stats / Hp):
/// a stat line "&lt;line&gt;.&lt;tier&gt;" gives 1/1/2/2/3 % a level by tier; Blessing ("bless") gives 1/1/1/1/2 % to every stat.
/// Stats are base x level/rarity factor x (1 + percent), rounded once, the same double maths as the device.
/// </summary>
public static class ResearchCombat
{
    /// <summary>Index of each stat in <see cref="Percents"/>' result.</summary>
    public const int HP = 0, Attack = 1, Defense = 2, Speed = 3, Armour = 4, Intelligence = 5, Luck = 6, Count = 7;

    static readonly int[] StatPer = { 1, 1, 2, 2, 3 }, BlessPer = { 1, 1, 1, 1, 2 };

    static readonly Dictionary<string, int> Lines = new()
    {
        ["vitality"] = HP, ["might"] = Attack, ["guard"] = Defense, ["swift"] = Speed,
        ["armour"] = Armour, ["wisdom"] = Intelligence, ["fortune"] = Luck,
    };

    /// <summary>Total percent per stat from research levels (id "might.3", level); other lines are ignored.</summary>
    public static int[] Percents(IEnumerable<(string id, int level)> levels)
    {
        var pct = new int[Count];
        foreach (var (id, level) in levels)
        {
            int dot = id.IndexOf('.');
            if (dot <= 0 || !int.TryParse(id.AsSpan(dot + 1), out int tier) || tier < 1 || tier > 5 || level <= 0) continue;
            string line = id.Substring(0, dot);
            if (line == "bless")
                for (int s = 0; s < Count; s++) pct[s] += BlessPer[tier - 1] * level;
            else if (Lines.TryGetValue(line, out int stat))
                pct[stat] += StatPer[tier - 1] * level;
        }
        return pct;
    }

    /// <summary>Stats at a level and rarity with research percents (Unity PlayerResearch.Stats).</summary>
    public static HeroStats Stats(HeroStats b, int level, Rarity r, int[] pct)
    {
        float f = Progression.StatFactor(level, r);
        int S(int v, int p) => (int)MathF.Round((float)(v * (double)f * (1.0 + p / 100.0)));
        return new HeroStats(S(b.attack, pct[Attack]), S(b.defense, pct[Defense]), S(b.speed, pct[Speed]),
                             S(b.armour, pct[Armour]), S(b.intelligence, pct[Intelligence]), S(b.luck, pct[Luck]));
    }

    /// <summary>Max HP at a level and rarity with research (Unity PlayerResearch.Hp).</summary>
    public static int MaxHealth(int baseHp, int level, Rarity r, int[] pct) =>
        (int)MathF.Round((float)(baseHp * (double)Progression.StatFactor(level, r) * (1.0 + pct[HP] / 100.0)));
}
