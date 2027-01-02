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
        ("en", "English"), ("hi", "हिन्दी"), ("es", "Español"), ("pt-BR", "Português (Brasil)"), ("id", "Bahasa Indonesia"),
        ("ko", "한국어"), ("ja", "日本語"), ("vi", "Tiếng Việt"), ("fr", "Français"), ("zh-Hans", "简体中文"),
    };

    public static string Current { get; private set; } = "en";
    public static string CurrentName => Languages.FirstOrDefault(l => l.code == Current).name ?? "English";
    public static event Action Changed;

    static Dictionary<string, string> map = new Dictionary<string, string>();   // English -> current language
    // what each text showed last: its English and what we put there (ours, so not translated again)
    static readonly Dictionary<TMP_Text, (string en, string shown)> seen = new Dictionary<TMP_Text, (string, string)>();
    static bool ready;

    /// <summary>The current language's text for an English string (the English when it has none).</summary>
    public static string T(string english) => english != null && map.TryGetValue(english, out var s) ? s : english;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Start()
    {
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);   // the editor keeps statics between Play sessions
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
        SetLanguage(PlayerPrefs.GetString(PrefKey, "en"), save: false);
    }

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
        }
        catch (Exception e) { Debug.LogWarning("Loc: " + e.Message); map = new Dictionary<string, string>(); code = "en"; }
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
            if (t.text != shown) t.text = shown;
        }
        foreach (var t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!seen.ContainsKey(t)) OnTextChanged(t);
    }

    static void OnTextChanged(UnityEngine.Object obj)
    {
        if (obj is not TMP_Text t) return;
        string cur = t.text;
        if (seen.TryGetValue(t, out var s) && s.shown == cur) return;   // ours, or nothing new
        if (cur == null || t.GetComponentInParent<TMP_InputField>() is { } field && field.textComponent == t) { seen[t] = (cur, cur); return; }   // what a player types stays as typed
        var shown = T(cur);
        seen[t] = (cur, shown);
        if (shown != cur) t.text = shown;
        if (seen.Count > 20000) foreach (var dead in seen.Keys.Where(k => k == null).ToList()) seen.Remove(dead);
    }
}
