using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A meteor falls on each target (built in code). A shadow grows at the target's feet while a molten rock
/// streaks down at a slant from above the caster's side, trailing fire and smoke. When it lands (the hit time):
/// a white-hot flash, a shockwave ring on the ground, embers fly, the camera shakes and the skill's impact prefab
/// (e.g. a fire explosion) bursts on the target.
/// </summary>
public class MeteorFall : MonoBehaviour
{
    public const float Fall = 0.6f;          // seconds from appearing to landing (the skill's lead time)
    const float After = 0.9f;                // the trail, ring and embers fade out after the hit

    static Sprite rockSprite, puffSprite;
    // the user's meteor art (Resources/Meteor/Meteor.png: the rock at the bottom, its flame tail pointing up); null = the code-drawn rock
    static Sprite art;
    static bool artLooked;
    static Material mat;
    static readonly Color Hot = new Color(1f, 0.85f, 0.4f);
    static readonly Color Fire = new Color(1f, 0.45f, 0.12f);
    static readonly Color Ember = new Color(1f, 0.3f, 0.08f);
    static readonly Color Smoke = new Color(0.22f, 0.17f, 0.15f);

    class Puff
    {
        public SpriteRenderer r;
        public Vector3 pos, vel;
        public float size, age, life, grow, spin;
        public Color color;
        public bool smoke;
    }

    readonly List<Puff> puffs = new List<Puff>();
    SpriteRenderer rock, halo, core, shadow, flash, ring;
    SkillVfx vfx;
    HeroCombatant target;
    Vector3 from, land, feet;
    float age, hitAt, h, spawnAcc;
    int frontOrder, groundOrder, layer;
    bool landed;

    public static void Play(HeroCombatant caster, IReadOnlyList<HeroCombatant> targets, SkillVfx vfx, float hitAt)
    {
        if (targets == null) return;
        foreach (var t in targets) if (t != null) Spawn(caster, t, vfx, hitAt);
    }

    static void Spawn(HeroCombatant caster, HeroCombatant t, SkillVfx vfx, float hitAt)
    {
        Build();
        var m = new GameObject("SkillVFX_Meteor").AddComponent<MeteorFall>();
        m.vfx = vfx;
        m.target = t;
        m.hitAt = Mathf.Max(0.15f, hitAt);
        SkillVfxPlayer.Body(t, out m.feet, out var center, out float th);
        m.h = th * Mathf.Max(0.5f, vfx != null ? vfx.size : 1f);
        m.land = Vector3.Lerp(m.feet, center, 0.35f);
        // it comes in from above, slanting down from the caster's side
        float side = caster != null && caster.transform.position.x < t.transform.position.x ? -1f : 1f;
        m.from = m.land + new Vector3(side * m.h * 2.2f, m.h * 3.6f, 0f);

        var body = t.Visual != null ? t.Visual.GetComponent<SpriteRenderer>() : null;
        m.layer = body != null ? body.sortingLayerID : 0;
        m.frontOrder = (body != null ? body.sortingOrder : 0) + 6;
        m.groundOrder = (body != null ? body.sortingOrder : 0) - 1;
        m.Setup();
    }

    void Setup()
    {
        shadow = Part(puffSprite, mat, groundOrder);
        halo = Part(SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, frontOrder);
        rock = Part(art != null ? art : rockSprite, mat, frontOrder + 1);
        core = Part(SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, frontOrder + 2);
        flash = Part(SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, frontOrder + 3);
        ring = Part(SkillVfxPlayer.RingSprite, SkillVfxPlayer.RingMat, groundOrder);
        flash.enabled = ring.enabled = false;
    }

