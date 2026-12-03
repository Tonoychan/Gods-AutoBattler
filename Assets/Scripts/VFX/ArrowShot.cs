using UnityEngine;

/// <summary>
/// A real arrow for ranged skills (SkillVfxStyle.Arrow): it leaves the bow hand, flies fast and straight with a
/// glowing streak behind it in the skill's color, and calls onArrive when it hits. Replaces the beam of the
/// hero's ranged attack for that shot (RangedBeamAttack.ProjectileOverride).
/// </summary>
public class ArrowShot : MonoBehaviour
{
    const float Speed = 26f;          // world units per second
    const float MinTime = 0.12f;
    const float StreakTime = 0.18f;   // the streak lingers a moment after the hit

    Vector3 from, to;
    float duration, age, length;
    Color color;
    System.Action onArrive;
    bool arrived;
    SpriteRenderer arrow, streakGlow, streakCore, tipGlow;

    static Sprite arrowSprite;

    /// <param name="length">Arrow length in world units.</param>
    public static void Fire(Vector3 from, Vector3 to, Color color, float length, System.Action onArrive)
    {
        SkillVfxPlayer.BuildAssets();
        var go = new GameObject("ArrowShot");
        var a = go.AddComponent<ArrowShot>();
        a.from = from;
        a.to = to;
        a.color = color;
        a.length = length;
        a.onArrive = onArrive;
        a.duration = Mathf.Max(MinTime, Vector3.Distance(from, to) / Speed);

        int order = SkillVfxPlayer.Order + 3;
        a.streakGlow = SkillVfxPlayer.MakeSprite(go.transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, color, order);
        a.streakCore = SkillVfxPlayer.MakeSprite(go.transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, Color.white, order + 1);
        a.tipGlow = SkillVfxPlayer.MakeSprite(go.transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, color, order + 1);
        var ar = new GameObject("Arrow");
        ar.transform.SetParent(go.transform, false);
        a.arrow = ar.AddComponent<SpriteRenderer>();
        a.arrow.sprite = ArrowSprite();
        a.arrow.sortingOrder = order + 2;
        a.LateUpdate();
        BattleVisuals.BusyFor(a.duration + StreakTime);
    }

    void LateUpdate()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / duration);
        var dir = (to - from).normalized;
        if (dir == Vector3.zero) dir = Vector3.right;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        var tip = Vector3.Lerp(from, to, k);

        if (!arrived && k >= 1f)
        {
            arrived = true;
            arrow.enabled = false;
            var cb = onArrive;
            onArrive = null;
            cb?.Invoke();
        }

        // the arrow: its tip leads, so the body sits behind the tip
        if (!arrived)
        {
            arrow.transform.position = tip - dir * length * 0.5f;
            arrow.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            arrow.transform.localScale = Vector3.one * length;
        }

        // the streak: from a little behind the arrow to its tip, fading after the hit
        float after = arrived ? Mathf.Clamp01((age - duration) / StreakTime) : 0f;
        if (after >= 1f) { Destroy(gameObject); return; }
        float alpha = 1f - after;
        float trailLen = Mathf.Min(Vector3.Distance(from, tip), length * 3.5f) * (1f - after);
        var tail = tip - dir * trailLen;
        float w = length * 0.12f;
        Stretch(streakGlow, tail, tip, w * 2.6f, color, 0.55f * alpha);
        Stretch(streakCore, tail, tip, w * 0.8f, Color.white, 0.8f * alpha);
        SkillVfxPlayer.Place(tipGlow, tip, length * 0.55f * (0.9f + 0.1f * Mathf.Sin(age * 50f)), color, (arrived ? 0f : 0.8f));
    }

    static void Stretch(SpriteRenderer r, Vector3 a, Vector3 b, float w, Color c, float alpha)
    {
        var d = b - a;
        float len = Mathf.Max(0.001f, d.magnitude);
        var size = r.sprite != null ? r.sprite.bounds.size : Vector3.one;
        r.transform.position = (a + b) * 0.5f;
        r.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        r.transform.localScale = new Vector3((len + w) / size.x, w / size.y, 1f);
        SkillVfxPlayer.SetColor(r, c, alpha);
    }

    // ---------------------------------------------------------------- the arrow (drawn once, 1 unit long, pointing right)

    static Sprite ArrowSprite()
    {
        if (arrowSprite != null) return arrowSprite;
        const int w = 160, h = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Arrow" };
        var px = new Color[w * h];
        var outline = new Color(0.22f, 0.1f, 0.03f, 1f);
        var shaft = new Color(0.78f, 0.52f, 0.22f, 1f);
        var shaftLight = new Color(0.95f, 0.75f, 0.4f, 1f);
        var head = new Color(1f, 0.86f, 0.35f, 1f);
        var headLight = new Color(1f, 0.98f, 0.8f, 1f);
        var feather = new Color(0.95f, 0.3f, 0.25f, 1f);
        var featherLight = new Color(1f, 0.6f, 0.5f, 1f);
        float cy = h * 0.5f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dy = Mathf.Abs(y + 0.5f - cy);
                float fx = (x + 0.5f) / w;   // 0 = back, 1 = tip
                Color c = new Color(0, 0, 0, 0);

                // arrowhead: a triangle over the last 22%
                float headStart = 0.78f;
                float headHalf = (1f - fx) / (1f - headStart) * h * 0.42f;
                bool inHead = fx >= headStart && dy <= headHalf;
                // shaft: a thin bar from the fletching to the head
                bool inShaft = fx >= 0.04f && fx < headStart + 0.02f && dy <= 2.2f;
                // fletching: two feathers at the back, swept toward the tip
                float fl = (fx - 0.02f) / 0.24f;   // 0..1 along the feathers
                bool inFeather = fl >= 0f && fl <= 1f && dy >= 1.5f && dy <= 2f + 9f * (1f - Mathf.Abs(fl * 2f - 1f) * 0.6f) * (fl < 0.85f ? 1f : (1f - fl) / 0.15f);

                if (inFeather) c = Color.Lerp(feather, featherLight, Mathf.PingPong(x * 0.25f, 1f) * 0.5f);
                if (inShaft) c = dy < 0.8f ? shaftLight : shaft;
                if (inHead) c = dy < headHalf * 0.35f ? headLight : head;

                // dark outline: a pixel next to a filled one
                if (c.a == 0f)
                {
                    bool near = false;
                    for (int oy = -2; oy <= 2 && !near; oy++)
                        for (int ox = -2; ox <= 2 && !near; ox++)
                        {
                            int nx = x + ox, ny = y + oy;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                            float ndy = Mathf.Abs(ny + 0.5f - cy), nfx = (nx + 0.5f) / w;
                            float nHalf = (1f - nfx) / (1f - headStart) * h * 0.42f;
                            float nfl = (nfx - 0.02f) / 0.24f;
                            near = (nfx >= headStart && ndy <= nHalf) || (nfx >= 0.04f && nfx < headStart + 0.02f && ndy <= 2.2f) ||
                                   (nfl >= 0f && nfl <= 1f && ndy >= 1.5f && ndy <= 2f + 9f * (1f - Mathf.Abs(nfl * 2f - 1f) * 0.6f) * (nfl < 0.85f ? 1f : (1f - nfl) / 0.15f));
                        }
                    if (near) c = outline;
                }
                px[y * w + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        arrowSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);   // 1 unit long
        return arrowSprite;
    }
}
