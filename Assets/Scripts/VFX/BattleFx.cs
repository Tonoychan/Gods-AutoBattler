using System.Linq;
using System.Collections.Generic;
using CartoonFX;
using UnityEngine;

/// <summary>
/// Spawns the particle prefabs of the BattleFxLibrary (Cartoon FX Remaster, Wallcoeur impacts, Hyper Casual FX)
/// at a hero and plays the matching sound. Effects are sized from the hero's height, drawn above the heroes
/// and below the HUD, and clean themselves up. Called from HeroStatusVfx, SkillVfxPlayer and the battle.
/// </summary>
public static class BattleFx
{
    /// <summary>Sorting order added to every renderer of a spawned effect: above heroes (and the built-in skill VFX), below the HUD canvas (50).</summary>
    public const int BaseOrder = 44;

    static bool configured;

    // ================= combat events =================

    /// <summary>A hero was hit (or dodged): impact burst + sound, chosen from the result.</summary>
    public static void Hit(HeroCombatant hero, DamageResult r)
    {
        if (BattleVisuals.Quiet) return;
        var lib = BattleFxLibrary.Instance;
        if (lib == null || hero == null) return;
        SkillVfxPlayer.Body(hero, out var feet, out var center, out float h);

        if (r.dodged)
        {
            Spawn(lib.dodge, center + Vector3.up * h * 0.1f, h * lib.hitSize);
            BattleSfx.Play(lib.dodgeSound, 0.8f);
            return;
        }
        if (r.sourceEffect != null && r.sourceEffect.woundMark)
        {
            var vfx = hero.GetComponent<HeroStatusVfx>();   // the bleed runs from its cut, no burst
            if (vfx != null) vfx.Bleed();
            return;
        }
        if (r.sourceEffect != null && r.sourceEffect.tickVfx != null)
        {
            EffectTick(hero, r.sourceEffect);
            return;
        }
        if (r.sourceEffect != null)
        {
            Spawn(lib.effectTick, center, h * lib.hitSize * 0.8f, tint: r.sourceEffect.color);
            return;
        }
        // a little off-center toward the hit side reads better than dead center
        Vector3 at = center + new Vector3(Random.Range(-0.08f, 0.08f) * h, Random.Range(0f, 0.12f) * h, 0f);
        if (r.immune)   // the blow glances off: a small gold spark, no hit burst
        {
            Spawn(lib.shieldHit, at, h * lib.hitSize * 0.7f, tint: HeroHUD.ImmuneColor);
            BattleSfx.Play(lib.magicalHitSound, 0.5f);
            return;
        }
        if (r.absorbed > 0 && r.absorbed >= r.amount)
        {
            Spawn(lib.shieldHit, at, h * lib.hitSize, tint: SkillVfxPlayer.ShieldColor);
            BattleSfx.Play(lib.magicalHitSound, 0.7f);
            return;
        }

        bool magic = r.type == DamageType.Magical;
        if (!r.ownImpact)   // a skill with its own burst (e.g. Vajra's lightning) doesn't get the general one too
            Spawn(magic ? lib.magicalHit : lib.physicalHit, at, h * lib.hitSize * (magic ? lib.magicalScale : 1f));
        if (magic) BattleSfx.Play(lib.magicalHitSound);
        else BattleSfx.PlayAny(lib.physicalHits);

        if (r.critical)
        {
            Spawn(lib.criticalHit, at, h * lib.criticalSize);
            BattleSfx.Play(lib.criticalHitSound);
            if (lib.criticalWords != null && lib.criticalWords.Length > 0 && Random.value < lib.criticalWordChance)
                Spawn(lib.criticalWords[Random.Range(0, lib.criticalWords.Length)],
                      feet + Vector3.up * h * 0.85f + Vector3.right * Random.Range(-0.15f, 0.15f) * h, h * lib.wordSize, BaseOrder + 4);
        }
    }

