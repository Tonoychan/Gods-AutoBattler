#nullable disable   // also compiled by battle-sim (nullable on there); Unity code has no null annotations
/// <summary>
/// Event rules on one fighter for a whole fight, in percent (Docs/Events.md F5): a boss that takes 30% more magical damage, a team
/// that heals 50% better. An array as in the match record: empty = none. They are not status effects: nothing removes them
/// and they give no icon. Changes to stats don't need a rule: they are in the fighter's numbers when the fight starts.
/// Compiled into battle-sim too.
/// </summary>
public static class FightRules
{
    public const int DealtPhysical = 0, DealtMagical = 1, TakenPhysical = 2, TakenMagical = 3, Healing = 4,
        /// <summary>Percent of its HP it starts the fight without (health carried over from the last one).</summary>
        Wounds = 5,
        /// <summary>Percent of its max HP it heals at the end of every round.</summary>
        RoundHeal = 6,
        /// <summary>The team's first normal attack of the fight also hits every other enemy, for this percent of its damage.</summary>
        FirstSweep = 7,
        /// <summary>Percent more damage dealt while below half HP (Asgard's perk, Docs/Civilizations.md).</summary>
        LowHpDealt = 8,
        /// <summary>A shield of this percent of max HP when the fight starts (Kemet's perk).</summary>
        StartShield = 9, Count = 10;

    static float At(float[] rules, int i) => rules != null && i < rules.Length ? rules[i] : 0f;

    /// <summary>True damage has no rule. hp / max: the dealer's health now (the below-half-HP bonus).</summary>
    public static float Dealt(float[] rules, DamageType type, int hp = 1, int max = 1) =>
        type == DamageType.True ? 0f
        : (type == DamageType.Physical ? At(rules, DealtPhysical) : At(rules, DealtMagical)) + (hp * 2 < max ? At(rules, LowHpDealt) : 0f);

    public static float Taken(float[] rules, DamageType type) =>
        type == DamageType.Physical ? At(rules, TakenPhysical) : type == DamageType.Magical ? At(rules, TakenMagical) : 0f;

    public static float Healed(float[] rules) => At(rules, Healing);

    /// <summary>The HP it starts with: never dead.</summary>
    public static int StartHp(float[] rules, int max)
    {
        float wounds = At(rules, Wounds);
        return wounds <= 0f ? max : System.Math.Max(1, System.Math.Min(max, CombatFormulas.Round(max * (1f - wounds / 100f))));
    }

    /// <summary>The shield it starts the fight with.</summary>
    public static int StartShieldPoints(float[] rules, int max) => CombatFormulas.Round(max * At(rules, StartShield) / 100f);

    /// <summary>What it heals at the end of a round, before "heals more" and the like.</summary>
    public static int HealEachRound(float[] rules, int max) => CombatFormulas.Round(max * At(rules, RoundHeal) / 100f);

    /// <summary>The other enemies' share of the first attack's damage: 1 = all of it, 0 = no sweep.</summary>
    public static float Sweep(float[] rules) => At(rules, FirstSweep) / 100f;
}
