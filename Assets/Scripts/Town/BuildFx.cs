using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rebuild / upgrade effect on a town building (design board "RebuildVfx" / "UpgradeVfx").
/// While it builds: the building shakes, a hammer knocks on it with gold hit-stars, dust puffs and bricks fly.
/// When it finishes (Finish): white flash, a gold ring on the ground, a squash-and-stretch bounce and a sparkle burst.
/// World-space sprites under the building, so they pan and zoom with the town camera.
/// </summary>
[RequireComponent(typeof(TownBuilding))]
public class BuildFx : MonoBehaviour
{
    TownBuilding building;
    SpriteRenderer sr;
    Transform hammer;
    SpriteRenderer hit;
    Vector3 basePos;
    float w, h, nextPuff, nextBrick, swing;
    Vector2 c;   // centre of the art: the sprites' pivots sit at their base
    bool wasWorking;

    class Bit { public SpriteRenderer r; public Vector2 v; public float age, life, spin, grow, startSize; public Color color; public bool gravity; }
    readonly List<Bit> bits = new List<Bit>();
    readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();

    static readonly Color Gold = new Color(1f, 0.84f, 0.29f), Dust = new Color(0.93f, 0.87f, 0.76f);
    static readonly Color Brick = new Color(0.77f, 0.4f, 0.25f), Sand = new Color(0.85f, 0.7f, 0.48f);

    void Awake()
    {
        building = GetComponent<TownBuilding>();
        sr = GetComponent<SpriteRenderer>();
        basePos = transform.localPosition;
    }

    /// <summary>Size of the building art in its own (unscaled) units: the effect is laid out in those.</summary>
    void Measure()
    {
        var b = sr != null && sr.sprite != null ? sr.sprite.bounds.size : Vector3.one;
        w = b.x; h = b.y;
        c = sr != null && sr.sprite != null ? (Vector2)sr.sprite.bounds.center : Vector2.zero;
    }

    void Update()
    {
        var pb = PlayerBuildings.Current;
        bool working = pb.IsBuilding(building.id);
        if (working != wasWorking) { Measure(); SetHammer(working); wasWorking = working; }

        // shake while worked on
        transform.localPosition = working ? basePos + new Vector3(Mathf.Sin(Time.unscaledTime * 55f) * w * 0.004f, 0f, 0f) : basePos;

        if (working)
        {
            // hammer: swing down fast, lift slower; a hit-star flashes at each knock
            swing += Time.unscaledDeltaTime / 0.5f;
            float s = swing % 1f;
            float ang = s < 0.45f ? Mathf.Lerp(20f, -30f, Ease(s / 0.45f)) : s < 0.55f ? -30f : Mathf.Lerp(-30f, 20f, (s - 0.55f) / 0.45f);   // raised → knock
            hammer.localRotation = Quaternion.Euler(0f, 0f, ang);
            float k = s < 0.45f ? 0f : Mathf.Clamp01(1f - (s - 0.45f) / 0.25f);
            hit.color = new Color(1f, 0.95f, 0.6f, k);
            hit.transform.localScale = Vector3.one * Size(hit.sprite, w * (0.12f + 0.05f * (1f - k)));

            if (Time.unscaledTime >= nextPuff)
            {
                nextPuff = Time.unscaledTime + 0.3f;
                Spawn(SummonArt.Circle, Dust, new Vector2(Random.Range(-0.25f, 0.25f) * w, -0.3f * h), new Vector2(Random.Range(-0.08f, 0.08f) * w, 0.15f * h),
                      w * 0.12f, 1.1f, 1.6f, 0f, false, 0.8f);
            }
            if (Time.unscaledTime >= nextBrick)
            {
                nextBrick = Time.unscaledTime + 0.3f;
                Spawn(SummonArt.SoftPill, Random.value < 0.5f ? Brick : Sand, new Vector2(-0.12f * w, -0.05f * h),
                      new Vector2(Random.Range(-0.35f, 0.35f) * w, Random.Range(0.35f, 0.55f) * h), w * 0.035f, 0.9f, 0f, Random.Range(-400f, 400f), true, 1f);
            }
        }
        Animate();
    }

