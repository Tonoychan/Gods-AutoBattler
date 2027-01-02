using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

/// <summary>
/// The game's languages (Unity Localization, string table "UI", keyed by the English text; source
/// Assets/Localization/ui-strings.tsv, imported by Tools > Localization > Import Strings). Every TextMeshPro text is
/// watched: when it shows an English string the table has, it shows the chosen language's instead, so prefab labels
/// and exact strings set from code need no changes. Text built at runtime ("4 of 5 left today") needs <see cref="T"/>.
/// The choice is saved in PlayerPrefs "settings.language"; English until the player picks another.
/// </summary>
public static class Loc
{
    public const string Table = "UI";
    const string PrefKey = "settings.language";

    /// <summary>(locale code, the language's own name), in the Settings picker's order.</summary>
    public static readonly (string code, string name)[] Languages =
    {
        ("en", "English"), ("hi", "\uE900\u0939\uE901\u0926\u0940"),   // हिन्दी pre-shaped (tools/loc/shape_hindi.py prints it)
        ("es", "Español"), ("pt-BR", "Português (Brasil)"), ("id", "Bahasa Indonesia"),
        ("ko", "한국어"), ("ja", "日本語"), ("vi", "Tiếng Việt"), ("fr", "Français"), ("zh-Hans", "简体中文"),
    };

    public static string Current { get; private set; } = "en";
    public static string CurrentName => Languages.FirstOrDefault(l => l.code == Current).name ?? "English";
    public static event Action Changed;

    static Dictionary<string, string> map = new Dictionary<string, string>();   // English -> current language
    // what each text showed last: its English and what we put there (ours, so not translated again)
    static readonly Dictionary<TMP_Text, (string en, string shown)> seen = new Dictionary<TMP_Text, (string, string)>();
    static bool ready;
    static List<TMP_FontAsset> originalOrder;   // TMP Settings' fallbacks as saved (the editor puts them back after Play)
    // texts seen changing while TextMeshPro draws them: a text set inside its own callback isn't drawn, so the
    // translation goes on just before the canvases render (at most a frame later)
    static readonly List<TMP_Text> pending = new List<TMP_Text>();
    /// <summary>A translation may shrink to this share of the label's size to fit (English never shrinks more than it did).</summary>
    public const float MinShrink = 0.65f;
    // labels a translation made shrink-to-fit: their own size settings, to put back for English
    static readonly Dictionary<TMP_Text, (bool auto, float size, float min, float max)> shrunk = new Dictionary<TMP_Text, (bool, float, float, float)>();

    // keys with {0} / {1} ("Clear campaign {0}"): any text they match, the numbers carried into the translation
    static List<(System.Text.RegularExpressions.Regex match, string text)> patterns = new List<(System.Text.RegularExpressions.Regex, string)>();

    /// <summary>The current language's text for an English string (the English when it has none): an exact entry, or a
    /// {0} pattern ("Summon {0} times" -> "Invocar 3 veces").</summary>
    public static string T(string english)
    {
        if (english == null) return null;
        if (map.TryGetValue(english, out var s)) return s;
        foreach (var (match, text) in patterns)
        {
            var m = match.Match(english);
            if (!m.Success) continue;
            var args = new object[m.Groups.Count - 1];
            for (int i = 1; i < m.Groups.Count; i++) args[i - 1] = m.Groups[i].Value;
            try { return string.Format(text, args); } catch (FormatException) { return english; }
        }
        return english;
    }

    static List<(System.Text.RegularExpressions.Regex, string)> PatternsOf(Dictionary<string, string> entries) => entries
        .Where(e => e.Key.Contains("{0}"))
        .Select(e => (new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(e.Key).Replace(@"\{0}", "(.+?)").Replace(@"\{1}", "(.+?)") + "$"), e.Value))
        .ToList();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Start()
    {
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);   // the editor keeps statics between Play sessions
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
        Canvas.willRenderCanvases -= Pump;
        Canvas.willRenderCanvases += Pump;
        SetLanguage(PlayerPrefs.GetString(PrefKey, "en"), save: false);
    }

#if UNITY_EDITOR
    // a script reload during Play (the editor recompiling) doesn't run RuntimeInitializeOnLoadMethod again
    [UnityEditor.InitializeOnLoadMethod]
    static void AfterEditorReload()
    {
        if (Application.isPlaying) UnityEditor.EditorApplication.delayCall += Start;
        // the reordered fallbacks live in the TMP Settings asset: put its saved order back when Play stops
        UnityEditor.EditorApplication.playModeStateChanged += state =>
        {
            if (state != UnityEditor.PlayModeStateChange.ExitingPlayMode || originalOrder == null || TMP_Settings.fallbackFontAssets == null) return;
            TMP_Settings.fallbackFontAssets.Clear();
            TMP_Settings.fallbackFontAssets.AddRange(originalOrder);
            originalOrder = null;
        };
    }
