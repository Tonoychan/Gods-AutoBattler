using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays skill VFX, built at runtime from generated sprites and particles with the additive sprite shader
/// (like the beam), so no prefabs are needed. One hidden host object runs the animations.
///   Shockwave  - per-skill (SkillVfx): charge on the caster, rings roll out, every target bursts.
///   Impact     - burst + flash on a target.
///   Blessing   - a buff lands: light from above, petals open, sparkles fall (effect's color).
///   Curse      - a debuff lands: dark ring closes in, motes sink.
///   Cleanse    - debuffs removed: golden pillar rises, sparkles fly up.
///   Heal       - green glow and rising sparkles (HeroStatusVfx plays it on any heal).
///   ShieldBreak- the shield bubble shatters (HeroStatusVfx).
/// </summary>
public class SkillVfxPlayer : MonoBehaviour
{
    const float ChargeTime = 0.45f;
    const float WaveTime = 0.35f;
    public const int Order = 40;

    public static readonly Color HealColor = new Color(0.4f, 1f, 0.5f);
    public static readonly Color CleanseColor = new Color(1f, 0.9f, 0.55f);
    public static readonly Color ShieldColor = new Color(0.55f, 0.85f, 1f);

    static SkillVfxPlayer host;
    internal static Sprite GlowSprite, RingSprite, StarSprite, PlusSprite, PetalSprite, CrescentSprite;
    internal static Material GlowMat, RingMat, StarMat, PlusMat, PetalMat, CrescentMat;

    /// <summary>Toon (cel) look for the code-drawn effects: hard colour bands with a dark rim instead of soft glows
    /// (Custom/ToonSprite, kept in builds by Resources/ToonSpriteMat). Off = the soft additive glow. Applies at once.</summary>
    public static bool Toon
    {
        get => toon;
        set
        {
            toon = value;
            if (GlowMat == null) return;    // BuildAssets picks it up
            var sh = EffectShader();
            foreach (var m in new[] { GlowMat, RingMat, StarMat, PlusMat, PetalMat, CrescentMat }) if (m != null) m.shader = sh;
            GlowMat.SetFloat("_Opacity", GlowOpacity);
        }
    }
    static bool toon;   // off: the user kept the soft glows (2026-12-30); the bench switch still tries it
    // the soft glow (auras, charge-up, halos) stays see-through under toon, so it never hides the hero it sits on
    const float GlowOpacity = 0.5f;

    static Shader EffectShader()
    {
        Shader sh = null;
        if (toon)
        {
            var keep = Resources.Load<Material>("ToonSpriteMat");
            sh = keep != null ? keep.shader : Shader.Find("Custom/ToonSprite");
        }
        if (sh == null) sh = Shader.Find("Custom/AdditiveSprite");
        return sh != null ? sh : Shader.Find("Sprites/Default");
    }
    bool shaking;

    // ================= public API =================

    /// <summary>Seconds a chain-lightning bolt takes to jump to each next target.</summary>
    public const float ChainHop = 0.16f;

    /// <summary>Shakes the camera (used by effects outside this class).</summary>
    internal static void ShakeCamera(float duration, float magnitude) { if (!BattleVisuals.Quiet) Host().StartCoroutine(Host().Shake(duration, magnitude)); }

    /// <summary>Styles where something travels target to target (each target is hit as it arrives).</summary>
    public static bool Travels(SkillVfxStyle style) => style == SkillVfxStyle.ChainLightning || style == SkillVfxStyle.Chakra || style == SkillVfxStyle.SunBeam;

    /// <summary>Seconds between hits for a travelling style.</summary>
    public static float HopTime(SkillVfxStyle style) => style == SkillVfxStyle.Chakra ? ChakraThrow.Hop : style == SkillVfxStyle.SunBeam ? SunBeam.Hop : ChainHop;

    /// <summary>The order a travelling style hits its targets (battle-sim SkillVfxPlayer.TravelOrder must match).</summary>
    public static List<HeroCombatant> TravelOrder(SkillVfxStyle style, HeroCombatant caster, IReadOnlyList<HeroCombatant> targets) =>
        style == SkillVfxStyle.SunBeam ? SweepOrder(caster, targets) : ChainOrder(caster, targets);

    /// <summary>Sun beam: top to bottom as a line pivoting on the caster meets them (highest slope first), from grid home spots.</summary>
    static Vector3 Home(HeroCombatant h) => h.OnGrid ? BattleSetup.CellPosition(h.GridCell, h.transform.position.x < 0f) : h.transform.position;

    static List<HeroCombatant> SweepOrder(HeroCombatant caster, IReadOnlyList<HeroCombatant> targets)
    {
        var c = Home(caster);
        float Dx(HeroCombatant t) => Mathf.Max(0.01f, Mathf.Abs(Home(t).x - c.x));
        float Slope(HeroCombatant t) => (Home(t).y - c.y) / Dx(t);
        var order = new List<HeroCombatant>();
        foreach (var t in targets) if (t != null && !order.Contains(t)) order.Add(t);
        order.Sort((a, b) => { int s = Slope(b).CompareTo(Slope(a)); return s != 0 ? s : Dx(a).CompareTo(Dx(b)); });   // same line: nearer first
        return order;
    }

