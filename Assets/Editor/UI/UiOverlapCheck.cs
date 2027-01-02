using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > UI > Check Overlaps: loads every screen prefab into a canvas at 16:9, 20:9 and 4:3 and lists text that runs
/// out of its box, text drawn over other text, and text off the screen (Logs/UiOverlapCheck.txt). The prefabs hold the
/// builders' sample text, so run <see cref="Check"/> on live screens in Play mode too for real data.
/// </summary>
public static class UiOverlapCheck
{
    const string ScreenDir = "Assets/UI/Prefabs/Screens";
    static readonly Vector2[] Sizes = { new Vector2(1920, 1080), new Vector2(2400, 1080), new Vector2(1920, 1440) };
    const float Slack = 4f;   // canvas units a glyph may poke out (outlines, italics)

    [MenuItem("Tools/UI/Check Overlaps")]
    public static void Menu()
    {
        var report = CheckAllPrefabs();
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/UiOverlapCheck.txt", report);
        Debug.Log("UI overlap check: Logs/UiOverlapCheck.txt\n" + report);
    }

    /// <param name="translate">A language's text for an English string (LocalizationSetup.CheckLanguages): each screen is
    /// shown in it, translated labels shrink like Loc does, and only those that still don't fit are listed.</param>
    public static string CheckAllPrefabs(string only = null, System.Func<string, string> translate = null)
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            foreach (var path in Directory.GetFiles(ScreenDir, "*.prefab").OrderBy(p => p))
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (only != null && name != only) continue;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var found = new SortedSet<string>();
                foreach (var size in Sizes)
                {
                    var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
                    SceneManager_Move(canvasGo, scene);
                    canvasGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                    var crt = (RectTransform)canvasGo.transform;
                    crt.sizeDelta = size;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    var rt = (RectTransform)go.transform;
                    rt.SetParent(crt, false);
                    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                    go.SetActive(true);
                    var translated = new HashSet<string>();
                    if (translate != null)
                        foreach (var t in rt.GetComponentsInChildren<TMP_Text>(true))
                        {
                            string tr = translate(t.text);
                            if (tr == t.text) continue;
                            float max = t.enableAutoSizing ? t.fontSizeMax : t.fontSize;
                            t.fontSizeMax = max;
                            t.fontSizeMin = Mathf.Min(t.enableAutoSizing ? t.fontSizeMin : max, max * Loc.MinShrink);
                            t.enableAutoSizing = true;
                            t.text = tr;
                            translated.Add(Short(tr));
                        }
                    foreach (var line in Check(rt, crt))
                        if (translate == null || (!line.StartsWith("text over text") && translated.Any(tr => line.EndsWith($"\"{tr}\""))))
                            found.Add($"{line} @{size.x}x{size.y}");
                    Object.DestroyImmediate(canvasGo);
                }
                // the same problem at several sizes reads as one line with its sizes
                foreach (var g in found.GroupBy(l => l.Substring(0, l.LastIndexOf(" @"))))
                    sb.AppendLine($"{name}: {g.Key} [{string.Join(" ", g.Select(l => l.Substring(l.LastIndexOf('@') + 1)))}]");
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
        return sb.Length == 0 ? "no problems found\n" : sb.ToString();
    }

    /// <summary>Renders one screen prefab at a canvas size to a PNG (for looking at what <see cref="Check"/> found).</summary>
    public static string Snapshot(string screen, int w, int h, string png)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var rtex = new RenderTexture(w, h, 24);
        try
        {
            var camGo = new GameObject("Cam", typeof(Camera));
            SceneManager_Move(camGo, scene);
            var cam = camGo.GetComponent<Camera>();
            cam.scene = scene;
            cam.orthographic = true; cam.orthographicSize = h / 2f;
            cam.transform.position = new Vector3(0, 0, -100);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.2f, 0.2f, 0.2f);
            cam.targetTexture = rtex;
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            SceneManager_Move(canvasGo, scene);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            var crt = (RectTransform)canvasGo.transform;
            crt.sizeDelta = new Vector2(w, h);
            crt.position = Vector3.zero;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{ScreenDir}/{screen}.prefab"), scene);
            var rt = (RectTransform)go.transform;
            rt.SetParent(crt, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.SetActive(true);
            Canvas.ForceUpdateCanvases();
            foreach (var lg in rt.GetComponentsInChildren<LayoutGroup>(false).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)lg.transform);
            foreach (var t in rt.GetComponentsInChildren<TMP_Text>(false)) t.ForceMeshUpdate();
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rtex;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = prev;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(png));
            File.WriteAllBytes(png, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return png;
        }
        finally { rtex.Release(); EditorSceneManager.ClosePreviewScene(scene); }
    }

    static void SceneManager_Move(GameObject go, UnityEngine.SceneManagement.Scene scene) =>
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);

    /// <summary>Problems under <paramref name="root"/>; <paramref name="screen"/> is the canvas (its rect is the screen).</summary>
    public static List<string> Check(RectTransform root, RectTransform screen)
    {
        Canvas.ForceUpdateCanvases();
        foreach (var lg in root.GetComponentsInChildren<LayoutGroup>(false).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)lg.transform);
        Canvas.ForceUpdateCanvases();

        var screenRect = WorldRect(screen, screen.rect);
        var items = new List<(TMP_Text t, Rect r, string path)>();
        var problems = new List<string>();
        foreach (var t in root.GetComponentsInChildren<TMP_Text>(false))
        {
            if (!t.enabled || string.IsNullOrWhiteSpace(t.text) || t.color.a < 0.05f || Hidden(t.transform)) continue;
            t.ForceMeshUpdate();
            if (t.textInfo.characterCount == 0) continue;
            var b = t.textBounds;
            var own = t.rectTransform.rect;
            var drawn = new Rect(b.min.x, b.min.y, b.size.x, b.size.y);
            string path = NodePath(t.transform, root);
            if (t.overflowMode == TextOverflowModes.Overflow &&
                (drawn.xMin < own.xMin - Slack || drawn.xMax > own.xMax + Slack || drawn.yMin < own.yMin - Slack || drawn.yMax > own.yMax + Slack))
                problems.Add($"overflows its box: {path} \"{Short(t.text)}\"");
            else if (t.overflowMode == TextOverflowModes.Ellipsis && t.isTextTruncated)
                problems.Add($"cut short (...): {path} \"{Short(t.text)}\"");
            var world = WorldRect(t.rectTransform, drawn);
            var clip = ClipRect(t.transform);
            if (clip == null && !Inside(world, screenRect)) problems.Add($"off the screen: {path} \"{Short(t.text)}\"");
            if (clip is { } c) { if (!world.Overlaps(c)) continue; world = Intersect(world, c); }
            items.Add((t, world, path));
        }
        for (int i = 0; i < items.Count; i++)
            for (int j = i + 1; j < items.Count; j++)
            {
                var (a, ra, pa) = items[i];
                var (b, rb, pb) = items[j];
                if (!ra.Overlaps(rb)) continue;
                var x = Intersect(ra, rb);
                if (x.width * x.height < 0.2f * Mathf.Min(ra.width * ra.height, rb.width * rb.height)) continue;
                if (a.text == b.text) continue;   // a drop-shadow copy of the same text
                problems.Add($"text over text: {pa} \"{Short(a.text)}\" / {pb} \"{Short(b.text)}\"");
            }
        return problems;
    }

    static bool Hidden(Transform t)
    {
        for (; t != null; t = t.parent)
            if (t.TryGetComponent<CanvasGroup>(out var g) && g.alpha < 0.05f) return true;
        return false;
    }

    static Rect? ClipRect(Transform t)
    {
        Rect? clip = null;
        for (var p = t.parent; p != null; p = p.parent)
        {
            if (!(p.TryGetComponent<RectMask2D>(out _) || p.TryGetComponent<Mask>(out _))) continue;
            var r = WorldRect((RectTransform)p, ((RectTransform)p).rect);
            clip = clip is { } c ? Intersect(c, r) : r;
        }
        return clip;
    }

    static Rect WorldRect(RectTransform rt, Rect local)
    {
        var a = rt.TransformPoint(local.min);
        var b = rt.TransformPoint(local.max);
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    static bool Inside(Rect a, Rect outer) =>
        a.xMin >= outer.xMin - Slack && a.xMax <= outer.xMax + Slack && a.yMin >= outer.yMin - Slack && a.yMax <= outer.yMax + Slack;

    static Rect Intersect(Rect a, Rect b) =>
        Rect.MinMaxRect(Mathf.Max(a.xMin, b.xMin), Mathf.Max(a.yMin, b.yMin), Mathf.Min(a.xMax, b.xMax), Mathf.Min(a.yMax, b.yMax));

    static string NodePath(Transform t, Transform root)
    {
        var parts = new List<string>();
        for (; t != null && t != root; t = t.parent) parts.Add(t.name);
        parts.Reverse();
        return string.Join("/", parts);
    }

    static string Short(string s)
    {
        s = System.Text.RegularExpressions.Regex.Replace(s, "<[^>]+>", "").Replace("\n", " ");
        return s.Length > 40 ? s.Substring(0, 40) + "…" : s;
    }
}
