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
        string? uniqueId = unit.UniqueSkillId;
        if (string.IsNullOrWhiteSpace(uniqueId) && unit.UseUnique && heroEntry != null)
            uniqueId = heroEntry.UniqueSkillId;

        if (unit.UseUnique && !string.IsNullOrWhiteSpace(uniqueId) &&
            skills.TryGetSkill(uniqueId, out var unique))
            combatant.Skills.SetUnique(unique);

        if (unit.EquippedSkillIds == null) return;
        for (int i = 0; i < SkillLoadout.EquipSlotCount && i < unit.EquippedSkillIds.Length; i++)
        {
            var id = unit.EquippedSkillIds[i];
            if (string.IsNullOrWhiteSpace(id)) continue;
            if (skills.TryGetSkill(id, out var eq))
                combatant.Skills.Equip(i, eq);
        }
    }
}