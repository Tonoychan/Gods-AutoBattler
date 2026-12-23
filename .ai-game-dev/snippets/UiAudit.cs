using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class UiAudit
{
    static Rect Box(RectTransform rt) { var c = new Vector3[4]; rt.GetWorldCorners(c); return Rect.MinMaxRect(c.Min(p => p.x), c.Min(p => p.y), c.Max(p => p.x), c.Max(p => p.y)); }
    static Rect And(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Max(a.xMin, b.xMin), Mathf.Max(a.yMin, b.yMin), Mathf.Max(Mathf.Max(a.xMin, b.xMin), Mathf.Min(a.xMax, b.xMax)), Mathf.Max(Mathf.Max(a.yMin, b.yMin), Mathf.Min(a.yMax, b.yMax)));
    static Rect Ink(TMP_Text t)
    {
        t.ForceMeshUpdate();
        var b = t.textBounds; if (b.size.x <= 0 || b.size.x > 1e5f) return new Rect();
        var m = t.transform.localToWorldMatrix; Vector3 lo = m.MultiplyPoint(b.min), hi = m.MultiplyPoint(b.max);
        return Rect.MinMaxRect(Mathf.Min(lo.x, hi.x), Mathf.Min(lo.y, hi.y), Mathf.Max(lo.x, hi.x), Mathf.Max(lo.y, hi.y));
    }
    static string Path(Transform t, Transform top) { var s = t.name; while (t.parent != null && t.parent != top) { t = t.parent; s = t.name + "/" + s; } return s; }
    static float Alpha(Transform t) { float a = 1; foreach (var g in t.GetComponentsInParent<CanvasGroup>()) a *= g.alpha; return a; }

    /// <summary>What looks wrong in everything that is drawn under a transform.</summary>
    public static string Lint(Transform top)
    {
        var sb = new StringBuilder();
        float k = top.lossyScale.x;
        var screen = Box((RectTransform)top.GetComponentInParent<Canvas>().rootCanvas.transform);
        var texts = new List<(TMP_Text t, Rect ink, Rect seen)>();
        foreach (var t in top.GetComponentsInChildren<TMP_Text>())
        {
            if (!t.isActiveAndEnabled || string.IsNullOrWhiteSpace(t.text) || t.color.a < 0.05f || Alpha(t.transform) < 0.05f) continue;
            var ink = Ink(t); if (ink.width <= 0) continue;
            var seen = ink; foreach (var m in t.GetComponentsInParent<RectMask2D>()) seen = And(seen, Box((RectTransform)m.transform)); foreach (var m in t.GetComponentsInParent<Mask>()) seen = And(seen, Box((RectTransform)m.transform));
            if (seen.width < 2 * k || seen.height < 2 * k) continue;
            bool scroll = t.GetComponentInParent<ScrollRect>() != null;
            var box = Box(t.rectTransform);
            string at = Path(t.transform, top) + $" \"{(t.text.Length > 40 ? t.text.Substring(0, 40) : t.text).Replace('\n', ' ')}\"";
            if (t.isTextTruncated) sb.AppendLine("CUT " + at);
            if (ink.width > box.width + 4 * k && box.width > 4 * k) sb.AppendLine($"WIDER by {(ink.width - box.width) / k:0} {at}");
            if (ink.height > box.height + 10 * k && box.height > 4 * k && t.textInfo.lineCount > 1) sb.AppendLine($"TALLER by {(ink.height - box.height) / k:0} {at}");
            if (!scroll && (ink.xMin < screen.xMin - k || ink.xMax > screen.xMax + k || ink.yMin < screen.yMin - k || ink.yMax > screen.yMax + k)) sb.AppendLine("OFF SCREEN " + at);
            var card = t.transform.parent == null ? null : t.transform.parent.GetComponentsInParent<Image>().FirstOrDefault(i => i.enabled && i.sprite != null && i.color.a > 0.3f);
            if (card != null) { var c = Box(card.rectTransform); if (ink.xMin < c.xMin - 3 * k || ink.xMax > c.xMax + 3 * k || ink.yMin < c.yMin - 8 * k || ink.yMax > c.yMax + 8 * k) if (!(Mathf.Min(c.width, c.height) < 110 * k && t.transform.parent == card.transform && And(c, ink).height < 1)) sb.AppendLine($"OUT OF CARD {card.name}: {at}"); }
            texts.Add((t, ink, seen));
        }
        for (int i = 0; i < texts.Count; i++)
            for (int j = i + 1; j < texts.Count; j++)
            {
                var o = And(texts[i].seen, texts[j].seen);
                if (o.width > 6 * k && o.height > 9 * k) sb.AppendLine($"OVERLAP {Path(texts[i].t.transform, top)} \"{texts[i].t.text}\" AND {Path(texts[j].t.transform, top)} \"{texts[j].t.text}\"".Replace('\n', ' '));
            }
        return sb.ToString();
    }

    /// <summary>The screen on top of the main canvas, a picture of it, and what looks wrong.</summary>
    public static async Task<string> Shoot(string name, string dir, Transform top = null)
    {
        await Task.Delay(350);
        System.IO.Directory.CreateDirectory(dir);
        ScreenCapture.CaptureScreenshot($"{dir}/{name}.png");
        await Task.Delay(120);
        if (top == null)
        {
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode != RenderMode.WorldSpace).OrderBy(c => c.sortingOrder).ToList();
            var sb = new StringBuilder();
            foreach (var c in canvases)
            {
                // from the last full-screen child on: what is under it can't be seen
                var kids = c.transform.Cast<Transform>().Where(t => t.gameObject.activeInHierarchy).ToList();
                int from = kids.FindLastIndex(t => t.TryGetComponent<Image>(out var i) && i.enabled && i.color.a > 0.98f && Box((RectTransform)t).width >= Box((RectTransform)c.transform).width - 1);
                foreach (var t in kids.Skip(Mathf.Max(0, from))) { var found = Lint(t); if (found.Length > 0) sb.Append($"[{t.name}]\n{found}"); }
            }
            return $"=== {name}\n{sb}";
        }
        return $"=== {name}\n{Lint(top)}";
    }

    const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
    public static string Dir = System.IO.Directory.CreateDirectory("Temp/UiAudit").FullName;
    static readonly StringBuilder log = new StringBuilder();
    public static string Log { get { var s = log.ToString(); log.Clear(); return s; } }
    public static TownController Town => Object.FindAnyObjectByType<TownController>();
    public static object Field(object on, string name) => on.GetType().GetField(name, F).GetValue(on);
    public static void CloseAll() => typeof(TownController).GetMethod("CloseScreens", F).Invoke(Town, null);
    public static object Call(object on, string method, params object[] a)
    {
        var mi = on.GetType().GetMethods(F).First(x => x.Name == method && x.GetParameters().Length >= a.Length);
        return mi.Invoke(on, mi.GetParameters().Select((p, i) => i < a.Length ? a[i] : p.HasDefaultValue ? p.DefaultValue : null).ToArray());
    }
    /// <summary>Opens one of the Town's screens (its field, a method, its arguments) after closing the others.</summary>
    public static async Task Screen(string name, string field, string method = "Open", object arg = null, int wait = 700, string then = null, object thenArg = null)
    {
        try
        {
            CloseAll();
            await Task.Delay(60);
            var on = Field(Town, field);
            if (arg != null) Call(on, method, arg); else Call(on, method);
            if (then != null) { await Task.Delay(400); if (thenArg != null) Call(on, then, thenArg); else Call(on, then); }
            await Task.Delay(wait);
            log.Append(await Shoot(name, Dir));
        }
        catch (System.Exception e) { log.AppendLine($"=== {name} ERROR {(e.InnerException ?? e).Message}"); }
    }
    public static async Task Shot(string name, int wait = 400) { await Task.Delay(wait); log.Append(await Shoot(name, Dir)); }
    public static bool Press(string text, Transform under = null)
    {
        var b = (under != null ? under.GetComponentsInChildren<Button>() : Object.FindObjectsByType<Button>(FindObjectsSortMode.None)).FirstOrDefault(x => x.isActiveAndEnabled && (x.name == text || x.GetComponentsInChildren<TMP_Text>().Any(t => t.text == text)));
        if (b == null) { log.AppendLine($"no button {text}"); return false; }
        b.onClick.Invoke();
        return true;
    }

    public static async Task Scene(string name, string shot, int wait)
    {
        SceneTransition.Load(name);
        for (int i = 0; i < 150 && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != name; i++) await Task.Delay(100);
        await Shot(shot, wait);
    }
    public static async Task On(object on, string method, object arg, string shot, int wait = 900)
    {
        try { if (arg != null) Call(on, method, arg); else Call(on, method); } catch (System.Exception e) { log.AppendLine($"=== {shot} ERROR {(e.InnerException ?? e).Message}"); return; }
        await Shot(shot, wait);
    }
}
