using UnityEngine;

public enum SkillVfxStyle { None, Shockwave, ChainLightning, Chakra, Arrow, AreaStrike, FireTrial, ArmourBreak, Slash, Zap, EarthShatter, OutlineGlow, Meteor, Thrust }

[Serializable]
public class SkillVfx
{
    public SkillVfxStyle style = SkillVfxStyle.None;
    public Color color = new(0f, 0f, 0f, 0f);
    public GameObject? impactPrefab;
    public bool Enabled => style != SkillVfxStyle.None || impactPrefab != null;
    public Color ColorFor(SkillDefinition skill) => color.a > 0f ? color : (skill != null ? skill.color : Color.white);
}

public enum TargetSide { Enemies, Allies, Self }

[Serializable]
public class SkillTargeting
{
    public TargetSide side = TargetSide.Enemies;
    public string Describe() => side.ToString();
}

/// <summary>POCO skill (Unity uses ScriptableObject).</summary>
public sealed class SkillDefinition
{
    public string displayName = "Skill";
    public Color color = new(1f, 0.85f, 0.3f);
    public int cooldownRounds;
    public int maxUsesPerBattle;
    public SkillTargeting targeting = new();
    public SkillVfx vfx = new();
    public List<SkillAction> actions = new();

    public string DisplayName => displayName;
}