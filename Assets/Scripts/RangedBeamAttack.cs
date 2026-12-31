using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Energy-beam ranged attack VFX. Driven by Animation Events on the RangedAttack clip:
///   ChargeStart() - an energy orb gathers at the fire point
///   Fire()        - the beam shoots from the fire point to the target (or max range)
///   EndBeam()     - the beam fades out
/// All visuals are built at runtime, so the only setup is the fire point, target and material.
/// </summary>
[RequireComponent(typeof(Animator))]
public class RangedBeamAttack : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Where the beam starts (the sword tip on the thrust frames). Local X is mirrored when facing left.")]
    public Transform firePoint;
    [Tooltip("Opponent to shoot at. If empty, the beam fires straight ahead to Max Range.")]
    public Transform target;
    [Tooltip("Additive material (Custom/AdditiveSprite).")]
    public Material additiveMaterial;

    [Header("Look")]
    public Color coreColor = new Color(0.85f, 1f, 1f, 1f);
    public Color glowColor = new Color(0.15f, 0.65f, 1f, 0.9f);
    public float orbSize = 0.7f;
    public float beamWidth = 0.55f;
    public int sortingOrder = 20;

    [Header("Behaviour")]
    public float maxRange = 12f;
    public float beamSpeed = 35f;
    public float fadeTime = 0.2f;
    [Tooltip("Trigger set on the target's Animator when the beam lands.")]
    public string targetHitTrigger = "Hit";
    public string attackStateName = "RangedAttack";

    [Header("Damage (when attacker and target are Heroes)")]
    public DamageType damageType = DamageType.Magical;
    [Tooltip("Skill multiplier on the raw stat (1 = basic attack).")]
    public float damagePower = 1.5f;

    /// <summary>When set, the next beam impact calls this instead of dealing damage itself (cleared after use).</summary>
    [System.NonSerialized] public System.Action OverrideImpact;
    /// <summary>
    /// Set for one shot: instead of the beam, this is called at Fire with (from, to, arrive); the projectile
    /// calls arrive when it hits (that runs OverrideImpact). Cleared once used.
    /// </summary>
    [System.NonSerialized] public System.Action<Vector3, Vector3, System.Action> ProjectileOverride;
    /// <summary>
    /// Set for one shot: the beam also splits off to these targets (one extra beam each, reaching them as the main
    /// beam reaches its target). Cleared once used.
    /// </summary>
    [System.NonSerialized] public List<Transform> ExtraTargets;

    // a skill's own beam look (SetLook), undone by ResetLook
    Color homeCore, homeGlow;
    float homeWidth, homeOrb, lookSize = 1f;
    bool lookSet;

    /// <summary>For one skill shot: the beam takes this color and size (1 = normal). Undo with ResetLook.</summary>
    public void SetLook(Color color, float size)
    {
        if (!lookSet) { homeCore = coreColor; homeGlow = glowColor; homeWidth = beamWidth; homeOrb = orbSize; lookSet = true; }
        glowColor = color;
        coreColor = Color.Lerp(color, Color.white, 0.55f);
        lookSize = size;
        beamWidth = homeWidth * size;
        orbSize = homeOrb * size;
        RefreshParticles();
    }

    public void ResetLook()
    {
        if (!lookSet) return;
        coreColor = homeCore; glowColor = homeGlow; beamWidth = homeWidth; orbSize = homeOrb; lookSize = 1f;
        lookSet = false;
        RefreshParticles();
    }

    void RefreshParticles()
    {
        if (chargeParticles == null || impactParticles == null) return;
        float s = Scale * lookSize;
        var cm = chargeParticles.main;
        cm.startColor = new ParticleSystem.MinMaxGradient(coreColor, glowColor);
        cm.startSize = new ParticleSystem.MinMaxCurve(0.06f * s, 0.16f * s);
        var im = impactParticles.main;
        im.startColor = new ParticleSystem.MinMaxGradient(coreColor, glowColor);
        im.startSize = new ParticleSystem.MinMaxCurve(0.1f * s, 0.3f * s);
        im.startSpeed = new ParticleSystem.MinMaxCurve(3f * s, 8f * s);
    }

    Animator animator;
    SpriteRenderer bodyRenderer;
    Sprite radialSprite, beamSprite;

    Transform vfxRoot;
    SpriteRenderer orbGlow, orbCore, headGlow, headCore, beamGlow, beamCore;
    ParticleSystem chargeParticles, sparkParticles, impactParticles;

    enum Phase { None, Charging, Firing, Fading }
    Phase phase = Phase.None;
    float phaseTime;
    Vector3 beamStart, beamEnd;
    float beamLength;      // current length of the beam
    float targetLength;    // full length to the hit point
    bool impacted;
    float fadeStartLength;

    float Scale => Mathf.Abs(transform.lossyScale.y);

    void Awake()
    {
        animator = GetComponent<Animator>();
        bodyRenderer = GetComponent<SpriteRenderer>();
        BuildSprites();
        BuildVfx();
        SetVisible(false);
    }

    // ---------------- Animation Events ----------------

    public void ChargeStart()
    {
        FaceTarget();
        phase = Phase.Charging;
        phaseTime = 0f;
        impacted = false;
        beamLength = 0f;
        SetVisible(false);
        if (ProjectileOverride != null) return;   // an arrow: no magic charge at the hand
        orbGlow.enabled = orbCore.enabled = true;
        chargeParticles.Play();
        var lib = BattleFxLibrary.Instance;
        if (lib != null) BattleSfx.Play(lib.beamCharge, 0.6f);
    }

    public void Fire()
    {
        if (phase == Phase.None) ChargeStart();   // allow Fire without a charge
        FaceTarget();
        if (ProjectileOverride != null)
        {
            // a skill shoots its own projectile (e.g. an arrow): no beam; the hit lands when the projectile arrives
            var shoot = ProjectileOverride;
            ProjectileOverride = null;
            chargeParticles.Stop();
            phase = Phase.None;
            SetVisible(false);
            impacted = true;   // nothing for EndBeam to land
            Vector3 start = FirePosition();
            shoot(start, ComputeHitPoint(start), () =>
            {
                var callback = OverrideImpact;
                OverrideImpact = null;
                callback?.Invoke();
            });
            return;
        }
        phase = Phase.Firing;
        phaseTime = 0f;
        chargeParticles.Stop();

        beamStart = FirePosition();
        beamEnd = ComputeHitPoint(beamStart);
        targetLength = Vector2.Distance(beamStart, beamEnd);
        beamLength = 0f;
        impacted = false;

        beamGlow.enabled = beamCore.enabled = headGlow.enabled = headCore.enabled = true;
        orbGlow.enabled = orbCore.enabled = true;
        StartExtras(beamStart);
        var lib = BattleFxLibrary.Instance;
        if (lib != null) BattleSfx.Play(lib.beamFire);
    }

    public void EndBeam()
    {
        if (phase == Phase.None || phase == Phase.Fading) return;
        if (!impacted && phase == Phase.Firing) { beamLength = targetLength; Impact(); }
        phase = Phase.Fading;
        phaseTime = 0f;
        fadeStartLength = beamLength;
    }

    // ---------------- Update ----------------

    void LateUpdate()
    {
        if (phase == Phase.None) return;

        // Cancel if something (e.g. Hit or Death) interrupted the attack.
        if (!animator.IsInTransition(0) && !animator.GetCurrentAnimatorStateInfo(0).IsName(attackStateName))
        {
            Cancel();
            return;
        }

        phaseTime += Time.deltaTime;
        float s = Scale;
        Vector3 fp = FirePosition();
        float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 40f);

        switch (phase)
        {
            case Phase.Charging:
            {
                float t = Mathf.Clamp01(phaseTime / 0.35f);
                float size = Mathf.Lerp(0.15f, 1f, t) * orbSize * s * pulse;
                PlaceOrb(fp, size);
                chargeParticles.transform.position = fp;
                break;
            }
            case Phase.Firing:
            {
                beamStart = fp;
                beamLength = Mathf.MoveTowards(beamLength, targetLength, beamSpeed * s * Time.deltaTime);
                if (!impacted && beamLength >= targetLength - 0.001f) Impact();
                DrawBeam(1f, pulse);
                DrawExtras(fp, 1f, pulse);
                PlaceOrb(fp, orbSize * 1.1f * s * pulse);
                EmitSparks();
                break;
            }
            case Phase.Fading:
            {
                float t = Mathf.Clamp01(phaseTime / fadeTime);
                beamStart = fp;
                beamLength = fadeStartLength;
                DrawBeam(1f - t, pulse);
                DrawExtras(fp, 1f - t, pulse);
                PlaceOrb(fp, orbSize * s * (1f - t));
                if (t >= 1f) { phase = Phase.None; SetVisible(false); }
                break;
            }
        }
    }

    void Cancel()
    {
        phase = Phase.None;
        chargeParticles.Stop();
        SetVisible(false);
    }

    // ---------------- Helpers ----------------

    void FaceTarget()
    {
        if (target == null || bodyRenderer == null) return;
        bool left = target.position.x < transform.position.x;
        bodyRenderer.flipX = left;
    }

    float Facing => bodyRenderer != null && bodyRenderer.flipX ? -1f : 1f;

    // borrowed by skill beams that sweep on their own (SunBeam): same strip, orb, material and sparks as this beam
    internal Sprite BeamSprite => beamSprite;
    internal Sprite RadialSprite => radialSprite;
    internal Material MaterialOf(Sprite sp) => additiveMaterial != null ? MaterialFor(sp.texture) : null;
    internal float WorldBeamWidth => (lookSet ? homeWidth : beamWidth) * Scale;
    internal float WorldOrbSize => (lookSet ? homeOrb : orbSize) * Scale;
    internal int SortingOrder => sortingOrder;
    internal void EmitSpark(ParticleSystem.EmitParams ep) => sparkParticles.Emit(ep, 1);

    internal Vector3 FirePosition()
    {
        if (firePoint == null) return transform.position + new Vector3(0.9f * Facing, 0.75f, 0f) * Scale;
        Vector3 local = firePoint.localPosition;
        local.x = Mathf.Abs(local.x) * Facing;
        return transform.TransformPoint(local);
    }

    Vector3 ComputeHitPoint(Vector3 from) => ComputeHitPoint(from, target);

    Vector3 ComputeHitPoint(Vector3 from, Transform target)
    {
        Vector3 dir = new Vector3(Facing, 0f, 0f);
        if (target != null)
        {
            var r = target.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                Bounds b = r.bounds;
                // aim at the target's chest (the beam tilts a little when the target is on another lane),
                // so the impact lands on the target and not on a hero standing next to it in the formation
                float y = b.min.y + b.size.y * 0.55f;
                float x = b.center.x - Mathf.Sign(b.center.x - from.x) * b.extents.x * 0.25f;
                return new Vector3(x, y, from.z);
            }
            return new Vector3(target.position.x, from.y, from.z);
        }
        return from + dir * maxRange;
    }

    void PlaceOrb(Vector3 pos, float size)
    {
        orbGlow.transform.position = pos;
        orbGlow.transform.localScale = Vector3.one * size * 2.2f;
        orbCore.transform.position = pos;
        orbCore.transform.localScale = Vector3.one * size;
    }

    void DrawBeam(float alpha, float pulse) =>
        DrawRay(beamGlow, beamCore, headGlow, headCore, beamStart, beamEnd, beamLength, alpha, pulse);

    // ---------------- Extra beams (one per extra target, e.g. a skill that hits 2 enemies) ----------------

    class ExtraRay
    {
        public Transform target;
        public SpriteRenderer glow, core, headGlow, headCore;
        public Vector3 end;
        public float length;
        public bool hit;
    }

    readonly List<ExtraRay> extras = new List<ExtraRay>();
    int extraCount;

    void StartExtras(Vector3 from)
    {
        extraCount = 0;
        var list = ExtraTargets;
        ExtraTargets = null;
        if (list == null) return;
        foreach (var t in list)
        {
            if (t == null) continue;
            if (extraCount == extras.Count)
                extras.Add(new ExtraRay
                {
                    glow = MakeRenderer("ExtraBeamGlow", beamSprite, glowColor, sortingOrder),
                    core = MakeRenderer("ExtraBeamCore", beamSprite, coreColor, sortingOrder + 1),
                    headGlow = MakeRenderer("ExtraHeadGlow", radialSprite, glowColor, sortingOrder + 2),
                    headCore = MakeRenderer("ExtraHeadCore", radialSprite, coreColor, sortingOrder + 3),
                });
            var e = extras[extraCount++];
            e.target = t;
            e.end = ComputeHitPoint(from, t);
            e.length = 0f;
            e.hit = false;
            e.glow.enabled = e.core.enabled = e.headGlow.enabled = e.headCore.enabled = true;
        }
    }

    // each extra beam keeps pace with the main one, so all targets are reached in the same moment
    void DrawExtras(Vector3 from, float alpha, float pulse)
    {
        float progress = targetLength > 0.001f ? Mathf.Clamp01(beamLength / targetLength) : 1f;
        for (int i = 0; i < extraCount; i++)
        {
            var e = extras[i];
            float full = Vector2.Distance(from, e.end);
            if (phase == Phase.Firing) e.length = full * progress;
            DrawRay(e.glow, e.core, e.headGlow, e.headCore, from, e.end, e.length, alpha, pulse);
        }
    }

    void HitExtras()
    {
        for (int i = 0; i < extraCount; i++)
        {
            var e = extras[i];
            if (e.hit) continue;
            e.hit = true;
            e.length = Vector2.Distance(beamStart, e.end);
            impactParticles.transform.position = e.end;   // world-space particles: a second burst at this spot
            impactParticles.Emit(40);
        }
    }

    void DrawRay(SpriteRenderer glowR, SpriteRenderer coreR, SpriteRenderer headGlowR, SpriteRenderer headCoreR,
                 Vector3 start, Vector3 end, float length, float alpha, float pulse)
    {
        float s = Scale;
        Vector3 dir = (end - start).normalized;
        if (dir == Vector3.zero) dir = Vector3.right * Facing;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Quaternion rot = Quaternion.Euler(0, 0, angle);
        float len = Mathf.Max(0.001f, length);
        float w = beamWidth * s * alpha * pulse;

        // beam sprite is 1x1 unit with a left-center pivot
        glowR.transform.SetPositionAndRotation(start, rot);
        glowR.transform.localScale = new Vector3(len, w * 2.2f, 1f);
        coreR.transform.SetPositionAndRotation(start, rot);
        coreR.transform.localScale = new Vector3(len, w * 0.8f, 1f);

        Vector3 head = start + dir * len;
        float hs = beamWidth * s * 1.6f * Mathf.Max(alpha, 0.01f) * pulse;
        headGlowR.transform.position = head;
        headGlowR.transform.localScale = Vector3.one * hs * 1.8f;
        headCoreR.transform.position = head;
        headCoreR.transform.localScale = Vector3.one * hs * 0.8f;

        SetAlpha(glowR, glowColor, alpha);
        SetAlpha(coreR, coreColor, alpha);
        SetAlpha(headGlowR, glowColor, alpha);
        SetAlpha(headCoreR, coreColor, alpha);
    }

    static void SetAlpha(SpriteRenderer r, Color c, float a) { c.a *= a; r.color = c; }

    void EmitSparks()
    {
        if (beamLength <= 0.05f) return;
        Vector3 dir = (beamEnd - beamStart).normalized;
        float s = Scale;
        var ep = new ParticleSystem.EmitParams();
        for (int i = 0; i < 3; i++)
        {
            float along = Random.Range(0f, beamLength);
            Vector3 perp = new Vector3(-dir.y, dir.x, 0f);
            ep.position = beamStart + dir * along + perp * Random.Range(-0.5f, 0.5f) * beamWidth * s;
            ep.velocity = dir * Random.Range(2f, 6f) * s + perp * Random.Range(-1.5f, 1.5f) * s;
            ep.startSize = Random.Range(0.05f, 0.14f) * s * lookSize;
            ep.startLifetime = Random.Range(0.15f, 0.35f);
            ep.startColor = Random.value < 0.5f ? coreColor : glowColor;
            sparkParticles.Emit(ep, 1);
        }
    }

    void Impact()
    {
        impacted = true;
        Vector3 head = beamStart + (beamEnd - beamStart).normalized * beamLength;
        impactParticles.transform.position = head;
        impactParticles.Play();
        HitExtras();

        // A battle system can take over what the hit does (it already resolved the damage).
        if (OverrideImpact != null)
        {
            var callback = OverrideImpact;
            OverrideImpact = null;
            callback();
            return;
        }

        if (target == null) return;

        // Real damage when both sides are heroes: HeroHealth plays Hit/Death and drives the HUD.
        var targetHealth = target.GetComponentInParent<HeroHealth>();
        var targetHero = target.GetComponentInParent<Hero>();
        var selfHero = GetComponentInParent<Hero>();
        if (targetHealth != null && targetHero != null && selfHero != null)
        {
            targetHealth.TakeDamage(CombatFormulas.ResolveAttack(selfHero, targetHero, damageType, damagePower));
            return;
        }

        if (!string.IsNullOrEmpty(targetHitTrigger))
        {
            var targetAnimator = target.GetComponentInChildren<Animator>();
            if (targetAnimator != null && targetAnimator.runtimeAnimatorController != null)
                targetAnimator.SetTrigger(targetHitTrigger);
        }
    }

    // ---------------- Construction ----------------

    void SetVisible(bool v)
    {
        orbGlow.enabled = orbCore.enabled = v;
        headGlow.enabled = headCore.enabled = v;
        beamGlow.enabled = beamCore.enabled = v;
        if (!v)
        {
            foreach (var e in extras) e.glow.enabled = e.core.enabled = e.headGlow.enabled = e.headCore.enabled = false;
            extraCount = 0;
        }
    }

    void BuildSprites()
    {
        // soft radial glow
        const int R = 64;
        var radial = new Texture2D(R, R, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < R; y++)
            for (int x = 0; x < R; x++)
            {
                float dx = (x + 0.5f) / R * 2f - 1f, dy = (y + 0.5f) / R * 2f - 1f;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float a = Mathf.Pow(1f - d, 2.2f);
                radial.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        radial.Apply();
        radialSprite = Sprite.Create(radial, new Rect(0, 0, R, R), new Vector2(0.5f, 0.5f), R, 0, SpriteMeshType.FullRect);

        // beam strip: soft across its width, flat along its length, slight fade at the start
        const int BW = 32, BH = 32;
        var beam = new Texture2D(BW, BH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < BH; y++)
            for (int x = 0; x < BW; x++)
            {
                float v = (y + 0.5f) / BH * 2f - 1f;
                float across = Mathf.Exp(-v * v * 4f) * (1f - Mathf.Abs(v));
                float u = (x + 0.5f) / BW;
                float ends = Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.12f);   // soft start/end
                beam.SetPixel(x, y, new Color(1, 1, 1, across * Mathf.SmoothStep(0f, 1f, ends)));
            }
        beam.Apply();
        // 1x1 world unit, pivot at left-center so scale.x = length and scale.y = width
        beamSprite = Sprite.Create(beam, new Rect(0, 0, BW, BH), new Vector2(0f, 0.5f), BW, 0, SpriteMeshType.FullRect);
    }

    SpriteRenderer MakeRenderer(string name, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(vfxRoot, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.color = color;
        // one material per texture so sprites with different textures never batch together
        if (additiveMaterial != null) r.sharedMaterial = MaterialFor(sprite.texture);
        r.sortingOrder = order;
        return r;
    }

    ParticleSystem MakeParticles(string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(vfxRoot, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f;
        main.maxParticles = 300;

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = false;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));

        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sortingOrder = order;
        if (additiveMaterial != null) pr.sharedMaterial = MaterialFor(radialSprite.texture);
        return ps;
    }

    readonly System.Collections.Generic.Dictionary<Texture, Material> materials = new System.Collections.Generic.Dictionary<Texture, Material>();

    Material MaterialFor(Texture tex)
    {
        if (!materials.TryGetValue(tex, out var m))
        {
            m = new Material(additiveMaterial) { mainTexture = tex, name = additiveMaterial.name + "_" + tex.name };
            materials[tex] = m;
        }
        return m;
    }

    void BuildVfx()
    {
        vfxRoot = new GameObject(name + "_BeamVFX").transform;   // unparented so flips/scales don't distort it

        beamGlow = MakeRenderer("BeamGlow", beamSprite, glowColor, sortingOrder);
        beamCore = MakeRenderer("BeamCore", beamSprite, coreColor, sortingOrder + 1);
        orbGlow  = MakeRenderer("OrbGlow", radialSprite, glowColor, sortingOrder + 2);
        orbCore  = MakeRenderer("OrbCore", radialSprite, coreColor, sortingOrder + 3);
        headGlow = MakeRenderer("HeadGlow", radialSprite, glowColor, sortingOrder + 2);
        headCore = MakeRenderer("HeadCore", radialSprite, coreColor, sortingOrder + 3);

        float s = Scale;

        // charge: particles spawn on a ring and get sucked inward
        chargeParticles = MakeParticles("ChargeParticles", sortingOrder + 4);
        {
            var main = chargeParticles.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 0.3f;
            main.startSpeed = -2.6f * s;
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f * s, 0.16f * s);
            main.startColor = new ParticleSystem.MinMaxGradient(coreColor, glowColor);
            var em = chargeParticles.emission; em.rateOverTime = 70f;
            var sh = chargeParticles.shape; sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.8f * s; sh.radiusThickness = 0f;
        }

        // sparks along the beam (emitted manually)
        sparkParticles = MakeParticles("BeamSparks", sortingOrder + 4);

        // impact burst
        impactParticles = MakeParticles("ImpactBurst", sortingOrder + 5);
        {
            var main = impactParticles.main;
            main.duration = 0.3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f * s, 8f * s);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f * s, 0.3f * s);
            main.startColor = new ParticleSystem.MinMaxGradient(coreColor, glowColor);
            var em = impactParticles.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 45), new ParticleSystem.Burst(0.08f, 20) });
            var sh = impactParticles.shape; sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.15f * s;
            var limit = impactParticles.limitVelocityOverLifetime; limit.enabled = true; limit.dampen = 0.15f; limit.limit = 0f;
        }
    }

    void OnDestroy()
    {
        if (vfxRoot != null) Destroy(vfxRoot.gameObject);
    }
}
