public sealed class HeroSkills
{
    readonly HeroCombatant owner;
    readonly List<SkillState> states = new();
    SkillLoadout loadout = new();

    public HeroSkills(HeroCombatant owner) => this.owner = owner;

    public int AttacksMade { get; set; }
    public IReadOnlyList<SkillState> States => states;
    public SkillLoadout Loadout => loadout;

    public void SetLoadout(SkillLoadout value) => loadout = value ?? new SkillLoadout();

    public void Equip(int equipSlot, SkillDefinition? skill)
    {
        if (equipSlot < 0 || equipSlot >= SkillLoadout.EquipSlotCount) return;
        if (loadout.equipped == null || loadout.equipped.Length != SkillLoadout.EquipSlotCount)
            loadout.equipped = new SkillDefinition[SkillLoadout.EquipSlotCount];
        loadout.equipped[equipSlot] = skill;
    }

    public void SetUnique(SkillDefinition? skill) => loadout.unique = skill;

    public void ResetForBattle()
    {
        states.Clear();
        AttacksMade = 0;
        foreach (var def in loadout.All())
        {
            var s = new SkillState { Definition = def, Owner = owner };
            def.trigger?.OnBattleStart(s);
            states.Add(s);
        }
    }

    public void ResetForCycle()
    {
        foreach (var s in states) s.ResetForCycle();
    }

    public SkillState? ChooseReaction(IBattle battle, out HeroCombatant? source)
    {
        source = null;
        foreach (var s in states)
        {
            if (s.Definition.trigger == null || !s.IsReady(battle.Round) || StunRule.Stops(s)) continue;
            if (s.Definition.trigger.CheckReaction(s, battle, out source)) return s;
        }
        return null;
    }

    public void MarkUsed(SkillState s, int round, HeroCombatant? source)
    {
        s.Uses++;
        s.LastUsedRound = round;
        if (source != null) s.FiredFor.Add(source);
    }
}

[Serializable]
public class SkillLoadout
{
    public const int EquipSlotCount = 2;
    public SkillDefinition? unique;
    public SkillDefinition?[] equipped = new SkillDefinition[EquipSlotCount];

    public IEnumerable<SkillDefinition> All()
    {
        if (unique != null) yield return unique;
        for (int i = 0; i < EquipSlotCount; i++)
        {
            var s = equipped != null && i < equipped.Length ? equipped[i] : null;
            if (s != null) yield return s;
        }
    }
}