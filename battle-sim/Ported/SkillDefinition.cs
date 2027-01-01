using UnityEngine;

/// <summary>POCO skill definition (Unity uses ScriptableObject).</summary>
public class SkillDefinition
{
    public string displayName = "Skill";
    public Color color = new(1f, 0.85f, 0.3f);
    public SkillType type;   // Active and Assault stop while stunned (StunRule)
    public int cooldownRounds;
    public int maxUsesPerBattle;
    public bool resetsEachCycle = true;
    public SkillTrigger trigger = new ChanceTrigger();
    public SkillTargeting targeting = new();
    public SkillDelivery delivery = SkillDelivery.Instant;
    public SkillVfx vfx = new();
    public List<SkillAction> actions = new();
    public StatusEffectDefinition? passiveEffect;
    public bool passiveForTeam;

    public string DisplayName => displayName;
}