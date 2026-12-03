using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Heroes > Skill Creator
/// Create and edit skills and status effects. Skills are built from a trigger, targeting, a delivery
/// and a list of actions; effects from a list of behaviours. Assign skills to heroes in the Hero Creator.
/// </summary>
public class SkillCreatorWindow : EditorWindow
{
    public const string SkillsFolder = "Assets/Heroes/Skills";
    public const string EffectsFolder = "Assets/Heroes/StatusEffects";
    const float ListWidth = 230f;

    enum Tab { Skills, StatusEffects }

    Tab tab;
    List<SkillDefinition> skills = new List<SkillDefinition>();
    List<StatusEffectDefinition> effects = new List<StatusEffectDefinition>();
    ScriptableObject selected;
    SerializedObject so;
    Vector2 listScroll, editScroll;
    string search = "", newName = "";

    static GUIStyle header, itemTitle, itemSub;

    [MenuItem("Tools/Heroes/Skill Creator")]
    public static void Open() => Open(null);

    public static void Open(UnityEngine.Object asset)
    {
        var w = GetWindow<SkillCreatorWindow>("Skill Creator");
        w.minSize = new Vector2(760, 520);
        w.Refresh();
        if (asset is SkillDefinition s) { w.tab = Tab.Skills; w.Select(s); }
        else if (asset is StatusEffectDefinition e) { w.tab = Tab.StatusEffects; w.Select(e); }
    }

    void OnEnable()
    {
        Refresh();
        Undo.undoRedoPerformed += OnUndo;
    }

    void OnDisable() => Undo.undoRedoPerformed -= OnUndo;
    void OnUndo() { so?.Update(); Repaint(); }
    void OnProjectChange() { Refresh(); Repaint(); }