#endif

    public static void SetLanguage(string code, bool save = true)
    {
        if (Languages.All(l => l.code != code)) code = "en";
        try
        {
            if (!ready) { LocalizationSettings.InitializationOperation.WaitForCompletion(); ready = true; }
            var locale = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier(code));
            var next = new Dictionary<string, string>();
            if (locale != null && code != "en")
            {
                LocalizationSettings.SelectedLocale = locale;
                var table = LocalizationSettings.StringDatabase.GetTableAsync(Table, locale).WaitForCompletion();
                if (table != null)
                    foreach (var e in table.Values)
                        if (!string.IsNullOrEmpty(e.Value) && e.SharedEntry != null) next[e.SharedEntry.Key] = e.Value;
            }
            else if (locale != null) LocalizationSettings.SelectedLocale = locale;
            map = next;
            patterns = PatternsOf(next);
        }
        catch (Exception e) { Debug.LogWarning("Loc: " + e.Message); map = new Dictionary<string, string>(); patterns.Clear(); code = "en"; }
        Current = code;
        if (save) { PlayerPrefs.SetString(PrefKey, code); PlayerPrefs.Save(); }
        OrderFallbackFonts(code);
        Reapply();
        Changed?.Invoke();
    }

    /// <summary>The language's own font first among TextMeshPro's fallbacks (Japanese and Chinese share characters
    /// but draw them differently).</summary>
    static void OrderFallbackFonts(string code)
    {
        var list = TMP_Settings.fallbackFontAssets;
        if (list == null) return;
        originalOrder ??= list.ToList();
        string want = code switch { "hi" => "Devanagari", "ko" => "KR", "ja" => "JP", "zh-Hans" => "SC", _ => null };
        if (want == null) return;
        var f = list.FirstOrDefault(x => x != null && x.name.Contains("Noto") && x.name.Contains(want));
        if (f == null) return;
        list.Remove(f);
        list.Insert(0, f);
    }

    /// <summary>Every text already on screen in the new language (back to its English first).</summary>
    static void Reapply()
    {
        foreach (var t in seen.Keys.ToList())
        {
            if (t == null) { seen.Remove(t); continue; }
            var en = seen[t].en;
            var shown = T(en);
            seen[t] = (en, shown);
            Fit(t, shown != en);
            if (t.text != shown) t.text = shown;
        }
        foreach (var t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!seen.ContainsKey(t)) OnTextChanged(t);
    }

    /// <summary>A translated label may shrink to fit its box (translations run longer); English gets its own settings back.</summary>
    static void Fit(TMP_Text t, bool translated)
    {
        if (translated)
        {
            if (shrunk.ContainsKey(t)) return;
            shrunk[t] = (t.enableAutoSizing, t.fontSize, t.fontSizeMin, t.fontSizeMax);
            float max = t.enableAutoSizing ? t.fontSizeMax : t.fontSize;
            t.fontSizeMax = max;
            t.fontSizeMin = Mathf.Min(t.enableAutoSizing ? t.fontSizeMin : max, max * MinShrink);
            t.enableAutoSizing = true;
        }
        else if (shrunk.Remove(t, out var o))
        {
            t.enableAutoSizing = o.auto;
            t.fontSizeMin = o.min;
            t.fontSizeMax = o.max;
            t.fontSize = o.size;
        }
    }

    static void Pump()
    {
        if (pending.Count == 0) return;
        var now = pending.ToArray();
        pending.Clear();
        foreach (var t in now)
        {
            if (t == null || !seen.TryGetValue(t, out var s)) continue;
            Fit(t, s.shown != s.en);
            if (t.text != s.shown) t.text = s.shown;
        }
    }

    static void OnTextChanged(UnityEngine.Object obj)
    {
        if (obj is not TMP_Text t) return;
        string cur = t.text;
        if (seen.TryGetValue(t, out var s) && s.shown == cur) return;   // ours, or nothing new
        if (cur == null || t.GetComponentInParent<TMP_InputField>() is { } field && field.textComponent == t) { seen[t] = (cur, cur); return; }   // what a player types stays as typed
        var shown = T(cur);
        seen[t] = (cur, shown);
        if (shown != cur || shrunk.ContainsKey(t)) pending.Add(t);
        if (seen.Count > 20000)
        {
            foreach (var dead in seen.Keys.Where(k => k == null).ToList()) seen.Remove(dead);
            foreach (var dead in shrunk.Keys.Where(k => k == null).ToList()) shrunk.Remove(dead);
        }
    }
}
