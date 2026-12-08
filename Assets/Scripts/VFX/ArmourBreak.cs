using System.Collections;
using UnityEngine;

/// <summary>
/// "Armour broken" on a hero (built in code): a steel shield pops up over its chest, shudders as a crack runs
/// down the middle with a flash, then splits into two halves that tumble away to the sides with a few shards.
/// Drawn just over the hero and under any hero standing in front of it.
/// </summary>
public class ArmourBreak : MonoBehaviour
{
    static Sprite leftHalf, rightHalf, crackSprite, shardSprite;
    static Material mat;

    public static void Play(HeroCombatant target)
    {
        if (target == null || target.Visual == null) return;
        var go = new GameObject("SkillVFX_ArmourBreak");
        var ab = go.AddComponent<ArmourBreak>();
        ab.StartCoroutine(ab.Run(target));
    }

    IEnumerator Run(HeroCombatant target)
    {
        Build();
        var body = target.Visual.GetComponent<SpriteRenderer>();
        int order = (body != null ? body.sortingOrder : 0) + 1;
        int layer = body != null ? body.sortingLayerID : 0;
        SkillVfxPlayer.Body(target, out var feet, out var center, out float h);
        var at = feet + Vector3.up * h * 0.55f;
        float size = h * 0.42f;

        SpriteRenderer Part(Sprite s, Material m)
        {
            var g = new GameObject(s.name);
            g.transform.SetParent(transform, false);
            var r = g.AddComponent<SpriteRenderer>();
            r.sprite = s; r.sharedMaterial = m; r.sortingLayerID = layer; r.sortingOrder = order;
            return r;
        }
        var left = Part(leftHalf, mat);
        var right = Part(rightHalf, mat);
        var crack = Part(crackSprite, mat);
        SkillVfxPlayer.BuildAssets();
        var flash = Part(SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat);
        const int N = 7;
        var shards = new SpriteRenderer[N];
        var shardVel = new Vector3[N];
        var shardSpin = new float[N];
        for (int i = 0; i < N; i++)
        {
            shards[i] = Part(shardSprite, mat);
            shards[i].enabled = false;
            float a = Random.Range(20f, 160f) * Mathf.Deg2Rad;
            shardVel[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * h * Random.Range(1.2f, 2.2f);
            shardSpin[i] = Random.Range(-720f, 720f);
        }

        const float pop = 0.15f, shake = 0.22f, split = 0.6f;
        float total = pop + shake + split;
        Vector3 lPos = at, rPos = at, lVel = new Vector3(-1.1f, 1.2f, 0f) * h, rVel = new Vector3(1.1f, 1.2f, 0f) * h;
        float lRot = 0f, rRot = 0f;
        var shardPos = new Vector3[N];
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            float a = 1f;
            if (t < pop)
            {
                // pops in with a little overshoot
                float k = t / pop;
                float s = size * (0.3f + 0.7f * k + 0.25f * Mathf.Sin(k * Mathf.PI));
                foreach (var r in new[] { left, right }) { r.transform.position = at; r.transform.localScale = Vector3.one * s; r.transform.rotation = Quaternion.identity; }
                crack.enabled = false;
            }
            else if (t < pop + shake)
            {
                // shudders as the crack runs down from the top
                float k = (t - pop) / shake;
                var jitter = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * h * 0.012f;
                foreach (var r in new[] { left, right }) { r.transform.position = at + jitter; r.transform.localScale = Vector3.one * size; }
                crack.enabled = true;
                crack.transform.position = at + jitter;
                crack.transform.localScale = Vector3.one * size;
                var cc = Color.white; cc.a = Mathf.Clamp01(k * 3f); crack.color = cc;
            }
            else
            {
                // splits: the halves fly apart, spin away and fall; shards scatter
                float k = (t - pop - shake) / split;
                if (!shards[0].enabled)
                {
                    for (int i = 0; i < N; i++) { shards[i].enabled = true; shardPos[i] = at + new Vector3(Random.Range(-0.05f, 0.05f) * h, Random.Range(-0.12f, 0.12f) * h, 0f); }
                    lPos = rPos = at;
                }
                crack.enabled = false;
                float dt = Time.deltaTime;
                var g = Vector3.down * h * 5f;
                lVel += g * dt; rVel += g * dt;
                lPos += lVel * dt; rPos += rVel * dt;
                lRot += 150f * dt; rRot -= 150f * dt;   // tilt outward as they fall
                left.transform.position = lPos; left.transform.rotation = Quaternion.Euler(0f, 0f, lRot);
                right.transform.position = rPos; right.transform.rotation = Quaternion.Euler(0f, 0f, rRot);
                a = 1f - k * k;
                for (int i = 0; i < N; i++)
                {
                    shardVel[i] += g * dt;
                    shardPos[i] += shardVel[i] * dt;
                    shards[i].transform.position = shardPos[i];
                    shards[i].transform.rotation = Quaternion.Euler(0f, 0f, shardSpin[i] * t);
                    shards[i].transform.localScale = Vector3.one * size * 0.22f;
                    var sc = Color.white; sc.a = a; shards[i].color = sc;
                }
            }
            var c = Color.white; c.a = a; left.color = c; right.color = c;

            // a white flash as it breaks
            float fk = t < pop + shake ? 0f : Mathf.Clamp01(1f - (t - pop - shake) / 0.2f);
            SkillVfxPlayer.Place(flash, at, size * 2.2f, new Color(1f, 0.95f, 0.8f), 0.9f * fk);
            yield return null;
        }
        Destroy(gameObject);
    }

