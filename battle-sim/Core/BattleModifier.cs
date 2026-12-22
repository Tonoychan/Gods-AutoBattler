namespace BattleSim;

/// <summary>
/// One event modifier as the blueprint has it. target: "all", "front" (the first column), "back" (the others) or a hero id.
/// stat, in percent: damage, physicalDamage, magicalDamage (dealt), damageTaken, physicalTaken, magicalTaken, healing (received),
/// wounds (starts without that much of its HP), roundHeal (of its max HP, every round), firstSweep (the team's first attack hits every enemy),
/// or hp, attack, defense, speed, armour, intelligence, luck.
/// </summary>
public sealed record BattleModifier(string target, string stat, float value)
{
    static readonly Dictionary<string, int[]> Rules = new(StringComparer.OrdinalIgnoreCase)
    {
        ["damage"] = [FightRules.DealtPhysical, FightRules.DealtMagical], ["physicalDamage"] = [FightRules.DealtPhysical], ["magicalDamage"] = [FightRules.DealtMagical],
        ["damageTaken"] = [FightRules.TakenPhysical, FightRules.TakenMagical], ["physicalTaken"] = [FightRules.TakenPhysical], ["magicalTaken"] = [FightRules.TakenMagical],
        ["healing"] = [FightRules.Healing], ["wounds"] = [FightRules.Wounds], ["roundHeal"] = [FightRules.RoundHeal], ["firstSweep"] = [FightRules.FirstSweep],
    };

    public bool Known => Rules.ContainsKey(stat) || stat.Equals("hp", StringComparison.OrdinalIgnoreCase) || Enum.TryParse<HeroStatType>(stat, true, out _);

    bool Hits(FightUnit u) => target switch
    {
        null or "" or "all" => true, "front" => u.Column == 0, "back" => u.Column > 0, _ => string.Equals(target, u.HeroId, StringComparison.OrdinalIgnoreCase),
    };

    /// <summary>Puts the modifiers on a team that is ready to fight (its places are set). An unknown one does nothing.</summary>
    public static void Apply(IEnumerable<FightUnit> team, IEnumerable<BattleModifier>? modifiers)
    {
        if (modifiers == null) return;
        foreach (var u in team)
            foreach (var m in modifiers.Where(m => m.stat != null && m.Hits(u)))
            {
                float factor = Math.Max(0f, 1f + m.value / 100f);
                if (Rules.TryGetValue(m.stat, out var at))
                {
                    if (u.Rules.Length == 0) u.Rules = new float[FightRules.Count];
                    foreach (int i in at) u.Rules[i] += m.value;
                }
                else if (m.stat.Equals("hp", StringComparison.OrdinalIgnoreCase))
                {
                    u.Hp = Math.Max(1, CombatFormulas.Round(u.Hp * factor));
                    u.MaxHp = Math.Max(1, CombatFormulas.Round(u.MaxHp * factor));
                }
                else if (Enum.TryParse<HeroStatType>(m.stat, true, out var stat))
                {
                    var s = u.Stats;
                    s.Set(stat, CombatFormulas.Round(s.Get(stat) * factor));
                    u.Stats = s;
                }
            }
    }
}
