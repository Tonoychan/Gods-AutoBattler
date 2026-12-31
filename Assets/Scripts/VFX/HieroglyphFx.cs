using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Thoth's Scribe's Insight (user, 2026-12-31): golden hieroglyphs (ankh, eye, water, feather, sun, reed) float up around a hero
/// and fade. Each glyph is a few line strokes in a unit box, drawn twice (soft wide glow + thin bright core), over every hero.
/// </summary>
public class HieroglyphFx : MonoBehaviour
{
    const float Life = 1.1f;
    const int PerHero = 4;
    static Material mat;

    static readonly Vector2[][][] Glyphs = BuildGlyphs();

    public static void Play(HeroCombatant target, Color color)
    {
        if (BattleVisuals.Quiet || target == null) return;
        var go = new GameObject("SkillVFX_Hieroglyphs");
        go.AddComponent<HieroglyphFx>().StartCoroutine(BattleVisuals.Track(go.GetComponent<HieroglyphFx>().Run(target, color)));
        BattleVisuals.BusyFor(Life * 0.6f);
    }

    IEnumerator Run(HeroCombatant target, Color color)
    {
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            mat = new Material(shader) { name = "Hieroglyph" };
        }
        SkillVfxPlayer.Body(target, out var feet, out _, out float h);
        var gold = Color.Lerp(color, new Color(1f, 0.85f, 0.35f), 0.5f);
        var items = new List<(LineRenderer[] lines, Vector2[][] strokes, Vector3 start, float delay, float size)>();
        var picks = new List<int>(); for (int i = 0; i < Glyphs.Length; i++) picks.Add(i);
        for (int i = 0; i < PerHero; i++)
        {
            int k = Random.Range(0, picks.Count); var glyph = Glyphs[picks[k]]; picks.RemoveAt(k);   // no repeats on one hero
            float side = (i % 2 == 0 ? -1f : 1f) * Random.Range(0.35f, 0.55f);
            var start = feet + new Vector3(side * h, h * Random.Range(0.2f, 0.75f), 0f);
            var lines = new LineRenderer[glyph.Length * 2];
            for (int s = 0; s < glyph.Length; s++)
            {
                lines[s * 2] = Line(glyph[s].Length, SkillVfxPlayer.Order);
                lines[s * 2 + 1] = Line(glyph[s].Length, SkillVfxPlayer.Order + 1);
            }
            items.Add((lines, glyph, start, i * 0.08f, h * Random.Range(0.28f, 0.34f)));
        }
        for (float t = 0f; t < Life + PerHero * 0.08f; t += Time.deltaTime)
        {
            foreach (var it in items)
            {
                float a = t - it.delay;
                float k = Mathf.Clamp01(a / Life);
                float alpha = a < 0f ? 0f : Mathf.Clamp01(a / 0.15f) * (1f - Mathf.Clamp01((k - 0.6f) / 0.4f));
                var at = it.start + Vector3.up * h * 0.3f * k;
                for (int s = 0; s < it.strokes.Length; s++)
                {
                    var stroke = it.strokes[s];
                    for (int p = 0; p < stroke.Length; p++)
                    {
                        var pos = at + (Vector3)(stroke[p] * it.size);
                        it.lines[s * 2].SetPosition(p, pos);
                        it.lines[s * 2 + 1].SetPosition(p, pos);
                    }
                    Set(it.lines[s * 2], gold, 0.45f * alpha, it.size * 0.22f);
                    Set(it.lines[s * 2 + 1], Color.Lerp(gold, Color.white, 0.5f), alpha, it.size * 0.09f);
                }
            }
            yield return null;
        }
        Destroy(gameObject);
    }

    LineRenderer Line(int points, int order)
    {
        var lr = new GameObject("Stroke").AddComponent<LineRenderer>();
        lr.transform.SetParent(transform, false);
        lr.sharedMaterial = mat;
        lr.useWorldSpace = true;
        lr.positionCount = points;
        lr.numCapVertices = 3; lr.numCornerVertices = 3;
        lr.sortingOrder = order;
        return lr;
    }

    static void Set(LineRenderer lr, Color c, float alpha, float width)
    {
        c.a = alpha;
        lr.startColor = lr.endColor = c;
        lr.widthMultiplier = width;
    }

    // ---------------------------------------------------------------- the glyphs, in a unit box (-0.5..0.5)

    static Vector2[] Arc(Vector2 c, float rx, float ry, float from, float to, int n = 14)
    {
        var p = new Vector2[n];
        for (int i = 0; i < n; i++) { float a = Mathf.Lerp(from, to, i / (n - 1f)) * Mathf.Deg2Rad; p[i] = c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry); }
        return p;
    }

    static Vector2[][][] BuildGlyphs() => new Vector2[][][]
    {
        // ankh: loop, stem, cross bar
        new[] { Arc(new Vector2(0f, 0.25f), 0.16f, 0.22f, -90f, 270f, 18), new[] { new Vector2(0f, 0.03f), new Vector2(0f, -0.5f) }, new[] { new Vector2(-0.3f, -0.02f), new Vector2(0.3f, -0.02f) } },
        // eye: upper and lower lid, pupil, the cheek mark and the curl
        new[] { Arc(new Vector2(0f, -0.2f), 0.42f, 0.42f, 152f, 28f), Arc(new Vector2(0f, 0.2f), 0.42f, 0.28f, 208f, 332f), Arc(new Vector2(0f, 0.02f), 0.08f, 0.08f, 0f, 360f, 10),
                new[] { new Vector2(-0.05f, -0.1f), new Vector2(-0.08f, -0.42f) }, new[] { new Vector2(0.12f, -0.1f), new Vector2(0.25f, -0.3f), new Vector2(0.38f, -0.32f), new Vector2(0.42f, -0.22f) } },
        // water: two zigzag ripples
        new[] { new[] { new Vector2(-0.45f, 0.12f), new Vector2(-0.3f, 0.24f), new Vector2(-0.15f, 0.12f), new Vector2(0f, 0.24f), new Vector2(0.15f, 0.12f), new Vector2(0.3f, 0.24f), new Vector2(0.45f, 0.12f) },
                new[] { new Vector2(-0.45f, -0.18f), new Vector2(-0.3f, -0.06f), new Vector2(-0.15f, -0.18f), new Vector2(0f, -0.06f), new Vector2(0.15f, -0.18f), new Vector2(0.3f, -0.06f), new Vector2(0.45f, -0.18f) } },
        // feather (Ma'at): curved quill and its vane
        new[] { new[] { new Vector2(0.05f, -0.5f), new Vector2(0.02f, -0.1f), new Vector2(0.05f, 0.25f), new Vector2(0.18f, 0.48f) },
                new[] { new Vector2(0.02f, -0.3f), new Vector2(-0.2f, -0.05f), new Vector2(-0.22f, 0.25f), new Vector2(-0.05f, 0.42f), new Vector2(0.18f, 0.48f) } },
        // sun disc: circle with a dot
        new[] { Arc(Vector2.zero, 0.36f, 0.36f, 0f, 360f, 22), Arc(Vector2.zero, 0.06f, 0.06f, 0f, 360f, 8) },
        // reed: stem and leaf
        new[] { new[] { new Vector2(0f, -0.5f), new Vector2(0f, 0.3f) }, new[] { new Vector2(0f, 0.05f), new Vector2(0.18f, 0.25f), new Vector2(0.22f, 0.48f), new Vector2(0.05f, 0.35f), new Vector2(0f, 0.3f) } },
    };
}