    /// <summary>Chain order: from the caster to the nearest target, then on to the nearest one not hit yet
    /// (from grid home spots, like the server: a hero still walking home must not change the order).</summary>
    public static List<HeroCombatant> ChainOrder(HeroCombatant caster, IReadOnlyList<HeroCombatant> targets)
    {
        var left = new List<HeroCombatant>();
        foreach (var t in targets) if (t != null && !left.Contains(t)) left.Add(t);
        var order = new List<HeroCombatant>();
        Vector3 from = caster != null ? Home(caster) : Vector3.zero;
        while (left.Count > 0)
        {
            var next = left[0];
            foreach (var t in left)
                if ((Home(t) - from).sqrMagnitude < (Home(next) - from).sqrMagnitude) next = t;
            order.Add(next);
            left.Remove(next);
            from = Home(next);
        }
        return order;
    }

    /// <summary>A skill's own impact burst (if it has one) on a target, now.</summary>
    internal static GameObject ImpactOn(SkillVfx vfx, HeroCombatant target)
    {
        if (target == null) return null;
        var go = ImpactPrefab(vfx, BoundsOf(target));
        if (vfx.impactOnTop && go != null) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sortingOrder = Order + 2;   // over every hero
        else BattleFx.OnHero(go, target);   // over the target, under any hero standing in front of it
        return go;
    }

    /// <summary>A lightning strike on a target: the skill's burst without its round glow (just arcs and sparks).</summary>
    internal static void ChainImpact(SkillVfx vfx, HeroCombatant target)
    {
        var burst = ImpactOn(vfx, target);
        if (burst != null && burst.TryGetComponent<ParticleSystemRenderer>(out var roundGlow)) roundGlow.enabled = false;
    }

    /// <summary>Seconds from Play until the hit should land (the battle waits this long before applying the skill).</summary>
    public static float LeadTime(SkillVfx vfx) =>
        vfx == null ? 0f :
        vfx.style == SkillVfxStyle.Shockwave ? ChargeTime + WaveTime :
        vfx.style == SkillVfxStyle.AreaStrike ? AreaStrike.LeadTime :
        vfx.style == SkillVfxStyle.EarthShatter ? EarthShatter.Rumble :
        vfx.style == SkillVfxStyle.Meteor ? MeteorFall.Fall :
        vfx.style == SkillVfxStyle.FieldRain ? BattleFx.FieldRainLead() :
        vfx.style == SkillVfxStyle.Serpent ? SerpentSwoop.HitAt :
        vfx.style == SkillVfxStyle.Sandstorm ? SandstormFx.HitAt :
        vfx.style == SkillVfxStyle.ClonePop ? ClonePop.HitAt : 0f;

    /// <summary>Starts the skill's own effect (Shockwave). Targets burst at hitAt seconds, when the battle applies the damage.</summary>
    public static void Play(SkillVfx vfx, Color color, HeroCombatant caster, IReadOnlyList<HeroCombatant> targets, float hitAt)
    {
        if (BattleVisuals.Quiet) return;
        if (vfx == null || !vfx.Enabled || caster == null) return;
        if (vfx.style == SkillVfxStyle.ChainLightning)
        {
            ChainLightning.Play(caster, targets, color, ChainHop, vfx);
            return;
        }
        if (vfx.style == SkillVfxStyle.Chakra)
        {
            ChakraThrow.Play(caster, targets, color, vfx);
            return;
        }
        if (vfx.style == SkillVfxStyle.AreaStrike)
        {
            AreaStrike.Play(caster, targets, color, vfx, hitAt);
            return;
        }
        if (vfx.style == SkillVfxStyle.SunBeam)
        {
            SunBeam.Play(caster, targets, color, vfx);   // targets already in TravelOrder
            return;
        }
        if (vfx.style == SkillVfxStyle.Hieroglyphs)
        {
            foreach (var t in targets) { HieroglyphFx.Play(t, color); Glow(t, color); }
            return;
        }
        if (vfx.style == SkillVfxStyle.ClonePop)
        {
            foreach (var t in targets) ClonePop.Play(caster, t, vfx);
            return;
        }
        if (vfx.style == SkillVfxStyle.Sandstorm)
        {
            SandstormFx.Play(caster, targets);
            Host().StartCoroutine(Host().ImpactsAt(vfx, targets, hitAt));   // the skill's own hit burst as the sand strikes
            return;
        }
        if (vfx.style == SkillVfxStyle.Serpent)
        {
            SerpentSwoop.Play(caster, targets, color);
            return;
        }
        if (vfx.style == SkillVfxStyle.FieldRain)
        {
            BattleFx.FieldRain();
            foreach (var t in targets) ImpactOn(vfx, t);   // droplets on each target
            return;
        }
        if (vfx.style == SkillVfxStyle.WingWrap)
        {
            foreach (var t in targets) { WingWrap.Play(t, color); ImpactOn(vfx, t); }
            return;
        }
        if (vfx.style == SkillVfxStyle.Zap)
        {
            foreach (var t in targets) { ZapHit.Play(t, Bright(color)); ImpactOn(vfx, t); }
            return;
        }
        if (vfx.style == SkillVfxStyle.Thrust)
        {
            foreach (var t in targets) { ThrustPierce.Play(t, caster, Bright(color)); ImpactOn(vfx, t); }
            return;
        }
        if (vfx.style == SkillVfxStyle.Meteor)
        {
            MeteorFall.Play(caster, targets, vfx, hitAt);   // lands (and bursts the impact prefab) at hitAt
            return;
        }
        if (vfx.style == SkillVfxStyle.EarthShatter)
        {
            EarthShatter.Play(caster, targets, vfx, hitAt);   // bursts the impact prefab on each target as the ground breaks
            return;
        }
        if (vfx.style == SkillVfxStyle.Slash)
        {
            foreach (var t in targets) { SlashSwipe.Play(t, Bright(color), onTop: true); ImpactOn(vfx, t); }
            return;
        }
        if (vfx.style == SkillVfxStyle.SlashFlurry)
        {
            foreach (var t in targets) SlashSwipe.Flurry(t, Bright(color));
            return;
        }
        if (vfx.style == SkillVfxStyle.ArmourBreak)
        {
            foreach (var t in targets) { ArmourBreak.Play(t); ImpactOn(vfx, t); }
            return;
        }
        if (vfx.style == SkillVfxStyle.FireTrial)
        {
            foreach (var t in targets) FireTrial.Play(t, vfx, color);
            return;
        }
        if (vfx.style == SkillVfxStyle.OutlineGlow)
        {
            foreach (var t in targets) { Glow(t, color); ImpactOn(vfx, t); }
            return;
        }
        if (vfx.style == SkillVfxStyle.None)
        {
            // prefab only: burst on the targets right away
            foreach (var t in targets) if (t != null) ImpactOn(vfx, t);
            return;
        }
        var h = Host();
        var spots = new List<Bounds>();
        foreach (var t in targets) if (t != null && t != caster) spots.Add(BoundsOf(t));
        h.StartCoroutine(h.Shockwave(vfx, color, BoundsOf(caster), spots, hitAt));
        BattleSfx.Play(Lib?.beamCharge, 0.7f);
    }

