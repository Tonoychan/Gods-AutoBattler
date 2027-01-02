using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Heroes > Generate Face Portraits: finds the head in each hero's idle sprite and stores a square
/// crop around it in HeroDefinition.faceRect (used by HeroDefinition.FaceSprite for roster cards).
/// Heuristic: the top of the figure is the first row whose opaque width is more than a thin weapon tip;
/// the head is centered on the opaque pixels just below that. Fine-tune faceRect by hand if needed.
/// </summary>
public static class FacePortraitGenerator
{
    [MenuItem("Tools/Heroes/Generate Face Portraits")]
    public static void GenerateMenu() => Debug.Log(Generate());

    /// <param name="size">Crop side as a fraction of the figure height. 0.46 / 0.20 (2027-01-02): Athena's framing for all, the crop's
    /// top just above the head so crowns, helmets and ears are never cut (user: faces must look good everywhere).</param>
    /// <param name="drop">How far below the top of the head the crop's center sits, as a fraction of the figure height.</param>
    public static string Generate(float size = 0.46f, float drop = 0.20f)
    {
        var defs = AssetDatabase.FindAssets("t:HeroDefinition")
            .Select(g => AssetDatabase.LoadAssetAtPath<HeroDefinition>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(d => d != null && d.PreviewSprite != null).ToList();
        int done = 0;
        foreach (var def in defs)
            if (Generate(def, size, drop)) done++;
        AssetDatabase.SaveAssets();
        return $"Face portraits: {done}/{defs.Count} heroes.";
    }

    /// <summary>One hero only (e.g. after importing its new art). Returns false when it has no readable idle sprite.</summary>
    public static bool Generate(HeroDefinition def, float size = 0.46f, float drop = 0.20f)
    {
        {
            var sp = def.PreviewSprite;
            if (sp == null) return false;
            var r = sp.textureRect;
            var px = ReadPixels(sp.texture, r);
            int w = (int)r.width, h = (int)r.height;
            if (px == null) return false;

            // opaque count per row (row 0 = bottom)
            var rowCount = new int[h];
            int minY = h, maxY = -1;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (px[y * w + x].a > 0.4f) { rowCount[y]++; if (y < minY) minY = y; if (y > maxY) maxY = y; }
            if (maxY < 0) return false;

            // top of the figure: first row from the top that is wider than a weapon tip
            int thick = Mathf.Max(6, Mathf.RoundToInt(w * 0.09f));
            int top = maxY;
            while (top > minY && rowCount[top] < thick) top--;
            float figureH = top - minY;

            // head center x: median of opaque x in the band just below the top
            int bandBottom = Mathf.Max(minY, top - Mathf.RoundToInt(figureH * 0.18f));
            var xs = new System.Collections.Generic.List<int>();
            for (int y = bandBottom; y <= top; y++)
            for (int x = 0; x < w; x++)
                if (px[y * w + x].a > 0.4f) xs.Add(x);
            xs.Sort();
            float cx = xs.Count > 0 ? xs[xs.Count / 2] : w / 2f;
            float cy = top - figureH * drop;
            float side = Mathf.Min(figureH * size, Mathf.Min(w, h));

            var rect = new Rect(r.x + cx - side / 2, r.y + cy - side / 2, side, side);
            // keep inside the sprite's rect
            rect.x = Mathf.Clamp(rect.x, r.x, r.xMax - side);
            rect.y = Mathf.Clamp(rect.y, r.y, r.yMax - side);
            rect = new Rect(Mathf.Round(rect.x), Mathf.Round(rect.y), Mathf.Round(rect.width), Mathf.Round(rect.height));

            Undo.RecordObject(def, "Face portrait");
            def.faceRect = rect;
            def.faceUv = new Rect((rect.x - r.x) / r.width, (rect.y - r.y) / r.height, rect.width / r.width, rect.height / r.height);
            EditorUtility.SetDirty(def);
        }
        return true;
    }

    static Color[] ReadPixels(Texture2D tex, Rect r)
    {
        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var prev = RenderTexture.active;
        try
        {
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(r.x, r.y, r.width, r.height), 0, 0);
            copy.Apply();
            var px = copy.GetPixels();
            Object.DestroyImmediate(copy);
            return px;
        }
        finally
        {
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
