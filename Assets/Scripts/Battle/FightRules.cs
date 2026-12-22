/// <summary>
/// Event rules on one fighter for a whole fight, in percent (Docs/Events.md F5): a boss that takes 30% more magical damage, a team
/// that heals 50% better. An array as in the match record: empty = none. They are not status effects: nothing removes them
/// and they give no icon. Changes to stats don't need a rule: they are in the fighter's numbers when the fight starts.
/// Compiled into battle-sim too.
/// </summary>
public static class FightRules
{
    public const int DealtPhysical = 0, DealtMagical = 1, TakenPhysical = 2, TakenMagical = 3, Healing = 4, Count = 5;

    static float At(float[] rules, int i) => rules != null && i < rules.Length ? rules[i] : 0f;

    /// <summary>True damage has no rule.</summary>
    public static float Dealt(float[] rules, DamageType type) =>
        type == DamageType.Physical ? At(rules, DealtPhysical) : type == DamageType.Magical ? At(rules, DealtMagical) : 0f;

    public static float Taken(float[] rules, DamageType type) =>
        type == DamageType.Physical ? At(rules, TakenPhysical) : type == DamageType.Magical ? At(rules, TakenMagical) : 0f;

    public static float Healed(float[] rules) => At(rules, Healing);
}
