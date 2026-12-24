using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Exports UI prefabs as JSON trees + sprite PNGs for the design canvas (agent tooling, not game code).
/// Each prefab is laid out at 1920x1080 in a preview scene, so the open scene and the save are untouched.</summary>
public static class UiExport
{
    static string outDir;
    static readonly Dictionary<string, string> spriteFiles = new Dictionary<string, string>(); // key -> file name
    static readonly Dictionary<string, bool> spriteWhite = new Dictionary<string, bool>();
    static readonly CultureInfo C = CultureInfo.InvariantCulture;

    public static string Run(string dir, string[] prefabPaths)
    {
        outDir = dir;
        Directory.CreateDirectory(Path.Combine(dir, "img"));
        Directory.CreateDirectory(Path.Combine(dir, "json"));
        spriteFiles.Clear(); spriteWhite.Clear();
        var scene = EditorSceneManager.NewPreviewScene();
        var log = new StringBuilder();
        try
        {
            foreach (var path in prefabPaths)
            {
                try { log.AppendLine(ExportOne(scene, path)); }
                catch (System.Exception e) { log.AppendLine("FAIL " + path + ": " + e.Message); }
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
        log.AppendLine("sprites=" + spriteFiles.Count);
        return log.ToString();
    }

    static string ExportOne(UnityEngine.SceneManagement.Scene scene, string path)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var host = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
        SceneManagerMove(host, scene);
        var hrt = (RectTransform)host.transform;
        hrt.sizeDelta = new Vector2(1920, 1080);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.transform.SetParent(host.transform, false);
        go.SetActive(true);
        var rt = (RectTransform)go.transform;
        if (rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one) { rt.offsetMin = rt.offsetMax = Vector2.zero; }
        for (int i = 0; i < 3; i++)
        {
            foreach (var t in go.GetComponentsInChildren<TMP_Text>(false)) t.ForceMeshUpdate(true, true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            Canvas.ForceUpdateCanvases();
        }
        var sb = new StringBuilder();
        Node(sb, rt, hrt, 1f);
        var name = Path.GetFileNameWithoutExtension(path);
        var rel = path.Replace("Assets/UI/Prefabs/Screens/", "").Replace(".prefab", "").Replace("/", "_");
        rel = "P_" + rel;
        File.WriteAllText(Path.Combine(outDir, "json", rel + ".json"), sb.ToString());
        Object.DestroyImmediate(host);
        return "ok " + rel;
    }

    /// <summary>Live mode (Play): exports every visible screen-space canvas, back to front, as one screen.
    /// bg = the background picture file (game view without UI), or null.</summary>
    public static string Live(string dir, string name, string bg)
    {
        outDir = dir;
        Directory.CreateDirectory(Path.Combine(dir, "img"));
        Directory.CreateDirectory(Path.Combine(dir, "json"));
        var canvases = new List<Canvas>();
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
            if (c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace) canvases.Add(c);
        canvases.Sort((a, b) => a.sortingOrder.CompareTo(b.sortingOrder));
        if (canvases.Count == 0) return "no canvas";
        var size = ((RectTransform)canvases[0].transform).rect.size;
        var sb = new StringBuilder();
        sb.Append("{\"w\":").Append(F(size.x)).Append(",\"h\":").Append(F(size.y)).Append(",\"bg\":").Append(bg == null ? "null" : Q(bg)).Append(",\"layers\":[");
        int n = 0;
        foreach (var c in canvases)
        {
            var rt = (RectTransform)c.transform;
            if (rt.childCount == 0) continue;
            if (n++ > 0) sb.Append(',');
            var cs = rt.rect.size;
            // a canvas whose size differs (other scaler) is scaled to fit the screen
            sb.Append("{\"n\":").Append(Q(c.name)).Append(",\"x\":0,\"y\":0,\"w\":").Append(F(cs.x)).Append(",\"h\":").Append(F(cs.y));
            if (Mathf.Abs(cs.x - size.x) > 1) sb.Append(",\"sx\":").Append(F(size.x / cs.x)).Append(",\"sy\":").Append(F(size.y / cs.y)).Append(",\"px\":0,\"py\":1");
            sb.Append(",\"k\":[");
            int k = 0;
            foreach (Transform ch in rt)
                if (ch.gameObject.activeSelf && ch is RectTransform crt) { if (k++ > 0) sb.Append(','); Node(sb, crt, rt, 1f); }
            sb.Append("]}");
        }
        sb.Append("]}");
        File.WriteAllText(Path.Combine(dir, "json", name + ".json"), sb.ToString());
        return name + " " + F(size.x) + "x" + F(size.y) + " layers=" + n + " sprites=" + spriteFiles.Count;
    }

    static readonly List<Canvas> hidden = new List<Canvas>();
    /// <summary>Hides (true) or shows again (false) the screen-space canvases, for a background shot.</summary>
    public static void HideUi(bool hide)
    {
        if (hide)
        {
            hidden.Clear();
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
                if (c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace) { c.enabled = false; hidden.Add(c); }
        }
        else { foreach (var c in hidden) if (c != null) c.enabled = true; hidden.Clear(); }
    }

    static void SceneManagerMove(GameObject go, UnityEngine.SceneManagement.Scene s) =>
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, s);

    static string F(float v) => v.ToString("0.##", C);
    static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGBA(c);
    static string Q(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "").Replace("\t", " ") + "\"";

    static void Node(StringBuilder sb, RectTransform rt, RectTransform parent, float inheritedAlpha)
    {
        var r = rt.rect; var pr = parent.rect; var lp = rt.localPosition;
        float x = lp.x + r.xMin - pr.xMin, y = pr.yMax - (lp.y + r.yMax);
        sb.Append("{\"n\":").Append(Q(rt.name))
          .Append(",\"x\":").Append(F(x)).Append(",\"y\":").Append(F(y))
          .Append(",\"w\":").Append(F(r.width)).Append(",\"h\":").Append(F(r.height));
        var s = rt.localScale;
        if (Mathf.Abs(s.x - 1) > 0.001f || Mathf.Abs(s.y - 1) > 0.001f)
            sb.Append(",\"sx\":").Append(F(s.x)).Append(",\"sy\":").Append(F(s.y)).Append(",\"px\":").Append(F(rt.pivot.x)).Append(",\"py\":").Append(F(rt.pivot.y));
        var rz = rt.localEulerAngles.z; if (rz > 180) rz -= 360;
        if (Mathf.Abs(rz) > 0.01f) sb.Append(",\"rot\":").Append(F(rz)).Append(",\"px\":").Append(F(rt.pivot.x)).Append(",\"py\":").Append(F(rt.pivot.y));
        var cg = rt.GetComponent<CanvasGroup>();
        if (cg != null && cg.alpha < 0.999f) sb.Append(",\"op\":").Append(F(cg.alpha));
        if (rt.GetComponent<RectMask2D>() != null || rt.GetComponent<Mask>() != null) sb.Append(",\"clip\":1");

        var g = rt.GetComponent<Graphic>();
        if (g != null && g.enabled && g.color.a > 0.004f && !(rt.GetComponent<Mask>() is Mask m && !m.showMaskGraphic))
        {
            if (g is Image img) ImageJson(sb, img);
            else if (g is RawImage raw) RawJson(sb, raw);
            else if (g is TMP_Text t) TextJson(sb, t);
        }
        var kids = new List<RectTransform>();
        foreach (Transform c in rt) if (c.gameObject.activeSelf && c is RectTransform crt) kids.Add(crt);
        if (kids.Count > 0)
        {
            sb.Append(",\"k\":[");
            for (int i = 0; i < kids.Count; i++) { if (i > 0) sb.Append(','); Node(sb, kids[i], rt, inheritedAlpha); }
            sb.Append(']');
        }
        sb.Append('}');
    }

    static void ImageJson(StringBuilder sb, Image img)
    {
        var c = img.color;
        sb.Append(",\"img\":{");
        if (img.sprite == null) { sb.Append("\"kind\":\"solid\",\"color\":").Append(Q(Hex(c))).Append('}'); return; }
        var sp = img.sprite;
        bool white;
        var file = SpriteFile(sp, Color.white, out white);
        bool tinted = c.r < 0.995f || c.g < 0.995f || c.b < 0.995f;
        if (tinted && !white) file = SpriteFile(sp, new Color(c.r, c.g, c.b, 1), out _);
        string kind = img.type == Image.Type.Sliced && img.hasBorder ? "sliced" : img.type == Image.Type.Tiled ? "tiled" : img.type == Image.Type.Filled ? "filled" : "simple";
        sb.Append("\"kind\":").Append(Q(kind)).Append(",\"file\":").Append(Q(file))
          .Append(",\"mask\":").Append(white && tinted ? "1" : "0")
          .Append(",\"color\":").Append(Q(Hex(c)))
          .Append(",\"sw\":").Append(F(sp.rect.width)).Append(",\"sh\":").Append(F(sp.rect.height));
        if (img.hasBorder)
        {
            var b = sp.border; float ppu = img.pixelsPerUnit;
            sb.Append(",\"sb\":[").Append(F(b.x)).Append(',').Append(F(b.w)).Append(',').Append(F(b.z)).Append(',').Append(F(b.y)).Append(']') // left, top, right, bottom in sprite px
              .Append(",\"b\":[").Append(F(b.x / ppu)).Append(',').Append(F(b.w / ppu)).Append(',').Append(F(b.z / ppu)).Append(',').Append(F(b.y / ppu)).Append(']');
        }
        if (img.preserveAspect) sb.Append(",\"keep\":1");
        if (img.type == Image.Type.Filled)
            sb.Append(",\"fm\":").Append(Q(img.fillMethod.ToString())).Append(",\"fa\":").Append(F(img.fillAmount)).Append(",\"fo\":").Append(img.fillOrigin);
        sb.Append('}');
    }

    static void RawJson(StringBuilder sb, RawImage raw)
    {
        if (!(raw.texture is Texture2D tex)) return;
        var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.one * 0.5f);
        sp.name = tex.name;
        var file = SpriteFile(sp, Color.white, out _);
        sb.Append(",\"img\":{\"kind\":\"simple\",\"file\":").Append(Q(file)).Append(",\"mask\":0,\"color\":").Append(Q(Hex(raw.color))).Append('}');
    }