    /// <summary>How a hero that falls is shown (heroes are knocked down, not killed).</summary>
    public enum DeathStyle
    {
        DustPuff,        // A: quick dust puff at the feet + a white flash on the body
        MagicPoof,       // B: a cartoon "poof" cloud over the body
        StarFlash,       // C: a burst of star sparkles
        KnockoutStars,   // D: a dust puff + stars circling over the fallen hero ("seeing stars")
        Ring,            // E (chosen): just a quick expanding ring, no dust, cloud or stars
        SoulsEscape,     // the old one (rising souls), kept for comparison
    }

    public static DeathStyle Style = DeathStyle.Ring;

    public static void Death(HeroCombatant hero)
    {
        if (BattleVisuals.Quiet) return;
        var lib = BattleFxLibrary.Instance;
        if (lib == null || hero == null) return;
        SkillVfxPlayer.Body(hero, out var feet, out var center, out float h);
        float s = h * lib.koSize;
        switch (Style)
        {
            case DeathStyle.DustPuff:
                Spawn(lib.koDust, feet + Vector3.up * h * 0.2f, s * 1.3f);
                SpriteGlow.Play(hero, Color.white, 0.35f);
                break;
            case DeathStyle.MagicPoof:
                Faster(Spawn(lib.koMagicPoof, center, s), 1.6f);
                break;
            case DeathStyle.StarFlash:
                Spawn(lib.koStarFlash, center, s * 0.8f);
                break;
            case DeathStyle.Ring:
            {
                // just the expanding ring of the dust effect, with its smoke cloud hidden
                var ring = Spawn(lib.koDust, feet + Vector3.up * h * 0.3f, s * 1.2f);
                if (ring != null && ring.TryGetComponent<ParticleSystemRenderer>(out var smoke)) smoke.enabled = false;
                break;
            }
            case DeathStyle.KnockoutStars:
                Spawn(lib.koDust, feet + Vector3.up * h * 0.15f, s);
                KnockoutStars.Play(feet + Vector3.up * h * 0.45f, h);
                break;
            default:
                Spawn(lib.death, center, h * lib.deathSize);
                break;
        }
        BattleSfx.Play(lib.deathSound);
    }