    // ---------------------------------------------------------------- sprites

    // the crack: a jagged line down the middle of the shield (x as a function of y)
    static float CrackX(float y)
    {
        float tri = Mathf.Abs(Mathf.Repeat(y * 3.2f + 0.25f, 1f) - 0.5f) * 2f - 0.5f;   // zig-zag -0.5..0.5
        return tri * 0.22f;
    }

    // a heater shield: flat top, straight sides, curving to a point at the bottom (x -1..1, y -1..1)
    static float HalfWidth(float y)
    {
        if (y > 0.85f) return -1f;
        if (y > -0.15f) return 0.82f;
        float k = (y + 1f) / 0.85f;
        return k <= 0f ? -1f : 0.82f * Mathf.Sqrt(k);
    }

    static Color Shield(float x, float y, int side)
    {
        float w = HalfWidth(y);
        if (w < 0f || Mathf.Abs(x) > w) return Color.clear;
        float cx = CrackX(y);
        if (side < 0 && x > cx) return Color.clear;
        if (side > 0 && x < cx) return Color.clear;
        float edge = Mathf.Min(w - Mathf.Abs(x), 0.85f - y);
        var outline = new Color(0.1f, 0.1f, 0.14f, 1f);
        if (edge < 0.05f) return outline;
        if (Mathf.Abs(x - cx) < 0.035f) return outline;                     // the broken edge
        if (edge < 0.17f) return new Color(0.95f, 0.75f, 0.3f, 1f);         // gold rim
        if (edge < 0.21f) return new Color(0.45f, 0.32f, 0.12f, 1f);
        // steel plate: lighter at the top-left, a raised ridge down the middle
        float shade = 0.55f + 0.3f * Mathf.Clamp01(0.5f - x * 0.4f + y * 0.4f);
        if (Mathf.Abs(x) < 0.09f) shade += 0.18f;
        return new Color(shade * 0.85f, shade * 0.9f, shade, 1f);
    }

    static Sprite Make(string name, int n, System.Func<float, float, Color> f)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                tex.SetPixel(x, y, f((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f));
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);   // 1 unit across
        s.name = name;
        return s;
    }

    static void Build()
    {
        if (mat != null) return;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        mat = new Material(shader) { name = "ArmourBreak" };
        leftHalf = Make("ArmourLeft", 128, (x, y) => Shield(x, y, -1));
        rightHalf = Make("ArmourRight", 128, (x, y) => Shield(x, y, 1));
        // the glowing crack, drawn over the whole shield before it splits
        crackSprite = Make("ArmourCrack", 128, (x, y) =>
        {
            if (HalfWidth(y) < 0f || Mathf.Abs(x) > HalfWidth(y)) return Color.clear;
            float d = Mathf.Abs(x - CrackX(y));
            if (d < 0.03f) return new Color(1f, 1f, 0.9f, 1f);
            if (d < 0.07f) return new Color(1f, 0.6f, 0.2f, 1f - (d - 0.03f) / 0.04f);
            return Color.clear;
        });
        // a small steel shard
        shardSprite = Make("ArmourShard", 32, (x, y) =>
        {
            bool inside = y > -0.8f && Mathf.Abs(x) < (0.8f - y) * 0.45f && y < 0.8f;
            if (!inside) return Color.clear;
            float edge = Mathf.Min((0.8f - y) * 0.45f - Mathf.Abs(x), y + 0.8f);
            return edge < 0.12f ? new Color(0.12f, 0.12f, 0.16f, 1f) : new Color(0.78f, 0.82f, 0.9f, 1f);
        });
    }
}
