using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Levels > Level Editor: list / search / create / duplicate / delete levels and edit each
/// level's enemy team on the 4x4 grid (hero, cell, stats, unique + equip skills).
/// Levels are stored one asset per level at Assets/Levels/Chapter{NN}/Level_{chapter}-{number}.asset
/// and listed in play order in Resources/LevelDatabase.
/// </summary>
public class LevelEditorWindow : EditorWindow
{
    public const string LevelsRoot = "Assets/Levels";
    public const string ResourcesFolder = "Assets/Resources";
    const string DatabasePath = ResourcesFolder + "/LevelDatabase.asset";
    const string CatalogPath = ResourcesFolder + "/GameCatalog.asset";
    const string ThemePath = ResourcesFolder + "/UiTheme.asset";
    const string BasePrefabPath = "Assets/Prefabs/Hero/Hero.prefab";
    const string BattleScenePath = "Assets/Scenes/Battle.unity";

    LevelDatabase db;
    GameCatalog cat;
    LevelDefinition level;
    string search = "";
    Vector2 listScroll, detailScroll;
    Vector2Int? cell;
    string[] heroNames, skillNames;

    [MenuItem("Tools/Levels/Level Editor")]
    public static void Open() => GetWindow<LevelEditorWindow>("Level Editor").minSize = new Vector2(860, 560);

    [MenuItem("Tools/Levels/Refresh Game Catalog")]
    public static void RefreshCatalogMenu() { RefreshCatalog(); EnsureDatabase(); Debug.Log("Game catalog and level database refreshed."); }

    [MenuItem("Tools/Levels/Reset Player Progress")]
    static void ResetProgress()
    {
        PlayerProgress.ResetAll();
        PlayerPrefs.DeleteKey("player.lineup");
        Debug.Log("Player progress and lineup cleared.");
    }

    void OnEnable()
    {
        db = EnsureDatabase();
        cat = RefreshCatalog();
        EnsureTheme();
        if (level == null && db.Count > 0) level = db.Get(0);
        BuildNames();
    }

    void OnFocus()
    {
        if (db != null) { SyncDatabase(db); BuildNames(); }
    }

    void BuildNames()
    {
        heroNames = new[] { "(none)" }.Concat(cat.heroes.Select(h => h.displayName)).ToArray();
        skillNames = new[] { "(none)" }.Concat(cat.equipSkills.Select(s => $"{s.type}/{s.DisplayName}")).ToArray();
    }

    // ================================================================ assets

    public static LevelDatabase EnsureDatabase()
    {
        EnsureFolder(ResourcesFolder);
        var d = AssetDatabase.LoadAssetAtPath<LevelDatabase>(DatabasePath);
        if (d == null)
        {
            d = CreateInstance<LevelDatabase>();
            AssetDatabase.CreateAsset(d, DatabasePath);
        }
        SyncDatabase(d);
        return d;
    }