    /// <summary>Only the bursts on the targets (for skills that already animate: Melee / Ranged / Mirror).</summary>
    public static void PlayImpacts(SkillVfx vfx, Color color, IReadOnlyList<HeroCombatant> targets, HeroCombatant caster)
    {
        if (BattleVisuals.Quiet) return;
        if (vfx == null || !vfx.Enabled) return;
        float s = (caster != null ? BoundsOf(caster).size.y : 2f) * vfx.size;
        if (vfx.style == SkillVfxStyle.EarthShatter) { EarthShatter.Play(caster, targets, vfx, 0.02f); return; }   // breaks at once
        foreach (var t in targets)
        {
            if (vfx.style == SkillVfxStyle.ChainLightning) { ChainImpact(vfx, t); continue; }   // e.g. a second strike
            if (vfx.style == SkillVfxStyle.FireTrial) { FireTrial.Play(t, vfx, color); continue; }
            if (vfx.style == SkillVfxStyle.ArmourBreak) { ArmourBreak.Play(t); ImpactOn(vfx, t); continue; }
            if (vfx.style == SkillVfxStyle.Slash) { SlashSwipe.Play(t, Bright(color), onTop: true); ImpactOn(vfx, t); continue; }   // over every hero: a back-row target's cut stays visible
            if (vfx.style == SkillVfxStyle.SlashFlurry) { SlashSwipe.Flurry(t, Bright(color)); continue; }   // the cuts are the impact
            if (vfx.style == SkillVfxStyle.Zap) { ZapHit.Play(t, Bright(color)); ImpactOn(vfx, t); continue; }
            if (vfx.style == SkillVfxStyle.OutlineGlow) { Glow(t, color); ImpactOn(vfx, t); continue; }
            if (vfx.style == SkillVfxStyle.Meteor) { ImpactOn(vfx, t); continue; }   // already landed: just the burst
            if (vfx.style == SkillVfxStyle.Thrust) { ThrustPierce.Play(t, caster, Bright(color)); ImpactOn(vfx, t); continue; }
            if (vfx.style == SkillVfxStyle.Chakra || vfx.style == SkillVfxStyle.Arrow || vfx.style == SkillVfxStyle.AreaStrike) { ImpactOn(vfx, t); continue; }
            if (vfx.style != SkillVfxStyle.None) Impact(t, color, s);
            if (t != null) ImpactOn(vfx, t);
        }
        if (vfx.cameraShake) Host().StartCoroutine(Host().Shake(0.2f, 0.05f * s));
    }

    /// <summary>The skill's own particle prefab (if it has one) on a target.</summary>
    static GameObject ImpactPrefab(SkillVfx vfx, Bounds target)
    {
        if (vfx == null || vfx.impactPrefab == null) return null;
        var go = BattleFx.Spawn(vfx.impactPrefab, target.center, target.size.y * vfx.impactPrefabSize, BattleFx.BaseOrder + 2);
        BattleFx.EndLoopsAfter(go, 0.8f);   // a looping effect is cut short: a skill burst should be brief
        return go;
    }

    public static void Impact(HeroCombatant target, Color color, float size = 0f)
    {
        if (target == null) return;
        var b = BoundsOf(target);
        Host().StartCoroutine(Host().ImpactRoutine(b, color, size > 0f ? size : b.size.y));
    }

    /// <summary>A status effect was put on the hero: blessing for buffs, curse for debuffs.</summary>
    public static void EffectApplied(HeroCombatant target, StatusEffectDefinition effect)
    {
        if (BattleVisuals.Quiet) return;
        if (target == null || effect == null) return;
        if (!string.IsNullOrEmpty(effect.applyText)) target.ShowCallout(effect.applyText, effect.color);
        if (effect.quietApply) return;             // its ongoing look (e.g. stun stars) is enough
        BattleFx.EffectApplied(target, effect);
        if (effect.tickVfx != null) return;        // effects with their own tick look (e.g. burn) show just that
        if (effect.kind == EffectKind.Buff) Blessing(target, effect.color);
        else Curse(target, effect.color);
    }

    /// <summary>The same hue at full brightness, so a dark effect color (e.g. earth brown) still reads as a glow.</summary>
    internal static Color Bright(Color c)
    {
        Color.RGBToHSV(c, out float h, out float s, out float v);
        var b = Color.HSVToRGB(h, s * 0.8f, Mathf.Max(v, 1f));
        b.a = c.a;
        return b;
    }

