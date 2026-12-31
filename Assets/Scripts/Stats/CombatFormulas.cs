using System;
using System.Collections.Generic;
using UnityEngine;

public enum DamageType
{
    /// <summary>Reduced by Defense and Armour.</summary>
    Physical,
    /// <summary>Reduced by Defense only.</summary>
    Magical,
    /// <summary>Not reduced at all (burn, poison, ...).</summary>
    True,
}

public struct DamageResult
{
    public DamageType type;
    public int amount;     // final damage after mitigation (0 when dodged)
    public bool dodged;
    /// <summary>The attacker missed (blind); dodged is true as well.</summary>
    public bool missed;
    public bool critical;
    /// <summary>Damage soaked by a shield (already taken out of amount's effect on HP).</summary>
    public int absorbed;
    /// <summary>The status effect that dealt it (burn, poison...), or null for attacks and skills.</summary>
    public StatusEffectDefinition sourceEffect;
    /// <summary>The skill that dealt it plays its own impact burst, so the general hit burst is skipped.</summary>
    public bool ownImpact;
    /// <summary>The target takes no damage of this kind (e.g. Untouchable): shown as IMMUNE, not 0.</summary>
    public bool immune;

    public override string ToString() =>
        dodged ? $"{type}: DODGED" : $"{type}: {amount}{(critical ? " (CRIT)" : "")}";
}

/// <summary>
/// All the stat math in one place. Tweak the constants below to rebalance.
///
///   Physical damage = ATK * (1 - defenseReduction) * (1 - armourReduction)
///   Magical damage  = INT * (1 - defenseReduction)
///   reduction(x)    = x / (x + MitigationScale)          -> diminishing returns, never 100%
///
///   Dodge chance    = defender LUK / (LUK + DodgeScale), capped at MaxDodgeChance
///   Crit chance     = BaseCritChance + attacker LUK / (LUK + CritScale), capped at MaxCritChance
///   Crit multiplier = BaseCritMultiplier + attacker LUK * CritMultiplierPerLuck, capped
///
///   Turn order      = highest SPD first (ties: higher LUK, then random)
/// </summary>
public static class CombatFormulas
{
    // --- Mitigation (Defense / Armour) ---
    /// <summary>Stat value that gives 50% reduction. 100 DEF = 50%, 300 DEF = 75%.</summary>
    public const float MitigationScale = 100f;

    // --- Luck ---
    public const float DodgeScale = 300f;          // 100 LUK -> 25% dodge
    public const float MaxDodgeChance = 0.5f;

    public const float BaseCritChance = 0.05f;
    public const float CritScale = 200f;           // 100 LUK -> 5% + 33% = 38% crit
    public const float MaxCritChance = 0.75f;

    public const float BaseCritMultiplier = 1.5f;
    public const float CritMultiplierPerLuck = 0.005f; // 100 LUK -> 2.0x
    public const float MaxCritMultiplier = 3f;

    /// <summary>Damage that lands always deals at least this much.</summary>
    public const int MinimumDamage = 1;

    /// <summary>All rounding in a fight. A half always goes up, with a little room: the editor keeps more digits than the
    /// server and phones do, so a hit of exactly 12.5 rounded either way there and the same fight could end differently.</summary>
    public static int Round(float v) => (int)System.Math.Floor(v + 0.501);

    // ---------------- Individual stat effects ----------------

    /// <summary>Fraction (0..1) of incoming physical AND magical damage negated by Defense.</summary>
    public static float DefenseReduction(int defense) => Reduction(defense);

    /// <summary>Fraction (0..1) of incoming physical damage negated by Armour (applied after Defense).</summary>
    public static float ArmourReduction(int armour) => Reduction(armour);

    public static float DodgeChance(int luck) =>
        Mathf.Min(MaxDodgeChance, Ratio(luck, DodgeScale));

    public static float CritChance(int luck) =>
        Mathf.Min(MaxCritChance, BaseCritChance + Ratio(luck, CritScale));

    public static float CritMultiplier(int luck) =>
        Mathf.Min(MaxCritMultiplier, BaseCritMultiplier + Mathf.Max(0, luck) * CritMultiplierPerLuck);

