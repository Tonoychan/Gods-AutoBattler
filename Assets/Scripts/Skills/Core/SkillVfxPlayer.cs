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
    internal static Sprite GlowSprite, RingSprite, StarSprite, PlusSprite, PetalSprite;
    internal static Material GlowMat, RingMat, StarMat, PlusMat, PetalMat;
    bool shaking;

    // ================= public API =================

    /// <summary>Seconds from Play until the hit should land (the battle waits this long before applying the skill).</summary>
    public static float LeadTime(SkillVfx vfx) =>
        vfx != null && vfx.style == SkillVfxStyle.Shockwave ? ChargeTime + WaveTime : 0f;

    /// <summary>Starts the skill's own effect (Shockwave). Targets burst at hitAt seconds, when the battle applies the damage.</summary>
    public static void Play(SkillVfx vfx, Color color, HeroCombatant caster, IReadOnlyList<HeroCombatant> targets, float hitAt)
    {
        if (vfx == null || !vfx.Enabled || caster == null) return;
        if (vfx.style == SkillVfxStyle.None)
        {
            // prefab only: burst on the targets right away
            foreach (var t in targets) if (t != null) ImpactPrefab(vfx, BoundsOf(t));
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
        if (vfx == null || !vfx.Enabled) return;
        float s = (caster != null ? BoundsOf(caster).size.y : 2f) * vfx.size;
        foreach (var t in targets)
        {
            if (vfx.style != SkillVfxStyle.None) Impact(t, color, s);
            if (t != null) ImpactPrefab(vfx, BoundsOf(t));
        }
        if (vfx.cameraShake) Host().StartCoroutine(Host().Shake(0.2f, 0.05f * s));
    }

    /// <summary>The skill's own particle prefab (if it has one) on a target.</summary>
    static void ImpactPrefab(SkillVfx vfx, Bounds target)
    {
        if (vfx == null || vfx.impactPrefab == null) return;
        BattleFx.Spawn(vfx.impactPrefab, target.center, target.size.y * vfx.impactPrefabSize, BattleFx.BaseOrder + 2);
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
        if (target == null || effect == null) return;
        BattleFx.EffectApplied(target, effect);
        if (effect.kind == EffectKind.Buff) Blessing(target, effect.color);
        else Curse(target, effect.color);
    }

    public static void Blessing(HeroCombatant target, Color color)
    {
        Run(target, h => Host().BlessingRoutine(h, color));
        BattleSfx.Play(Lib?.buffSound);
    }

    public static void Curse(HeroCombatant target, Color color)
    {
        Run(target, h => Host().CurseRoutine(h, color));
        BattleSfx.Play(Lib?.debuffSound, 0.8f);
    }

    public static void Cleanse(HeroCombatant target)
    {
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
        if (target == null || !target.isActiveAndEnabled) return;
        Host().StartCoroutine(routine(target));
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
        var groundRing = MakeSprite(root, RingSprite, RingMat, core, Order + 3);
        var airRing = MakeSprite(root, RingSprite, RingMat, color, Order + 2);

        BattleFx.Slam(feet, s);
        var debris = MakeParticles(root, "Debris", Order + 4, GlowMat);
        Burst(debris, feet, 70, core, color, 0.04f * s, 0.12f * s, 0.3f, 0.6f, a => new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.35f + 0.15f, 0f) * Random.Range(2f, 5.5f) * s);

        for (float t = 0f; t < WaveTime; t += Time.deltaTime)
        {
            float k = t / WaveTime;
            float e = 1f - (1f - k) * (1f - k);
            float w = Mathf.Max(0.01f, 2f * reach * e);
            groundRing.transform.position = feet;
            groundRing.transform.localScale = new Vector3(w, Mathf.Min(w * 0.12f, s * 0.6f), 1f);   // flat wave along the ground
            SetColor(groundRing, core, 1f - 0.5f * k);
            Place(airRing, center, s * (0.3f + 2.2f * e), color, 1f - k);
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
        Body(hero, out var feet, out var center, out float h);
        Color color = CleanseColor, core = Color.white;
        var root = new GameObject("SkillVFX_Cleanse").transform;
        var pillar = MakeSprite(root, GlowSprite, GlowMat, color, Order);
        var floorRing = MakeSprite(root, RingSprite, RingMat, core, Order + 1);
        var bodyRing = MakeSprite(root, RingSprite, RingMat, color, Order + 2);
        var rise = MakeParticles(root, "Rise", Order + 3, StarMat);
        Burst(rise, feet + Vector3.up * h * 0.2f, 30, core, color, 0.07f * h, 0.15f * h, 0.45f, 0.8f,
              a => new Vector3(Mathf.Cos(a) * 0.35f, Random.Range(1.2f, 2.6f), 0f) * h, h * 0.35f);

        const float dur = 0.7f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            float a = Mathf.Clamp01(t / 0.1f) * (1f - k);
            // the pillar rises off the hero, carrying the debuffs away
            pillar.transform.position = center + Vector3.up * h * 0.5f * EaseOut(k);
            pillar.transform.localScale = new Vector3(h * 0.5f * (1f - 0.4f * k), h * 1.6f, 1f);
            SetColor(pillar, color, 0.7f * a);
            floorRing.transform.position = feet;
            float rw = h * (0.2f + 1.2f * EaseOut(k));
            floorRing.transform.localScale = new Vector3(rw, rw * 0.25f, 1f);
            SetColor(floorRing, core, 1f - k);
            Place(bodyRing, center + Vector3.up * h * 0.6f * k, h * (0.5f + 0.4f * k), color, 0.8f * (1f - k));
            yield return null;
        }
        pillar.enabled = floorRing.enabled = bodyRing.enabled = false;
        yield return new WaitForSeconds(0.6f);
        Destroy(root.gameObject);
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
        var shader = Shader.Find("Custom/AdditiveSprite");
        if (shader == null) shader = Shader.Find("Sprites/Default");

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
