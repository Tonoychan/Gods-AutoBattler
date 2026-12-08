using UnityEngine;
using UnityEngine.UI;

/// <summary>Which portal effect a banner shows over the altar.</summary>
public enum PortalStyle { Vortex, Lotus }

/// <summary>
/// The summon portal over the altar: closed it is a faint glow, Open() grows it, Burst() flares it when a summon
/// starts (and for each whole hero / skill revealed). Sized as a fraction of its parent's height.
/// </summary>
public abstract class PortalFx : MonoBehaviour
{
    [Tooltip("Portal diameter as a fraction of the parent's height (0: keep the built size).")]
    public float heightOfParent;

    public abstract bool IsOpen { get; }
    public abstract void Open();
    public abstract void Close();
    public abstract void Burst();

    public static PortalFx Create(PortalStyle style, RectTransform parent) => style switch
    {
        PortalStyle.Vortex => SummonPortal.Create(parent),
        _ => LotusPortal.Create(parent),
    };

    /// <summary>Scales the portal so its built size matches heightOfParent of the parent's height.</summary>
    protected void FitToParent(float baseSize)
    {
        var rt = (RectTransform)transform;
        if (heightOfParent > 0f && rt.parent is RectTransform parent && parent.rect.height > 1f)
            rt.localScale = Vector3.one * (parent.rect.height * heightOfParent / baseSize);
    }

    protected static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return x <= 0f ? 0f : 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    protected static float EaseOut(float x) => 1f - Mathf.Pow(1f - Mathf.Clamp01(x), 3f);
}

/// <summary>
/// Portal option B, "Lotus Bloom": a glowing pink-and-gold lotus that slowly turns and breathes over the altar,
/// with petals drifting up. Burst: the lotus blooms open in a golden flash, a ring of light rolls out and petals
/// scatter. Built from UI images drawn in code (no art files).
/// </summary>
public class LotusPortal : PortalFx
{
    const float BaseSize = 450f;
    const int Outer = 8, Inner = 8, Floaters = 14, Flyers = 24;

    RectTransform lotus, outerRing, innerRing, core, glow, bloom, wave;
    Image glowImg, floorImg, coreImg, haloImg, bloomImg, waveImg;
    readonly Image[] outerImgs = new Image[Outer], innerImgs = new Image[Inner];
    readonly RectTransform[] floaters = new RectTransform[Floaters], flyers = new RectTransform[Flyers];
    readonly Image[] floaterImgs = new Image[Floaters], flyerImgs = new Image[Flyers];
    readonly float[] floaterSeed = new float[Floaters];
    readonly Vector2[] flyerDir = new Vector2[Flyers];
    readonly float[] flyerSpeed = new float[Flyers];
    float open, openTarget, burst, burstAge = 99f;

    public override bool IsOpen => openTarget > 0f;
    public override void Open() => openTarget = 1f;
    public override void Close() => openTarget = 0f;
    public override void Burst() { burst = 1f; burstAge = 0f; }

    public static LotusPortal Create(RectTransform parent)
    {
        var rt = UiKit.Make("LotusPortal", parent);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(BaseSize, BaseSize);
        var p = rt.gameObject.AddComponent<LotusPortal>();
        p.Build(rt);
        return p;
    }

