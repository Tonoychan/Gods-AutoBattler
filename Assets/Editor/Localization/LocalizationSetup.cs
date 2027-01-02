using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Tools > Localization > Import Strings: makes what the languages need if it is missing (the Noto fallback fonts for
/// Hindi / Korean / Japanese / Chinese, the Localization settings, a Locale per <see cref="Loc.Languages"/>, the "UI"
/// string table) and fills the table from Assets/Localization/ui-strings.tsv (a column per locale code, "en" first;
/// \n for a line break). Export Untranslated lists the prefabs' texts the file lacks, for translators.
/// </summary>
public static class LocalizationSetup
{
    const string Dir = "Assets/Localization";
    const string Source = Dir + "/ui-strings.tsv";
    const string HindiShaped = Dir + "/ui-strings.hi-shaped.tsv";   // tools/loc/shape_hindi.py: TextMeshPro can't shape Devanagari
    const string FontDir = "Assets/UI/Fonts/Noto";

    [MenuItem("Tools/Localization/Import Strings")]
    public static void Import() => Debug.Log(ImportAll());

    public static string ImportAll()
    {
        Directory.CreateDirectory(Dir + "/Locales");
        Directory.CreateDirectory(Dir + "/Tables");
        MakeFonts();

        var settings = LocalizationEditorSettings.ActiveLocalizationSettings;
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<LocalizationSettings>();
            AssetDatabase.CreateAsset(settings, Dir + "/LocalizationSettings.asset");
            LocalizationEditorSettings.ActiveLocalizationSettings = settings;
        }
        foreach (var (code, _) in Loc.Languages)
        {
            var id = new LocaleIdentifier(code);
            if (LocalizationEditorSettings.GetLocale(id) != null) continue;
            var locale = Locale.CreateLocale(id);
            AssetDatabase.CreateAsset(locale, $"{Dir}/Locales/{code}.asset");
            LocalizationEditorSettings.AddLocale(locale);
        }

        var collection = LocalizationEditorSettings.GetStringTableCollection(Loc.Table)
                         ?? LocalizationEditorSettings.CreateStringTableCollection(Loc.Table, Dir + "/Tables");
        foreach (var locale in LocalizationEditorSettings.GetLocales())
            if (collection.GetTable(locale.Identifier) == null) collection.AddNewTable(locale.Identifier);

        var lines = File.ReadAllLines(Source, Encoding.UTF8).Where(l => l.Trim().Length > 0 && !l.StartsWith("#")).ToList();
        var head = lines[0].Split('\t');
        int rows = 0;
        foreach (var line in lines.Skip(1))
        {
            var cells = line.Split('\t');
            string key = Unescape(cells[0]);
            if (key.Length == 0) continue;
            if (collection.SharedData.GetEntry(key) == null) collection.SharedData.AddKey(key);
            for (int c = 0; c < head.Length && c < cells.Length; c++)
            {
                if (collection.GetTable(new LocaleIdentifier(head[c].Trim())) is not StringTable table) continue;
                string value = Unescape(cells[c]);
                if (value.Length == 0) continue;
                table.AddEntry(key, value);
                EditorUtility.SetDirty(table);
            }
            rows++;
        }
        // Hindi as drawn: the pre-shaped strings replace the readable ones
        int shaped = 0;
        if (File.Exists(HindiShaped) && collection.GetTable(new LocaleIdentifier("hi")) is StringTable hiTable)
        {
            foreach (var line in File.ReadAllLines(HindiShaped, Encoding.UTF8).Skip(1).Where(l => l.Length > 0 && !l.StartsWith("#") && !l.StartsWith("en\t")))
            {
                var cells = line.Split('\t');
                if (cells.Length < 2 || collection.SharedData.GetEntry(Unescape(cells[0])) == null) continue;
                hiTable.AddEntry(Unescape(cells[0]), Unescape(cells[1]));
                shaped++;
            }
            EditorUtility.SetDirty(hiTable);
        }
        EditorUtility.SetDirty(collection.SharedData);
        AssetDatabase.SaveAssets();
        return $"Localization: {rows} strings x {head.Length} languages imported into table {Loc.Table}; {shaped} Hindi strings pre-shaped";
    }

    static string Unescape(string s) => s.Trim().Replace("\\n", "\n");

    /// <summary>A dynamic TextMeshPro font per Noto file, added to TMP Settings' fallbacks (so every font can draw them).</summary>
    static void MakeFonts()
    {
        var fallbacks = (TMP_Settings.fallbackFontAssets ?? new List<TMP_FontAsset>()).Where(f => f != null).ToList();
        foreach (var ttf in Directory.GetFiles(FontDir).Where(f => f.EndsWith(".ttf") || f.EndsWith(".otf")))
        {
            string path = Path.ChangeExtension(ttf, null).Replace('\\', '/') + " SDF.asset";
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (fa == null)
            {
                var font = AssetDatabase.LoadAssetAtPath<Font>(ttf.Replace('\\', '/'));
                fa = TMP_FontAsset.CreateFontAsset(font, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                fa.name = Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(fa, path);
                fa.atlasTextures[0].name = fa.name + " Atlas";
                fa.material.name = fa.name + " Material";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
                AssetDatabase.AddObjectToAsset(fa.material, fa);
                // the atlas fills at runtime: don't ship what the editor drew (the property is internal)
                var so = new SerializedObject(fa);
                so.FindProperty("m_ClearDynamicDataOnBuild").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(fa);
            }
            if (!fallbacks.Contains(fa)) fallbacks.Add(fa);
        }
        TMP_Settings.fallbackFontAssets = fallbacks;
        EditorUtility.SetDirty(TMP_Settings.instance);
    }

    /// <summary>Tools > Localization > Check Languages: every screen in every language (Logs/LanguageCheck.txt): the
    /// translated labels that overflow even shrunk to Loc.MinShrink. Shorten those translations in the TSV.</summary>
    [MenuItem("Tools/Localization/Check Languages")]
    public static void CheckLanguagesMenu()
    {
        var report = CheckLanguages();
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/LanguageCheck.txt", report, Encoding.UTF8);
        Debug.Log("Language check: Logs/LanguageCheck.txt\n" + report);
    }

    public static string CheckLanguages(string only = null)
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection(Loc.Table);
        var sb = new StringBuilder();
        foreach (var (code, _) in Loc.Languages)
        {
            if (code == "en" || collection.GetTable(new LocaleIdentifier(code)) is not StringTable table) continue;
            var map = table.Values.Where(e => e.SharedEntry != null && !string.IsNullOrEmpty(e.Value)).ToDictionary(e => e.SharedEntry.Key, e => e.Value);
            string r = UiOverlapCheck.CheckAllPrefabs(only, s => s != null && map.TryGetValue(s, out var v) ? v : s);
            sb.AppendLine($"== {code}").Append(r);
        }
        return sb.ToString();
    }

    [MenuItem("Tools/Localization/Export Untranslated")]
    public static void Export()
    {
        var have = new HashSet<string>(File.ReadAllLines(Source, Encoding.UTF8).Skip(1).Select(l => Unescape(l.Split('\t')[0])));
        var found = new SortedSet<string>();
        foreach (var f in Directory.GetFiles("Assets/UI/Prefabs", "*.prefab", SearchOption.AllDirectories))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), @"m_text: (.*)"))
            {
                string t = m.Groups[1].Value.Trim();
                if (t.Length > 1 && (t[0] == '"' || t[0] == '\'')) t = t.Substring(1, t.Length - 2);
                t = Regex.Unescape(t.Replace("''", "'"));
                if (Regex.IsMatch(t, "[A-Za-z]{2}") && !have.Contains(t)) found.Add(t.Replace("\n", "\\n"));
            }
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/untranslated.tsv", "en\n" + string.Join("\n", found), Encoding.UTF8);
        Debug.Log($"Localization: {found.Count} prefab texts not in {Source} -> Logs/untranslated.tsv (sample data in them, names and numbers, need no translation)");
    }
}
