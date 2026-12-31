public sealed class SkillState
{
    public SkillDefinition Definition = null!;
    public HeroCombatant Owner = null!;
    public int Uses;
    public int LastUsedRound = int.MinValue / 2;
    public readonly HashSet<HeroCombatant> FiredFor = new();
    public readonly HashSet<string> Flags = new();
    public readonly HashSet<string> MatchFlags = new();

    public bool IsReady(int round) =>
        (Definition.maxUsesPerBattle == 0 || Uses < Definition.maxUsesPerBattle) &&
        (round - LastUsedRound > Definition.cooldownRounds ||
         (Definition.cooldownRounds == 0 && Definition.trigger != null && Definition.trigger.RepeatsInRound));

    public void ResetForCycle()
    {
        if (!Definition.resetsEachCycle) return;
        Uses = 0;
        FiredFor.Clear();
        Flags.Clear();
        Definition.trigger?.OnCycleStart(this);
    }
}