    /// <summary>The build is done: flash, ring, bounce and sparkles.</summary>
    public void Finish()
    {
        Measure();
        building.Celebrate();
        Spawn(SummonArt.Glow, Color.white, new Vector2(0f, 0f), Vector2.zero, w * 0.9f, 0.55f, 0.6f, 0f, false, 1f);
        Spawn(SummonArt.Ring, Gold, new Vector2(0f, -0.32f * h), Vector2.zero, w * 0.4f, 0.7f, 1.6f, 0f, false, 0.9f, squashY: 0.42f);
        for (int i = 0; i < 9; i++)
        {
            float a = Random.Range(20f, 160f) * Mathf.Deg2Rad;
            Spawn(SummonArt.Sparkle, i % 2 == 0 ? Gold : Color.white, new Vector2(0f, 0f),
                  new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(0.4f, 0.75f) * w, w * Random.Range(0.06f, 0.1f), 0.8f, 0f, 180f, false, 1f);
        }
    }

    // ---------------------------------------------------------------- parts

    void SetHammer(bool on)
    {
        if (on && hammer == null)
        {
            hammer = new GameObject("Hammer").transform;
            hammer.SetParent(transform, false);
            hammer.localPosition = c + new Vector2(-0.3f * w, -0.02f * h);   // the grip, left of the middle (the level plaque is on the right)
            var art = Part(hammer, Resources.Load<Sprite>("Fx/Hammer"), Color.white, 4);   // pivot on the grip (import settings)
            art.transform.localScale = Vector3.one * Size(art.sprite, 0.28f * w);
            hit = Part(transform, SummonArt.Sparkle, Color.clear, 5);
            hit.transform.localPosition = c + new Vector2(-0.1f * w, -0.06f * h);
        }
        if (hammer != null) hammer.gameObject.SetActive(on);
        if (hit != null) hit.gameObject.SetActive(on);
    }

    SpriteRenderer Part(Transform parent, Sprite s, Color c, int order)
    {
        var r = new GameObject(s != null ? s.name : "Part").AddComponent<SpriteRenderer>();
        r.transform.SetParent(parent, false);
        r.sprite = s;
        r.color = c;
        r.sortingLayerID = sr.sortingLayerID;
        r.sortingOrder = sr.sortingOrder + order;
        return r;
    }

    static float Size(Sprite s, float width) => s == null ? 1f : width / Mathf.Max(0.0001f, s.bounds.size.x);
    static float Ease(float t) => t * t;

    void Spawn(Sprite s, Color c, Vector2 pos, Vector2 vel, float size, float life, float grow, float spin, bool gravity, float alpha, float squashY = 1f)
    {
        var r = pool.Count > 0 ? pool.Pop() : Part(transform, s, c, 6);
        r.gameObject.SetActive(true);
        r.sprite = s;
        r.transform.localPosition = this.c + pos;   // the field, not the colour parameter
        r.transform.localRotation = Quaternion.identity;
        c.a = alpha;
        r.color = c;
        float k = Size(s, size);
        r.transform.localScale = new Vector3(k, k * squashY, 1f);
        bits.Add(new Bit { r = r, v = vel, life = life, grow = grow, spin = spin, color = c, gravity = gravity, startSize = k });
    }

    void Animate()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            var b = bits[i];
            b.age += dt;
            float t = b.age / b.life;
            if (t >= 1f) { b.r.gameObject.SetActive(false); pool.Push(b.r); bits.RemoveAt(i); continue; }
            if (b.gravity) b.v.y -= h * 2.2f * dt;
            b.r.transform.localPosition += (Vector3)(b.v * dt);
            b.r.transform.Rotate(0f, 0f, b.spin * dt);
            var sc = b.r.transform.localScale;
            float k = b.startSize * (1f + b.grow * t);
            b.r.transform.localScale = new Vector3(k, k * (sc.y / Mathf.Max(0.0001f, sc.x)), 1f);
            var c = b.color; c.a *= 1f - t * t;
            b.r.color = c;
        }
    }
}
