// Ported from Assets/Scripts/Stats/CombatFormulas.cs — keep constants and methods aligned.

using BattleSim;
using UnityEngine;

public static class CombatFormulas
{
    public const float MitigationScale = 100f;
    public const float DodgeScale = 300f;
    public const float MaxDodgeChance = 0.5f;
    public const float BaseCritChance = 0.05f;
    public const float CritScale = 200f;
    public const float MaxCritChance = 0.75f;
    public const float BaseCritMultiplier = 1.5f;
    public const float CritMultiplierPerLuck = 0.005f;
    public const float MaxCritMultiplier = 3f;
    public const int MinimumDamage = 1;

    /// <summary>All rounding in a fight. A half always goes up, with a little room: the editor keeps more digits than the
    /// server and phones do, so a hit of exactly 12.5 rounded either way there and the same fight could end differently.</summary>
    public static int Round(float v) => (int)System.Math.Floor(v + 0.501);

    public static float DefenseReduction(int defense) => Reduction(defense);
    public static float ArmourReduction(int armour) => Reduction(armour);
    public static float DodgeChance(int luck) => Mathf.Min(MaxDodgeChance, Ratio(luck, DodgeScale));
    public static float CritChance(int luck) => Mathf.Min(MaxCritChance, BaseCritChance + Ratio(luck, CritScale));
    public static float CritMultiplier(int luck) =>
        Mathf.Min(MaxCritMultiplier, BaseCritMultiplier + Mathf.Max(0, luck) * CritMultiplierPerLuck);

    public static float RawDamage(HeroStats attacker, DamageType type) =>
        type == DamageType.Magical ? attacker.intelligence : attacker.attack;

    public static float DamageTakenMultiplier(HeroStats defender, DamageType type)
    {
        if (type == DamageType.True) return 1f;
        float m = 1f - DefenseReduction(defender.defense);
        if (type == DamageType.Physical) m *= 1f - ArmourReduction(defender.armour);
        return m;
    }

    public static DamageResult ResolveAttack(HeroStats attacker, HeroStats defender, DamageType type,
        float power = 1f, Random? rng = null) =>
        ResolveDamage(RawDamage(attacker, type) * power, attacker, defender, type, true, true, rng);

    public static DamageResult ResolveDamage(float raw, HeroStats attacker, HeroStats defender, DamageType type,
        bool canDodge = true, bool canCrit = true, Random? rng = null, bool forceCrit = false) =>
        ResolveDamage(raw, attacker, defender, type, default, canDodge, canCrit, rng, forceCrit);

    public static DamageResult ResolveDamage(float raw, HeroStats attacker, HeroStats defender, DamageType type,
        HitModifiers mods, bool canDodge = true, bool canCrit = true, Random? rng = null, bool forceCrit = false)
    {
        var result = new DamageResult { type = type };

        if (canDodge && mods.missChance > 0f && Roll(rng) < mods.missChance)
        {
            result.dodged = true;
            result.missed = true;
            return result;
        }

        float dodge = Mathf.Min(MaxDodgeChance, DodgeChance(defender.luck) + mods.dodgeBonus) * (1f - Mathf.Clamp01(mods.ignoreDodge));
        if (canDodge && Roll(rng) < dodge)
        {
            result.dodged = true;
            return result;
        }

        if (mods.armourPenetration > 0f)
            defender.armour = CombatFormulas.Round(defender.armour * (1f - Mathf.Clamp01(mods.armourPenetration)));
        float damage = raw * DamageTakenMultiplier(defender, type);

        float critChance = Mathf.Min(MaxCritChance, CritChance(attacker.luck) + mods.critChanceBonus);
        if (forceCrit || (canCrit && Roll(rng) < critChance))
        {
            result.critical = true;
            damage *= CritMultiplier(attacker.luck) + mods.critDamageBonus;
        }

        result.amount = raw <= 0f ? 0 : Mathf.Max(MinimumDamage, Round(damage));   // immune = nothing, not the 1 minimum
        return result;
    }

    static float Reduction(int stat) => Ratio(stat, MitigationScale);
    static float Ratio(int stat, float scale)
    {
        float s = Mathf.Max(0, stat);
        return s / (s + scale);
    }

    static float Roll(Random? rng) => rng != null ? (float)rng.NextDouble() : SimRng.Value;

    /// <summary>Sorts into acting order: highest Speed, then Luck, then random tie-break.</summary>
    public static void SortByTurnOrder(List<HeroCombatant> units, Random? rng = null)
    {
        rng ??= SimRng.Current;
        var tieBreak = units.ToDictionary(u => u, _ => rng.Next());
        units.Sort((a, b) =>
        {
            int c = b.Hero.Stats.speed.CompareTo(a.Hero.Stats.speed);
            if (c != 0) return c;
            c = b.Hero.Stats.luck.CompareTo(a.Hero.Stats.luck);
            if (c != 0) return c;
            return tieBreak[a].CompareTo(tieBreak[b]);
        });
    }
}