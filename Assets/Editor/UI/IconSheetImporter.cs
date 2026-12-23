using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Cuts the Gemini icon sheets (Docs/Art/UiIconPrompts.md) into one sprite per icon.
/// Input:  Assets/UI/IconSheets/&lt;Sheet&gt;.png (4x2 grid on pure green) + &lt;Sheet&gt;.txt (8 names, in order).
/// Output: Assets/UI/Icons/Game/&lt;Name&gt;.png, green keyed out (edges unmixed), trimmed, at most 256 px.
/// </summary>
public static class IconSheetImporter
{
    const string SheetDir = "Assets/UI/IconSheets";
    const string OutDir = "Assets/UI/Icons/Game";
    const int Pad = 4, MinPiece = 60;
    const string PictureDir = "Assets/Art/MapSource", EventDir = "Assets/Art/Events";

    [MenuItem("Tools/UI/Import Icon Sheets", priority = 40)]
    static void ImportAll()
    {
        Directory.CreateDirectory(OutDir);
        foreach (var png in Directory.GetFiles(SheetDir, "*.png"))
            Debug.Log(Import(png.Replace('\\', '/')));
        AssetDatabase.Refresh();
    }

    /// <summary>Whole pictures (Docs/Art/PlaceholderPrompts.md part 1): the map's to Resources/Map, Krishna and his hill to Art/Events.</summary>
    [MenuItem("Tools/UI/Import Map Pictures", priority = 41)]
    public static void ImportPictures()
    {
        Directory.CreateDirectory(EventDir);
        foreach (var png in Directory.GetFiles(PictureDir, "*.png"))
        {
            string name = Path.GetFileNameWithoutExtension(png);
            bool ui = name is "KrishnaLifting" or "GovardhanHill";
            Debug.Log(Cut(png.Replace('\\', '/'), new[] { name }, 1, 1, ui ? EventDir : "Assets/Resources/Map", ui ? 900 : 512, 6));
        }
    }

    public static string Import(string pngPath)
    {
        string namesPath = Path.ChangeExtension(pngPath, ".txt");
        if (!File.Exists(namesPath)) return $"{pngPath}: no {Path.GetFileName(namesPath)} with the icon names, skipped";
        var names = File.ReadAllLines(namesPath).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();

        return Cut(pngPath, names, 4, 2, OutDir, 256, 0);
    }