    /// <summary>Raw (pre-mitigation) damage for an attack type.</summary>
    public static float RawDamage(HeroStats attacker, DamageType type) =>
        type == DamageType.Magical ? attacker.intelligence : attacker.attack;

    /// <summary>Multiplier (0..1) the defender applies to incoming damage of this type.</summary>
    public static float DamageTakenMultiplier(HeroStats defender, DamageType type)
    {
        if (type == DamageType.True) return 1f;
        float m = 1f - DefenseReduction(defender.defense);
        if (type == DamageType.Physical) m *= 1f - ArmourReduction(defender.armour);
        return m;
    }

    // ---------------- Full attack resolution ----------------

    /// <param name="power">Skill multiplier on the raw stat (1 = a basic attack).</param>
    /// <param name="rng">Optional seeded random for deterministic tests/replays.</param>
    public static DamageResult ResolveAttack(HeroStats attacker, HeroStats defender, DamageType type,
                                             float power = 1f, System.Random rng = null) =>
        ResolveDamage(RawDamage(attacker, type) * power, attacker, defender, type, true, true, rng);

    /// <summary>
    /// Resolves any amount of raw (pre-mitigation) damage: dodge roll, mitigation, crit roll, minimum damage.
    /// Skills use this with their own raw value (e.g. 1.5 x INT + 10).
    /// </summary>
    public static DamageResult ResolveDamage(float raw, HeroStats attacker, HeroStats defender, DamageType type,
                                             bool canDodge = true, bool canCrit = true, System.Random rng = null,
                                             bool forceCrit = false) =>
        ResolveDamage(raw, attacker, defender, type, default, canDodge, canCrit, rng, forceCrit);

    /// <summary>Same, with bonuses from skills and effects (extra dodge / crit, armour penetration, blind...).</summary>
    public static DamageResult ResolveDamage(float raw, HeroStats attacker, HeroStats defender, DamageType type, HitModifiers mods,
                                             bool canDodge = true, bool canCrit = true, System.Random rng = null,
                                             bool forceCrit = false)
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

    public static DamageResult ResolveAttack(Hero attacker, Hero defender, DamageType type,
                                             float power = 1f, System.Random rng = null) =>
        ResolveAttack(attacker.Stats, defender.Stats, type, power, rng);

    // ---------------- Speed / turn order ----------------

    /// <summary>Sorts heroes into acting order: highest Speed first, ties broken by Luck, then randomly.</summary>
    public static void SortByTurnOrder(List<Hero> heroes, System.Random rng = null)
    {
        rng ??= BattleRandom.Current;
        var tieBreak = new Dictionary<Hero, int>();
        foreach (var h in heroes) tieBreak[h] = rng.Next();

        heroes.Sort((a, b) =>
        {
            int c = b.Stats.speed.CompareTo(a.Stats.speed);
            if (c != 0) return c;
            c = b.Stats.luck.CompareTo(a.Stats.luck);
            if (c != 0) return c;
            return tieBreak[a].CompareTo(tieBreak[b]);
        });
    }

    // ---------------- Helpers ----------------

    static float Reduction(int stat) => Ratio(stat, MitigationScale);

    static float Ratio(int stat, float scale)
    {
        float s = Mathf.Max(0, stat);
        return s / (s + scale);
    }

    static float Roll(System.Random rng) => rng != null ? (float)rng.NextDouble() : BattleRandom.Value;
}

/// <summary>Bonuses on one hit, gathered from the attacker's and defender's effects (see Combat.Hit). Fractions (0.12 = 12%).</summary>
public struct HitModifiers
{
    public float dodgeBonus;
    /// <summary>Share of the defender's dodge chance ignored (Precision).</summary>
    public float ignoreDodge;
    public float critChanceBonus;
    /// <summary>Added to the crit multiplier (0.3: 1.5x becomes 1.8x).</summary>
    public float critDamageBonus;
    /// <summary>Share of the defender's armour ignored.</summary>
    public float armourPenetration;
    /// <summary>Chance the attacker misses outright (blind).</summary>
    public float missChance;
}
