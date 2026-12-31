using UnityEngine;

public static class SkillVfxPlayer
{
    public static void PlayImpacts(SkillVfx vfx, Color color, IList<HeroCombatant> targets, HeroCombatant caster) { }
    public static void PlayImpacts(SkillVfx vfx, Color color, HeroCombatant[] targets, HeroCombatant caster) { }
    public static void EffectApplied(HeroCombatant target, StatusEffectDefinition effect) { }
    public static void Cleanse(HeroCombatant target, bool debuffs = true) { }
    public static void ShieldBreak(HeroCombatant target) { }
    public static void ShieldShatter(HeroCombatant target, HeroCombatant attacker) { }
    public static void Glow(HeroCombatant target, Color color) { }
    public static void Flash(HeroCombatant target, Color color) { }
    public static void Play(SkillVfx vfx, Color color, HeroCombatant caster, IList<HeroCombatant> targets, float hitAt) { }
    public static float LeadTime(SkillVfx vfx) => 0.15f;
    public static float HopTime(SkillVfxStyle style) => 0.1f;
    public static bool Travels(SkillVfxStyle style) => style == SkillVfxStyle.ChainLightning || style == SkillVfxStyle.Chakra || style == SkillVfxStyle.SunBeam;

    /// <summary>Unity SkillVfxPlayer.TravelOrder.</summary>
    public static List<HeroCombatant> TravelOrder(SkillVfxStyle style, HeroCombatant caster, IList<HeroCombatant> targets) =>
        style == SkillVfxStyle.SunBeam ? SweepOrder(caster, targets) : ChainOrder(caster, targets);

    /// <summary>Unity SkillVfxPlayer.SweepOrder: highest slope from the caster first (positions are grid home spots).</summary>
    static List<HeroCombatant> SweepOrder(HeroCombatant caster, IList<HeroCombatant> targets)
    {
        float Dx(HeroCombatant t) => Math.Max(0.01f, Math.Abs(t.PositionX - caster.PositionX));
        float Slope(HeroCombatant t) => (t.PositionY - caster.PositionY) / Dx(t);
        var order = new List<HeroCombatant>();
        foreach (var t in targets) if (t != null && !order.Contains(t)) order.Add(t);
        order.Sort((a, b) => { int s = Slope(b).CompareTo(Slope(a)); return s != 0 ? s : Dx(a).CompareTo(Dx(b)); });   // same line: nearer first
        return order;
    }

    /// <summary>Unity SkillVfxPlayer.ChainOrder: from the caster to the nearest target, then the nearest not hit yet.</summary>
    public static List<HeroCombatant> ChainOrder(HeroCombatant caster, IList<HeroCombatant> targets)
    {
        var left = new List<HeroCombatant>();
        foreach (var t in targets) if (t != null && !left.Contains(t)) left.Add(t);
        var order = new List<HeroCombatant>();
        float fx = caster.PositionX, fy = caster.PositionY;
        float Dist(HeroCombatant t) => (t.PositionX - fx) * (t.PositionX - fx) + (t.PositionY - fy) * (t.PositionY - fy);
        while (left.Count > 0)
        {
            var next = left[0];
            foreach (var t in left)
                if (Dist(t) < Dist(next)) next = t;
            order.Add(next);
            left.Remove(next);
            fx = next.PositionX; fy = next.PositionY;
        }
        return order;
    }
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