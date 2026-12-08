using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vines that grow out of the ground, wind up a hero's legs and hold it for as long as an effect lasts (e.g. Bind).
/// Each strand is a spiral around the body: the turns on the far side draw behind the hero, the near side in front.
/// Leafy: roots spread on the ground, bark-textured vines (thick at the ground, thin at the tips) climb the legs,
/// leaves on short stems open as the vine grows past, and each tip ends in a curled tendril.
/// Other styles: Water (Varuna's aqua coils), Thorny (dark vines with thorns), Rope (a golden noose).
/// Owned and driven by HeroStatusVfx (one per hero).
/// </summary>
public class VineBind
{
    public enum Style { None, Leafy, Water, Thorny, Rope }

    const int Strands = 2;
    const int SegPoints = 10;       // points per half turn
    const float GrowTime = 0.7f, FadeTime = 0.35f;

    readonly Transform root;
    readonly List<LineRenderer> lines = new List<LineRenderer>();    // vine: one per half turn, so each can sort front or back
    readonly List<LineRenderer> roots = new List<LineRenderer>();    // roots spreading on the ground
    readonly List<LineRenderer> curls = new List<LineRenderer>();    // tendril at each tip
    readonly List<SpriteRenderer> bits = new List<SpriteRenderer>(); // leaves / thorns / sparkles
    static Material barkMat, smoothMat, bitMat;
    static Sprite leafSprite, thornSprite;

    Style shown = Style.None;
    float grow;                     // 0..1 how far up the vines have grown
    float fade = 1f;

    public VineBind(Transform root) { this.root = root; }

    /// <param name="feet">Bottom of the hero.</param>
    /// <param name="h">Hero height.</param>
    /// <param name="order">The hero's own sorting order (vines use order-1 behind and order+1 in front).</param>
    public void Update(Style style, Vector3 feet, float h, int layer, int order)
    {
        if (style != Style.None)
        {
            if (shown != style) { shown = style; grow = 0f; Build(style); }
            grow = Mathf.Min(1f, grow + Time.deltaTime / GrowTime);
            fade = 1f;
        }
        else if (shown != Style.None)
        {
            fade -= Time.deltaTime / FadeTime;   // the effect ended: the vines wither away
            if (fade <= 0f) { shown = Style.None; Clear(); return; }
        }
        else return;

        Draw(shown, feet, h, layer, order);
    }

    // ---------------------------------------------------------------- look

    struct Look
    {
        public Color a, b;          // vine color from the ground up
        public float width;         // share of hero height (at the ground)
        public float top;           // how high it climbs (share of height)
        public float turns;
        public float radius;        // share of height
        public bool leaves, thorns, sparkles, roots, curls, bark;
        public Color bitColor;
    }

    static Look For(Style s)
    {
        switch (s)
        {
            case Style.Water:
                return new Look { a = new Color(0.1f, 0.45f, 0.95f), b = new Color(0.45f, 0.95f, 1f), width = 0.045f, top = 0.55f,
                                  turns = 2.5f, radius = 0.2f, sparkles = true, bitColor = new Color(0.85f, 1f, 1f) };
            case Style.Thorny:
                return new Look { a = new Color(0.3f, 0.22f, 0.14f), b = new Color(0.4f, 0.45f, 0.2f), width = 0.05f, top = 0.55f,
                                  turns = 2.5f, radius = 0.2f, thorns = true, roots = true, bark = true, bitColor = new Color(0.25f, 0.15f, 0.1f) };
            case Style.Rope:
                return new Look { a = new Color(0.75f, 0.55f, 0.25f), b = new Color(1f, 0.85f, 0.45f), width = 0.05f, top = 0.5f,
                                  turns = 3f, radius = 0.19f, bark = true };
            default:
                return new Look { a = new Color(0.42f, 0.3f, 0.16f), b = new Color(0.45f, 0.72f, 0.25f), width = 0.06f, top = 0.6f,
                                  turns = 2f, radius = 0.21f, leaves = true, roots = true, curls = true, bark = true,
                                  bitColor = new Color(0.4f, 0.8f, 0.28f) };
        }
    }

