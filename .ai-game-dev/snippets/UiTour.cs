using System.Reflection;
using UnityEngine;

/// <summary>Opens Town screens for UI screenshots (agent tooling, not game code).</summary>
public static class UiTour
{
    const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

    public static object Field(string name)
    {
        var tc = Object.FindFirstObjectByType<TownController>();
        return typeof(TownController).GetField(name, F).GetValue(tc);
    }

    /// <summary>Closes every screen field that has Close(), then calls method on the named one.</summary>
    public static string Open(string field, string method = "Open", object[] args = null)
    {
        var tc = Object.FindFirstObjectByType<TownController>();
        foreach (var f in typeof(TownController).GetFields(F))
        {
            var v = f.GetValue(tc);
            if (v == null || f.FieldType.IsPrimitive) continue;
            var close = v.GetType().GetMethod("Close", F, null, System.Type.EmptyTypes, null);
            if (close != null && f.Name != field) { try { close.Invoke(v, null); } catch { } }
        }
        if (field == null) return "closed";
        var s = typeof(TownController).GetField(field, F).GetValue(tc);
        var m = s.GetType().GetMethod(method, F);
        m.Invoke(s, args ?? new object[m.GetParameters().Length]);
        return "ok";
    }

    public static object Call(string field, string method, params object[] args)
    {
        var s = Field(field);
        return s.GetType().GetMethod(method, F).Invoke(s, args);
    }

    /// <summary>Saves the Game View as a JPG, scaled to width w (agent tooling for review pages).</summary>
    public static string Shot(string path, int w = 1600, bool flip = false)
    {
        var gvType = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");
        var gv = Resources.FindObjectsOfTypeAll(gvType)[0];
        var src = (RenderTexture)gvType.BaseType.GetField("m_TargetTexture", F).GetValue(gv);
        if (src == null) return "no game view texture";
        int h = Mathf.RoundToInt(w * (float)src.height / src.width);
        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        if (flip) Graphics.Blit(src, rt, new Vector2(1, -1), new Vector2(0, 1)); else Graphics.Blit(src, rt);
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
        System.IO.File.WriteAllBytes(path, tex.EncodeToJPG(82));
        Object.DestroyImmediate(tex);
        return path;
    }

    /// <summary>Calls a (possibly private) method by name on an object, picking the overload by argument count.</summary>
    public static object Inv(object o, string method, params object[] a)
    {
        foreach (var m in o.GetType().GetMethods(F))
            if (m.Name == method && m.GetParameters().Length == a.Length)
            {
                var ps = m.GetParameters();
                if (a.Length == 1 && a[0] != null && !ps[0].ParameterType.IsInstanceOfType(a[0]) && !ps[0].ParameterType.IsEnum) continue;
                return m.Invoke(o, a);
            }
        throw new System.Exception("no " + method + "/" + a.Length + " on " + o.GetType().Name);
    }

    public static void SetF(object o, string field, object value) => o.GetType().GetField(field, F).SetValue(o, value);
    public static object GetF(object o, string field) => o.GetType().GetField(field, F).GetValue(o);

    /// <summary>Contact sheet (4 columns, 400px) of the JPGs in dir whose names start between from and to.</summary>
    public static string Sheet(string dir, string from, string to, string outName = "sheet.jpg")
    {
        var files = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OrderBy(System.Linq.Enumerable.Where(System.IO.Directory.GetFiles(dir, "*.jpg"), f =>
        { var n = System.IO.Path.GetFileName(n0(f)); return string.CompareOrdinal(n, from) >= 0 && string.CompareOrdinal(n, to) < 0; }), f => f));
        int cw = 400, ch = 225, cols = 4, rows = Mathf.Max(1, (files.Length + cols - 1) / cols);
        var sheet = new Texture2D(cw * cols, ch * rows, TextureFormat.RGB24, false);
        for (int i = 0; i < files.Length; i++)
        {
            var t = new Texture2D(2, 2); t.LoadImage(System.IO.File.ReadAllBytes(files[i]));
            var rt = RenderTexture.GetTemporary(cw, ch); Graphics.Blit(t, rt); RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, cw, ch), (i % cols) * cw, (rows - 1 - i / cols) * ch);
            RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt); Object.DestroyImmediate(t);
        }
        sheet.Apply(); System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, outName), sheet.EncodeToJPG(80));
        Object.DestroyImmediate(sheet);
        return string.Join(",", System.Linq.Enumerable.Select(files, f => System.IO.Path.GetFileNameWithoutExtension(f)));
    }
    static string n0(string f) => f;

    /// <summary>Grabs a cropped Game View region (normalized, top-left origin) scaled to w x h into dst at (dx, dy) (bottom-left origin).</summary>
    public static void Grab(Texture2D dst, int dx, int dy, int w, int h, float x0, float y0, float x1, float y1)
    {
        var gvType = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");
        var gv = Resources.FindObjectsOfTypeAll(gvType)[0];
        var src = (RenderTexture)gvType.BaseType.GetField("m_TargetTexture", F).GetValue(gv);
        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        // the game view texture is stored top-down: v = 1 at the bottom of the output samples y0
        Graphics.Blit(src, rt, new Vector2(x1 - x0, -(y1 - y0)), new Vector2(x0, y1));
        var prev = RenderTexture.active; RenderTexture.active = rt;
        dst.ReadPixels(new Rect(0, 0, w, h), dx, dy);
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
    }
}