    /// <summary>Plays a spawned effect faster (shorter), e.g. so a knock-down doesn't hold up the fight.</summary>
    static void Faster(GameObject go, float speed)
    {
        if (go == null) return;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) { var m = ps.main; m.simulationSpeed *= speed; }
    }

    public static void Vanish(HeroCombatant unit)
    {
        if (BattleVisuals.Quiet) return;
        var lib = BattleFxLibrary.Instance;
        if (lib == null || unit == null) return;
        SkillVfxPlayer.Body(unit, out var feet, out var center, out float h);
        Spawn(lib.summonVanish, center, h * lib.vanishSize);
    }

    /// <summary>Extra sparkles for a heal (the glow and the sound come from SkillVfxPlayer).</summary>
    /// <summary>A status effect's own burst (e.g. poison cloud) on the hero it was put on.</summary>
    public static void EffectApplied(HeroCombatant hero, StatusEffectDefinition effect)
    {
        if (BattleVisuals.Quiet) return;
        if (hero == null || effect == null || !hero.isActiveAndEnabled) return;
        if (effect.tickVfx != null) { EffectTick(hero, effect); return; }   // e.g. a burn shows its flames, no apply burst
        if (effect.applyVfx == null) return;
        SkillVfxPlayer.Body(hero, out var feet, out var center, out float h);
        var go = Spawn(effect.applyVfx, center, h * effect.applyVfxSize);
        if (go == null) return;
        OnHero(go, hero);   // over this hero, behind heroes in front
        if (!effectVfx.TryGetValue(hero, out var list)) effectVfx[hero] = list = new List<(StatusEffectDefinition, GameObject)>();
        list.Add((effect, go));
    }

    // the visuals each status effect spawned on each hero, so they can go when the effect goes
    static readonly Dictionary<HeroCombatant, List<(StatusEffectDefinition def, GameObject go)>> effectVfx =
        new Dictionary<HeroCombatant, List<(StatusEffectDefinition, GameObject)>>();

    /// <summary>
    /// Fades out the visuals of effects this hero no longer has (cleansed, expired, cleared at the cycle),
    /// so a removed poison doesn't keep its cloud. Called whenever the hero's effects change.
    /// </summary>
    public static void ClearRemovedEffectVfx(HeroCombatant hero, HeroStatusEffects effects)
    {
        if (hero == null || !effectVfx.TryGetValue(hero, out var list)) return;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var (def, go) = list[i];
            if (go == null) { list.RemoveAt(i); continue; }
            if (effects != null && effects.Has(def) && !hero.Health.IsDead) continue;
            ParticleFadeOut.Start(go);
            list.RemoveAt(i);
        }
        if (list.Count == 0) effectVfx.Remove(hero);
    }

    /// <summary>
    /// An effect's tick look: a few small copies of its tickVfx at random spots over the body (e.g. little flames),
    /// staggered a little, each burning briefly and then dying down.
    /// </summary>
    public static void EffectTick(HeroCombatant hero, StatusEffectDefinition effect)
    {
        if (hero == null || effect == null || effect.tickVfx == null) return;
        SkillVfxPlayer.Body(hero, out var feet, out var center, out float h);
        int n = Mathf.Max(1, effect.tickVfxCount);
        for (int i = 0; i < n; i++)
        {
            // spread over the body: left to right across the width, bottom to top across the height
            float x = (n == 1 ? 0f : (i / (float)(n - 1) - 0.5f) * 0.36f + Random.Range(-0.05f, 0.05f)) * h;
            float y = Random.Range(0.2f, 0.7f) * h;
            var at = feet + new Vector3(x, y, 0f);
            float size = h * effect.tickVfxSize * Random.Range(0.85f, 1.15f);
            Host.Run(i * 0.07f, () =>
            {
                var go = Spawn(effect.tickVfx, at, size);
                Quiet(go);
                OnHero(go, hero);
                Host.Run(0.45f, () => ParticleFadeOut.Start(go));
            });
        }
    }

    // looping visuals shown at a hero's feet while an effect lasts (e.g. a small fire for a burn)
    static readonly Dictionary<(HeroCombatant, StatusEffectDefinition), GameObject> idleVfx =
        new Dictionary<(HeroCombatant, StatusEffectDefinition), GameObject>();

    /// <summary>Starts the idle look of every effect the hero has, and fades out the ones it no longer has.</summary>
    public static void SyncIdleVfx(HeroCombatant hero, HeroStatusEffects effects)
    {
        if (hero == null) return;
        bool dead = hero.Health != null && hero.Health.IsDead;
        foreach (var key in new List<(HeroCombatant, StatusEffectDefinition)>(idleVfx.Keys))
        {
            if (key.Item1 != hero) continue;
            var go = idleVfx[key];
            if (go != null && !dead && effects != null && effects.Has(key.Item2)) continue;
            if (go != null) ParticleFadeOut.Start(go);
            idleVfx.Remove(key);
        }
        if (dead || effects == null || !hero.isActiveAndEnabled) return;
        foreach (var e in effects.Active)
        {
            var def = e.Definition;
            if (def.idleVfx == null || idleVfx.ContainsKey((hero, def))) continue;
            SkillVfxPlayer.Body(hero, out var feet, out var center, out float h);
            float scale = h * def.idleVfxSize;
            var go = Spawn(def.idleVfx, feet, scale);
            if (go == null) continue;
            Quiet(go);
            OnHero(go, hero);
            var body = hero.Visual != null ? hero.Visual.GetComponent<SpriteRenderer>() : null;
            Widen(go, scale, (body != null ? Mathf.Min(body.bounds.size.x, h * 0.6f) : h * 0.45f) * 0.8f);
            go.AddComponent<FollowFeet>().hero = hero;
            idleVfx[(hero, def)] = go;
        }
    }

    /// <summary>Hides the smoke of a fire effect: in the middle of a fight it only clouds the heroes.</summary>
    static void Quiet(GameObject go)
    {
        if (go == null) return;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            if (ps.name.Contains("Smoke")) ps.gameObject.SetActive(false);
    }

    /// <summary>
    /// Draws an effect right over its hero's own sprite and under any hero standing in front of it
    /// (heroes are 2 sorting orders apart by depth, so +1 sits between them).
    /// </summary>
    internal static void OnHero(GameObject go, HeroCombatant hero)
    {
        if (go == null || hero == null || hero.Visual == null) return;
        var body = hero.Visual.GetComponent<SpriteRenderer>();
        if (body == null) return;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.sortingLayerID = body.sortingLayerID;
            r.sortingOrder = body.sortingOrder + 1;
        }
    }

    /// <summary>Spreads a fire's emission across the given world width (more flames, same flame size).</summary>
    static void Widen(GameObject go, float scale, float worldWidth)
    {
        if (go == null || scale <= 0f) return;
        float radius = worldWidth * 0.5f / scale;
        // a little fire covers ~0.3 of its scale; more flames as the line gets wider (capped)
        float more = Mathf.Clamp(worldWidth / (scale * 0.3f), 1f, 3f);
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>())
        {
            var shape = ps.shape;
            if (!shape.enabled || shape.radius >= radius) continue;
            shape.radius = radius;
            shape.radiusThickness = 1f;                        // fill the whole line, not just its two ends
            // flatten the emitter into a line along the ground: a cone facing the screen spans x and y,
            // a cone turned to face up (x = 270) already spans x and depth only
            bool facesScreen = Mathf.Abs(Mathf.DeltaAngle(ps.transform.localEulerAngles.x, 0f)) < 1f;
            if (facesScreen) shape.scale = new Vector3(1f, 0.04f, 1f);
            var em = ps.emission;
            em.rateOverTimeMultiplier *= more;
        }
    }

    /// <summary>Keeps an effect at a hero's feet while it moves (dashes, knock-backs), and in its draw order.</summary>
    class FollowFeet : MonoBehaviour
    {
        public HeroCombatant hero;
        void LateUpdate()
        {
            if (hero == null || !hero.isActiveAndEnabled) { if (GetComponent<ParticleFadeOut>() == null) ParticleFadeOut.Start(gameObject); return; }
            SkillVfxPlayer.Body(hero, out var feet, out var center, out float h);
            transform.position = new Vector3(feet.x, feet.y, 0f);
            OnHero(gameObject, hero);   // follows the hero's order (it is raised while it dashes in to attack)
        }
    }

    /// <summary>Seconds until the first raindrops reach the heroes (the skill's hits and buffs wait for them).</summary>
    public static float FieldRainLead()
    {
        var lib = BattleFxLibrary.Instance;
        var cam = Camera.main;
        if (BattleVisuals.Quiet || lib == null || lib.fieldRain == null || cam == null) return 0f;
        var heroes = Object.FindObjectsByType<HeroCombatant>(FindObjectsSortMode.None).Where(h => h.isActiveAndEnabled && !h.Health.IsDead).ToList();
        if (heroes.Count == 0) return 0f;
        SkillVfxPlayer.Body(heroes[0], out _, out _, out float heroHeight);
        float top = cam.transform.position.y + (cam.orthographic ? cam.orthographicSize : 5f) + heroHeight * 0.1f;
        float middle = heroes.Average(h => SkillVfxPlayer.BoundsOf(h).center.y);
        float s = heroHeight * lib.fieldRainSize, speed = 0f;
        foreach (var ps in lib.fieldRain.GetComponentsInChildren<ParticleSystem>(true)) speed = Mathf.Max(speed, ps.main.startSpeed.constantMax);
        speed *= s * Mathf.Abs(lib.fieldRain.transform.localScale.y);   // world speed: the prefab's own scale times ours (measured 16 units/s)
        // the first drops get there after the fall time; the heavy part of the shower (drops keep starting for 0.4 s) ~0.25 s later
        return speed <= 0f ? 0f : (top - middle) / speed + 0.25f;
    }

    /// <summary>Rain over the whole battlefield: falls from the top of the screen across its full width, on both teams.</summary>
    public static void FieldRain()
    {
        if (BattleVisuals.Quiet) return;
        var lib = BattleFxLibrary.Instance;
        var cam = Camera.main;
        if (lib == null || lib.fieldRain == null || cam == null) return;
        var heroes = Object.FindObjectsByType<HeroCombatant>(FindObjectsSortMode.None).Where(h => h.isActiveAndEnabled && !h.Health.IsDead).ToList();
        if (heroes.Count == 0) return;
        SkillVfxPlayer.Body(heroes[0], out _, out _, out float heroHeight);
        float ground = heroes.Min(h => SkillVfxPlayer.BoundsOf(h).min.y);
        // the screen's edges in the world
        float halfH = cam.orthographic ? cam.orthographicSize : 5f, halfW = halfH * cam.aspect;
        var cp = cam.transform.position;
        float top = cp.y + halfH, left = cp.x - halfW, right = cp.x + halfW;
        // normal-size rain patches laid side by side over the full width (one scaled-up rain has huge drops)
        float s = heroHeight * lib.fieldRainSize, step = s * 3.5f;
        int n = Mathf.Max(1, Mathf.CeilToInt((right - left) / step) + 1);
        for (int i = 0; i < n; i++)
        {
            var go = Spawn(lib.fieldRain, new Vector3(left + i * step, top + heroHeight * 0.1f, 0f), s, BaseOrder + 3);
            if (go == null) continue;
            // a short, heavy shower: denser drops, emitting for 0.4 s; each drop lives long enough to reach the ground
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = false;
                main.duration = 0.4f;
                main.prewarm = false;
                float speed = Mathf.Max(0.01f, main.startSpeed.constantMax * Mathf.Abs(go.transform.lossyScale.y));   // world speed
                float fall = (top - ground) / speed;
                if (fall > main.startLifetime.constantMax) main.startLifetime = fall * 1.05f;
                var em = ps.emission;
                em.rateOverTimeMultiplier *= 2.5f;
                ps.Play(false);
            }
        }
    }

    /// <summary>A debuff was removed: soft sparkles over the hero's body.</summary>
    public static bool Cleanse(HeroCombatant hero)
    {
        if (BattleVisuals.Quiet) return true;
        var lib = BattleFxLibrary.Instance;
        if (lib == null || hero == null || lib.cleanse == null) return false;
        var b = SkillVfxPlayer.BoundsOf(hero);
        OnHero(Spawn(lib.cleanse, b.center, b.size.y * lib.cleanseSize, BaseOrder + 2), hero);
        return true;
    }

    public static void Heal(HeroCombatant hero)
    {
        if (BattleVisuals.Quiet) return;
        var lib = BattleFxLibrary.Instance;
        if (lib == null || hero == null) return;
        SkillVfxPlayer.Body(hero, out var feet, out var center, out float h);
        OnHero(Spawn(lib.heal, feet + Vector3.up * h * 0.05f, h * lib.healSize), hero);   // over this hero, behind heroes in front
    }

    /// <summary>Ground slam under a shockwave as it launches.</summary>
    public static void Slam(Vector3 feet, float size, Color? tint = null)
    {
        if (BattleVisuals.Quiet) return;
        var lib = BattleFxLibrary.Instance;
        if (lib == null) return;
        Spawn(lib.shockwaveSlam, feet, size * lib.slamSize, BaseOrder - 6, tint);
        BattleSfx.Play(lib.shockwaveSound);
    }

    /// <summary>Confetti and fireworks over the winners.</summary>
    public static void Victory(IEnumerable<HeroCombatant> winners)
    {
        if (BattleVisuals.Quiet) return;
        var lib = BattleFxLibrary.Instance;
        if (lib == null) return;
        var spots = new List<Vector3>();
        float h = 2f;
        foreach (var w in winners)
        {
            if (w == null || w.Health.IsDead) continue;
            w.Celebrate();   // victory pose (heroes with the art)
            SkillVfxPlayer.Body(w, out var feet, out var center, out h);
            spots.Add(center);
            Spawn(lib.victoryConfetti, feet + Vector3.up * h * 0.2f, h * lib.confettiSize);
        }
        if (spots.Count == 0) return;
        for (int i = 0; i < lib.fireworkCount; i++)
        {
            var s = spots[i % spots.Count];
            var pos = s + new Vector3(Random.Range(-0.6f, 0.6f) * h, Random.Range(0.6f, 1.1f) * h, 0f);
            Host.Run(i * 0.35f, () => Spawn(lib.victoryFirework, pos, h * lib.fireworkSize, BaseOrder - 4));
        }
        BattleSfx.Play(lib.victorySound, 1f, 0f);
    }

    // ================= spawning =================

    /// <summary>
    /// Instantiates an effect prefab at pos, uniformly scaled, drawn at the given sorting order (the prefab's own
    /// orders are kept relative to it). Optional tint multiplies the particles' start color. Destroys itself when done.
    /// </summary>
    public static GameObject Spawn(GameObject prefab, Vector3 pos, float scale, int order = BaseOrder, Color? tint = null)
    {
        if (prefab == null) return null;
        Configure();
        pos.z = 0f;
        var go = Object.Instantiate(prefab, pos, prefab.transform.rotation);
        go.transform.localScale = prefab.transform.localScale * scale;

        float life = 0f;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;   // follow the root's scale
            if (tint.HasValue)
            {
                var c = main.startColor;
                c.colorMin *= tint.Value; c.colorMax *= tint.Value; c.color *= tint.Value;
                main.startColor = c;
            }
            float l = main.duration + main.startLifetime.constantMax + main.startDelay.constantMax;
            if (!main.loop && l > life) life = l;
        }
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sortingOrder += order;
        if (life > 0f) BattleVisuals.BusyFor(life);   // one-shot bursts count as playing (loops, e.g. a burning fire, don't)

        // Cartoon FX clean themselves up; anything else is removed once its particles are done
        if (go.GetComponent<CFXR_Effect>() == null) Object.Destroy(go, life > 0f ? life + 0.1f : 3f);
        return go;
    }

    /// <summary>If the effect loops, stops it after the given seconds (its particles fade out).</summary>
    public static void EndLoopsAfter(GameObject go, float seconds)
    {
        if (go == null) return;
        bool loops = false;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) loops |= ps.main.loop;
        if (loops) Host.Run(seconds, () => ParticleFadeOut.Start(go));
    }

    static void Configure()
    {
        if (configured) return;
        configured = true;
        // the battle has its own camera shake; 3D point lights do nothing under the 2D renderer
        CFXR_Effect.GlobalDisableCameraShake = true;
        CFXR_Effect.GlobalDisableLights = true;
    }

    /// <summary>Tiny scene object that runs delayed spawns.</summary>
    class Host : MonoBehaviour
    {
        static Host instance;

        public static void Run(float delay, System.Action action)
        {
            if (delay <= 0f) { action(); return; }
            if (instance == null) instance = new GameObject("BattleFx").AddComponent<Host>();
            instance.StartCoroutine(instance.After(delay, action));
        }

        System.Collections.IEnumerator After(float delay, System.Action action)
        {
            yield return new WaitForSeconds(delay);
            action();
        }
    }

#if UNITY_EDITOR
    [UnityEditor.InitializeOnEnterPlayMode]
    static void ResetStatics() => configured = false;
#endif
}
