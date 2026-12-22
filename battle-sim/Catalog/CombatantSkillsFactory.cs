namespace BattleSim;

public static class CombatantSkillsFactory
{
    /// <summary>Attach equipped / unique skills from fight unit desc + optional hero defaults.</summary>
    public static void ApplyLoadout(
        FightUnit unit,
        HeroCombatant combatant,
        HeroCombatEntry? heroEntry,
        SkillCombatCatalog skills)
    {
        if (heroEntry != null)
        {
            combatant.AttackStyle = heroEntry.AttackStyle;
            combatant.ArrowShot = heroEntry.ArrowShot;
            combatant.MagicalMelee = heroEntry.MagicalMelee;
        }
        string? uniqueId = unit.UniqueSkillId;
        if (string.IsNullOrWhiteSpace(uniqueId) && unit.UseUnique && heroEntry != null)
            uniqueId = heroEntry.UniqueSkillId;

        if (unit.UseUnique && !string.IsNullOrWhiteSpace(uniqueId) &&
            skills.AtLevel(unit.UniqueSkillLevel).TryGetSkill(uniqueId, out var unique))
            combatant.Skills.SetUnique(unique);

        if (unit.EquippedSkillIds == null) return;
        for (int i = 0; i < SkillLoadout.EquipSlotCount && i < unit.EquippedSkillIds.Length; i++)
        {
            var id = unit.EquippedSkillIds[i];
            if (string.IsNullOrWhiteSpace(id)) continue;
            int level = unit.EquippedSkillLevels is { } lv && i < lv.Length ? lv[i] : 1;
            if (skills.AtLevel(level).TryGetSkill(id, out var eq))
                combatant.Skills.Equip(i, eq);
        }
    }
}