    static void TextJson(StringBuilder sb, TMP_Text t)
    {
        var mat = t.fontSharedMaterial;
        sb.Append(",\"txt\":{\"s\":").Append(Q(t.text))
          .Append(",\"font\":").Append(Q(t.font != null ? t.font.name : ""))
          .Append(",\"size\":").Append(F(t.enableAutoSizing ? t.fontSize : t.fontSize))
          .Append(",\"style\":").Append((int)t.fontStyle)
          .Append(",\"color\":").Append(Q(Hex(t.color)))
          .Append(",\"ha\":").Append(Q(t.horizontalAlignment.ToString()))
          .Append(",\"va\":").Append(Q(t.verticalAlignment.ToString()))
          .Append(",\"wrap\":").Append(t.textWrappingMode != TextWrappingModes.NoWrap ? "1" : "0")
          .Append(",\"ov\":").Append(Q(t.overflowMode.ToString()))
          .Append(",\"cs\":").Append(F(t.characterSpacing))
          .Append(",\"ls\":").Append(F(t.lineSpacing))
          .Append(",\"m\":[").Append(F(t.margin.x)).Append(',').Append(F(t.margin.y)).Append(',').Append(F(t.margin.z)).Append(',').Append(F(t.margin.w)).Append(']');
        if (mat != null)
        {
            if (mat.HasProperty("_OutlineWidth") && mat.GetFloat("_OutlineWidth") > 0.01f)
                sb.Append(",\"ow\":").Append(F(mat.GetFloat("_OutlineWidth"))).Append(",\"oc\":").Append(Q(Hex(mat.GetColor("_OutlineColor"))));
            if (mat.IsKeywordEnabled("UNDERLAY_ON") && mat.HasProperty("_UnderlayColor"))
                sb.Append(",\"uc\":").Append(Q(Hex(mat.GetColor("_UnderlayColor"))))
                  .Append(",\"ux\":").Append(F(mat.GetFloat("_UnderlayOffsetX"))).Append(",\"uy\":").Append(F(mat.GetFloat("_UnderlayOffsetY")))
                  .Append(",\"ud\":").Append(F(mat.HasProperty("_UnderlaySoftness") ? mat.GetFloat("_UnderlaySoftness") : 0));
        }
        sb.Append('}');
    }