    LineRenderer Line(string name, bool bark)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = bark ? barkMat : smoothMat;
        lr.textureMode = bark ? LineTextureMode.Tile : LineTextureMode.Stretch;
        lr.useWorldSpace = true;
        lr.numCapVertices = 4;
        lr.numCornerVertices = 3;
        lr.alignment = LineAlignment.TransformZ;
        return lr;
    }

    void Build(Style style)
    {
        Clear();
        Assets();
        var look = For(style);
        int strands = style == Style.Rope ? 1 : Strands;
        int halves = Mathf.CeilToInt(look.turns * 2f);
        for (int s = 0; s < strands; s++)
            for (int i = 0; i < halves; i++) lines.Add(Line("Vine", look.bark));
        if (look.roots) for (int i = 0; i < 5; i++) roots.Add(Line("Root", look.bark));
        if (look.curls) for (int s = 0; s < strands; s++) curls.Add(Line("Tendril", false));

        int nBits = look.leaves ? 14 : look.thorns ? 16 : look.sparkles ? 8 : 0;
        for (int i = 0; i < nBits; i++)
        {
            var go = new GameObject("VineBit");
            go.transform.SetParent(root, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = look.sparkles ? SkillVfxPlayer.StarSprite : look.thorns ? thornSprite : leafSprite;
            r.sharedMaterial = look.sparkles ? SkillVfxPlayer.StarMat : bitMat;
            bits.Add(r);
        }
    }

    void Draw(Style style, Vector3 feet, float h, int layer, int order)
    {
        var look = For(style);
        float t = Time.time;
        int strands = style == Style.Rope ? 1 : Strands;
        int halves = Mathf.CeilToInt(look.turns * 2f);
        float rx = h * look.radius, ry = rx * 0.22f;
        float height = h * look.top;
        float baseW = h * look.width;
        float reach = 1f - (1f - grow) * (1f - grow);   // how far up the spiral the tips are (eased)

        // a point on strand s at 0..1 up the spiral (tighter at the ankles, a little sway near the tips)
        Vector3 At(int s, float u, out float depth)
        {
            float ang = u * look.turns * Mathf.PI * 2f + s * Mathf.PI + t * (style == Style.Water ? 1.5f : 0f);
            float taper = Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(u * 2f));
            float sway = Mathf.Sin(t * 2f + u * 6f + s) * h * 0.012f * u;
            depth = Mathf.Sin(ang);
            var p = feet + new Vector3(Mathf.Cos(ang) * rx * taper + sway, u * height + depth * ry, 0f);
            p.z = 0f;
            return p;
        }
        float WidthAt(float u) => baseW * Mathf.Lerp(1.25f, 0.45f, u);   // thick at the ground, thin at the tips
        Color ColorAt(float u, bool behind)
        {
            var c = Color.Lerp(look.a, look.b, Mathf.SmoothStep(0f, 1f, u));
            if (behind) c = Color.Lerp(c, Color.black, 0.3f);              // shaded on the far side
            c.a *= fade;
            return c;
        }

        // ---- the climbing vine, one line per half turn, only as far as it has grown
        int li = 0;
        for (int s = 0; s < strands; s++)
            for (int i = 0; i < halves; i++, li++)
            {
                var lr = lines[li];
                float u0 = i / (look.turns * 2f), u1 = Mathf.Min(1f, (i + 1) / (look.turns * 2f));
                u1 = Mathf.Min(u1, reach);
                if (u1 <= u0 + 0.001f) { lr.enabled = false; continue; }
                lr.enabled = true;
                lr.positionCount = SegPoints;
                float mid = 0f;
                for (int k = 0; k < SegPoints; k++)
                {
                    float u = Mathf.Lerp(u0, u1, k / (SegPoints - 1f));
                    lr.SetPosition(k, At(s, u, out float d));
                    mid += d;
                }
                bool behind = mid > 0f;
                // far side behind the hero, near side in front (heroes are 2 orders apart, so ±1 stays between them)
                lr.sortingLayerID = layer;
                lr.sortingOrder = behind ? order - 1 : order + 1;
                float w0 = WidthAt(u0), w1 = WidthAt(u1);
                if (style == Style.Water) { float wob = 1f + 0.15f * Mathf.Sin(t * 6f + i); w0 *= wob; w1 *= wob; }
                lr.widthMultiplier = 1f;
                lr.widthCurve = new AnimationCurve(new Keyframe(0f, w0), new Keyframe(1f, w1));
                lr.startColor = ColorAt(u0, behind); lr.endColor = ColorAt(u1, behind);
                if (look.bark) lr.sharedMaterial.mainTextureScale = new Vector2(1f / (baseW * 2.5f), 1f);
            }

        // ---- roots: gnarled tendrils spreading out over the ground from the feet, then the vines rise from them
        float rootGrow = Mathf.Clamp01(grow * 2.5f);
        for (int i = 0; i < roots.Count; i++)
        {
            var lr = roots[i];
            float side = i % 2 == 0 ? 1f : -1f;
            float spread = (0.45f + 0.12f * i) * side;
            float front = (i % 3 - 1) * 0.5f;                 // some roots reach toward the viewer, some away
            bool behind = front > 0.1f;
            const int n = 8;
            lr.positionCount = n;
            for (int k = 0; k < n; k++)
            {
                float u = k / (n - 1f) * rootGrow;
                float x = spread * rx * 1.05f * u;
                float y = front * ry * 1.6f * u + Mathf.Sin(u * 5f + i) * h * 0.015f * u;   // gnarled
                lr.SetPosition(k, feet + new Vector3(x + side * rx * 0.25f, y + h * 0.01f, 0f));
            }
            lr.sortingLayerID = layer;
            lr.sortingOrder = behind ? order - 1 : order + 1;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, baseW * 1.1f), new Keyframe(1f, baseW * 0.15f));
            var c = ColorAt(0f, behind);
            lr.startColor = c; lr.endColor = c;
            lr.enabled = rootGrow > 0.02f;
        }

        // ---- a curled tendril where each vine ends
        for (int s = 0; s < curls.Count; s++)
        {
            var lr = curls[s];
            bool show = grow > 0.85f;
            lr.enabled = show;
            if (!show) continue;
            var tip = At(s, reach, out float d);
            float open = Mathf.Clamp01((grow - 0.85f) / 0.15f);
            const int n = 14;
            lr.positionCount = n;
            float dir = s == 0 ? 1f : -1f;
            for (int k = 0; k < n; k++)
            {
                float u = k / (n - 1f);
                float ang = u * Mathf.PI * 3f * open;
                float r = h * 0.05f * (1f - u * 0.75f);
                lr.SetPosition(k, tip + new Vector3(dir * (Mathf.Sin(ang) * r), u * h * 0.03f + (1f - Mathf.Cos(ang)) * r * 0.6f, 0f));
            }
            lr.sortingLayerID = layer;
            lr.sortingOrder = d > 0f ? order - 1 : order + 1;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, baseW * 0.35f), new Keyframe(1f, baseW * 0.1f));
            var c = ColorAt(1f, d > 0f);
            lr.startColor = c; lr.endColor = c;
        }

        // ---- leaves (on short stems, opening as the vine grows past) / thorns / sparkles
        for (int i = 0; i < bits.Count; i++)
        {
            var r = bits[i];
            float u = 0.1f + 0.88f * (i + 0.5f) / bits.Count;
            int s = i % strands;
            float open = Mathf.Clamp01((reach - u) / 0.12f);
            r.enabled = open > 0f;
            if (!r.enabled) continue;
            var p = At(s, u, out float d);
            var ahead = At(s, Mathf.Min(1f, u + 0.01f), out _);
            var tangent = (ahead - p).normalized;
            bool behind = d > 0f;
            r.sortingLayerID = layer;
            r.sortingOrder = behind ? order - 1 : order + 1;
            float side = (i / strands) % 2 == 0 ? 1f : -1f;
            var normal = new Vector3(-tangent.y, tangent.x, 0f) * side;
            var c = look.bitColor;
            if (behind) c = Color.Lerp(c, Color.black, 0.3f);
            c.a = fade;
            if (look.leaves)
            {
                // the leaf points out from the vine and a little up, and flutters
                var outDir = (normal + Vector3.up * 0.6f).normalized;
                float ang = Mathf.Atan2(outDir.y, outDir.x) * Mathf.Rad2Deg - 90f + Mathf.Sin(t * 2.4f + i * 1.3f) * 10f;
                float size = h * Mathf.Lerp(0.13f, 0.09f, u) * open;
                r.transform.rotation = Quaternion.Euler(0f, 0f, ang);
                r.transform.position = p;   // the stem sits on the vine
                r.transform.localScale = new Vector3(size, size, 1f);
                r.color = Color.Lerp(c, new Color(0.75f, 0.95f, 0.45f, c.a), (i % 3) * 0.15f);   // a few lighter leaves
            }
            else if (look.thorns)
            {
                float ang = Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg - 90f;
                float size = h * 0.07f * open;
                r.transform.rotation = Quaternion.Euler(0f, 0f, ang);
                r.transform.position = p;
                r.transform.localScale = new Vector3(size, size, 1f);
                r.color = c;
            }
            else
            {
                float tw = 0.6f + 0.4f * Mathf.Sin(t * 9f + i * 2.3f);
                r.transform.position = p;
                r.transform.rotation = Quaternion.Euler(0f, 0f, t * 60f + i * 30f);
                r.transform.localScale = Vector3.one * h * 0.09f * tw * open;
                r.color = c;
            }
        }
    }

    void Clear()
    {
        foreach (var l in lines) if (l != null) Object.Destroy(l.gameObject);
        foreach (var l in roots) if (l != null) Object.Destroy(l.gameObject);
        foreach (var l in curls) if (l != null) Object.Destroy(l.gameObject);
        foreach (var b in bits) if (b != null) Object.Destroy(b.gameObject);
        lines.Clear(); roots.Clear(); curls.Clear(); bits.Clear();
    }

    public void Destroy() => Clear();

    // ---------------------------------------------------------------- textures (white, tinted by vertex color)

    static void Assets()
    {
        SkillVfxPlayer.BuildAssets();
        if (barkMat != null) return;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        // bark: across the vine a dark outline, a rounded body and a light highlight; along it, twisting grooves
        const int W = 64, H = 32;
        var bark = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, name = "VineBark" };
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float v = (y + 0.5f) / H, u = (x + 0.5f) / W;
                float across = Mathf.Abs(v - 0.5f) * 2f;                       // 0 middle, 1 edge
                float shade = Mathf.Lerp(1f, 0.55f, across * across);         // rounded
                shade += 0.35f * Mathf.Exp(-Mathf.Pow((v - 0.68f) / 0.08f, 2f)); // highlight
                float groove = Mathf.Repeat(u * 2f + v * 0.9f, 1f);            // diagonal twist
                shade *= 1f - 0.28f * Mathf.Exp(-Mathf.Pow((groove - 0.5f) / 0.06f, 2f));
                bool edge = across > 0.78f;
                var c = edge ? new Color(0.18f, 0.12f, 0.08f) : new Color(shade, shade, shade);
                bark.SetPixel(x, y, new Color(Mathf.Min(1f, c.r), Mathf.Min(1f, c.g), Mathf.Min(1f, c.b), 1f));
            }
        bark.Apply();
        barkMat = new Material(shader) { mainTexture = bark, name = "VineBark" };

        smoothMat = new Material(shader) { name = "VineSmooth" };
        bitMat = new Material(shader) { name = "VineBit" };

        // leaf: pointed oval, dark outline, two-tone halves and a central vein; stem end at the bottom
        leafSprite = Draw("VineLeaf", 64, 96, (x, y) =>
        {
            // x -1..1 across, y 0..1 base to tip
            float w = 0.95f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(y)), 0.75f) * (y < 0.08f ? 0f : 1f);
            if (y < 0.1f && Mathf.Abs(x) < 0.08f) return new Color(0.2f, 0.32f, 0.1f, 1f);   // stem
            if (Mathf.Abs(x) > w) return Color.clear;
            if (Mathf.Abs(x) > w - 0.14f) return new Color(0.12f, 0.22f, 0.07f, 1f);           // outline
            if (Mathf.Abs(x) < 0.05f) return new Color(0.55f, 0.75f, 0.35f, 1f);               // vein
            float side = x < 0f ? 0.82f : 1f;                                                  // two-tone halves
            float g = side * (0.85f + 0.15f * y);
            return new Color(g, g, g, 1f);
        });
        // thorn: a hooked triangle with a dark outline
        thornSprite = Draw("VineThorn", 48, 64, (x, y) =>
        {
            float w = 0.9f * (1f - y);
            float cx = 0.25f * y * y;                                                          // bends to one side
            float dx = Mathf.Abs(x - cx);
            if (dx > w || y < 0f) return Color.clear;
            if (dx > w - 0.18f) return new Color(0.1f, 0.06f, 0.04f, 1f);
            float g = 0.7f + 0.3f * y;
            return new Color(g, g, g, 1f);
        });
    }

    /// <summary>A sprite from a color function (x -1..1 across, y 0..1 bottom to top); pivot at the bottom middle, 1 unit tall.</summary>
    static Sprite Draw(string name, int w, int h, System.Func<float, float, Color> color)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, color((x + 0.5f) / w * 2f - 1f, (y + 0.5f) / h));
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), h);
        s.name = name;
        return s;
    }
}