    /// <summary>The hero's outline glows in the color and fades (OutlineGlow style; the buff look, without the sound).</summary>
    public static void Glow(HeroCombatant target, Color color)
    {
        if (BattleVisuals.Quiet) return;
        if (target != null && target.isActiveAndEnabled) SpriteGlow.Play(target, Bright(color), 1.2f);
    }

    public static void Blessing(HeroCombatant target, Color color)
    {
        if (BattleVisuals.Quiet) return;
        if (target != null && target.isActiveAndEnabled) SpriteGlow.Play(target, Bright(color), 1.2f);   // the hero glows in the buff's color
        BattleSfx.Play(Lib?.buffSound);
    }

    /// <summary>How a debuff shows when it lands: the closing ring, or the hero lighting up red.</summary>
    public enum DebuffLook { Ring, RedOutline, RedOutlineTint, RedTint }
    public static DebuffLook DebuffApply = DebuffLook.RedOutlineTint;   // the chosen look (B, user 2026-12-30)
    public static readonly Color DebuffRed = new Color(1f, 0.16f, 0.12f);

    public static void Curse(HeroCombatant target, Color color)
    {
        if (BattleVisuals.Quiet) return;
        BattleSfx.Play(Lib?.debuffSound, 0.8f);
        if (DebuffApply == DebuffLook.Ring) { Run(target, h => Host().CurseRoutine(h, color)); return; }
        if (target == null || !target.isActiveAndEnabled) return;
        if (DebuffApply != DebuffLook.RedTint) SpriteGlow.Play(target, DebuffRed, 0.9f);
        if (DebuffApply != DebuffLook.RedOutline) Run(target, h => Host().RedTintRoutine(h));
    }

    static readonly HashSet<HeroCombatant> tinting = new HashSet<HeroCombatant>();

    // the hero's body flushes red and fades back
    IEnumerator RedTintRoutine(HeroCombatant hero)
    {
        var body = hero.Visual != null ? hero.Visual.GetComponent<SpriteRenderer>() : null;
        if (body == null || !tinting.Add(hero)) yield break;
        var tint = new Color(1f, 0.35f, 0.32f, 1f);
        const float dur = 0.7f;
        for (float t = 0f; t < dur && body != null; t += Time.deltaTime)
        {
            float k = t / dur;
            float w = k < 0.15f ? k / 0.15f : 1f - (k - 0.15f) / 0.85f;
            var c = Color.Lerp(Color.white, tint, w); c.a = body.color.a; body.color = c;
            yield return null;
        }
        if (body != null) { var c = Color.white; c.a = body.color.a; body.color = c; }
        tinting.Remove(hero);
    }

    /// <param name="debuffs">True: debuffs were removed (soft sparkles); false: buffs were stripped (light outline).</param>
    public static void Cleanse(HeroCombatant target, bool debuffs = true)
    {
        if (!(debuffs && BattleFx.Cleanse(target)))   // no sparkles set up: the outline as before
            Run(target, h => Host().CleanseRoutine(h));
        BattleSfx.Play(Lib?.buffSound);
    }

    public static void Heal(HeroCombatant target)
    {
        Run(target, h => Host().HealRoutine(h));
        if (target == null || !target.isActiveAndEnabled) return;
        BattleFx.Heal(target);
        BattleSfx.Play(Lib?.healSound, 0.8f);
    }

    /// <summary>Shield Shatter: the shield cracks like glass and bursts into shards.</summary>
    public static void ShieldShatter(HeroCombatant target, HeroCombatant attacker)
    {
        if (BattleVisuals.Quiet) return;
        GlassShatter.Play(target, attacker);
        BattleSfx.Play(Lib?.shieldBreakSound, 0.9f);
    }

    public static void ShieldBreak(HeroCombatant target)
    {
        Run(target, h => Host().ShieldBreakRoutine(h));
        BattleSfx.Play(Lib?.shieldBreakSound, 0.8f);
    }

    static BattleFxLibrary Lib => BattleFxLibrary.Instance;

    /// <summary>Quick flash on a hero (e.g. when it splits into mirror images).</summary>
    public static void Flash(HeroCombatant target, Color color) => Run(target, h => Host().FlashRoutine(h, color));

    static void Run(HeroCombatant target, System.Func<HeroCombatant, IEnumerator> routine)
    {
        if (BattleVisuals.Quiet) return;
        if (target == null || !target.isActiveAndEnabled) return;
        Host().StartCoroutine(BattleVisuals.Track(routine(target)));
    }

    // ================= body metrics =================

    internal static Bounds BoundsOf(HeroCombatant h)
    {
        var sr = h != null && h.Visual != null ? h.Visual.GetComponent<SpriteRenderer>() : null;
        if (sr != null && sr.sprite != null) return sr.bounds;
        return new Bounds((h != null ? h.transform.position : Vector3.zero) + Vector3.up, new Vector3(1f, 2f, 0f));
    }

    /// <summary>Feet point, body center and visible height of a hero (sprite bounds include some empty padding).</summary>
    internal static void Body(HeroCombatant h, out Vector3 feet, out Vector3 center, out float height)
    {
        var b = BoundsOf(h);
        height = b.size.y * 0.87f;
        feet = new Vector3(b.center.x, b.min.y + height * 0.03f, b.center.z);
        center = feet + Vector3.up * height * 0.45f;
    }

    // ================= skill effects =================

