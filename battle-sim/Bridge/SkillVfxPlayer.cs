using UnityEngine;

public static class SkillVfxPlayer
{
    public static void PlayImpacts(SkillVfx vfx, Color color, IList<HeroCombatant> targets, HeroCombatant caster) { }
    public static void PlayImpacts(SkillVfx vfx, Color color, HeroCombatant[] targets, HeroCombatant caster) { }
    public static void EffectApplied(HeroCombatant target, StatusEffectDefinition effect) { }
    public static void Cleanse(HeroCombatant target) { }
    public static void ShieldBreak(HeroCombatant target) { }
    public static void Glow(HeroCombatant target, Color color) { }
    public static void Flash(HeroCombatant target, Color color) { }
    public static void Play(SkillVfx vfx, Color color, HeroCombatant caster, IList<HeroCombatant> targets, float hitAt) { }
    public static float LeadTime(SkillVfx vfx) => 0.15f;
    public static float HopTime(SkillVfxStyle style) => 0.1f;
    public static bool Travels(SkillVfxStyle style) => false;
    public static IList<HeroCombatant> ChainOrder(HeroCombatant caster, IList<HeroCombatant> targets) => targets;
    public static Bounds BoundsOf(HeroCombatant hero) => new Bounds(Vector3.zero, Vector3.one);
}

public struct Bounds
{
    public Vector3 center;
    public Vector3 size;
    public Bounds(Vector3 center, Vector3 size) { this.center = center; this.size = size; }
}

public struct Vector3
{
    public float x, y, z;
    public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    public static Vector3 zero => new(0, 0, 0);
    public static Vector3 one => new(1, 1, 1);
}