    SpriteRenderer Part(Sprite s, Material m, int order)
    {
        var g = new GameObject(s.name);
        g.transform.SetParent(transform, false);
        var r = g.AddComponent<SpriteRenderer>();
        r.sprite = s; r.sharedMaterial = m;
        r.sortingLayerID = layer; r.sortingOrder = order;
        return r;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (landed && age >= hitAt + After && puffs.Count == 0) { Destroy(gameObject); return; }

        float k = Mathf.Clamp01(age / hitAt);
        if (!landed)
        {
            // accelerates as it falls
            float e = k * k * (0.4f + 0.6f * k) / 1f;
            Vector3 pos = Vector3.Lerp(from, land, e);
            Vector3 dir = (land - from).normalized;
            float size = h * 0.34f;
            float pulse = 1f + 0.1f * Mathf.Sin(age * 50f);

            rock.transform.position = pos;
            if (art != null)
            {
                // the painted meteor: its tail points back along the fall, no tint
                rock.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg - 90f);
                rock.transform.localScale = Vector3.one * size * 3.6f / Mathf.Max(0.01f, art.bounds.size.y);   // the rock is ~1/4 of the picture: about the old rock's size
                rock.color = Color.white;
            }
            else
            {
                rock.transform.rotation = Quaternion.Euler(0f, 0f, age * 420f);
                rock.transform.localScale = Vector3.one * size;
                rock.color = Color.Lerp(new Color(0.55f, 0.3f, 0.2f), new Color(1f, 0.6f, 0.35f), k);
            }
            halo.transform.position = pos - dir * size * 0.15f;
            halo.transform.localScale = new Vector3(size * 2.6f, size * 2.6f, 1f) * pulse;
            halo.color = new Color(Fire.r, Fire.g, Fire.b, 0.85f * Mathf.Clamp01(age / 0.1f));
            core.transform.position = pos + dir * size * 0.1f;
            core.transform.localScale = Vector3.one * size * 1.1f * pulse;
            core.color = new Color(Hot.r, Hot.g, Hot.b, 0.7f * Mathf.Clamp01(age / 0.1f));

            // a fire and smoke trail behind it
            spawnAcc += Time.deltaTime * 90f;
            while (spawnAcc >= 1f)
            {
                spawnAcc -= 1f;
                bool smoke = Random.value < 0.3f;
                var perp = new Vector3(-dir.y, dir.x, 0f);
                puffs.Add(new Puff
                {
                    r = Part(smoke ? puffSprite : SkillVfxPlayer.GlowSprite, smoke ? mat : SkillVfxPlayer.GlowMat,
                             smoke ? frontOrder - 1 : frontOrder),
                    pos = pos - dir * size * 0.35f + perp * Random.Range(-0.3f, 0.3f) * size,
                    vel = -dir * h * Random.Range(0.3f, 0.9f) + perp * Random.Range(-0.3f, 0.3f) * h,
                    size = size * (smoke ? Random.Range(0.9f, 1.4f) : Random.Range(0.9f, 1.5f)),
                    life = smoke ? Random.Range(0.45f, 0.7f) : Random.Range(0.18f, 0.32f),
                    grow = smoke ? 1.6f : -0.6f,
                    spin = Random.Range(-90f, 90f),
                    color = smoke ? Smoke : (Random.value < 0.5f ? Hot : Fire),
                    smoke = smoke,
                });
            }

            // the shadow at the feet darkens and grows as it comes
            shadow.transform.position = feet;
            shadow.transform.localScale = new Vector3(h * Mathf.Lerp(0.15f, 0.7f, e), h * Mathf.Lerp(0.05f, 0.2f, e), 1f);
            shadow.color = new Color(0f, 0f, 0f, 0.55f * e);

            if (age >= hitAt) Land();
        }
        else
        {
            float t = age - hitAt;
            float f = Mathf.Clamp01(t / 0.25f);
            flash.transform.position = land;
            flash.transform.localScale = Vector3.one * h * Mathf.Lerp(1.2f, 2.2f, f);
            flash.color = new Color(1f, 0.92f, 0.7f, 0.9f * (1f - f));
            float rk = Mathf.Clamp01(t / 0.45f);
            ring.transform.position = feet;
            ring.transform.localScale = new Vector3(h * Mathf.Lerp(0.3f, 1.9f, rk), h * Mathf.Lerp(0.1f, 0.6f, rk), 1f);
            ring.color = new Color(Fire.r, Fire.g, Fire.b, 0.9f * (1f - rk));
            float sk = Mathf.Clamp01(t / 0.6f);
            shadow.transform.localScale = new Vector3(h * 0.8f, h * 0.23f, 1f);
            shadow.color = new Color(0.08f, 0.04f, 0.02f, 0.55f * (1f - sk));   // a scorch that fades
        }

        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            var p = puffs[i];
            p.age += Time.deltaTime;
            if (p.age >= p.life) { Destroy(p.r.gameObject); puffs.RemoveAt(i); continue; }
            float pk = p.age / p.life;
            p.pos += p.vel * Time.deltaTime;
            if (!p.smoke && p.grow == 0f) p.vel += Vector3.down * h * 4f * Time.deltaTime;   // embers fall
            p.vel *= 1f - Time.deltaTime * 1.5f;
            p.r.transform.position = p.pos;
            p.r.transform.rotation = Quaternion.Euler(0f, 0f, p.spin * p.age);
            p.r.transform.localScale = Vector3.one * p.size * Mathf.Max(0.05f, 1f + p.grow * pk);
            var c = p.smoke ? p.color : Color.Lerp(p.color, Ember, pk);
            c.a = (p.smoke ? 0.55f : 1f) * (1f - pk) * Mathf.Clamp01(p.age / 0.04f);
            p.r.color = c;
        }
    }

    void Land()
    {
        landed = true;
        rock.enabled = halo.enabled = core.enabled = false;
        flash.enabled = ring.enabled = true;
        SkillVfxPlayer.ShakeCamera(0.3f, h * 0.06f);
        BattleSfx.Play(BattleFxLibrary.Instance != null ? BattleFxLibrary.Instance.shockwaveSound : null, 0.9f);
        // embers burst out and fall, smoke billows
        for (int i = 0; i < 16; i++)
        {
            float a = Random.Range(15f, 165f) * Mathf.Deg2Rad;
            puffs.Add(new Puff
            {
                r = Part(SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, frontOrder),
                pos = land,
                vel = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * h * Random.Range(1.2f, 2.6f),
                size = h * Random.Range(0.06f, 0.12f), life = Random.Range(0.4f, 0.7f), grow = 0f,
                color = Random.value < 0.5f ? Hot : Fire,
            });
        }
        for (int i = 0; i < 6; i++)
            puffs.Add(new Puff
            {
                r = Part(puffSprite, mat, frontOrder - 1), smoke = true,
                pos = feet + new Vector3(Random.Range(-0.3f, 0.3f) * h, Random.Range(0f, 0.2f) * h, 0f),
                vel = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.2f, 0.5f), 0f) * h,
                size = h * Random.Range(0.3f, 0.45f), life = Random.Range(0.6f, 0.9f), grow = 1f,
                spin = Random.Range(-60f, 60f), color = Smoke,
            });
        if (target != null)
        {
            SkillVfxPlayer.ImpactOn(vfx, target);
            // the ground splits under it (look only; user, 2026-12-31): the cracks, rocks and dust, without a second burst
            EarthShatter.Play(null, new[] { target }, new SkillVfx { size = vfx != null ? vfx.size : 1f }, 0.02f);
        }
    }

    // ---------------------------------------------------------------- sprites

    static void Build()
    {
        SkillVfxPlayer.BuildAssets();
        if (!artLooked) { artLooked = true; art = Resources.Load<Sprite>("Meteor/Meteor"); }
        if (mat != null) return;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        mat = new Material(shader) { name = "MeteorFall" };

        // the meteor: a lumpy rock with glowing molten cracks, lit from the top left
        rockSprite = Make("MeteorRock", 64, 64, (u, v) =>
        {
            float ang = Mathf.Atan2(v, u);
            float r = 0.8f + 0.1f * Mathf.Sin(ang * 3f + 0.4f) + 0.06f * Mathf.Sin(ang * 7f + 1.3f);
            float d = Mathf.Sqrt(u * u + v * v);
            if (d > r) return Color.clear;
            float light = Mathf.Clamp01(0.55f + 0.45f * (-u * 0.6f + v * 0.8f) / r);
            float crack = Mathf.Abs(Mathf.Sin(u * 9f + Mathf.Sin(v * 7f) * 1.4f)) * Mathf.Abs(Mathf.Sin(v * 8f - u * 3f));
            var baseC = new Color(0.32f, 0.2f, 0.16f) * (0.5f + light);
            var c = crack < 0.12f ? new Color(1f, 0.75f, 0.3f) : baseC;
            if (d > r - 0.1f) c *= 0.7f;
            c.a = 1f;
            return c;
        });
        // a puff: a soft round cloud (smoke, shadow)
        puffSprite = Make("MeteorPuff", 64, 64, (u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            return new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), 1.5f));
        });
    }

    static Sprite Make(string name, int w, int hgt, System.Func<float, float, Color> f)
    {
        var tex = new Texture2D(w, hgt, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
        var px = new Color[w * hgt];
        for (int y = 0; y < hgt; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = f((x + 0.5f) / w * 2f - 1f, (y + 0.5f) / hgt * 2f - 1f);
        tex.SetPixels(px);
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, w, hgt), new Vector2(0.5f, 0.5f), w);   // 1 unit wide
        s.name = name;
        return s;
    }
}
