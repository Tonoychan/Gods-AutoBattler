using UnityEngine;

/// <summary>
/// "Seeing stars": a few solid cartoon stars circle over a knocked-down hero for about a second, then fade.
/// Short on purpose, so it reads as "down" without holding up the fight.
/// </summary>
public class KnockoutStars : MonoBehaviour
{
    const int Count = 3;
    const float Duration = 1.0f;

    static Sprite starSprite;

    readonly SpriteRenderer[] stars = new SpriteRenderer[Count];
    float age, radius, size;

    public static void Play(Vector3 at, float heroHeight)
    {
        var go = new GameObject("KnockoutStars");
        go.transform.position = new Vector3(at.x, at.y, 0f);
        var k = go.AddComponent<KnockoutStars>();
        k.radius = heroHeight * 0.3f;
        k.size = heroHeight * 0.24f;
        for (int i = 0; i < Count; i++)
        {
            var s = new GameObject("Star").AddComponent<SpriteRenderer>();
            s.transform.SetParent(go.transform, false);
            s.sprite = StarSprite();
            s.sortingOrder = BattleFx.BaseOrder + 2;
            k.stars[i] = s;
        }
        k.LateUpdate();
    }

    void LateUpdate()
    {
        age += Time.deltaTime;
        if (age >= Duration) { Destroy(gameObject); return; }
        float pop = Mathf.Clamp01(age / 0.15f);                         // pop in
        float fade = Mathf.Clamp01((Duration - age) / 0.3f);            // fade out at the end
        for (int i = 0; i < Count; i++)
        {
            float a = age * 7f + i * Mathf.PI * 2f / Count;
            // a flat ellipse, like a halo seen from the side; stars in front are bigger and drawn on top
            float front = -Mathf.Sin(a);
            var s = stars[i];
            s.transform.localPosition = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * 0.35f, 0f);
            s.transform.localScale = Vector3.one * size * (0.75f + 0.25f * front) * (0.6f + 0.4f * pop);
            s.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(age * 9f + i) * 15f);
            s.sortingOrder = BattleFx.BaseOrder + (front > 0f ? 3 : 1);
            s.color = new Color(1f, 1f, 1f, pop * fade);
        }
    }

    /// <summary>A filled 5-point star, yellow with an orange outline (1 world unit wide).</summary>
    static Sprite StarSprite()
    {
        if (starSprite != null) return starSprite;
        const int N = 96;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "KO Star" };
        var fill = new Color(1f, 0.9f, 0.25f);
        var rim = new Color(0.85f, 0.4f, 0.05f);
        var px = new Color[N * N];
        float aa = 1.5f / N;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                // how far inside the star edge (positive = inside), in units of the outer radius
                Vector2 p = new Vector2((x + 0.5f) / N * 2f - 1f, (y + 0.5f) / N * 2f - 1f) / 0.95f;
                float d = StarDistance(p);
                float inner = Mathf.Clamp01((d - 0.09f) / aa + 0.5f);
                var c = Color.Lerp(rim, fill, inner);
                c = Color.Lerp(c, Color.white, Mathf.Clamp01(p.y) * 0.25f * inner);   // a little highlight toward the top
                c.a = Mathf.Clamp01(d / aa + 0.5f);
                px[y * N + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        starSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        return starSprite;
    }

    // a distance-like value to a 5-point star edge (outer radius 1, inner 0.45), pointing up
    static float StarDistance(Vector2 p)
    {
        const float outer = 1f, inner = 0.45f;
        float ang = Mathf.Atan2(p.x, p.y);                    // 0 = straight up
        float seg = Mathf.PI * 2f / 5f;
        float t = Mathf.Repeat(ang, seg) / seg;                // 0..1 within one point
        float tri = Mathf.Abs(t - 0.5f) * 2f;                  // 1 at a tip, 0 between tips
        float edge = Mathf.Lerp(inner, outer, tri);
        return edge - p.magnitude;
    }
}
