using System.Collections;
using UnityEngine;

/// <summary>
/// Shield Shatter (user, 2026-12-31): the target's shield breaks like glass and vanishes. A pale-blue glass dome
/// (where the shield bubble was), cracks race across it from the attacker's side while it shudders, then it bursts into
/// spinning glass shards that fall and fade, with a white flash. Built in code, drawn over every hero.
/// </summary>
public class GlassShatter : MonoBehaviour
{
    const float CrackTime = 0.2f, ShardTime = 0.65f;
    const int Cracks = 7, CrackPoints = 6, Shards = 22;
    static Sprite dome, shard;
    static Material lineMat;
    static readonly Color Glass = new Color(0.7f, 0.9f, 1f);

    public static void Play(HeroCombatant target, HeroCombatant attacker)
    {
        if (BattleVisuals.Quiet || target == null) return;
        var go = new GameObject("SkillVFX_GlassShatter");
        var g = go.AddComponent<GlassShatter>();
        g.StartCoroutine(BattleVisuals.Track(g.Run(target, attacker)));
        BattleVisuals.BusyFor(CrackTime + 0.3f);
    }

    IEnumerator Run(HeroCombatant target, HeroCombatant attacker)
    {
        Build();
        SkillVfxPlayer.Body(target, out _, out var center, out float h);
        float rx = h * 0.42f, ry = h * 0.55f;   // the bubble's half width / height
        float side = attacker != null ? Mathf.Sign(attacker.transform.position.x - center.x) : -1f;
        int order = SkillVfxPlayer.Order;

        var domeR = Sprite("Dome", dome, order);
        domeR.transform.position = center;
        domeR.transform.localScale = new Vector3(rx * 2f / dome.bounds.size.x, ry * 2f / dome.bounds.size.y, 1f);

        // cracks: jagged lines from the hit point (attacker's side) out to the rim
        var hit = center + new Vector3(side * rx * 0.55f, ry * 0.1f, 0f);
        var lines = new LineRenderer[Cracks];
        var paths = new Vector3[Cracks][];
        for (int i = 0; i < Cracks; i++)
        {
            float a = Mathf.Atan2(0.1f, -side) + (i - (Cracks - 1) * 0.5f) * 0.55f + Random.Range(-0.15f, 0.15f);
            var end = center + new Vector3(Mathf.Cos(a) * rx * 1.02f, Mathf.Sin(a) * ry * 1.02f, 0f);
            var p = new Vector3[CrackPoints];
            var perp = new Vector3(-(end - hit).y, (end - hit).x, 0f).normalized;
            for (int k = 0; k < CrackPoints; k++)
            {
                float u = k / (CrackPoints - 1f);
                p[k] = Vector3.Lerp(hit, end, u) + perp * (k == 0 || k == CrackPoints - 1 ? 0f : Random.Range(-1f, 1f) * h * 0.04f);
            }
            paths[i] = p;
            var lr = new GameObject("Crack").AddComponent<LineRenderer>();
            lr.transform.SetParent(transform, false);
            lr.sharedMaterial = lineMat; lr.useWorldSpace = true; lr.numCornerVertices = 0; lr.sortingOrder = order + 1;
            lr.widthMultiplier = h * 0.012f;
            lr.startColor = lr.endColor = Color.white;
            lines[i] = lr;
        }

        // crack phase: the dome shudders as the cracks race to the rim
        for (float t = 0f; t < CrackTime; t += Time.deltaTime)
        {
            float k = t / CrackTime;
            var jitter = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * h * 0.01f * k;
            domeR.transform.position = center + jitter;
            SkillVfxPlayer.SetColor(domeR, Glass, Mathf.Clamp01(t / 0.05f));
            for (int i = 0; i < Cracks; i++)
            {
                int n = Mathf.Clamp(Mathf.CeilToInt(k * 1.3f * (CrackPoints - 1)) + 1, 2, CrackPoints);
                lines[i].positionCount = n;
                for (int j = 0; j < n; j++) lines[i].SetPosition(j, paths[i][j] + jitter);
            }
            yield return null;
        }
        foreach (var lr in lines) Destroy(lr.gameObject);
        Destroy(domeR.gameObject);
        SkillVfxPlayer.Flash(target, Color.white);

        // shatter: glass shards burst outward from the dome, spin, fall and fade
        var rs = new SpriteRenderer[Shards];
        var pos = new Vector3[Shards]; var vel = new Vector3[Shards]; var spin = new float[Shards]; var size = new float[Shards];
        for (int i = 0; i < Shards; i++)
        {
            float a = Random.value * Mathf.PI * 2f, r = Mathf.Sqrt(Random.value);
            pos[i] = center + new Vector3(Mathf.Cos(a) * rx * r, Mathf.Sin(a) * ry * r, 0f);
            vel[i] = ((pos[i] - hit).normalized * Random.Range(1.2f, 2.4f) + Vector3.up * 0.6f) * h;
            spin[i] = Random.Range(-900f, 900f);
            size[i] = h * Random.Range(0.12f, 0.24f);
            rs[i] = Sprite("Shard", shard, order + 1);
            rs[i].transform.rotation = Quaternion.Euler(0f, 0f, Random.value * 360f);
        }
        for (float t = 0f; t < ShardTime; t += Time.deltaTime)
        {
            float dt = Time.deltaTime, a = 1f - (t / ShardTime) * (t / ShardTime);
            for (int i = 0; i < Shards; i++)
            {
                vel[i] += Vector3.down * h * 5f * dt;
                pos[i] += vel[i] * dt;
                rs[i].transform.position = pos[i];
                rs[i].transform.Rotate(0f, 0f, spin[i] * dt);
                rs[i].transform.localScale = Vector3.one * size[i] / shard.bounds.size.x;
                float glint = 0.75f + 0.25f * Mathf.Sin(t * 30f + i);   // shards catch the light as they turn
                SkillVfxPlayer.SetColor(rs[i], Color.Lerp(Glass, Color.white, 0.3f * glint), a);
            }
            yield return null;
        }
        Destroy(gameObject);
    }

    SpriteRenderer Sprite(string n, Sprite s, int order)
    {
        var r = new GameObject(n).AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform, false);
        r.sprite = s; r.sortingOrder = order;
        r.color = new Color(1f, 1f, 1f, 0f);
        return r;
    }

    static void Build()
    {
        if (dome != null) return;
        var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        lineMat = new Material(sh) { name = "GlassCrack" };
        // the dome: a faint glassy fill, brighter toward the rim, a white rim line and a shine at the top left
        const int N = 128;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                Color c = Color.clear;
                if (r <= 1f)
                {
                    float a = 0.18f + 0.35f * r * r * r;
                    if (r > 0.93f) a = 0.95f;   // rim
                    float sx = u + 0.45f, sy = v - 0.45f;
                    if (sx * sx * 3f + sy * sy < 0.04f) a = 0.8f;   // shine
                    c = new Color(1f, 1f, 1f, a * Mathf.Clamp01((1f - r) * 40f));
                }
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        dome = UnityEngine.Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        // a shard: a thin sliver of glass with a white edge
        const int S = 32;
        var st = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f;
                float w = (1f - v) * 0.35f;            // a long triangle, point up
                bool inside = v > -0.9f && v < 0.95f && Mathf.Abs(u) < w;
                float edge = inside ? Mathf.Min(w - Mathf.Abs(u), v + 0.9f) : 0f;
                st.SetPixel(x, y, !inside ? Color.clear : edge < 0.1f ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 1f, 1f, 0.8f));
            }
        st.Apply();
        shard = UnityEngine.Sprite.Create(st, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
    }
}