    /// <summary>Writes the sprite (times tint) as a PNG once; returns its file name. white = the sprite is white/grey-white, so CSS can tint it.</summary>
    static string SpriteFile(Sprite sp, Color tint, out bool white)
    {
        var tex = sp.texture;
        Rect tr;
        try { tr = sp.textureRect; } catch { tr = sp.rect; }
        // stable across calls and sessions: texture asset + sprite rect + tint
        var texId = AssetDatabase.TryGetGUIDAndLocalFileIdentifier(tex, out string guid, out long _) ? guid : tex.name + tex.width + "x" + tex.height;
        var key = texId + "_" + sp.name + "_" + tr + "_" + ColorUtility.ToHtmlStringRGB(tint);
        if (spriteFiles.TryGetValue(key, out var f)) { white = spriteWhite[key]; return f; }
        int w = Mathf.Max(1, Mathf.RoundToInt(tr.width)), h = Mathf.Max(1, Mathf.RoundToInt(tr.height));
        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(tex, rt);
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        outTex.ReadPixels(new Rect(tr.x, tr.y, w, h), 0, 0); outTex.Apply();
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        var px = outTex.GetPixels32();
        int seen = 0, whiteish = 0;
        for (int i = 0; i < px.Length; i++)
        {
            var p = px[i];
            if (p.a < 25) continue;
            seen++;
            int mn = Mathf.Min(p.r, Mathf.Min(p.g, p.b)), mx = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
            if (mn > 200 && mx - mn < 16) whiteish++;
            if (tint != Color.white) { p.r = (byte)(p.r * tint.r); p.g = (byte)(p.g * tint.g); p.b = (byte)(p.b * tint.b); px[i] = p; }
        }
        white = seen > 0 && whiteish > seen * 0.9f;
        if (tint != Color.white) { outTex.SetPixels32(px); outTex.Apply(); }
        var safe = System.Text.RegularExpressions.Regex.Replace(sp.name, "[^A-Za-z0-9_-]", "_");
        if (safe.Length > 40) safe = safe.Substring(0, 40);
        var md5 = System.Security.Cryptography.MD5.Create().ComputeHash(Encoding.UTF8.GetBytes(key));
        var file = safe + "_" + System.BitConverter.ToString(md5, 0, 4).Replace("-", "").ToLowerInvariant() + ".png";
        File.WriteAllBytes(Path.Combine(outDir, "img", file), outTex.EncodeToPNG());
        Object.DestroyImmediate(outTex);
        spriteFiles[key] = file; spriteWhite[key] = white;
        return file;
    }
}
