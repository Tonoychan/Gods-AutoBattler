using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Draws a SkillDefinition / StatusEffectDefinition. Shared by the Skill Creator and the Inspector.</summary>
public static class SkillAssetGUI
{
    static GUIStyle section, summary;

    static void InitStyles()
    {
        if (section != null) return;
        section = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12 };
        summary = new GUIStyle(EditorStyles.helpBox) { fontSize = 11, richText = true, wordWrap = true, padding = new RectOffset(8, 8, 6, 6) };
    }

    static void Section(string title, string hint = null)
    {
        GUILayout.Space(8);
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(title, section);
            if (!string.IsNullOrEmpty(hint)) GUILayout.Label(hint, EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
        }
        var r = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(r, new Color(0.5f, 0.5f, 0.5f, 0.35f));
        GUILayout.Space(2);
    }

    static void Field(SerializedObject so, string name, string label = null, string tooltip = null)
    {
        var p = so.FindProperty(name);
        if (p == null) return;
        EditorGUILayout.PropertyField(p, label != null ? new GUIContent(label, tooltip ?? p.tooltip) : null, true);
    }

    // ================================================================ skills

    public static void DrawSkill(SerializedObject so)
    {
        InitStyles();
        var skill = (SkillDefinition)so.targetObject;
        so.Update();

        EditorGUILayout.LabelField(skill.Summary(), summary);

        Section("Identity");
        Field(so, "displayName", "Name");
        Field(so, "category", "Slot", "Unique = the hero's signature slot (slot 1). Equipable = slots 2 and 3.");
        Field(so, "type", "Type", "Assault / Active / Passive / Command (equipable skills).");
        Field(so, "description");
        Field(so, "icon");
        Field(so, "color", "Color", "Skill name popup and log color.");

        Section("When", "trigger + limits");
        SkillEditorGUI.ManagedReferenceField(so.FindProperty("trigger"), typeof(SkillTrigger), "Trigger");
        Field(so, "cooldownRounds", "Cooldown (rounds)");
        Field(so, "maxUsesPerBattle", "Max Uses", "0 = unlimited. Per cycle, or per match when Resets Each Cycle is off.");
        Field(so, "resetsEachCycle", "Resets Each Cycle");

        Section("Who", "targets (living heroes only)");
        var t = so.FindProperty("targeting");
        var side = t.FindPropertyRelative("side");
        var count = t.FindPropertyRelative("count");
        EditorGUILayout.PropertyField(side);
        if (side.enumValueIndex != (int)TargetSide.Self)
        {
            EditorGUILayout.PropertyField(count);
            if (count.enumValueIndex == (int)TargetCount.Several) EditorGUILayout.PropertyField(t.FindPropertyRelative("number"));
            if (count.enumValueIndex != (int)TargetCount.All) EditorGUILayout.PropertyField(t.FindPropertyRelative("pick"));
            if (side.enumValueIndex == (int)TargetSide.Allies) EditorGUILayout.PropertyField(t.FindPropertyRelative("includeSelf"));
            EditorGUILayout.PropertyField(t.FindPropertyRelative("excludeAttackTarget"));
            EditorGUILayout.PropertyField(t.FindPropertyRelative("row"));
            EditorGUILayout.PropertyField(t.FindPropertyRelative("maxHealthPercent"), new GUIContent("Max Health %", "Only heroes at or below this % HP (0 = no limit)."));
        }

        Section("How", "animation");
        Field(so, "delivery");
        var vfx = so.FindProperty("vfx");
        var style = vfx.FindPropertyRelative("style");
        EditorGUILayout.PropertyField(style, new GUIContent("VFX"));
        if (style.enumValueIndex != (int)SkillVfxStyle.None)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(vfx.FindPropertyRelative("color"));
            EditorGUILayout.PropertyField(vfx.FindPropertyRelative("size"));
            EditorGUILayout.PropertyField(vfx.FindPropertyRelative("cameraShake"));
            EditorGUI.indentLevel--;
        }
        EditorGUILayout.PropertyField(vfx.FindPropertyRelative("impactPrefab"), new GUIContent("Impact Prefab"));
        if (vfx.FindPropertyRelative("impactPrefab").objectReferenceValue != null)
            EditorGUILayout.PropertyField(vfx.FindPropertyRelative("impactPrefabSize"), new GUIContent("Impact Size"));

        Section("What", "applied to each target, top to bottom");
        SkillEditorGUI.ManagedReferenceList(so.FindProperty("actions"), typeof(SkillAction), "Add Action",
                                            o => ((SkillAction)o).Describe());
        Field(so, "passiveEffect", "Passive Effect (self)", "Optional always-on effect on the hero itself, besides the trigger (applied at the start of the battle and of every cycle).");

        so.ApplyModifiedProperties();

        Section("Used by");
        var users = HeroesUsing(skill).ToList();
        if (users.Count == 0) EditorGUILayout.LabelField("No hero has this skill yet. Assign it in the Hero Creator (Skills section).", EditorStyles.wordWrappedMiniLabel);
        foreach (var (hero, slot) in users)
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label($"{hero.displayName} — {slot}", GUILayout.ExpandWidth(true));
                if (GUILayout.Button("Ping", EditorStyles.miniButton, GUILayout.Width(40))) EditorGUIUtility.PingObject(hero);
            }
    }

    public static IEnumerable<(HeroDefinition hero, string slot)> HeroesUsing(SkillDefinition skill)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:HeroDefinition"))
        {
            var h = AssetDatabase.LoadAssetAtPath<HeroDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (h == null || h.skills == null) continue;
            if (h.skills.unique == skill) yield return (h, "Unique slot");
            for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
                if (h.skills.GetEquipped(i) == skill) yield return (h, $"Equip slot {i + 1}");
        }
    }

    // ================================================================ status effects

    public static void DrawEffect(SerializedObject so)
    {
        InitStyles();
        var effect = (StatusEffectDefinition)so.targetObject;
        so.Update();

        using (new EditorGUILayout.HorizontalScope())
        {
            var r = GUILayoutUtility.GetRect(44, 44, GUILayout.Width(44));
            DrawBadge(r, effect, effect.defaultDuration);
            GUILayout.Space(6);
            EditorGUILayout.LabelField(effect.Summary(), summary);
        }

        Section("Identity");
        Field(so, "displayName", "Name");
        Field(so, "kind", "Kind", "Buff = good for the hero (green frame). Debuff = bad (red frame). Cleanse skills remove by kind.");
        Field(so, "description");

        Section("Badge", "shown next to the hero's name");
        Field(so, "icon", "Icon", "Optional. Without one, the short label is shown on the color.");
        Field(so, "shortLabel", "Short Label");
        Field(so, "color");

        Section("Behaviour", "ticks at the end of every round · re-applying refreshes the duration");
        Field(so, "defaultDuration", "Default Duration (rounds)");
        Field(so, "lastsWholeFight", "Lasts Whole Fight");
        Field(so, "survivesCycles", "Survives Cycle Reset");
        Field(so, "maxStacks", "Max Stacks");
        Field(so, "isControl", "Control Effect");
        Field(so, "countsTurns", "Counts Turns");
        Field(so, "removable", "Removable");
        Field(so, "endsWhenCasterFalls", "Ends When Caster Falls", "Auras: removed from everyone when the hero who applied it is defeated.");
        Field(so, "applyVfx", "Apply VFX");
        if (effect.applyVfx != null) Field(so, "applyVfxSize", "Apply VFX Size");
        SkillEditorGUI.ManagedReferenceList(so.FindProperty("components"), typeof(StatusEffectComponent), "Add Behaviour",
                                            o => ((StatusEffectComponent)o).Describe());

        so.ApplyModifiedProperties();

        Section("Used by");
        var users = SkillsUsing(effect).ToList();
        if (users.Count == 0) EditorGUILayout.LabelField("No skill applies this effect yet (use an 'Apply Status Effect' action).", EditorStyles.wordWrappedMiniLabel);
        foreach (var s in users)
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(s.DisplayName, GUILayout.ExpandWidth(true));
                if (GUILayout.Button("Ping", EditorStyles.miniButton, GUILayout.Width(40))) EditorGUIUtility.PingObject(s);
            }
    }

    public static IEnumerable<SkillDefinition> SkillsUsing(StatusEffectDefinition effect)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:SkillDefinition"))
        {
            var s = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (s != null && s.actions.OfType<ApplyEffectAction>().Any(a => a.effect == effect)) yield return s;
        }
    }

    /// <summary>The badge as it looks in game: kind-colored frame, icon or label on the color, rounds in the corner.</summary>
    public static void DrawBadge(Rect r, StatusEffectDefinition e, int rounds)
    {
        if (e == null) return;
        EditorGUI.DrawRect(r, e.kind == EffectKind.Buff ? new Color(0.35f, 1f, 0.45f) : new Color(1f, 0.3f, 0.3f));
        var inner = new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6);
        EditorGUI.DrawRect(inner, e.icon != null ? new Color(0.1f, 0.1f, 0.12f) : e.color);
        if (e.icon != null)
        {
            var tex = AssetPreview.GetAssetPreview(e.icon) ?? e.icon.texture;
            if (tex != null) GUI.DrawTexture(inner, tex, ScaleMode.ScaleToFit);
        }
        else
        {
            var label = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(r.height * 0.3f), normal = { textColor = Color.white } };
            GUI.Label(inner, e.shortLabel, label);
        }
        var num = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.LowerRight, fontSize = Mathf.RoundToInt(r.height * 0.32f), normal = { textColor = Color.white } };
        GUI.Label(new Rect(r.x, r.y, r.width + 2, r.height + 4), rounds.ToString(), num);
    }
}

[CustomEditor(typeof(SkillDefinition))]
public class SkillDefinitionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        if (GUILayout.Button("Open in Skill Creator")) SkillCreatorWindow.Open(target);
        SkillAssetGUI.DrawSkill(serializedObject);
    }
}

[CustomEditor(typeof(StatusEffectDefinition))]
public class StatusEffectDefinitionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        if (GUILayout.Button("Open in Skill Creator")) SkillCreatorWindow.Open(target);
        SkillAssetGUI.DrawEffect(serializedObject);
    }
}