    IEnumerator Shockwave(SkillVfx vfx, Color color, Bounds cb, List<Bounds> targets, float hitAt)
    {
        float s = Mathf.Max(0.5f, cb.size.y) * vfx.size;
        Color core = Color.Lerp(color, Color.white, 0.6f);
        Vector3 center = cb.center;
        Vector3 feet = new Vector3(cb.center.x, cb.min.y + cb.size.y * 0.08f, cb.center.z);

        var root = new GameObject("SkillVFX_Shockwave").transform;
        var aura = MakeSprite(root, GlowSprite, GlowMat, color, Order);
        var auraCore = MakeSprite(root, GlowSprite, GlowMat, core, Order + 1);
        var floor = MakeSprite(root, GlowSprite, GlowMat, color, Order - 1);

        var motes = MakeParticles(root, "Charge", Order + 2, GlowMat);
        {
            motes.transform.position = center;
            var main = motes.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 0.3f;
            main.startSpeed = -2.4f * s;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f * s, 0.08f * s);
            main.startColor = new ParticleSystem.MinMaxGradient(core, color);
            var em = motes.emission; em.rateOverTime = 110f;
            var sh = motes.shape; sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.75f * s; sh.radiusThickness = 0f;
            motes.Play();
        }

        float charge = Mathf.Max(0.05f, hitAt - WaveTime);
        for (float t = 0f; t < charge; t += Time.deltaTime)
        {
            float k = t / charge;
            float pulse = 1f + 0.12f * Mathf.Sin(t * 40f);
            Place(aura, center, s * (0.4f + 0.9f * k) * pulse, color, 0.75f * k);
            Place(auraCore, center, s * (0.2f + 0.4f * k) * pulse, core, k);
            PlaceFlat(floor, feet, s * (0.6f + 1.4f * k), color, 0.7f * k);
            yield return null;
        }
        motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);

        float reach = s * 1.5f;
        foreach (var tb in targets) reach = Mathf.Max(reach, Mathf.Abs(tb.center.x - feet.x) + tb.size.x * 0.5f);
        // toward the targets only: which side they are on (no targets = the caster's facing side, right for the left team)
        float dir = 1f, sumX = 0f;
        foreach (var tb in targets) sumX += tb.center.x - feet.x;
        if (targets.Count > 0 && sumX < 0f) dir = -1f;
        bool aimed = vfx.towardTargets;
        var groundRing = vfx.towardTargets ? MakeSprite(root, CrescentSprite, CrescentMat, color, Order + 3) : MakeSprite(root, RingSprite, RingMat, core, Order + 3);
        var airRing = vfx.towardTargets ? MakeSprite(root, GlowSprite, GlowMat, color, Order + 2) : MakeSprite(root, RingSprite, RingMat, color, Order + 2);

        BattleFx.Slam(feet, s, vfx.tintSlam ? color : (Color?)null);
        var debris = MakeParticles(root, "Debris", Order + 4, GlowMat);
        if (aimed)   // a forward spray: angles folded into a 70-degree fan toward the targets
            Burst(debris, feet, 70, core, color, 0.04f * s, 0.12f * s, 0.3f, 0.6f, a =>
            {
                float f = (a / (Mathf.PI * 2f) - 0.5f) * 1.2f;
                return new Vector3(dir * Mathf.Cos(f), Mathf.Sin(f) * 0.6f + 0.2f, 0f) * Random.Range(3f, 7f) * s;
            });
        else Burst(debris, feet, 70, core, color, 0.04f * s, 0.12f * s, 0.3f, 0.6f, a => new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.35f + 0.15f, 0f) * Random.Range(2f, 5.5f) * s);

        for (float t = 0f; t < WaveTime; t += Time.deltaTime)
        {
            float k = t / WaveTime;
            float e = 1f - (1f - k) * (1f - k);
            float w = Mathf.Max(0.01f, 2f * reach * e);
            if (aimed)
            {
                // a tall bright wave front travels to the targets, a glowing trail of light behind it
                float d = reach * e;
                var front = new Vector3(center.x + dir * d, center.y, center.z);
                groundRing.transform.position = front;   // a slash crescent sweeping forward, bowed toward the targets
                groundRing.transform.localScale = new Vector3(dir * s * (0.8f + 0.3f * k), s * (1.4f + 0.6f * k), 1f);
                SetColor(groundRing, color, 1f - 0.3f * k);
                airRing.transform.position = new Vector3(center.x + dir * d * 0.5f, center.y, center.z);
                airRing.transform.localScale = new Vector3(Mathf.Max(0.01f, d), s * 0.45f, 1f);
                SetColor(airRing, color, 0.7f * (1f - k));
            }
            else
            {
                groundRing.transform.position = feet;
                groundRing.transform.localScale = new Vector3(w, Mathf.Min(w * 0.12f, s * 0.6f), 1f);   // flat wave along the ground
                SetColor(groundRing, core, 1f - 0.5f * k);
                Place(airRing, center, s * (0.3f + 2.2f * e), color, 1f - k);
            }
            Place(aura, center, s * (1.3f + 1.6f * k), color, 0.9f * (1f - k));
            Place(auraCore, center, s * (0.6f - 0.4f * k), core, 1f - k);
            PlaceFlat(floor, feet, s * 2f, color, 0.7f * (1f - k));
            yield return null;
        }
        aura.enabled = auraCore.enabled = floor.enabled = airRing.enabled = false;

        foreach (var tb in targets)
        {
            StartCoroutine(ImpactRoutine(tb, color, s));
            ImpactPrefab(vfx, tb);
        }
        if (vfx.cameraShake) StartCoroutine(Shake(0.25f, 0.06f * s));

        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            SetColor(groundRing, core, 0.5f * (1f - t / 0.25f));
            yield return null;
        }
        groundRing.enabled = false;
        yield return new WaitForSeconds(0.6f);
        Destroy(root.gameObject);
    }

    /// <summary>The skill's impact burst on every target, at seconds from now.</summary>
    IEnumerator ImpactsAt(SkillVfx vfx, IReadOnlyList<HeroCombatant> targets, float at)
    {
        yield return new WaitForSeconds(at);
        foreach (var t in targets) if (t != null && t.isActiveAndEnabled) ImpactOn(vfx, t);
    }

    IEnumerator ImpactRoutine(Bounds tb, Color color, float s)
    {
        Color core = Color.Lerp(color, Color.white, 0.6f);
        var root = new GameObject("SkillVFX_Impact").transform;
        var flash = MakeSprite(root, GlowSprite, GlowMat, core, Order + 5);
        var ring = MakeSprite(root, RingSprite, RingMat, color, Order + 5);
        var sparks = MakeParticles(root, "Sparks", Order + 6, GlowMat);
        Vector3 at = tb.center;
        float size = Mathf.Clamp(tb.size.y, s * 0.5f, s * 1.5f);

        Burst(sparks, at, 40, core, color, 0.05f * size, 0.15f * size, 0.2f, 0.45f,
              a => new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * Random.Range(0.8f, 2.8f) * size);

        const float dur = 0.35f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            Place(flash, at, size * (0.6f + 0.6f * k), core, 1f - k);
            Place(ring, at, size * (0.2f + 1.1f * EaseOut(k)), color, 1f - k);
            yield return null;
        }
        flash.enabled = ring.enabled = false;
        yield return new WaitForSeconds(0.5f);
        Destroy(root.gameObject);
    }

    // ================= status / support effects =================

    IEnumerator BlessingRoutine(HeroCombatant hero, Color color)
    {
        Body(hero, out var feet, out var center, out float h);
        Color core = Color.Lerp(color, Color.white, 0.55f);
        var root = new GameObject("SkillVFX_Blessing").transform;

        // a beam of light comes down onto the hero
        var pillar = MakeSprite(root, GlowSprite, GlowMat, color, Order);
        var floor = MakeSprite(root, GlowSprite, GlowMat, color, Order - 1);
        var floorRing = MakeSprite(root, RingSprite, RingMat, core, Order);
        // petals open around the body
        const int N = 6;
        var petals = new SpriteRenderer[N];
        for (int i = 0; i < N; i++) petals[i] = MakeSprite(root, PetalSprite, PetalMat, i % 2 == 0 ? core : color, Order + 2);
        var heart = MakeSprite(root, GlowSprite, GlowMat, core, Order + 3);

        // sparkles drift down
        var sparkles = MakeParticles(root, "Sparkles", Order + 4, StarMat);
        {
            var main = sparkles.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f * h, 0.13f * h);
            main.startColor = new ParticleSystem.MinMaxGradient(core, color);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
            var vel = sparkles.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f * h, 0.15f * h);
            vel.y = new ParticleSystem.MinMaxCurve(-0.9f * h, -0.5f * h);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var em = sparkles.emission; em.rateOverTime = 40f;
            var sh = sparkles.shape; sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.6f * h, 0.1f, 0.1f);
            sparkles.transform.position = feet + Vector3.up * h * 1.05f;
            sparkles.Play();
        }

        BattleFx.OnHero(root.gameObject, hero);   // over this hero, behind heroes in front
        const float dur = 0.9f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            float inK = Mathf.Clamp01(t / 0.2f);
            float outK = Mathf.Clamp01((dur - t) / 0.35f);
            float a = inK * outK;
            // pillar: tall and narrow, slides down onto the hero
            pillar.transform.position = center + Vector3.up * h * 0.35f * (1f - inK);
            pillar.transform.localScale = new Vector3(h * 0.55f, h * 1.9f, 1f);
            SetColor(pillar, color, 0.55f * a);
            PlaceFlat(floor, feet, h * 1.1f, color, 0.6f * a);
            floorRing.transform.position = feet;
            float rw = h * (0.3f + 1.0f * EaseOut(k));
            floorRing.transform.localScale = new Vector3(rw, rw * 0.25f, 1f);
            SetColor(floorRing, core, 1f - k);
            // petals bloom outward and turn
            float open = EaseOut(Mathf.Clamp01(t / 0.45f));
            for (int i = 0; i < N; i++)
            {
                float ang = i * Mathf.PI * 2f / N + t * 1.6f;
                var dir = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                petals[i].transform.position = center + dir * h * 0.22f * open;
                petals[i].transform.rotation = Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg - 90f);
                petals[i].transform.localScale = new Vector3(h * 0.16f, h * 0.32f, 1f) * (0.3f + 0.7f * open);
                SetColor(petals[i], i % 2 == 0 ? core : color, 0.9f * a);
            }
            Place(heart, center, h * (0.25f + 0.15f * Mathf.Sin(t * 18f)), core, 0.8f * a);
            if (t > dur - 0.4f) sparkles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            yield return null;
        }
        Destroy(root.gameObject);
    }

    IEnumerator CurseRoutine(HeroCombatant hero, Color color)
    {
        Body(hero, out var feet, out var center, out float h);
        Color dark = Color.Lerp(color, new Color(0.35f, 0.1f, 0.45f), 0.5f);
        var root = new GameObject("SkillVFX_Curse").transform;
        var ring = MakeSprite(root, RingSprite, RingMat, color, Order + 2);
        var glow = MakeSprite(root, GlowSprite, GlowMat, dark, Order + 1);
        var motes = MakeParticles(root, "Sink", Order + 3, GlowMat);
        Burst(motes, center, 24, color, dark, 0.05f * h, 0.11f * h, 0.4f, 0.7f,
              a => new Vector3(Mathf.Cos(a) * 0.5f, -Random.Range(0.4f, 1.2f), 0f) * h);

        BattleFx.OnHero(root.gameObject, hero);   // over this hero, behind heroes in front
        const float dur = 0.5f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            Place(ring, center, h * (1.2f - 0.9f * EaseOut(k)), color, 1f - k * k);   // closes in
            Place(glow, center, h * 0.9f, dark, 0.6f * (1f - k));
            yield return null;
        }
        ring.enabled = glow.enabled = false;
        yield return new WaitForSeconds(0.5f);
        Destroy(root.gameObject);
    }

    IEnumerator CleanseRoutine(HeroCombatant hero)
    {
        // the hero lights up: a glowing outline hugs the body and a flash of light washes over it
        SpriteGlow.Play(hero, CleanseColor, 1.1f);
        yield break;
    }

    IEnumerator HealRoutine(HeroCombatant hero)
    {
        Body(hero, out var feet, out var center, out float h);
        Color color = HealColor, core = Color.Lerp(HealColor, Color.white, 0.6f);
        var root = new GameObject("SkillVFX_Heal").transform;
        var glow = MakeSprite(root, GlowSprite, GlowMat, color, Order);
        var floorRing = MakeSprite(root, RingSprite, RingMat, core, Order + 1);
        var pluses = MakeParticles(root, "Plus", Order + 3, PlusMat);
        Burst(pluses, feet + Vector3.up * h * 0.3f, 14, core, color, 0.1f * h, 0.18f * h, 0.6f, 0.9f,
              a => new Vector3(Mathf.Cos(a) * 0.15f, Random.Range(0.6f, 1.2f), 0f) * h, h * 0.35f, false);
        var motes = MakeParticles(root, "Motes", Order + 2, GlowMat);
        Burst(motes, feet + Vector3.up * h * 0.2f, 26, core, color, 0.04f * h, 0.09f * h, 0.5f, 0.9f,
              a => new Vector3(Mathf.Cos(a) * 0.2f, Random.Range(0.8f, 1.8f), 0f) * h, h * 0.4f);
        BattleFx.OnHero(root.gameObject, hero);   // over this hero, behind heroes in front

        const float dur = 0.6f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            Place(glow, center, h * (0.8f + 0.2f * k), color, 0.55f * Mathf.Clamp01(t / 0.1f) * (1f - k));
            floorRing.transform.position = feet;
            float rw = h * (0.3f + 0.8f * EaseOut(k));
            floorRing.transform.localScale = new Vector3(rw, rw * 0.25f, 1f);
            SetColor(floorRing, core, 1f - k);
            yield return null;
        }
        glow.enabled = floorRing.enabled = false;
        yield return new WaitForSeconds(0.7f);
        Destroy(root.gameObject);
    }

    IEnumerator ShieldBreakRoutine(HeroCombatant hero)
    {
        Body(hero, out var feet, out var center, out float h);
        Color color = ShieldColor, core = Color.white;
        var root = new GameObject("SkillVFX_ShieldBreak").transform;
        var ring = MakeSprite(root, RingSprite, RingMat, color, Order + 2);
        var shards = MakeParticles(root, "Shards", Order + 3, StarMat);
        Burst(shards, center, 30, core, color, 0.06f * h, 0.14f * h, 0.3f, 0.6f,
              a => new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * Random.Range(0.8f, 2f) * h, h * 0.45f);
        const float dur = 0.3f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            Place(ring, center, h * (1.0f + 0.5f * EaseOut(k)), color, 1f - k);
            yield return null;
        }
        ring.enabled = false;
        yield return new WaitForSeconds(0.6f);
        Destroy(root.gameObject);
    }

    IEnumerator FlashRoutine(HeroCombatant hero, Color color)
    {
        Body(hero, out var feet, out var center, out float h);
        var root = new GameObject("SkillVFX_Flash").transform;
        var glow = MakeSprite(root, GlowSprite, GlowMat, color, Order);
        var ring = MakeSprite(root, RingSprite, RingMat, Color.Lerp(color, Color.white, 0.5f), Order + 1);
        const float dur = 0.3f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            Place(glow, center, h * (0.8f + 0.5f * k), color, 0.8f * (1f - k));
            Place(ring, center, h * (0.4f + 0.9f * EaseOut(k)), color, 1f - k);
            yield return null;
        }
        Destroy(root.gameObject);
    }

    IEnumerator Shake(float duration, float magnitude)
    {
        var cam = Camera.main;
        if (cam == null || shaking) yield break;
        shaking = true;
        var tr = cam.transform;
        Vector3 origin = tr.localPosition;
        for (float t = 0f; t < duration && tr != null; t += Time.deltaTime)
        {
            Vector2 o = Random.insideUnitCircle * magnitude * (1f - t / duration);
            tr.localPosition = origin + new Vector3(o.x, o.y, 0f);
            yield return null;
        }
        if (tr != null) tr.localPosition = origin;
        shaking = false;
    }

    // ================= helpers =================

    static float EaseOut(float k) => 1f - (1f - k) * (1f - k);

    /// <summary>Emits count particles at once; velocity(angle) gives each one's velocity, spread = random offset radius.</summary>
    static void Burst(ParticleSystem ps, Vector3 at, int count, Color a, Color b, float minSize, float maxSize,
                      float minLife, float maxLife, System.Func<float, Vector3> velocity, float spread = 0f, bool spin = true)
    {
        var ep = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            Vector2 off = Random.insideUnitCircle * spread;
            ep.position = at + new Vector3(off.x, off.y * 0.6f, 0f);
            ep.velocity = velocity(ang);
            ep.startSize = Random.Range(minSize, maxSize);
            ep.startLifetime = Random.Range(minLife, maxLife);
            ep.startColor = Random.value < 0.5f ? a : b;
            ep.rotation = spin ? Random.Range(0f, 360f) : 0f;
            ps.Emit(ep, 1);
        }
    }

    internal static void Place(SpriteRenderer r, Vector3 pos, float size, Color c, float alpha)
    {
        r.transform.position = pos;
        r.transform.localScale = Vector3.one * Mathf.Max(0.001f, size);
        SetColor(r, c, alpha);
    }

    static void PlaceFlat(SpriteRenderer r, Vector3 pos, float width, Color c, float alpha)
    {
        r.transform.position = pos;
        r.transform.localScale = new Vector3(Mathf.Max(0.001f, width), Mathf.Max(0.001f, width * 0.22f), 1f);
        SetColor(r, c, alpha);
    }

    internal static void SetColor(SpriteRenderer r, Color c, float alpha) { c.a *= Mathf.Clamp01(alpha); r.color = c; }

    internal static SpriteRenderer MakeSprite(Transform parent, Sprite sprite, Material mat, Color color, int order)
    {
        BuildAssets();
        var go = new GameObject(sprite.name);
        go.transform.SetParent(parent, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sharedMaterial = mat;
        r.sortingOrder = order;
        SetColor(r, color, 0f);
        return r;
    }

    static ParticleSystem MakeParticles(Transform parent, string name, int order, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape; sh.enabled = false;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
        var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.dampen = 0.12f; limit.limit = 0f;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sortingOrder = order;
        pr.sharedMaterial = mat;
        return ps;
    }

    static SkillVfxPlayer Host()
    {
        if (host != null) return host;
        BuildAssets();
        host = new GameObject("SkillVFX").AddComponent<SkillVfxPlayer>();
        return host;
    }

    internal static void BuildAssets()
    {
        if (GlowSprite != null) return;
        const int R = 128;
        var shader = EffectShader();

        Sprite Make(string n, System.Func<float, float, float> alpha, out Material mat)
        {
            var tex = new Texture2D(R, R, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Vfx" + n };
            for (int y = 0; y < R; y++)
                for (int x = 0; x < R; x++)
                {
                    float dx = (x + 0.5f) / R * 2f - 1f, dy = (y + 0.5f) / R * 2f - 1f;
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(alpha(dx, dy))));
                }
            tex.Apply();
            mat = new Material(shader) { mainTexture = tex, name = "SkillVfx_" + n };
            // 1 world unit across, so localScale = size
            var sp = Sprite.Create(tex, new Rect(0, 0, R, R), new Vector2(0.5f, 0.5f), R, 0, SpriteMeshType.FullRect);
            sp.name = n;
            return sp;
        }

        GlowSprite = Make("Glow", (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 2.2f), out GlowMat);
        GlowMat.SetFloat("_Opacity", GlowOpacity);
        RingSprite = Make("Ring", (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);
            if (d > 1f) return 0f;
            float band = (d - 0.86f) / 0.07f;                     // bright edge, soft inner trail
            return Mathf.Exp(-band * band) + (d < 0.86f ? 0.25f * Mathf.Pow(d / 0.86f, 6f) : 0f);
        }, out RingMat);
        StarSprite = Make("Star", (x, y) =>
        {
            // four-point sparkle: two thin crossed rays plus a soft core
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
            float rays = Mathf.Max(Mathf.Exp(-ay * 30f) * (1f - ax), Mathf.Exp(-ax * 30f) * (1f - ay));
            float core = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) * 2.2f), 1.5f);
            return rays + core;
        }, out StarMat);
        PlusSprite = Make("Plus", (x, y) =>
        {
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
            bool bar = (ax < 0.22f && ay < 0.75f) || (ay < 0.22f && ax < 0.75f);
            float edge = Mathf.Min(Mathf.Abs(ax - 0.22f), Mathf.Abs(ay - 0.22f));
            return bar ? 1f : Mathf.Exp(-edge * edge * 60f) * 0.5f * (Mathf.Max(ax, ay) < 0.85f ? 1f : 0f);
        }, out PlusMat);
        CrescentSprite = Make("Crescent", (x, y) =>
        {
            // a slash crescent bowed to the right (+x): inside one circle, outside a second one shifted left;
            // thickest in the middle, tapering to points top and bottom
            float da = Mathf.Sqrt((x + 0.3f) * (x + 0.3f) + y * y), db = Mathf.Sqrt((x + 1.05f) * (x + 1.05f) + y * y);
            float inA = Mathf.Clamp01((1.28f - da) * 4f), outB = Mathf.Clamp01((db - 1.3f) * 4f);   // soft edges: toon bands inside
            return inA * outB * Mathf.Clamp01((1f - Mathf.Abs(y)) * 2.5f);
        }, out CrescentMat);
        PetalSprite = Make("Petal", (x, y) =>
        {
            // teardrop: wide at the bottom, pointed at the top
            float w = 0.55f * Mathf.Sqrt(Mathf.Clamp01((1f - y) * 0.5f)) * Mathf.Clamp01((1f + y) * 2f);
            if (w <= 0f) return 0f;
            float d = Mathf.Abs(x) / w;
            return Mathf.Clamp01((1f - d) * 3f) * Mathf.Clamp01(1f - Mathf.Abs(y));
        }, out PetalMat);
    }
}