    void Build(RectTransform rt)
    {
        const float s = BaseSize;
        glowImg = SummonArt.Deco(rt, "Glow", SummonArt.Glow, Color.clear, Vector2.one * s * 2f, Vector2.zero);
        glow = glowImg.rectTransform;
        floorImg = SummonArt.Deco(rt, "Floor", SummonArt.Glow, Color.clear, new Vector2(s * 1.4f, s * 0.25f), new Vector2(0f, -s * 0.62f));

        lotus = UiKit.Make("Lotus", rt);
        lotus.anchorMin = lotus.anchorMax = new Vector2(0.5f, 0.5f);
        lotus.sizeDelta = Vector2.zero;
        haloImg = SummonArt.Deco(lotus, "Halo", SummonArt.Glow, Color.clear, Vector2.one * s * 1.25f, Vector2.zero);
        outerRing = Ring(lotus, "Outer");
        innerRing = Ring(lotus, "Inner");
        for (int i = 0; i < Outer; i++) outerImgs[i] = Petal(outerRing, PetalPink, new Vector2(120f, 225f), i * 45f);
        for (int i = 0; i < Inner; i++) innerImgs[i] = Petal(innerRing, PetalGold, new Vector2(84f, 155f), i * 45f + 22.5f);
        coreImg = SummonArt.Deco(lotus, "Core", SummonArt.Glow, Color.white, Vector2.one * s * 0.5f, Vector2.zero);
        core = coreImg.rectTransform;

        for (int i = 0; i < Floaters; i++)
        {
            floaterImgs[i] = SummonArt.Deco(rt, "Floater", i % 2 == 0 ? PetalPink : PetalGold, Color.clear, new Vector2(16f, 26f), Vector2.zero);
            floaters[i] = floaterImgs[i].rectTransform;
            floaterSeed[i] = Random.value;
        }

        // the burst: a bright bloom, a ring of light and petals flung out
        bloomImg = SummonArt.Deco(rt, "Bloom", SummonArt.Glow, Color.clear, Vector2.one * s * 0.9f, Vector2.zero);
        bloom = bloomImg.rectTransform;
        waveImg = SummonArt.Deco(rt, "Wave", SummonArt.Ring, Color.clear, Vector2.one * s * 0.85f, Vector2.zero);
        wave = waveImg.rectTransform;
        for (int i = 0; i < Flyers; i++)
        {
            flyerImgs[i] = SummonArt.Deco(rt, "Flyer", i % 2 == 0 ? PetalPink : PetalGold, Color.clear, new Vector2(22f, 34f), Vector2.zero);
            flyers[i] = flyerImgs[i].rectTransform;
            float a = (i / (float)Flyers) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
            flyerDir[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            flyerSpeed[i] = Random.Range(380f, 680f);
        }
        lotus.localScale = Vector3.zero;
    }

    static RectTransform Ring(RectTransform parent, string name)
    {
        var r = UiKit.Make(name, parent);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = Vector2.zero;
        return r;
    }

    /// <summary>One petal, its base at the lotus centre, pointing out at the given angle.</summary>
    static Image Petal(RectTransform ring, Sprite sprite, Vector2 size, float angle)
    {
        var img = SummonArt.Deco(ring, "Petal", sprite, Color.white, size, Vector2.zero);
        img.rectTransform.pivot = new Vector2(0.5f, 0f);
        img.rectTransform.anchoredPosition = Vector2.zero;
        img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        return img;
    }

    void Update()
    {
        FitToParent(BaseSize);
        float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
        open = Mathf.MoveTowards(open, openTarget, dt * (openTarget > open ? 1.6f : 1.2f));
        burst = Mathf.Max(0f, burst - dt * 1.2f);
        burstAge += dt;
        float o = EaseOutBack(open);
        float pulse = Mathf.Sin(t * 2.6f) * 0.5f + 0.5f;
        float breathe = Mathf.Sin(t * Mathf.PI / 2f) * 0.5f + 0.5f;   // a 4 s breath

        // the lotus: grows open with a little twist, breathes, outer ring turns one way and inner the other
        lotus.gameObject.SetActive(open > 0.001f);
        lotus.localScale = Vector3.one * o * (0.94f + breathe * 0.1f + burst * 0.25f);
        lotus.localRotation = Quaternion.Euler(0f, 0f, (1f - open) * 60f);
        outerRing.localRotation = Quaternion.Euler(0f, 0f, -t * 7.2f);
        innerRing.localRotation = Quaternion.Euler(0f, 0f, t * 10f);
        // petals unfold from a bud as it opens: they start short and narrow
        float unfold = Mathf.SmoothStep(0.35f, 1f, open);
        var bright = Color.Lerp(Color.white, new Color(1.25f, 1.2f, 1.1f), burst);
        for (int i = 0; i < Outer; i++)
        {
            outerImgs[i].rectTransform.localScale = new Vector3(unfold, Mathf.Lerp(0.6f, 1f, unfold), 1f);
            outerImgs[i].color = new Color(bright.r, bright.g, bright.b, 0.92f * open);
        }
        for (int i = 0; i < Inner; i++)
        {
            innerImgs[i].rectTransform.localScale = new Vector3(unfold, Mathf.Lerp(0.7f, 1f, unfold), 1f);
            innerImgs[i].color = new Color(bright.r, bright.g, bright.b, open);
        }
        haloImg.color = new Color(1f, 0.72f, 0.82f, (0.35f + pulse * 0.12f) * open);
        core.localScale = Vector3.one * (0.9f + pulse * 0.18f + burst * 0.9f);
        coreImg.color = new Color(1f, 0.96f, 0.8f, (0.8f + pulse * 0.2f) * open);

        // closed: a faint warm glow over the altar, breathing; open: the full glow
        float idle = 0.12f + pulse * 0.06f;
        glow.localScale = Vector3.one * (0.6f + 0.4f * open + pulse * 0.05f + burst * 0.35f);
        glowImg.color = new Color(1f, 0.7f, 0.55f, Mathf.Lerp(idle, 0.42f + pulse * 0.12f, open) + burst * 0.4f);
        floorImg.color = new Color(1f, 0.78f, 0.5f, Mathf.Lerp(idle * 1.5f, 0.55f, open) + burst * 0.3f);

        // petals drifting up and swaying (a few even while it's closed)
        for (int i = 0; i < Floaters; i++)
        {
            float seed = floaterSeed[i];
            float life = Mathf.Repeat(t / (5f + seed * 2.5f) + seed, 1f);
            float x = (Mathf.Sin(seed * 40f) * 0.32f + Mathf.Sin(t * 1.3f + i) * 0.06f) * BaseSize;
            float y = Mathf.Lerp(-BaseSize * 0.35f, BaseSize * 0.85f, life);
            floaters[i].anchoredPosition = new Vector2(x, y);
            floaters[i].localRotation = Quaternion.Euler(0f, 0f, life * 240f + seed * 360f);
            floaters[i].localScale = Vector3.one * (0.7f + seed * 0.5f);
            floaterImgs[i].color = new Color(1f, 1f, 1f, Mathf.Sin(life * Mathf.PI) * 0.9f * Mathf.Lerp(i % 3 == 0 ? 0.5f : 0f, 1f, open));
        }

        // the burst: bloom flash, ring of light, petals flung out
        float bt = burstAge;
        bloom.localScale = Vector3.one * Mathf.Lerp(0.3f, 3f, EaseOut(bt / 0.8f));
        bloomImg.color = new Color(1f, 0.95f, 0.85f, Mathf.Clamp01(1f - bt / 0.8f));
        wave.localScale = Vector3.one * Mathf.Lerp(0.3f, 2.6f, EaseOut(bt / 1f));
        waveImg.color = new Color(1f, 0.82f, 0.48f, Mathf.Clamp01(1f - bt / 1f));
        for (int i = 0; i < Flyers; i++)
        {
            float life = bt / 1.3f;
            bool on = life < 1f;
            flyers[i].gameObject.SetActive(on);
            if (!on) continue;
            flyers[i].anchoredPosition = flyerDir[i] * flyerSpeed[i] * EaseOut(life);
            flyers[i].localRotation = Quaternion.Euler(0f, 0f, life * 300f + i * 37f);
            flyers[i].localScale = Vector3.one * Mathf.Lerp(1.3f, 0.4f, life);
            flyerImgs[i].color = new Color(1f, 1f, 1f, 1f - life);
        }
    }

    // ================================================================ petal sprites (drawn once)

    static Sprite petalPink, petalGold;
    static Sprite PetalPink => petalPink != null ? petalPink
        : petalPink = DrawPetal("PetalPink", new Color(0.96f, 0.72f, 0.18f), new Color(1f, 0.61f, 0.78f), new Color(1f, 0.94f, 0.96f));
    static Sprite PetalGold => petalGold != null ? petalGold
        : petalGold = DrawPetal("PetalGold", new Color(0.94f, 0.54f, 0.23f), new Color(1f, 0.82f, 0.48f), new Color(1f, 0.98f, 0.94f));

    /// <summary>An almond-shaped petal, base at the bottom, tip at the top, coloured base→middle→tip, with a light vein.</summary>
    static Sprite DrawPetal(string name, Color baseCol, Color midCol, Color tipCol)
    {
        const int W = 64, H = 128;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[W * H];
        for (int py = 0; py < H; py++)
        {
            float y = (py + 0.5f) / H;
            float half = 0.47f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(y, 1.3f))), 0.6f);
            var c = y < 0.45f ? Color.Lerp(baseCol, midCol, y / 0.45f) : Color.Lerp(midCol, tipCol, (y - 0.45f) / 0.55f);
            for (int pxX = 0; pxX < W; pxX++)
            {
                float x = Mathf.Abs((pxX + 0.5f) / W - 0.5f);
                float a = Mathf.Clamp01((half - x) * W / 1.5f);
                var col = c;
                if (half > 0f)
                {
                    float edge = x / half;
                    col = Color.Lerp(col, midCol * 0.85f, Mathf.SmoothStep(0.7f, 1f, edge) * 0.35f);   // a deeper rim
                    col = Color.Lerp(col, Color.white, Mathf.Clamp01(1f - x * W / 2.5f) * 0.3f * y);   // the vein
                }
                col.a = a;
                px[py * W + pxX] = col;
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), 100f);
    }
}
