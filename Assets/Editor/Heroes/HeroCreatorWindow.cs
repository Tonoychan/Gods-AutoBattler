using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Heroes > Hero Creator
/// Create and edit heroes: name, health, stats, and per animation any number of frames with their own
/// FPS, per-frame holds and the frames events fire on. Also builds the hero's prefab
/// (a variant of the base Hero prefab). Every hero shares one Animator Controller.
/// </summary>
public class HeroCreatorWindow : EditorWindow
{
    const string DefinitionsFolder = "Assets/Heroes/Definitions";
    const string PrefabsFolder = "Assets/Prefabs/Heroes";
    const string BasePrefabPath = "Assets/Prefabs/Hero/Hero.prefab";
    const float ListWidth = 220f;
    const float SlotSize = 72f;
    const float SlotWidth = SlotSize + 8f;

    HeroAnimationLibrary library;
    List<HeroDefinition> heroes = new List<HeroDefinition>();
    List<SkillDefinition> allSkills = new List<SkillDefinition>();
    HeroDefinition selected;
    SerializedObject so;

    Vector2 listScroll, editScroll;
    string search = "";
    string newHeroName = "";
    HeroAnimation previewAnimation = HeroAnimation.Idle;
    double previewStart, lastRepaint;
    bool previewPlaying = true;
    readonly Dictionary<HeroAnimation, bool> foldouts = new Dictionary<HeroAnimation, bool>();

    static GUIStyle headerStyle, sectionStyle, centeredMini, eventMini;

    [MenuItem("Tools/Heroes/Hero Creator")]
    public static void Open()
    {
        var w = GetWindow<HeroCreatorWindow>("Hero Creator");
        w.minSize = new Vector2(800, 540);
    }

    // ------------------------------------------------------------------ lifecycle

    void OnEnable()
    {
        RefreshAssets();
        previewStart = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        Undo.undoRedoPerformed += OnUndoRedo;
    }

    void OnDisable()
    {
        EditorApplication.update -= Tick;
        Undo.undoRedoPerformed -= OnUndoRedo;
    }

    void OnUndoRedo()
    {
        if (so != null) so.Update();
        Repaint();
    }

    void OnProjectChange()
    {
        RefreshAssets();
        Repaint();
    }

    void Tick()
    {
        if (selected == null || !previewPlaying) return;
        double now = EditorApplication.timeSinceStartup;
        if (now - lastRepaint < 1.0 / 30.0) return;   // ~30 fps preview
        lastRepaint = now;
        Repaint();
    }

