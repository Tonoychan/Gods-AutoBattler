namespace BattleSim;

/// <summary>Runs a skill's actions against targets (instant delivery — no animation / delivery port yet).</summary>
public static class SkillExecutor
{
    public static void ExecuteInstant(SkillDefinition skill, SimInstantBattle battle, HeroCombatant caster,
        IEnumerable<HeroCombatant> targets, Random? rng = null, SkillState? state = null)
    {
        if (skill == null || battle == null || caster == null) return;
        var ctx = new SkillContext
        {
            Battle = battle,
            Caster = caster,
            Skill = skill,
            Rng = rng,
            State = state,
        };
        foreach (var target in targets)
        {
            if (target == null || target.Health.IsDead) continue;
            foreach (var action in skill.actions)
            {
                if (action == null || !action.CanExecute(ctx)) continue;
                action.Execute(ctx, target);
            }
        }
    }
}