    /// <summary>Puts every LevelDefinition in the project into the database, in play order.</summary>
    static void SyncDatabase(LevelDatabase d)
    {
        var all = AssetDatabase.FindAssets("t:LevelDefinition")
            .Select(g => AssetDatabase.LoadAssetAtPath<LevelDefinition>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(l => l != null).ToList();
        var before = d.levels.ToList();
        d.levels = all;
        d.Sort();
        if (!before.SequenceEqual(d.levels)) { EditorUtility.SetDirty(d); AssetDatabase.SaveAssetIfDirty(d); }
    }

    public static GameCatalog RefreshCatalog()
    {
        EnsureFolder(ResourcesFolder);
        var c = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogPath);
        if (c == null)
        {
            c = CreateInstance<GameCatalog>();
            AssetDatabase.CreateAsset(c, CatalogPath);
        }
        bool In(Object a, string folder) => AssetDatabase.GetAssetPath(a).StartsWith("Assets/Heroes/" + folder + "/");
        var signed = Load<HeroDefinition>().Where(h => h.skills != null && h.skills.unique != null).OrderBy(h => h.displayName).ToList();
        var heroes = signed.Where(h => In(h, "Definitions") && !h.seasonal).ToList();
        var seasonal = signed.Where(h => In(h, "Definitions") && h.seasonal).ToList();
        // enemies don't need a skill (villains have none since 2026-12-28)
        var enemies = Load<HeroDefinition>().Where(h => In(h, "Enemies")).OrderBy(h => h.displayName).ToList();
        // keep the current order for heroes already listed; new ones go at the end
        var ordered = c.heroes.Where(heroes.Contains).Concat(heroes.Where(h => !c.heroes.Contains(h))).ToList();
        var skills = Load<SkillDefinition>().Where(s => s.category == SkillCategory.Equipable)
                                           .OrderBy(s => s.type).ThenBy(s => s.DisplayName).ToList();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabPath);
        var scout = AssetDatabase.LoadAssetAtPath<HeroDefinition>("Assets/Heroes/Definitions/Hamsa.asset");
        if (!ordered.SequenceEqual(c.heroes) || !skills.SequenceEqual(c.equipSkills) || c.heroPrefab != prefab || c.scout != scout
            || !seasonal.SequenceEqual(c.seasonal) || !enemies.SequenceEqual(c.enemies))
        {
            c.scout = scout;
            c.heroes = ordered;
            c.seasonal = seasonal;
            c.enemies = enemies;
            c.equipSkills = skills;
            c.heroPrefab = prefab;
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssetIfDirty(c);
        }
        return c;
    }

    static void EnsureTheme()
    {
        if (AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath) != null) return;
        var t = CreateInstance<UiTheme>();
        t.panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Theme/PanelDark.png");
        t.violetSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Theme/SquareViolet.png");
        t.orangeSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Theme/ButtonOrange.png");
        t.greenSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Theme/ButtonGreen.png");
        t.titleFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Alebardium/Bloodlines UI/Fonts/MedievalSharp SDF.asset");
        t.titleMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/UI/Theme/MedievalSharp SDF - Outline.mat");
        t.bodyFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        t.bodyMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Prefabs/Hero/LiberationSans SDF - HUD Outline.mat");
        AssetDatabase.CreateAsset(t, ThemePath);
        AssetDatabase.SaveAssets();
    }

    static List<T> Load<T>() where T : Object =>
        AssetDatabase.FindAssets("t:" + typeof(T).Name)
            .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).Where(x => x != null).ToList();

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    public static string PathFor(int chapter, int number) => $"{LevelsRoot}/Chapter{chapter:00}/Level_{chapter}-{number}.asset";

    /// <summary>Creates (or returns) the level asset for chapter-number; copies the enemies of 'from' when given.</summary>
    public static LevelDefinition CreateLevel(int chapter, int number, LevelDefinition from = null)
    {
        string path = PathFor(chapter, number);
        var existing = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
        if (existing != null) return existing;
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        var l = CreateInstance<LevelDefinition>();
        l.chapter = chapter;
        l.number = number;
        if (from != null)
        {
            l.maxRounds = from.maxRounds;
            l.enemies = from.enemies.Where(e => e != null).Select(e => e.Clone()).ToList();
        }
        AssetDatabase.CreateAsset(l, path);
        AssetDatabase.SaveAssets();
        SyncDatabase(EnsureDatabase());
        return l;
    }

    // ================================================================ GUI

    void OnGUI()
    {
        if (db == null || cat == null) OnEnable();
        using (new EditorGUILayout.HorizontalScope())
        {
            DrawList();
            DrawLevel();
        }
    }

    void DrawList()
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(240)))
        {
            EditorGUILayout.LabelField($"Levels ({db.Count})", EditorStyles.boldLabel);
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("New")) NewLevel(false);
                using (new EditorGUI.DisabledScope(level == null))
                {
                    if (GUILayout.Button("Duplicate")) NewLevel(true);
                    if (GUILayout.Button("Delete")) DeleteLevel();
                }
            }
            if (GUILayout.Button("New Chapter")) NewChapter();

            listScroll = EditorGUILayout.BeginScrollView(listScroll);
            int cleared = PlayerProgress.HighestCleared;
            int lastChapter = -1;
            for (int i = 0; i < db.Count; i++)
            {
                var l = db.Get(i);
                if (l == null) continue;
                string label = $"{l.Id}  {l.title}";
                if (!string.IsNullOrEmpty(search) && label.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0
                    && !l.enemies.Any(e => e?.hero != null && e.hero.displayName.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) >= 0))
                    continue;
                if (l.chapter != lastChapter) { EditorGUILayout.LabelField($"Chapter {l.chapter}", EditorStyles.miniBoldLabel); lastChapter = l.chapter; }
                bool bad = l.Problems().Count > 0;
                var style = new GUIStyle(EditorStyles.toolbarButton) { alignment = TextAnchor.MiddleLeft, fixedHeight = 22 };
                if (bad) style.normal.textColor = new Color(1f, 0.45f, 0.4f);
                string mark = i <= cleared ? " ✓" : "";
                if (GUILayout.Toggle(level == l, $"{label}  ({l.enemies.Count}){mark}", style) && level != l)
                {
                    level = l;
                    cell = null;
                    GUI.FocusControl(null);
                }
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.LabelField($"Player has cleared up to #{cleared + 1}", EditorStyles.miniLabel);
        }
    }

    void DrawLevel()
    {
        using (new EditorGUILayout.VerticalScope())
        {
            if (level == null) { EditorGUILayout.HelpBox("Create or pick a level.", MessageType.Info); return; }
            detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
            var so = new SerializedObject(level);
            so.Update();

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"Level {level.Id}", new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 }, GUILayout.Height(24));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Select Asset", GUILayout.Width(100))) { Selection.activeObject = level; EditorGUIUtility.PingObject(level); }
                if (GUILayout.Button("▶ Test in Battle", GUILayout.Width(120))) TestLevel();
            }
            EditorGUI.BeginChangeCheck();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(so.FindProperty("chapter"));
                EditorGUILayout.PropertyField(so.FindProperty("number"));
            }
            EditorGUILayout.PropertyField(so.FindProperty("title"));
            EditorGUILayout.PropertyField(so.FindProperty("maxRounds"));
            EditorGUILayout.PropertyField(so.FindProperty("notes"));
            bool idChanged = EditorGUI.EndChangeCheck();
            so.ApplyModifiedProperties();
            if (idChanged) RenameToId();

            foreach (var p in level.Problems()) EditorGUILayout.HelpBox(p, MessageType.Warning);

            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawGrid();
                GUILayout.Space(12);
                using (new EditorGUILayout.VerticalScope()) DrawCell();
            }
            EditorGUILayout.EndScrollView();
        }
    }

    void DrawGrid()
    {
        const float size = 92;
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(4 * (size + 4) + 20)))
        {
            EditorGUILayout.LabelField($"Enemy formation ({level.enemies.Count}/{FormationGrid.MaxUnits})   ← front line", EditorStyles.boldLabel);
            for (int lane = 0; lane < FormationGrid.Rows; lane++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(((char)('A' + lane)).ToString(), GUILayout.Width(14), GUILayout.Height(size));
                    for (int col = 0; col < FormationGrid.Columns; col++)    // enemy front column (0) is on the left, facing the player
                    {
                        var c = new Vector2Int(col, lane);
                        var e = level.At(c);
                        var r = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
                        r.width -= 4; r.height -= 4;
                        bool sel = cell == c;
                        EditorGUI.DrawRect(r, sel ? new Color(1f, 0.8f, 0.3f) : e != null ? new Color(0.55f, 0.3f, 0.35f) : new Color(0.22f, 0.2f, 0.3f));
                        var inner = new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4);
                        if (sel) EditorGUI.DrawRect(inner, e != null ? new Color(0.55f, 0.3f, 0.35f) : new Color(0.22f, 0.2f, 0.3f));
                        if (e?.hero != null)
                        {
                            var sp = e.hero.PreviewSprite;
                            if (sp != null) DrawSprite(new Rect(inner.x, inner.y, inner.width, inner.height - 16), sp, true);
                            GUI.Label(new Rect(inner.x, inner.yMax - 16, inner.width, 16), e.hero.displayName, CenterMini);
                        }
                        GUI.Label(new Rect(inner.x + 2, inner.y, 30, 14), FormationGrid.CellName(c), EditorStyles.miniLabel);
                        if (e != null && (e.GetEquipped(0) != null || e.GetEquipped(1) != null))
                            GUI.Label(new Rect(inner.xMax - 24, inner.y, 24, 14), "✦" + (e.equipped.Count(s => s != null)), EditorStyles.miniLabel);
                        if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
                        {
                            HandleCellClick(c, Event.current.button == 1);
                            Event.current.Use();
                        }
                    }
                }
            }
            EditorGUILayout.LabelField("Click a cell to edit it. Alt+click another cell to move the selected enemy there (swaps). Right-click a cell to clear it.", EditorStyles.wordWrappedMiniLabel);
        }
    }

    static GUIStyle centerMini;
    static GUIStyle CenterMini => centerMini ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };

    static void DrawSprite(Rect area, Sprite sp, bool flip)
    {
        var tex = sp.texture;
        var tr = sp.textureRect;
        var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
        float aspect = tr.width / tr.height;
        var r = area;
        if (aspect > area.width / area.height) { r.height = area.width / aspect; r.y += (area.height - r.height); }
        else { r.width = area.height * aspect; r.x += (area.width - r.width) / 2; }
        if (flip) { uv.x += uv.width; uv.width = -uv.width; }   // enemies face left
        GUI.DrawTextureWithTexCoords(r, tex, uv);
    }

    void HandleCellClick(Vector2Int c, bool clear)
    {
        var e = level.At(c);
        if (clear)
        {
            if (e != null) { Undo.RecordObject(level, "Remove enemy"); level.enemies.Remove(e); Save(); }
            cell = c;
        }
        else if (Event.current.alt && cell.HasValue && level.At(cell.Value) != null && cell.Value != c)
        {
            Undo.RecordObject(level, "Move enemy");
            var mover = level.At(cell.Value);
            if (e != null) e.cell = mover.cell;
            mover.cell = c;
            cell = c;
            Save();
        }
        else cell = c;
        GUI.FocusControl(null);
        Repaint();
    }

    void DrawCell()
    {
        if (!cell.HasValue) { EditorGUILayout.HelpBox("Select a cell on the grid.", MessageType.None); return; }
        var c = cell.Value;
        var e = level.At(c);
        EditorGUILayout.LabelField($"Cell {FormationGrid.CellName(c)}  (column {c.x + 1}{(c.x == 0 ? ", front line" : "")}, lane {(char)('A' + c.y)})", EditorStyles.boldLabel);

        int heroIdx = e?.hero != null ? cat.heroes.IndexOf(e.hero) + 1 : 0;
        int newHero = EditorGUILayout.Popup("Hero", heroIdx, heroNames);
        if (newHero != heroIdx)
        {
            Undo.RecordObject(level, "Set enemy hero");
            if (newHero == 0) { if (e != null) level.enemies.Remove(e); }
            else if (e != null) e.hero = cat.heroes[newHero - 1];
            else if (level.enemies.Count >= FormationGrid.MaxUnits) ShowNotification(new GUIContent($"At most {FormationGrid.MaxUnits} enemies"));
            else level.enemies.Add(new EnemyUnit { hero = cat.heroes[newHero - 1], cell = c });
            Save();
            e = level.At(c);
        }
        if (e == null || e.hero == null) return;

        EditorGUI.BeginChangeCheck();
        Undo.RecordObject(level, "Edit enemy");
        e.useUnique = EditorGUILayout.ToggleLeft($"Unique skill: {(e.hero.skills.unique != null ? e.hero.skills.unique.DisplayName : "none")}", e.useUnique);
        if (e.equipped == null || e.equipped.Length != SkillLoadout.EquipSlotCount) System.Array.Resize(ref e.equipped, SkillLoadout.EquipSlotCount);
        for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
        {
            int idx = e.equipped[i] != null ? cat.equipSkills.IndexOf(e.equipped[i]) + 1 : 0;
            int n = EditorGUILayout.Popup($"Equip slot {i + 1}", idx, skillNames);
            if (n != idx) e.equipped[i] = n == 0 ? null : cat.equipSkills[n - 1];
            if (e.equipped[i] != null) EditorGUILayout.LabelField(" ", e.equipped[i].description, EditorStyles.wordWrappedMiniLabel);
        }

        EditorGUILayout.Space(4);
        e.customStats = EditorGUILayout.ToggleLeft("Custom stats (off = the hero's own)", e.customStats);
        if (e.customStats)
        {
            if (GUILayout.Button("Copy hero's stats", GUILayout.Width(140))) { e.stats = e.hero.baseStats; e.maxHealth = e.hero.maxHealth; }
            e.maxHealth = Mathf.Max(1, EditorGUILayout.IntField("Max HP", e.maxHealth));
            var s = e.stats;
            s.attack = Mathf.Max(0, EditorGUILayout.IntField("Attack", s.attack));
            s.defense = Mathf.Max(0, EditorGUILayout.IntField("Defense", s.defense));
            s.speed = Mathf.Max(0, EditorGUILayout.IntField("Speed", s.speed));
            s.armour = Mathf.Max(0, EditorGUILayout.IntField("Armour", s.armour));
            s.intelligence = Mathf.Max(0, EditorGUILayout.IntField("Intelligence", s.intelligence));
            s.luck = Mathf.Max(0, EditorGUILayout.IntField("Luck", s.luck));
            e.stats = s;
        }
        else
        {
            var s = e.hero.baseStats;
            EditorGUILayout.LabelField($"HP {e.hero.maxHealth} · ATK {s.attack} · DEF {s.defense} · SPD {s.speed} · ARM {s.armour} · INT {s.intelligence} · LUK {s.luck}", EditorStyles.miniLabel);
        }
        if (EditorGUI.EndChangeCheck()) Save();

        EditorGUILayout.Space(6);
        if (GUILayout.Button("Remove enemy")) { Undo.RecordObject(level, "Remove enemy"); level.enemies.Remove(e); Save(); }
    }

    // ================================================================ actions

    void Save()
    {
        EditorUtility.SetDirty(level);
        AssetDatabase.SaveAssetIfDirty(level);
    }

    void NewLevel(bool copy)
    {
        int chapter = level != null ? level.chapter : 1;
        int number = db.levels.Where(l => l.chapter == chapter).Select(l => l.number).DefaultIfEmpty(0).Max() + 1;
        level = CreateLevel(chapter, number, copy ? level : null);
        db = EnsureDatabase();
        cell = null;
    }

    void NewChapter()
    {
        int chapter = db.levels.Select(l => l.chapter).DefaultIfEmpty(0).Max() + 1;
        level = CreateLevel(chapter, 1, level);
        db = EnsureDatabase();
        cell = null;
    }

    void DeleteLevel()
    {
        if (!EditorUtility.DisplayDialog("Delete level", $"Delete level {level.Id}? (asset: {AssetDatabase.GetAssetPath(level)})", "Delete", "Cancel")) return;
        AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(level));
        db = EnsureDatabase();
        level = db.Get(0);
        cell = null;
    }

    /// <summary>Keeps the asset's file name and folder in step with its chapter-number.</summary>
    void RenameToId()
    {
        string want = PathFor(level.chapter, level.number);
        string have = AssetDatabase.GetAssetPath(level);
        if (want == have) { SyncDatabase(db); return; }
        if (AssetDatabase.LoadAssetAtPath<LevelDefinition>(want) != null)
        {
            ShowNotification(new GUIContent($"Level {level.Id} already exists"));
            return;
        }
        EnsureFolder(Path.GetDirectoryName(want).Replace('\\', '/'));
        var err = AssetDatabase.MoveAsset(have, want);
        if (!string.IsNullOrEmpty(err)) Debug.LogWarning(err);
        SyncDatabase(db);
    }

    void TestLevel()
    {
        if (EditorApplication.isPlaying) { ShowNotification(new GUIContent("Stop play mode first")); return; }
        PlayerProgress.SelectedLevel = db.IndexOf(level);
        if (!File.Exists(BattleScenePath)) { ShowNotification(new GUIContent("No Battle scene at " + BattleScenePath)); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(BattleScenePath);
        EditorApplication.isPlaying = true;
    }
}