    /// <summary>edge: only pixels this close to the background can be see-through (a picture with green in it); 0 = anywhere (glows).</summary>
    static string Cut(string pngPath, string[] names, int Cols, int Rows, string outDir, int MaxSize, int edge)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(pngPath));
        int W = tex.width, H = tex.height, N = W * H;
        var src = tex.GetPixels32();
        UnityEngine.Object.DestroyImmediate(tex);

        // ---- key: pure green is background; pixels next to it get alpha from their excess green
        var px = new Color[N];
        var solid = new bool[N];
        bool Background(Color32 p) => p.g > 190 && (p.g - Mathf.Max(p.r, p.b)) / 255f > 0.43f;
        bool NearBackground(int i)
        {
            if (edge == 0) return true;
            int x = i % W, y = i / W;
            for (int yy = Math.Max(0, y - edge); yy <= Math.Min(H - 1, y + edge); yy++)
                for (int xx = Math.Max(0, x - edge); xx <= Math.Min(W - 1, x + edge); xx++)
                    if (Background(src[yy * W + xx])) return true;
            return false;
        }
        for (int i = 0; i < N; i++)
        {
            var p = src[i];
            float r = p.r / 255f, g = p.g / 255f, b = p.b / 255f;
            float excess = Mathf.Max(0f, g - Mathf.Max(r, b));
            if (Background(p)) continue;
            float a = 1f;
            if (p.g > 150 && excess > 0.06f && NearBackground(i))
            {
                // bright green-tinted: an edge or a soft glow painted over the green screen.
                // p = a·F + (1-a)·green, and F has no excess green, so the excess is the background share
                a = Mathf.Clamp01(1f - excess);
                if (a < 0.08f) continue;
                r = Mathf.Clamp01(r / a);
                b = Mathf.Clamp01(b / a);
                g = Mathf.Clamp01((g - (1f - a)) / a);
                g = Mathf.Min(g, Mathf.Max(r, b) + 0.06f);             // no green fringe left
            }
            px[i] = new Color(r, g, b, a);
            solid[i] = a > 0.5f;
        }

        // ---- connected pieces, each given to the cell its centre sits in
        int cw = W / Cols, ch = H / Rows;
        var label = new int[N];
        var stack = new int[N];
        var cells = new List<(int minX, int minY, int maxX, int maxY)>[Cols * Rows];
        for (int c = 0; c < cells.Length; c++) cells[c] = new List<(int, int, int, int)>();
        int id = 0;
        for (int s = 0; s < N; s++)
        {
            if (!solid[s] || label[s] != 0) continue;
            id++;
            int sp = 0, count = 0, minX = W, minY = H, maxX = 0, maxY = 0;
            long sx = 0, sy = 0;
            label[s] = id; stack[sp++] = s;
            while (sp > 0)
            {
                int i = stack[--sp], x = i % W, y = i / W;
                count++; sx += x; sy += y;
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                    int j = ny * W + nx;
                    if (!solid[j] || label[j] != 0) continue;
                    label[j] = id; stack[sp++] = j;
                }
            }
            if (count < MinPiece) continue;
            // the Gemini watermark sparkle sits in the bottom-right corner
            if ((count < 4000 || Cols == 1) && minX > W * 0.9f && maxY < H * 0.12f) continue;
            int col = Mathf.Clamp((int)(sx / count) / cw, 0, Cols - 1);
            int row = Mathf.Clamp((H - 1 - (int)(sy / count)) / ch, 0, Rows - 1);
            cells[row * Cols + col].Add((minX, minY, maxX, maxY));
        }

        var log = new List<string> { $"{Path.GetFileName(pngPath)}:" };
        for (int c = 0; c < Cols * Rows; c++)
        {
            if (c >= names.Length) break;
            if (cells[c].Count == 0) { log.Add($"  ⚠ cell {c + 1} ({names[c]}) is empty"); continue; }
            int x0 = Math.Max(0, cells[c].Min(b => b.minX) - Pad), y0 = Math.Max(0, cells[c].Min(b => b.minY) - Pad);
            int x1 = Math.Min(W - 1, cells[c].Max(b => b.maxX) + Pad), y1 = Math.Min(H - 1, cells[c].Max(b => b.maxY) + Pad);
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            var cut = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var buf = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                buf[y * w + x] = px[(y0 + y) * W + x0 + x];
            cut.SetPixels(buf);
            cut.Apply();
            float k = Mathf.Min(1f, MaxSize / (float)Mathf.Max(w, h));
            var outTex = k < 1f ? Scale(cut, Mathf.RoundToInt(w * k), Mathf.RoundToInt(h * k)) : cut;
            string path = $"{outDir}/{names[c]}.png";
            File.WriteAllBytes(path, outTex.EncodeToPNG());
            if (outTex != cut) UnityEngine.Object.DestroyImmediate(outTex);
            UnityEngine.Object.DestroyImmediate(cut);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = outDir.Contains("/Map");   // the map is seen from far away
            imp.SaveAndReimport();
            log.Add($"  {names[c]}: {w}x{h}{(k < 1f ? $" → {Mathf.RoundToInt(w * k)}x{Mathf.RoundToInt(h * k)}" : "")}");
        }
        return string.Join("\n", log);
    }

    /// <summary>Premultiplied box-filtered downscale (no dark halos).</summary>
    static Texture2D Scale(Texture2D src, int w, int h)
    {
        int sw = src.width, sh = src.height;
        var s = src.GetPixels();
        var d = new Color[w * h];
        float fx = sw / (float)w, fy = sh / (float)h;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int ax = (int)(x * fx), bx = Mathf.Max(ax + 1, (int)((x + 1) * fx));
            int ay = (int)(y * fy), by = Mathf.Max(ay + 1, (int)((y + 1) * fy));
            float r = 0, g = 0, b = 0, a = 0; int n = 0;
            for (int yy = ay; yy < by && yy < sh; yy++)
            for (int xx = ax; xx < bx && xx < sw; xx++)
            {
                var c = s[yy * sw + xx];
                r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a; n++;
            }
            d[y * w + x] = a > 0f ? new Color(r / a, g / a, b / a, a / n) : Color.clear;
        }
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels(d);
        t.Apply();
        return t;
    }
}
