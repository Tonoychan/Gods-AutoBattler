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
        var lib = BattleFxLibrary.Instance;
        if (lib == null || hero == null) return;
        SkillVfxPlayer.Body(hero, out var feet, out var center, out float h);

        if (r.dodged)
        {
            Spawn(lib.dodge, center + Vector3.up * h * 0.1f, h * lib.hitSize);
            BattleSfx.Play(lib.dodgeSound, 0.8f);
            return;
        }
        if (r.sourceEffect != null)
        {
            Spawn(lib.effectTick, center, h * lib.hitSize * 0.8f, tint: r.sourceEffect.color);
            return;
        }
        // a little off-center toward the hit side reads better than dead center
        Vector3 at = center + new Vector3(Random.Range(-0.08f, 0.08f) * h, Random.Range(0f, 0.12f) * h, 0f);
        if (r.absorbed > 0 && r.absorbed >= r.amount)
        {
            Spawn(lib.shieldHit, at, h * lib.hitSize, tint: SkillVfxPlayer.ShieldColor);
            BattleSfx.Play(lib.magicalHitSound, 0.7f);
            return;
        }

        bool magic = r.type == DamageType.Magical;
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

    public static void Death(HeroCombatant hero)
    {
        var lib = BattleFxLibrary.Instance;
        if (lib == null || hero == null) return;
        SkillVfxPlayer.Body(hero, out var feet, out var center, out float h);
        Spawn(lib.death, center, h * lib.deathSize);
        BattleSfx.Play(lib.deathSound);
    }

    public static void Vanish(HeroCombatant unit)
    {
        var lib = BattleFxLibrary.Instance;
        if (lib == null || unit == null) return;
        SkillVfxPlayer.Body(unit, out var feet, out var center, out float h);
        Spawn(lib.summonVanish, center, h * lib.vanishSize);
    }

    /// <summary>Extra sparkles for a heal (the glow and the sound come from SkillVfxPlayer).</summary>
    /// <summary>A status effect's own burst (e.g. poison cloud) on the hero it was put on.</summary>
    public static void EffectApplied(HeroCombatant hero, StatusEffectDefinition effect)
    {
        if (hero == null || effect == null || effect.applyVfx == null || !hero.isActiveAndEnabled) return;
        SkillVfxPlayer.Body(hero, out var feet, out var center, out float h);
        Spawn(effect.applyVfx, center, h * effect.applyVfxSize);
    }

    public static void Heal(HeroCombatant hero)
    {
        var lib = BattleFxLibrary.Instance;
        if (lib == null || hero == null) return;
        SkillVfxPlayer.Body(hero, out var feet, out var center, out float h);
        Spawn(lib.heal, feet + Vector3.up * h * 0.05f, h * lib.healSize);
    }

    /// <summary>Ground slam under a shockwave as it launches.</summary>
    public static void Slam(Vector3 feet, float size)
    {
        var lib = BattleFxLibrary.Instance;
        if (lib == null) return;
        Spawn(lib.shockwaveSlam, feet, size * lib.slamSize, BaseOrder - 6);
        BattleSfx.Play(lib.shockwaveSound);
    }

    /// <summary>Confetti and fireworks over the winners.</summary>
    public static void Victory(IEnumerable<HeroCombatant> winners)
    {
        var lib = BattleFxLibrary.Instance;
        if (lib == null) return;
        var spots = new List<Vector3>();
        float h = 2f;
        foreach (var w in winners)
        {
            if (w == null || w.Health.IsDead) continue;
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

        // Cartoon FX clean themselves up; anything else is removed once its particles are done
        if (go.GetComponent<CFXR_Effect>() == null) Object.Destroy(go, life > 0f ? life + 0.1f : 3f);
        return go;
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