    void RefreshAssets()
    {
        library = FindAssets<HeroAnimationLibrary>().FirstOrDefault();
        heroes = FindAssets<HeroDefinition>().OrderBy(h => h.name, StringComparer.OrdinalIgnoreCase).ToList();
        allSkills = FindAssets<SkillDefinition>().OrderBy(s => s.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
        if (selected != null && !heroes.Contains(selected)) Select(null);
    }

    static IEnumerable<T> FindAssets<T>() where T : UnityEngine.Object =>
        AssetDatabase.FindAssets("t:" + typeof(T).Name)
            .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(a => a != null);

    void Select(HeroDefinition def)
    {
        selected = def;
        so = def != null ? new SerializedObject(def) : null;
        if (def != null) EnsureAnimationLayout(def, library);
        GUI.FocusControl(null);
    }

    // ------------------------------------------------------------------ GUI

    void InitStyles()
    {
        if (headerStyle != null) return;
        headerStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 };
        sectionStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12 };
        centeredMini = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip };
        eventMini = new GUIStyle(centeredMini) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.75f, 0.25f) } };
    }

    void OnGUI()
    {
        InitStyles();
        using (new EditorGUILayout.HorizontalScope())
        {
            DrawHeroList();
            GUILayout.Box(GUIContent.none, GUILayout.Width(1), GUILayout.ExpandHeight(true));
            DrawEditor();
        }
    }

    // ---------------- left: list ----------------

    void DrawHeroList()
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(ListWidth)))
        {
            GUILayout.Label("Heroes", sectionStyle);
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);

            listScroll = EditorGUILayout.BeginScrollView(listScroll);
            foreach (var h in heroes)
            {
                if (!string.IsNullOrEmpty(search) &&
                    h.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (h.displayName ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;

                var r = GUILayoutUtility.GetRect(ListWidth - 20, 40);
                if (h == selected) EditorGUI.DrawRect(r, new Color(0.24f, 0.48f, 0.9f, 0.35f));
                else if (r.Contains(Event.current.mousePosition)) EditorGUI.DrawRect(r, new Color(1, 1, 1, 0.05f));

                DrawSprite(new Rect(r.x + 2, r.y + 2, 36, 36), h.PreviewSprite);
                var problems = Problems(h, library);
                var label = new GUIContent(h.displayName + (problems.Count > 0 ? "   ⚠" : ""),
                    problems.Count > 0 ? string.Join("\n", problems) : h.name);
                GUI.Label(new Rect(r.x + 44, r.y + 4, r.width - 44, 18), label, EditorStyles.boldLabel);
                GUI.Label(new Rect(r.x + 44, r.y + 21, r.width - 44, 16), h.name + ".asset", EditorStyles.miniLabel);

                if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
                {
                    Select(h);
                    Event.current.Use();
                }
            }
            if (heroes.Count == 0) EditorGUILayout.HelpBox("No heroes yet. Create one below.", MessageType.Info);
            EditorGUILayout.EndScrollView();

            GUILayout.Space(4);
            GUILayout.Label("New hero", EditorStyles.miniBoldLabel);
            newHeroName = EditorGUILayout.TextField(newHeroName);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newHeroName) || library == null))
            {
                if (GUILayout.Button("Create Hero")) CreateHero(newHeroName.Trim(), null);
                using (new EditorGUI.DisabledScope(selected == null))
                    if (GUILayout.Button(selected != null ? "Duplicate \"" + selected.displayName + "\"" : "Duplicate"))
                        CreateHero(newHeroName.Trim(), selected);
            }
            GUILayout.Space(4);
        }
    }

    // ---------------- right: editor ----------------

    void DrawEditor()
    {
        using (new EditorGUILayout.VerticalScope())
        {
            if (library == null)
            {
                EditorGUILayout.HelpBox("No HeroAnimationLibrary asset found. Create one (Assets > Create > Heroes > Animation Library) " +
                                        "and assign the shared controller and clips.", MessageType.Error);
                return;
            }
            if (selected == null)
            {
                EditorGUILayout.HelpBox("Select a hero on the left, or create a new one.", MessageType.Info);
                return;
            }

            // the selection survives script reloads but the SerializedObject doesn't
            if (so == null || so.targetObject != selected) Select(selected);
            so.Update();
            editScroll = EditorGUILayout.BeginScrollView(editScroll);

            DrawTopBar();
            GUILayout.Space(6);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.MinWidth(300)))
                {
                    Section("Identity");
                    EditorGUILayout.PropertyField(so.FindProperty("displayName"), new GUIContent("Display Name"));
                    GUILayout.Space(6);
                    DrawStats();
                    GUILayout.Space(6);
                    DrawPresentation();
                    GUILayout.Space(6);
                    DrawSkills();
                }
                GUILayout.Space(10);
                DrawPreview();
            }
            so.ApplyModifiedProperties();

            GUILayout.Space(8);
            DrawAnimations();

            EditorGUILayout.EndScrollView();
        }
    }

    void DrawTopBar()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(selected.displayName, headerStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Ping Asset", GUILayout.Width(80))) EditorGUIUtility.PingObject(selected);
        }

        string prefabPath = PrefabPathFor(selected);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(prefab != null ? "Prefab: " + prefabPath : "No prefab yet", EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(prefab != null ? "Update Prefab" : "Create Prefab", GUILayout.Width(110)))
                prefab = CreateOrUpdatePrefab(selected);
            using (new EditorGUI.DisabledScope(prefab == null))
            {
                if (GUILayout.Button("Select Prefab", GUILayout.Width(95))) { Selection.activeObject = prefab; EditorGUIUtility.PingObject(prefab); }
                if (GUILayout.Button("Add to Scene", GUILayout.Width(95))) AddToScene(prefab);
            }
        }

        var problems = Problems(selected, library);
        if (problems.Count > 0)
            EditorGUILayout.HelpBox(string.Join("\n", problems), MessageType.Warning);
    }

    void DrawStats()
    {
        Section("Stats");
        EditorGUILayout.PropertyField(so.FindProperty("maxHealth"), new GUIContent("Max Health"));

        var stats = so.FindProperty("baseStats");
        StatRow(stats, "attack", "Attack", v => "Physical damage " + v);
        StatRow(stats, "defense", "Defense", v => "-" + Pct(CombatFormulas.DefenseReduction(v)) + " all damage taken");
        StatRow(stats, "speed", "Speed", v => "Turn order (higher acts first)");
        StatRow(stats, "armour", "Armour", v => "-" + Pct(CombatFormulas.ArmourReduction(v)) + " physical damage taken");
        StatRow(stats, "intelligence", "Intelligence", v => "Magical damage " + v);
        StatRow(stats, "luck", "Luck", v => "Dodge " + Pct(CombatFormulas.DodgeChance(v)) + " · Crit " +
                                              Pct(CombatFormulas.CritChance(v)) + " ×" + CombatFormulas.CritMultiplier(v).ToString("0.##"));
    }

    void StatRow(SerializedProperty stats, string field, string label, Func<int, string> describe)
    {
        var p = stats.FindPropertyRelative(field);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.PropertyField(p, new GUIContent(label), GUILayout.MinWidth(180));
            GUILayout.Label(describe(p.intValue), EditorStyles.miniLabel, GUILayout.MinWidth(120));
        }
    }

    static string Pct(float f) => Mathf.RoundToInt(f * 100f) + "%";

    void DrawPresentation()
    {
        Section("Presentation");
        EditorGUILayout.PropertyField(so.FindProperty("visualScale"), new GUIContent("Sprite Scale"));
        EditorGUILayout.PropertyField(so.FindProperty("hudOffsetX"), new GUIContent("HUD Offset X", "Shifts the name/health bar sideways to sit over the body (mirrors when facing left)."));
        EditorGUILayout.PropertyField(so.FindProperty("firePoint"), new GUIContent("Beam Fire Point", "Where the ranged beam starts, in sprite space, facing right."));
    }

    // ---------------- skills ----------------

    void DrawSkills()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            Section("Skills");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Skill Creator", EditorStyles.miniButton, GUILayout.Width(90))) SkillCreatorWindow.Open();
        }
        var loadout = so.FindProperty("skills");
        SkillSlot(loadout.FindPropertyRelative("unique"), "1 · Unique", SkillCategory.Unique);
        var equipped = loadout.FindPropertyRelative("equipped");
        if (equipped.arraySize != SkillLoadout.EquipSlotCount) equipped.arraySize = SkillLoadout.EquipSlotCount;
        for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
            SkillSlot(equipped.GetArrayElementAtIndex(i), $"{i + 2} · Equip", SkillCategory.Equipable);

        if (selected.skills != null)
        {
            var problems = selected.skills.Problems();
            if (problems.Count > 0) EditorGUILayout.HelpBox(string.Join("\n", problems), MessageType.Warning);
        }
    }

    void SkillSlot(SerializedProperty prop, string label, SkillCategory category)
    {
        var current = prop.objectReferenceValue as SkillDefinition;
        var options = allSkills.Where(s => s.category == category || s == current).ToList();
        var names = options.Select(s => new GUIContent(s.DisplayName + (s.category != category ? "  (wrong slot)" : ""), s.Summary()))
                           .Prepend(new GUIContent("— empty —")).ToArray();
        int index = options.IndexOf(current) + 1;

        using (new EditorGUILayout.HorizontalScope())
        {
            int picked = EditorGUILayout.Popup(new GUIContent(label, category == SkillCategory.Unique
                ? "The hero's signature skill. Only Unique-category skills."
                : "An equipable skill. Only Equipable-category skills."), index, names);
            if (picked != index) prop.objectReferenceValue = picked == 0 ? null : options[picked - 1];
            using (new EditorGUI.DisabledScope(current == null))
                if (GUILayout.Button("Edit", EditorStyles.miniButton, GUILayout.Width(36))) SkillCreatorWindow.Open(current);
        }
        if (current != null)
        {
            string trig = current.trigger != null ? current.trigger.Describe() : "no trigger";
            EditorGUILayout.LabelField("      " + trig, EditorStyles.miniLabel);
        }
    }

    // ---------------- preview ----------------

    void DrawPreview()
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(230)))
        {
            Section("Preview");
            using (new EditorGUILayout.HorizontalScope())
            {
                var newAnim = (HeroAnimation)EditorGUILayout.EnumPopup(previewAnimation);
                if (newAnim != previewAnimation) { previewAnimation = newAnim; previewStart = EditorApplication.timeSinceStartup; }
                if (GUILayout.Button(previewPlaying ? "❚❚" : "▶", GUILayout.Width(28))) previewPlaying = !previewPlaying;
            }

            var rect = GUILayoutUtility.GetRect(220, 220, GUILayout.Width(220), GUILayout.Height(220));
            EditorGUI.DrawRect(rect, new Color(0.19f, 0.29f, 0.45f));

            var entry = library.Get(previewAnimation);
            var data = selected.GetAnimation(previewAnimation);
            if (data == null || data.frames.Count == 0)
            {
                GUI.Label(rect, "No frames", centeredMini);
                return;
            }

            bool loops = entry != null && entry.clip != null && entry.clip.isLooping;
            float duration = Mathf.Max(0.01f, data.Duration);
            float pause = loops ? 0f : 0.5f;   // rest on the last frame of one-shot animations
            float t = (float)((EditorApplication.timeSinceStartup - previewStart) % (duration + pause));
            int frame = data.FrameAtProgress(Mathf.Min(t / duration, 0.9999f));

            var sprites = data.frames.Select(f => f.sprite).ToArray();
            DrawSpriteAnchored(rect, sprites, sprites[frame]);

            var firing = data.events.Where(e => Mathf.Clamp(e.frame, 0, data.frames.Count - 1) == frame).Select(e => e.name).ToArray();
            if (firing.Length > 0)
                GUI.Label(new Rect(rect.x + 4, rect.y + 4, rect.width - 8, 16), "★ " + string.Join(", ", firing), eventMini);
            GUI.Label(new Rect(rect.x + 4, rect.yMax - 18, rect.width - 8, 16),
                $"frame {frame + 1}/{data.frames.Count} · {data.Duration:0.##}s{(loops ? " · loop" : "")}", EditorStyles.whiteMiniLabel);
        }
    }

    // ---------------- animations ----------------

    void DrawAnimations()
    {
        Section("Animations");
        EditorGUILayout.HelpBox("All heroes share one Animator; every animation here is this hero's own. Use as many frames as you like: " +
                                "FPS sets the speed and Hold (×N) keeps a frame on screen for N ticks. ★ marks the frames that fire events. " +
                                "Drag sprites (or a sliced texture) onto a row's drop area to replace its frames; hold Shift to add them to the end.",
                                MessageType.None);

        foreach (var entry in library.animations)
        {
            if (entry == null) continue;
            var data = selected.GetAnimation(entry.animation);
            if (data == null) continue;

            int missing = data.frames.Count(f => f.sprite == null);
            bool loops = entry.clip != null && entry.clip.isLooping;
            string status = data.frames.Count == 0 ? "  ⚠ no frames" : missing > 0 ? $"  ⚠ {missing} empty" : "  ✓";
            if (!foldouts.TryGetValue(entry.animation, out bool open)) open = true;
            open = EditorGUILayout.Foldout(open,
                $"{entry.animation}   ({data.frames.Count} frames · {data.TotalTicks} ticks · {data.Duration:0.##}s{(loops ? " · loops" : "")}){status}",
                true, EditorStyles.foldoutHeader);
            foldouts[entry.animation] = open;
            if (!open) continue;

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(16);
                using (new EditorGUILayout.VerticalScope())
                {
                    if (!string.IsNullOrEmpty(entry.notes)) EditorGUILayout.LabelField(entry.notes, EditorStyles.wordWrappedMiniLabel);
                    DrawAnimationToolbar(entry, data);
                    DrawFrames(data);
                    DrawEvents(entry, data);
                }
            }
            GUILayout.Space(8);
        }
    }

    void DrawAnimationToolbar(HeroAnimationLibrary.Entry entry, HeroAnimationFrames data)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUI.BeginChangeCheck();
            float fps = EditorGUILayout.FloatField(new GUIContent("FPS", "Ticks per second. A frame with Hold ×2 lasts 2 ticks."), data.fps, GUILayout.Width(200));
            if (EditorGUI.EndChangeCheck()) Modify("Change FPS", () => data.fps = Mathf.Max(0.1f, fps));

            GUILayout.Space(8);
            var drop = GUILayoutUtility.GetRect(120, 22, GUILayout.ExpandWidth(true));
            HandleDrop(drop, data, entry);

            if (GUILayout.Button(new GUIContent("Fill from Selection", "Replace the frames with the sprites selected in the Project window."), GUILayout.Width(125)))
                SetFrames(data, entry, CollectSprites(Selection.objects), append: false);
            if (GUILayout.Button("Clear", GUILayout.Width(50)))
                Modify("Clear Frames", () => data.frames.Clear());
            if (GUILayout.Button("Preview", GUILayout.Width(60)))
            { previewAnimation = entry.animation; previewStart = EditorApplication.timeSinceStartup; previewPlaying = true; }
        }
    }

    void DrawFrames(HeroAnimationFrames data)
    {
        float available = position.width - ListWidth - 50f;
        int perRow = Mathf.Max(1, Mathf.FloorToInt(available / SlotWidth));
        int count = data.frames.Count + 1;   // + the "add" slot

        for (int start = 0; start < count; start += perRow)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int i = start; i < Mathf.Min(start + perRow, count); i++)
                {
                    if (i == data.frames.Count) { DrawAddSlot(data); continue; }
                    if (DrawFrameSlot(data, i)) GUIUtility.ExitGUI();   // list changed: stop drawing this pass
                }
                GUILayout.FlexibleSpace();
            }
        }
    }

    /// <summary>Returns true when the frame list was restructured (removed / moved).</summary>
    bool DrawFrameSlot(HeroAnimationFrames data, int i)
    {
        var frame = data.frames[i];
        var firing = data.events.Where(e => Mathf.Clamp(e.frame, 0, data.frames.Count - 1) == i).Select(e => e.name).ToArray();

        using (new EditorGUILayout.VerticalScope(GUILayout.Width(SlotWidth)))
        {
            var r = GUILayoutUtility.GetRect(SlotSize, SlotSize, GUILayout.Width(SlotSize), GUILayout.Height(SlotSize));
            if (frame.sprite == null) EditorGUI.DrawRect(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0.9f, 0.3f, 0.2f, 0.45f));
            else if (firing.Length > 0) EditorGUI.DrawRect(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(1f, 0.7f, 0.2f, 0.6f));

            EditorGUI.BeginChangeCheck();
            var sprite = (Sprite)EditorGUI.ObjectField(r, frame.sprite, typeof(Sprite), false);
            if (EditorGUI.EndChangeCheck()) Modify("Set Frame Sprite", () => data.frames[i] = new HeroFrame(sprite, frame.hold));

            using (new EditorGUILayout.HorizontalScope(GUILayout.Width(SlotSize)))
            {
                GUILayout.Label("#" + (i + 1), EditorStyles.miniBoldLabel, GUILayout.Width(26));
                GUILayout.Label("×", EditorStyles.miniLabel, GUILayout.Width(10));
                EditorGUI.BeginChangeCheck();
                int hold = EditorGUILayout.IntField(Mathf.Max(1, frame.hold), EditorStyles.miniTextField, GUILayout.Width(30));
                if (EditorGUI.EndChangeCheck()) Modify("Change Hold", () => data.frames[i] = new HeroFrame(frame.sprite, hold));
            }

            using (new EditorGUILayout.HorizontalScope(GUILayout.Width(SlotSize)))
            {
                using (new EditorGUI.DisabledScope(i == 0))
                    if (GUILayout.Button(new GUIContent("◀", "Move left"), EditorStyles.miniButtonLeft, GUILayout.Width(24)))
                    { Modify("Move Frame", () => MoveFrame(data, i, i - 1)); return true; }
                if (GUILayout.Button(new GUIContent("✕", "Remove frame"), EditorStyles.miniButtonMid, GUILayout.Width(24)))
                { Modify("Remove Frame", () => RemoveFrame(data, i)); return true; }
                using (new EditorGUI.DisabledScope(i == data.frames.Count - 1))
                    if (GUILayout.Button(new GUIContent("▶", "Move right"), EditorStyles.miniButtonRight, GUILayout.Width(24)))
                    { Modify("Move Frame", () => MoveFrame(data, i, i + 1)); return true; }
            }

            GUILayout.Label(new GUIContent(firing.Length > 0 ? "★ " + string.Join(", ", firing) : " ",
                                           firing.Length > 0 ? "Fires: " + string.Join(", ", firing) : null),
                            eventMini, GUILayout.Width(SlotWidth));
        }
        return false;
    }

    void DrawAddSlot(HeroAnimationFrames data)
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(SlotWidth)))
        {
            if (GUILayout.Button(new GUIContent("+", "Add an empty frame"), GUILayout.Width(SlotSize), GUILayout.Height(SlotSize)))
                Modify("Add Frame", () => data.frames.Add(new HeroFrame(null, 1)));
        }
    }

    void DrawEvents(HeroAnimationLibrary.Entry entry, HeroAnimationFrames data)
    {
        if (entry.events == null || entry.events.Count == 0 || data.frames.Count == 0) return;

        GUILayout.Label("Events", EditorStyles.miniBoldLabel);
        var options = Enumerable.Range(0, data.frames.Count)
            .Select(i => $"Frame {i + 1}  ({(data.frames[i].sprite != null ? data.frames[i].sprite.name : "empty")})  @ {data.FrameStartTime(i):0.##}s")
            .ToArray();

        foreach (var info in entry.events)
        {
            var ev = data.events.FirstOrDefault(e => e.name == info.name);
            if (ev == null) continue;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(new GUIContent("★ " + info.name, info.description), GUILayout.Width(110));
                EditorGUI.BeginChangeCheck();
                int f = EditorGUILayout.Popup(Mathf.Clamp(ev.frame, 0, data.frames.Count - 1), options, GUILayout.MaxWidth(320));
                if (EditorGUI.EndChangeCheck()) Modify("Change Event Frame", () => ev.frame = f);
                if (!string.IsNullOrEmpty(info.description)) GUILayout.Label(info.description, EditorStyles.miniLabel);
            }
        }
    }

    void HandleDrop(Rect rect, HeroAnimationFrames data, HeroAnimationLibrary.Entry entry)
    {
        var e = Event.current;
        bool over = rect.Contains(e.mousePosition);
        if (over && DragAndDrop.objectReferences.Length > 0) EditorGUI.DrawRect(rect, new Color(0.3f, 0.6f, 1f, 0.25f));
        GUI.Box(rect, "Drop sprites here  (Shift = add to end)", new GUIStyle(EditorStyles.helpBox) { alignment = TextAnchor.MiddleCenter });

        if (!over) return;
        if (e.type == EventType.DragUpdated)
        {
            DragAndDrop.visualMode = CollectSprites(DragAndDrop.objectReferences).Count > 0 ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            e.Use();
        }
        else if (e.type == EventType.DragPerform)
        {
            DragAndDrop.AcceptDrag();
            SetFrames(data, entry, CollectSprites(DragAndDrop.objectReferences), append: e.shift);
            e.Use();
        }
    }

    void SetFrames(HeroAnimationFrames data, HeroAnimationLibrary.Entry entry, List<Sprite> sprites, bool append)
    {
        if (sprites.Count == 0)
        {
            ShowNotification(new GUIContent("Select sprites or a sliced texture first"));
            return;
        }
        Modify(append ? "Add Frames" : "Replace Frames", () =>
        {
            if (!append) data.frames.Clear();
            data.frames.AddRange(sprites.Select(s => new HeroFrame(s, 1)));
            if (!append) PlaceEventsAtDefaults(data, entry);   // new art: put events back at their usual spot
        });
    }

    static void PlaceEventsAtDefaults(HeroAnimationFrames data, HeroAnimationLibrary.Entry entry)
    {
        if (entry == null || entry.events == null) return;
        foreach (var info in entry.events)
        {
            var ev = data.events.FirstOrDefault(x => x.name == info.name);
            if (ev != null) ev.frame = Mathf.Max(0, data.FrameAtProgress(info.defaultPosition));
        }
    }

    static void RemoveFrame(HeroAnimationFrames data, int index)
    {
        data.frames.RemoveAt(index);
        foreach (var ev in data.events)
            if (ev.frame > index) ev.frame--;     // events stay on the same pose
    }

    static void MoveFrame(HeroAnimationFrames data, int from, int to)
    {
        var f = data.frames[from];
        data.frames.RemoveAt(from);
        data.frames.Insert(to, f);
        foreach (var ev in data.events)           // events follow their pose
        {
            if (ev.frame == from) ev.frame = to;
            else if (ev.frame == to) ev.frame = from;
        }
    }

    void Modify(string undoName, Action change)
    {
        Undo.RecordObject(selected, undoName);
        change();
        EditorUtility.SetDirty(selected);
        if (so != null) so.Update();
        Repaint();
    }

    /// <summary>Sprites from the given objects: sprites in natural name order, then textures' sub-sprites in sheet order.</summary>
    static List<Sprite> CollectSprites(UnityEngine.Object[] objects)
    {
        var loose = new List<Sprite>();
        var result = new List<Sprite>();
        foreach (var o in objects)
        {
            if (o is Sprite s) loose.Add(s);
            else if (o is Texture2D tex)
                result.AddRange(AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(tex)).OfType<Sprite>()
                    .OrderByDescending(sp => sp.rect.y).ThenBy(sp => sp.rect.x));
        }
        result.InsertRange(0, loose.OrderBy(sp => NaturalKey(sp.name), StringComparer.Ordinal));
        return result;
    }

    static string NaturalKey(string name) => Regex.Replace(name, @"\d+", m => m.Value.PadLeft(8, '0'));

    // ------------------------------------------------------------------ data

    /// <summary>Gives the hero an entry (and every event) for each animation in the library.</summary>
    public static void EnsureAnimationLayout(HeroDefinition def, HeroAnimationLibrary lib)
    {
        if (def == null || lib == null) return;
        bool changed = false;
        foreach (var entry in lib.animations)
        {
            if (entry == null) continue;
            var data = def.GetAnimation(entry.animation);
            if (data == null)
            {
                if (!changed) Undo.RecordObject(def, "Hero Animation Layout");
                data = new HeroAnimationFrames { animation = entry.animation, fps = entry.defaultFps };
                def.animations.Add(data);
                changed = true;
            }
            if (entry.events == null) continue;
            foreach (var info in entry.events)
            {
                if (data.events.Any(e => e.name == info.name)) continue;
                if (!changed) Undo.RecordObject(def, "Hero Animation Layout");
                data.events.Add(new HeroAnimationEvent { name = info.name, frame = Mathf.Max(0, data.FrameAtProgress(info.defaultPosition)) });
                changed = true;
            }
        }
        if (changed)
        {
            def.animations.Sort((a, b) => ((int)a.animation).CompareTo((int)b.animation));
            EditorUtility.SetDirty(def);
        }
    }

    static List<string> Problems(HeroDefinition def, HeroAnimationLibrary lib)
    {
        var list = new List<string>();
        if (lib == null) return list;
        foreach (var entry in lib.animations)
        {
            if (entry == null) continue;
            var data = def.GetAnimation(entry.animation);
            if (data == null || data.frames.Count == 0)
            {
                if (!entry.optional) list.Add($"{entry.animation}: no frames");
                continue;
            }
            int empty = data.frames.Count(f => f.sprite == null);
            if (empty > 0) list.Add($"{entry.animation}: {empty} frame(s) without a sprite");
        }
        return list;
    }

    void CreateHero(string displayName, HeroDefinition copyFrom)
    {
        EnsureFolder(DefinitionsFolder);
        string path = AssetDatabase.GenerateUniqueAssetPath($"{DefinitionsFolder}/{SafeFileName(displayName)}.asset");

        HeroDefinition def;
        if (copyFrom != null)
        {
            AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(copyFrom), path);
            def = AssetDatabase.LoadAssetAtPath<HeroDefinition>(path);
        }
        else
        {
            def = CreateInstance<HeroDefinition>();
            var template = heroes.FirstOrDefault();   // borrow the look settings of an existing hero
            if (template != null)
            {
                def.visualScale = template.visualScale;
                def.hudOffsetX = template.hudOffsetX;
                def.firePoint = template.firePoint;
            }
            AssetDatabase.CreateAsset(def, path);
        }
        def.displayName = displayName;
        EnsureAnimationLayout(def, library);
        EditorUtility.SetDirty(def);
        AssetDatabase.SaveAssets();

        newHeroName = "";
        RefreshAssets();
        Select(def);
    }

    // ------------------------------------------------------------------ prefab

    public static string PrefabPathFor(HeroDefinition def) => $"{PrefabsFolder}/{def.name}.prefab";

    /// <summary>Creates (or refreshes) the hero's prefab: a variant of the base Hero prefab with this definition.</summary>
    public static GameObject CreateOrUpdatePrefab(HeroDefinition def)
    {
        var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabPath);
        if (basePrefab == null)
        {
            EditorUtility.DisplayDialog("Hero Creator", "Base prefab not found at " + BasePrefabPath, "OK");
            return null;
        }
        AssetDatabase.SaveAssets();   // make sure the definition on disk is current
        EnsureFolder(PrefabsFolder);
        string path = PrefabPathFor(def);

        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
        var root = exists ? PrefabUtility.LoadPrefabContents(path) : (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        try
        {
            root.name = def.name;
            var hero = root.GetComponent<Hero>();
            var hso = new SerializedObject(hero);
            hso.FindProperty("definition").objectReferenceValue = def;
            hso.ApplyModifiedPropertiesWithoutUndo();
            hero.ApplyDefinition();
            foreach (var hud in root.GetComponentsInChildren<HeroHUD>(true))
                hud.SendMessage("OnValidate", SendMessageOptions.DontRequireReceiver);

            var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log($"Hero Creator: {(exists ? "updated" : "created")} {path}", saved);
            return saved;
        }
        finally
        {
            if (exists) PrefabUtility.UnloadPrefabContents(root);
            else DestroyImmediate(root);
        }
    }

    static void AddToScene(GameObject prefab)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        var view = SceneView.lastActiveSceneView;
        go.transform.position = view != null ? new Vector3(view.pivot.x, view.pivot.y, 0f) : Vector3.zero;
        Undo.RegisterCreatedObjectUndo(go, "Add Hero");
        Selection.activeGameObject = go;
        EditorSceneManager.MarkSceneDirty(go.scene);
    }

    // ------------------------------------------------------------------ helpers

    static void Section(string title)
    {
        GUILayout.Label(title, sectionStyle);
        var r = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(r, new Color(0.5f, 0.5f, 0.5f, 0.35f));
        GUILayout.Space(2);
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    static string SafeFileName(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c.ToString(), "");
        s = s.Replace(" ", "");
        return string.IsNullOrEmpty(s) ? "Hero" : s;
    }

    static void DrawSprite(Rect rect, Sprite sprite)
    {
        if (sprite == null || sprite.texture == null) return;
        var tr = sprite.textureRect;
        var tex = sprite.texture;
        var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
        float scale = Mathf.Min(rect.width / tr.width, rect.height / tr.height);
        var size = new Vector2(tr.width * scale, tr.height * scale);
        GUI.DrawTextureWithTexCoords(new Rect(rect.center - size / 2f, size), tex, uv, true);
    }

    /// <summary>Draws a frame so every frame of the set shares one scale and pivot spot (motion isn't distorted).</summary>
    static void DrawSpriteAnchored(Rect rect, Sprite[] set, Sprite sprite)
    {
        if (sprite == null || sprite.texture == null) return;
        float maxH = 1, maxAbove = 1, maxLeft = 1, maxRight = 1;
        foreach (var s in set)
        {
            if (s == null) continue;
            maxH = Mathf.Max(maxH, s.rect.height);
            maxAbove = Mathf.Max(maxAbove, s.rect.height - s.pivot.y);
            maxLeft = Mathf.Max(maxLeft, s.pivot.x);
            maxRight = Mathf.Max(maxRight, s.rect.width - s.pivot.x);
        }
        float scale = Mathf.Min((rect.width - 10) / (maxLeft + maxRight), (rect.height - 24) / maxH);
        var pivotPos = new Vector2(rect.x + 5 + maxLeft * scale, rect.y + 4 + maxAbove * scale);

        var tr = sprite.textureRect;
        var tex = sprite.texture;
        var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
        var r = new Rect(pivotPos.x - sprite.pivot.x * scale,
                         pivotPos.y - (sprite.rect.height - sprite.pivot.y) * scale,
                         sprite.rect.width * scale, sprite.rect.height * scale);
        GUI.DrawTextureWithTexCoords(r, tex, uv, true);
    }
}
