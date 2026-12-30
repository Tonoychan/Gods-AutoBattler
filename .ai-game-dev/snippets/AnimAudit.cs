using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Audit of every character's imported animations: frames cut at the sprite's edge, repeated frames, lengths.
// Writes strips (frames in play order) + report.csv to outDir.
public static class AnimAudit
{
    static readonly Dictionary<Texture2D, Texture2D> readable = new();

    static Texture2D Readable(Texture2D t)
    {
        if (readable.TryGetValue(t, out var r)) return r;
        var rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(t, rt);
        var prev = RenderTexture.active; RenderTexture.active = rt;
        r = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false);
        r.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); r.Apply();
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        readable[t] = r;
        return r;
    }

    static Color32[] Pixels(Sprite s, out int w, out int h)
    {
        var tr = s.textureRect;
        w = (int)tr.width; h = (int)tr.height;
        var tex = Readable(s.texture);
        var all = tex.GetPixels32();
        var px = new Color32[w * h];
        int x0 = (int)tr.x, y0 = (int)tr.y;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = all[(y0 + y) * tex.width + x0 + x];
        return px;
    }

    public static string Run(string outDir, string only)
    {
        Directory.CreateDirectory(outDir);
        readable.Clear();
        var csv = new StringBuilder("who,anim,frames,ticks,fps,seconds,cutFrames,worstCut,worstCutFrame,motion,maxJump,maxJumpAt,seam,dupRuns,emptyFrames\n");
        var guids = AssetDatabase.FindAssets("t:HeroDefinition");
        int n = 0;
        foreach (var g in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(g);
            var hd = AssetDatabase.LoadAssetAtPath<HeroDefinition>(path);
            if (hd == null || hd.animations == null || hd.animations.Count == 0) continue;
            if (!string.IsNullOrEmpty(only) && !only.Split(',').Contains(hd.name)) continue;
            string group = path.Contains("/Enemies/") ? "Enemies" : path.Contains("Beast") ? "Beasts" : "Heroes";
            foreach (var a in hd.animations)
            {
                if (a == null || !a.HasFrames) continue;
                int cutFrames = 0, worstCut = 0, worstCutAt = -1, dups = 0, empty = 0; var masks = new List<HashSet<long>>();
                Color32[] prevPx = null; Sprite prevS = null;
                var strip = new List<(Color32[] px, int w, int h)>();
                for (int i = 0; i < a.frames.Count; i++)
                {
                    var s = a.frames[i].sprite;
                    if (s == null) { empty++; continue; }
                    var px = Pixels(s, out int w, out int h);
                    int opaque = 0; foreach (var p in px) if (p.a > 40) opaque++;
                    if (opaque < 50) empty++;
                    int bx0 = w, bx1 = -1, by1 = -1;
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[y * w + x].a > 40) { if (x < bx0) bx0 = x; if (x > bx1) bx1 = x; if (y > by1) by1 = y; }
                    int cut = bx1 < 0 ? 0 : Mathf.Max(Run(px, w, h, bx0, true), Mathf.Max(Run(px, w, h, bx1, true), Run(px, w, h, by1, false)));
                    if (cut >= 14) cutFrames++;
                    if (cut > worstCut) { worstCut = cut; worstCutAt = i + 1; }
                    masks.Add(Mask(px, w, h, s));
                    if (prevS == s || (prevPx != null && prevPx.Length == px.Length && Same(prevPx, px))) dups++;
                    prevPx = px; prevS = s;
                    for (int k = 0; k < Mathf.Max(1, a.frames[i].hold); k++) strip.Add((px, w, h));
                }
                float motion = 0f, maxJump = 0f; int jumpAt = -1;
                for (int i = 1; i < masks.Count; i++) { float d = 1f - IoU(masks[i - 1], masks[i]); motion += d; if (d > maxJump) { maxJump = d; jumpAt = i + 1; } }
                motion = masks.Count > 1 ? motion / (masks.Count - 1) : 0f;
                float seam = masks.Count > 1 ? 1f - IoU(masks[masks.Count - 1], masks[Mathf.Clamp(a.loopFrom, 0, masks.Count - 1)]) : 0f;
                csv.Append($"{group}/{hd.name},{a.animation},{a.frames.Count},{a.TotalTicks},{a.fps},{a.Duration:0.00},{cutFrames},{worstCut},{worstCutAt},{motion:0.000},{maxJump:0.00},{jumpAt},{seam:0.00},{dups},{empty}\n");
                SaveStrip(strip, Path.Combine(outDir, group, hd.name, $"{a.animation}.png"));
                n++;
            }
        }
        File.WriteAllText(Path.Combine(outDir, "report.csv"), csv.ToString());
        foreach (var t in readable.Values) Object.DestroyImmediate(t);
        readable.Clear();
        return $"{n} animations";
    }

    // longest run of solid pixels along one border line (column x when vertical, else row y): a straight cut
    static int Run(Color32[] px, int w, int h, int at, bool vertical)
    {
        int best = 0, run = 0, len = vertical ? h : w;
        for (int i = 0; i < len; i++)
        {
            var p = vertical ? px[i * w + at] : px[at * w + i];
            run = p.a > 200 ? run + 1 : 0; if (run > best) best = run;
        }
        return best;
    }

    // solid pixels in pivot space, every 3rd pixel
    static HashSet<long> Mask(Color32[] px, int w, int h, Sprite s)
    {
        var m = new HashSet<long>(); int ox = (int)(s.pivot.x - s.textureRectOffset.x), oy = (int)(s.pivot.y - s.textureRectOffset.y);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[y * w + x].a > 100) m.Add(((long)((x - ox + 30000) / 3) << 20) | (long)((y - oy + 30000) / 3));
        return m;
    }

    static float IoU(HashSet<long> a, HashSet<long> b)
    {
        if (a.Count == 0 && b.Count == 0) return 1f;
        int inter = 0; foreach (var v in a) if (b.Contains(v)) inter++;
        return inter / (float)(a.Count + b.Count - inter);
    }

    static bool Same(Color32[] a, Color32[] b)
    {
        int diff = 0;
        for (int i = 0; i < a.Length; i += 7) if (Mathf.Abs(a[i].a - b[i].a) > 30) diff++;
        return diff < 20;
    }

    // every tick as one cell, scaled down, with a red line at each cell border so edge cuts show
    static void SaveStrip(List<(Color32[] px, int w, int h)> ticks, string file)
    {
        if (ticks.Count == 0) return;
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        int cw = ticks.Max(t => t.w), ch = ticks.Max(t => t.h);
        float k = Mathf.Min(1f, 220f / ch);
        int sw = Mathf.CeilToInt(cw * k), sh = Mathf.CeilToInt(ch * k);
        int cols = Mathf.Min(8, ticks.Count), rows = Mathf.CeilToInt(ticks.Count / (float)cols);
        var img = new Texture2D(cols * (sw + 4), rows * (sh + 4), TextureFormat.RGBA32, false);
        var bg = new Color32[img.width * img.height];
        for (int i = 0; i < bg.Length; i++) bg[i] = new Color32(70, 70, 80, 255);
        for (int i = 0; i < ticks.Count; i++)
        {
            var (px, w, h) = ticks[i];
            int ox = (i % cols) * (sw + 4) + 2, oy = (rows - 1 - i / cols) * (sh + 4) + 2;
            int dw = Mathf.CeilToInt(w * k), dh = Mathf.CeilToInt(h * k);
            for (int y = 0; y < dh; y++) for (int x = 0; x < dw; x++)
            {
                var p = px[Mathf.Min(h - 1, (int)(y / k)) * w + Mathf.Min(w - 1, (int)(x / k))];
                int o = (oy + y) * img.width + ox + x;
                var c = bg[o];
                float al = p.a / 255f;
                bg[o] = new Color32((byte)(p.r * al + c.r * (1 - al)), (byte)(p.g * al + c.g * (1 - al)), (byte)(p.b * al + c.b * (1 - al)), 255);
            }
            for (int y = -1; y <= dh; y++) { Put(bg, img.width, ox - 1, oy + y); Put(bg, img.width, ox + dw, oy + y); }
            for (int x = -1; x <= dw; x++) { Put(bg, img.width, ox + x, oy - 1); Put(bg, img.width, ox + x, oy + dh); }
        }
        img.SetPixels32(bg); img.Apply();
        File.WriteAllBytes(file, img.EncodeToPNG());
        Object.DestroyImmediate(img);
    }

    static void Put(Color32[] bg, int w, int x, int y)
    {
        int o = y * w + x;
        if (o >= 0 && o < bg.Length && x >= 0 && x < w) bg[o] = new Color32(200, 40, 40, 255);
    }
}
