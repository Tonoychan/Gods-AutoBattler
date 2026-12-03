using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// IMGUI helpers for the polymorphic ([SerializeReference]) parts of skills and status effects:
/// a type picker for a single part (the trigger) and an editable list with an "Add" menu (actions,
/// effect components). Every non-abstract subclass is found automatically, so a new trigger / action /
/// effect component class appears in the tools without touching editor code.
/// </summary>
public static class SkillEditorGUI
{
    static readonly Dictionary<Type, Type[]> typeCache = new Dictionary<Type, Type[]>();
    static GUIStyle partHeader, summaryStyle;

    public static Type[] ConcreteTypes(Type baseType)
    {
        if (!typeCache.TryGetValue(baseType, out var types))
        {
            types = TypeCache.GetTypesDerivedFrom(baseType)
                .Where(t => !t.IsAbstract && !t.IsGenericType && t.GetConstructor(Type.EmptyTypes) != null)
                .OrderBy(MenuName)
                .ToArray();
            typeCache[baseType] = types;
        }
        return types;
    }

    public static string MenuName(Type t) =>
        t.GetCustomAttribute<SkillPartAttribute>()?.MenuName ?? ObjectNames.NicifyVariableName(t.Name);

    public static string TooltipOf(Type t) => t.GetCustomAttribute<SkillPartAttribute>()?.Tooltip ?? "";

    static void InitStyles()
    {
        if (partHeader != null) return;
        partHeader = new GUIStyle(EditorStyles.boldLabel);
        summaryStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel) { normal = { textColor = new Color(0.7f, 0.75f, 0.8f) } };
    }

    // ---------------------------------------------------------------- single part (e.g. trigger)

    /// <summary>A type popup plus the fields of the chosen type.</summary>
    public static void ManagedReferenceField(SerializedProperty prop, Type baseType, string label)
    {
        InitStyles();
        var types = ConcreteTypes(baseType);
        var current = prop.managedReferenceValue?.GetType();
        int index = Array.IndexOf(types, current);
        var names = types.Select(t => new GUIContent(MenuName(t), TooltipOf(t))).Prepend(new GUIContent("(none)")).ToArray();

        EditorGUI.BeginChangeCheck();
        int picked = EditorGUILayout.Popup(new GUIContent(label), index + 1, names);
        if (EditorGUI.EndChangeCheck() && picked != index + 1)
        {
            prop.managedReferenceValue = picked == 0 ? null : Activator.CreateInstance(types[picked - 1]);
            prop.serializedObject.ApplyModifiedProperties();
        }

        if (prop.managedReferenceValue != null)
        {
            using (new EditorGUI.IndentLevelScope())
            {
                string tip = TooltipOf(prop.managedReferenceValue.GetType());
                if (!string.IsNullOrEmpty(tip)) EditorGUILayout.LabelField(tip, summaryStyle);
                DrawChildren(prop);
            }
        }
    }

    // ---------------------------------------------------------------- list of parts (actions, components)

    /// <summary>Each element in a box with its name, summary, move / remove buttons; an Add menu at the end.</summary>
    public static void ManagedReferenceList(SerializedProperty list, Type baseType, string addLabel, Func<object, string> describe)
    {
        InitStyles();
        int removeAt = -1, moveFrom = -1, moveTo = -1;

        for (int i = 0; i < list.arraySize; i++)
        {
            var element = list.GetArrayElementAtIndex(i);
            var value = element.managedReferenceValue;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    string title = value != null ? MenuName(value.GetType()) : "(missing type)";
                    GUILayout.Label($"{i + 1}. {title}", partHeader);
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(i == 0))
                        if (GUILayout.Button("▲", EditorStyles.miniButtonLeft, GUILayout.Width(24))) { moveFrom = i; moveTo = i - 1; }
                    using (new EditorGUI.DisabledScope(i == list.arraySize - 1))
                        if (GUILayout.Button("▼", EditorStyles.miniButtonMid, GUILayout.Width(24))) { moveFrom = i; moveTo = i + 1; }
                    if (GUILayout.Button("✕", EditorStyles.miniButtonRight, GUILayout.Width(24))) removeAt = i;
                }

                if (value == null)
                {
                    EditorGUILayout.HelpBox("This entry's class no longer exists (renamed or deleted). Remove it.", MessageType.Warning);
                    continue;
                }

                if (describe != null)
                {
                    string summary = SafeDescribe(describe, value);
                    if (!string.IsNullOrEmpty(summary)) EditorGUILayout.LabelField(summary, summaryStyle);
                }
                DrawChildren(element);
            }
        }

        if (removeAt >= 0)
        {
            list.GetArrayElementAtIndex(removeAt).managedReferenceValue = null;
            list.DeleteArrayElementAtIndex(removeAt);
        }
        else if (moveFrom >= 0) list.MoveArrayElement(moveFrom, moveTo);

        if (GUILayout.Button(addLabel + " ▾", GUILayout.Height(22)))
        {
            var menu = new GenericMenu();
            foreach (var t in ConcreteTypes(baseType))
            {
                var type = t;
                menu.AddItem(new GUIContent(MenuName(t), TooltipOf(t)), false, () =>
                {
                    list.serializedObject.Update();
                    int at = list.arraySize;
                    list.InsertArrayElementAtIndex(at);
                    list.GetArrayElementAtIndex(at).managedReferenceValue = Activator.CreateInstance(type);
                    list.serializedObject.ApplyModifiedProperties();
                });
            }
            menu.ShowAsContext();
        }
    }

    static string SafeDescribe(Func<object, string> describe, object value)
    {
        try { return describe(value); }
        catch { return ""; }
    }

    /// <summary>Draws a property's direct children (no foldout).</summary>
    public static void DrawChildren(SerializedProperty prop)
    {
        var it = prop.Copy();
        var end = prop.GetEndProperty();
        bool enter = true;
        while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
        {
            enter = false;
            EditorGUILayout.PropertyField(it, true);
        }
    }
}