    void Refresh()
    {
        skills = Find<SkillDefinition>().OrderBy(s => s.category).ThenBy(s => s.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
        effects = Find<StatusEffectDefinition>().OrderBy(e => e.kind).ThenBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
        if (selected == null) so = null;
    }

    static IEnumerable<T> Find<T>() where T : UnityEngine.Object =>
        AssetDatabase.FindAssets("t:" + typeof(T).Name)
            .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(a => a != null);

    void Select(ScriptableObject asset)
    {
        selected = asset;
        so = asset != null ? new SerializedObject(asset) : null;
        GUI.FocusControl(null);
    }

    // ------------------------------------------------------------------ GUI

    void OnGUI()
    {
        if (header == null)
        {
            header = new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 };
            itemTitle = new GUIStyle(EditorStyles.boldLabel) { clipping = TextClipping.Clip };
            itemSub = new GUIStyle(EditorStyles.miniLabel) { clipping = TextClipping.Clip };
        }

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            var newTab = (Tab)GUILayout.Toolbar((int)tab, new[] { $"Skills ({skills.Count})", $"Status Effects ({effects.Count})" },
                                                EditorStyles.toolbarButton, GUILayout.Width(300));
            if (newTab != tab) { tab = newTab; Select(null); }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Hero Creator", EditorStyles.toolbarButton)) HeroCreatorWindow.Open();
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            DrawList();
            GUILayout.Box(GUIContent.none, GUILayout.Width(1), GUILayout.ExpandHeight(true));
            DrawEditor();
        }
    }

    void DrawList()
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(ListWidth)))
        {
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            listScroll = EditorGUILayout.BeginScrollView(listScroll);

            if (tab == Tab.Skills)
            {
                foreach (var group in skills.GroupBy(s => s.category))
                {
                    GUILayout.Label(group.Key == SkillCategory.Unique ? "Unique skills" : "Equipable skills", EditorStyles.miniBoldLabel);
                    foreach (var s in group.Where(Matches))
                        ListItem(s, s.DisplayName, Short(s.trigger != null ? s.trigger.Describe() : "no trigger"), s.color, null);
                }
                if (skills.Count == 0) EditorGUILayout.HelpBox("No skills yet. Create one below.", MessageType.Info);
            }
            else
            {
                foreach (var group in effects.GroupBy(e => e.kind))
                {
                    GUILayout.Label(group.Key == EffectKind.Buff ? "Buffs" : "Debuffs", EditorStyles.miniBoldLabel);
                    foreach (var e in group.Where(Matches))
                        ListItem(e, e.DisplayName, $"{e.defaultDuration} round{(e.defaultDuration == 1 ? "" : "s")} · {e.components.Count(c => c != null)} behaviour(s)", e.color, e);
                }
                if (effects.Count == 0) EditorGUILayout.HelpBox("No status effects yet. Create one below.", MessageType.Info);
            }
            EditorGUILayout.EndScrollView();

            GUILayout.Space(4);
            string kind = tab == Tab.Skills ? "skill" : "status effect";
            GUILayout.Label("New " + kind, EditorStyles.miniBoldLabel);
            newName = EditorGUILayout.TextField(newName);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newName)))
            {
                if (GUILayout.Button("Create")) Create(newName.Trim(), null);
                using (new EditorGUI.DisabledScope(selected == null))
                    if (GUILayout.Button(selected != null ? $"Duplicate \"{NameOf(selected)}\"" : "Duplicate")) Create(newName.Trim(), selected);
            }
            GUILayout.Space(4);
        }
    }

    bool Matches(ScriptableObject a) =>
        string.IsNullOrEmpty(search) || NameOf(a).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
        a.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;

    static string NameOf(ScriptableObject a) =>
        a is SkillDefinition s ? s.DisplayName : a is StatusEffectDefinition e ? e.DisplayName : a.name;

    static string Short(string s) => s.Length > 40 ? s.Substring(0, 38) + "…" : s;

    void ListItem(ScriptableObject asset, string title, string sub, Color color, StatusEffectDefinition badge)
    {
        var r = GUILayoutUtility.GetRect(ListWidth - 20, 36);
        if (asset == selected) EditorGUI.DrawRect(r, new Color(0.24f, 0.48f, 0.9f, 0.35f));
        else if (r.Contains(Event.current.mousePosition)) EditorGUI.DrawRect(r, new Color(1, 1, 1, 0.05f));

        var swatch = new Rect(r.x + 4, r.y + 5, 26, 26);
        if (badge != null) SkillAssetGUI.DrawBadge(swatch, badge, badge.defaultDuration);
        else
        {
            EditorGUI.DrawRect(swatch, color);
            var icon = (asset as SkillDefinition)?.icon;
            if (icon != null && icon.texture != null) GUI.DrawTexture(swatch, AssetPreview.GetAssetPreview(icon) ?? icon.texture, ScaleMode.ScaleToFit);
        }
        GUI.Label(new Rect(r.x + 36, r.y + 2, r.width - 36, 18), title, itemTitle);
        GUI.Label(new Rect(r.x + 36, r.y + 18, r.width - 36, 16), sub, itemSub);

        if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
        {
            Select(asset);
            Event.current.Use();
        }
    }

    void DrawEditor()
    {
        using (new EditorGUILayout.VerticalScope())
        {
            if (selected == null)
            {
                EditorGUILayout.HelpBox(tab == Tab.Skills
                    ? "Select a skill on the left or create one.\n\nA skill = Trigger (when) + Targeting (who) + Delivery (animation) + Actions (what). " +
                      "Any hero can use any skill; assign them in the Hero Creator."
                    : "Select a status effect on the left or create one.\n\nAn effect = a badge + a duration in rounds + behaviours " +
                      "(stat modifier, damage / heal over time, skip turn...). It ticks at the end of every round.",
                    MessageType.Info);
                return;
            }
            if (so == null || so.targetObject != selected) Select(selected);

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(NameOf(selected), header);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Ping Asset", GUILayout.Width(80))) EditorGUIUtility.PingObject(selected);
                if (GUILayout.Button("Delete…", GUILayout.Width(70))) { Delete(selected); return; }
            }
            GUILayout.Label(AssetDatabase.GetAssetPath(selected), EditorStyles.miniLabel);

            editScroll = EditorGUILayout.BeginScrollView(editScroll);
            if (selected is SkillDefinition) SkillAssetGUI.DrawSkill(so);
            else SkillAssetGUI.DrawEffect(so);
            GUILayout.Space(10);
            EditorGUILayout.EndScrollView();
        }
    }

    // ------------------------------------------------------------------ create / delete

    void Create(string displayName, ScriptableObject copyFrom)
    {
        string folder = tab == Tab.Skills ? SkillsFolder : EffectsFolder;
        EnsureFolder(folder);
        string file = string.Concat(displayName.Split(System.IO.Path.GetInvalidFileNameChars())).Replace(" ", "");
        string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{(string.IsNullOrEmpty(file) ? "New" : file)}.asset");

        ScriptableObject asset;
        if (copyFrom != null)
        {
            AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(copyFrom), path);
            asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
        }
        else
        {
            asset = tab == Tab.Skills ? CreateInstance<SkillDefinition>() : (ScriptableObject)CreateInstance<StatusEffectDefinition>();
            AssetDatabase.CreateAsset(asset, path);
        }

        if (asset is SkillDefinition s)
        {
            s.displayName = displayName;
            if (copyFrom == null) s.actions.Add(new DamageAction());
        }
        else if (asset is StatusEffectDefinition e)
        {
            e.displayName = displayName;
            if (copyFrom == null || string.IsNullOrEmpty(e.shortLabel))
                e.shortLabel = new string(displayName.Where(char.IsLetter).Take(3).ToArray()).ToUpperInvariant();
        }
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();

        Undo.RegisterCreatedObjectUndo(asset, "Create " + displayName);
        newName = "";
        Refresh();
        Select(asset);
    }

    void Delete(ScriptableObject asset)
    {
        string usage = asset is SkillDefinition s
            ? string.Join("\n", SkillAssetGUI.HeroesUsing(s).Select(u => $"• {u.hero.displayName} ({u.slot})"))
            : string.Join("\n", SkillAssetGUI.SkillsUsing((StatusEffectDefinition)asset).Select(x => "• " + x.DisplayName));
        string msg = $"Delete '{NameOf(asset)}'?\n\n{AssetDatabase.GetAssetPath(asset)}" +
                     (string.IsNullOrEmpty(usage) ? "" : $"\n\nStill used by:\n{usage}\nThose slots will become empty.");
        if (!EditorUtility.DisplayDialog("Delete", msg, "Delete", "Cancel")) return;
        AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(asset));
        Select(null);
        Refresh();
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        var parts = folder.Split('/');
        string path = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = path + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(path, parts[i]);
            path = next;
        }
    }
}
