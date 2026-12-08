using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Tools > Town > Build Town Scene: draws the Town art (the Summon Shrine and the ground it stands on), creates the
/// standard Gacha banner (Resources/Gacha/StandardSummon) if missing, and builds Assets/Scenes/Town.unity as the
/// first scene in the build. Safe to run again: the art and scene are rebuilt, an existing banner is kept.
/// </summary>
public static class TownSceneBuilder
{
    const string ArtDir = "Assets/Art/Town";
    const string ShrinePath = ArtDir + "/SummonShrine.png";
    const string GroundPath = ArtDir + "/TownGround.png";
    const string BannerPath = "Assets/Resources/Gacha/StandardSummon.asset";
    const string ScenePath = "Assets/Scenes/Town.unity";
    const string SwayMatPath = ArtDir + "/TownSway.mat";

    // ================================================================ building animations
    // Points are in each building's source image pixels (x right, y down), read off the Gemini art.

    /// <summary>
    /// The stone paths of TownBackground.png as a little network the heroes walk on. Points are background pixels
    /// (x right, y down); they become world units the same way the background is placed (centred, 12 units tall).
    /// </summary>
    static void AddWalkers(TownWalkers walkers)
    {
        var size = ReadSize(BackgroundPath);
        float ppu = size.y / ViewHeight;
        Vector2 W(float x, float y) => new Vector2((x - size.x * 0.5f) / ppu, (size.y * 0.5f - y) / ppu);
        var pts = new[]
        {
            W(641, 363),    // 0  north-west cobble path, far end
            W(908, 481),    // 1  north-west path, middle
            W(1378, 470),   // 2  north, behind the Town Hall (not linked: a hero there pokes up over its roof)
            W(1923, 502),   // 3  north-east path, middle
            W(2190, 406),   // 4  north-east path, far end
            W(1004, 737),   // 5  west of the Town Hall
            W(1763, 748),   // 6  east of the Town Hall
            W(481, 812),    // 7  west path between the two left clearings
            W(929, 1068),   // 8  south-west path, middle
            W(684, 1239),   // 9  south-west path, far end
            W(1378, 1015),  // 10 south, between the Town Hall and the Academy
            W(1923, 1058),  // 11 south-east path, middle
            W(2222, 1196),  // 12 south-east path, by the steps
        };
        walkers.points = pts.ToList();
        // only paths in clear view: behind the Town Hall (2), the Academy (10) and the Coin Mine (7) a hero pokes up
        // over the roof and looks like it stands on it
        walkers.links = new[] { (0, 1), (1, 5), (5, 8), (8, 9), (3, 4), (3, 6), (6, 11), (11, 12) }
                        .Select(l => new Vector2Int(l.Item1, l.Item2)).ToList();
    }

    static Material SwayMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(SwayMatPath);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Custom/TownSway")) { name = "TownSway" };
        AssetDatabase.CreateAsset(mat, SwayMatPath);
        return mat;
    }

    static void Fx(TownBuildingFx fx, TownBuildingFx.Kind kind, float x, float y, float size, Color color, float rate)
        => fx.effects.Add(new TownBuildingFx.Effect { kind = kind, at = new Vector2(x, y), size = size, color = color, rate = rate });

    static void Cloth(TownBuildingFx fx, float x, float y, float w, float h, float amount, bool flag = false, float waves = 0.8f, float speed = 2.2f)
    {
        fx.cloth.Add(new TownBuildingFx.Cloth { area = new Rect(x, y, w, h), amount = amount, flag = flag, waves = waves, speed = speed });
        fx.swayMaterial = SwayMaterial();
    }

    static void AddFx(TownBuildingFx fx, string id)
    {
        var flame = new Color(1f, 0.6f, 0.15f);
        var gold = new Color(1f, 0.85f, 0.35f);
        var G = TownBuildingFx.Kind.Glow; var F = TownBuildingFx.Kind.Flame; var S = TownBuildingFx.Kind.Glint;
        var M = TownBuildingFx.Kind.Motes; var W = TownBuildingFx.Kind.Swirl;
        switch (id)
        {
            case "SummonShrine":
                Fx(fx, G, 875, 1166, 0.9f, new Color(0.75f, 0.35f, 1f), 1.2f);     // portal light
                Fx(fx, W, 875, 1166, 0.3f, new Color(0.85f, 0.55f, 1f), 1f);       // portal swirl
                Fx(fx, M, 875, 1290, 0.3f, new Color(0.85f, 0.6f, 1f), 3f);        // sparkles drifting out
                foreach (var p in new[] { (678, 808), (1099, 1015), (708, 1174), (654, 1299), (871, 1447), (1018, 1359) })
                    Fx(fx, F, p.Item1, p.Item2, 0.24f, flame, 1f);                 // diyas
                Cloth(fx, 1093, 200, 170, 72, 7f, flag: true, waves: 1.2f, speed: 4f);   // saffron flag
                break;
            case "CoinMine":
                Fx(fx, S, 896, 647, 0.3f, gold, 0.5f);                              // gold veins
                Fx(fx, S, 1261, 954, 0.35f, gold, 0.5f);
                Fx(fx, S, 1532, 1102, 0.25f, gold, 0.5f);
                Fx(fx, S, 1447, 933, 0.25f, gold, 0.4f);
                Fx(fx, S, 769, 1177, 0.35f, gold, 1.2f);                            // coin cart
                Fx(fx, S, 466, 1177, 0.25f, gold, 0.7f);                            // coin pot
                Fx(fx, M, 769, 1150, 0.3f, gold, 2f);
                Fx(fx, F, 689, 922, 0.22f, flame, 1f);                              // lamps
                Fx(fx, F, 991, 1140, 0.22f, flame, 1f);
                break;
            case "Academy":
                Fx(fx, G, 933, 1034, 1.0f, new Color(0.3f, 1f, 0.9f), 1f);         // lotus window
                Fx(fx, M, 933, 1080, 0.4f, new Color(0.5f, 1f, 0.95f), 2.5f);
                Fx(fx, S, 1489, 466, 0.3f, gold, 0.5f);                             // armillary sphere
                Fx(fx, S, 422, 1034, 0.15f, gold, 0.3f);                            // bell
                Cloth(fx, 307, 864, 43, 117, 4f);                                   // small banners
                Cloth(fx, 493, 933, 37, 127, 4f);
                Cloth(fx, 1595, 1012, 43, 128, 4f);
                break;
            case "AllianceTower":
                Cloth(fx, 715, 678, 75, 318, 7f);                                   // clan banners
                Cloth(fx, 920, 853, 71, 260, 7f);
                Cloth(fx, 1092, 811, 74, 265, 7f);
                Cloth(fx, 1267, 694, 74, 308, 7f);
                Fx(fx, S, 933, 753, 0.35f, gold, 0.6f);                             // gong
                break;
            case "TownHall":
                Cloth(fx, 644, 1108, 34, 100, 4f);                                  // banners by the door
                Cloth(fx, 825, 1108, 36, 180, 4f);
                Fx(fx, G, 779, 1166, 0.6f, new Color(1f, 0.75f, 0.35f), 0.8f);     // warm doorway
                Fx(fx, S, 1060, 456, 0.5f, new Color(1f, 0.9f, 0.6f), 0.4f);       // dome
                Fx(fx, S, 551, 530, 0.2f, gold, 0.3f);
                Fx(fx, S, 1574, 594, 0.2f, gold, 0.3f);
                break;
        }
    }

    // painted art (Gemini): each building on plain white is cut out into the sprite the scene uses
    const string BackgroundPath = ArtDir + "/TownBackground.png";
    /// <summary>The background fills the camera's height (orthographic size 6 = 12 units).</summary>
    const float ViewHeight = 12f;

    /// <summary>
    /// A building of the town. basePx = the width (source pixels) of its footprint (platform / base);
    /// width = how wide that footprint is in the town, in units; pivot = the centre of the footprint in the source
    /// image (0..1, v up); spot = where that centre stands on the background.
    /// </summary>
    struct BuildingArt
    {
        public string id, name;
        public float basePx, width;
        public Vector2 pivot, spot;
        public BuildingArt(string id, string name, float basePx, float width, Vector2 pivot, Vector2 spot)
        { this.id = id; this.name = name; this.basePx = basePx; this.width = width; this.pivot = pivot; this.spot = spot; }
        public string Source => $"{ArtDir}/{id}_Source.png";
        public string Sprite => $"{ArtDir}/{id}.png";
    }

    /// <summary>The Town Hall on the central plaza; the rest on the clearings around it.</summary>
    static readonly BuildingArt[] Buildings =
    {
        new BuildingArt("TownHall",      "Town Hall",      1659f, 5.6f, new Vector2(0.501f, 0.364f), new Vector2(0.03f, 0.25f)),
        new BuildingArt("SummonShrine",  "Summon Shrine",  1357f, 3.6f, new Vector2(0.502f, 0.340f), new Vector2(-5.9f, 1.6f)),
        new BuildingArt("CoinMine",      "Coin Mine",      1463f, 3.6f, new Vector2(0.518f, 0.301f), new Vector2(-6.0f, -2.0f)),
        new BuildingArt("Academy",       "Academy",        1627f, 4.0f, new Vector2(0.493f, 0.364f), new Vector2(0.02f, -3.6f)),
        new BuildingArt("AllianceTower", "Alliance Tower",  954f, 2.8f, new Vector2(0.500f, 0.268f), new Vector2(6.27f, 0.24f)),
    };


    [MenuItem("Tools/Town/Build Town Scene")]
    public static void BuildMenu()
    {
        if (File.Exists(ScenePath) &&
            !EditorUtility.DisplayDialog("Build Town Scene", "Town.unity exists. Rebuild it (the scene is replaced)?", "Rebuild", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    public static void Build()
    {
        // painted art when it's there, else the drawn placeholder shrine and ground
        bool painted = File.Exists(BackgroundPath) && Buildings.Any(b => File.Exists(b.Source));
        Sprite ground;
        var sprites = new System.Collections.Generic.List<(BuildingArt art, Sprite sprite)>();
        if (painted)
        {
            int bgHeight = ReadSize(BackgroundPath).y;
            ground = ImportSprite(BackgroundPath, bgHeight / ViewHeight, new Vector2(0.5f, 0.5f));
            foreach (var b in Buildings.Where(b => File.Exists(b.Source)))
            {
                CutOutWhite(b.Source, b.Sprite);
                sprites.Add((b, ImportSprite(b.Sprite, b.basePx / b.width, b.pivot)));
            }
        }
        else
        {
            ground = MakeArt(GroundPath, 1024, 320, DrawGround, 1024f / 15f, new Vector2(0.5f, 0.5f));
            var placeholder = new BuildingArt("SummonShrine", "Summon Shrine", 0f, 0f, Vector2.zero, new Vector2(0f, -4.1f));
            sprites.Add((placeholder, MakeArt(ShrinePath, 512, 512, DrawShrine, 512f / 6.2f, new Vector2(0.5f, 0.02f))));
        }
        MakeBanner();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // camera: the game's violet sky; Physics2DRaycaster so world sprites can be tapped
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.25f, 0.13f, 0.5f);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<Physics2DRaycaster>();

        var groundGo = new GameObject(painted ? "Background" : "Ground");
        var gsr = groundGo.AddComponent<SpriteRenderer>();
        gsr.sprite = ground;
        gsr.sortingOrder = -100;
        groundGo.transform.position = painted ? Vector3.zero : new Vector3(0f, -3.3f, 0f);

        var buildingsRoot = new GameObject("Buildings").transform;
        TownBuilding shrineBuilding = null;
        foreach (var (art, sprite) in sprites)
        {
            var go = new GameObject(art.id);
            go.transform.SetParent(buildingsRoot);
            go.transform.position = art.spot;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            // buildings lower on screen draw in front of the ones behind them
            sr.sortingOrder = Mathf.RoundToInt(-art.spot.y * 10f);
            var col = go.AddComponent<PolygonCollider2D>();   // follows the sprite's outline
            col.isTrigger = true;
            var building = go.AddComponent<TownBuilding>();
            building.id = art.id;
            building.displayName = art.name;
            if (art.id == "SummonShrine") shrineBuilding = building;
            if (painted) AddFx(go.AddComponent<TownBuildingFx>(), art.id);
        }


        // UI: the same canvas setup as the Lineup scene
        var canvasGo = new GameObject("Canvas", typeof(RectTransform));
        canvasGo.layer = 5;
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();

        if (painted) new GameObject("Ambience").AddComponent<TownAmbience>();   // petals, fireflies, pond glints
        if (painted) AddWalkers(new GameObject("Walkers").AddComponent<TownWalkers>());

        var town = new GameObject("Town").AddComponent<TownController>();
        var so = new SerializedObject(town);
        so.FindProperty("canvasRoot").objectReferenceValue = canvasGo.transform;
        so.FindProperty("summonShrine").objectReferenceValue = shrineBuilding;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildFirst(ScenePath);
        Debug.Log($"Town scene built: {ScenePath} (first scene in the build).");
    }

    // ================================================================ assets

    static void MakeBanner()
    {
        if (AssetDatabase.LoadAssetAtPath<GachaBanner>(BannerPath) != null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(BannerPath));
        var b = ScriptableObject.CreateInstance<GachaBanner>();
        b.displayName = "Divine Summon";
        b.description = "Summon heroes, equip skills and their shards. 10 shards make a hero or skill.";
        b.heroWeight = 1f; b.skillWeight = 4f; b.heroShardWeight = 45f; b.skillShardWeight = 50f;
        b.shardsMin = 1; b.shardsMax = 3;
        b.costSingle = 1; b.costTen = 10;
        AssetDatabase.CreateAsset(b, BannerPath);
        AssetDatabase.SaveAssets();
    }

    static void AddToBuildFirst(string path)
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
        scenes.Insert(0, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    static Vector2Int ReadSize(string path)
    {
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(path));
        var size = new Vector2Int(tex.width, tex.height);
        Object.DestroyImmediate(tex);
        return size;
    }

    /// <summary>
    /// Turns the plain white backdrop of a generated building image transparent: a flood fill from the image's
    /// edges over near-white pixels (so whites inside the building, like the portal's glow, stay), then the
    /// anti-aliased rim is un-blended from white so it has no white fringe.
    /// </summary>
    public static void CutOutWhite(string src, string dst)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(src));
        int w = tex.width, h = tex.height;
        var px = tex.GetPixels32();

        bool IsBackdrop(Color32 c)
        {
            int min = Mathf.Min(c.r, Mathf.Min(c.g, c.b)), max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            return min > 140 && max - min < 30;   // white, or the soft grey drop shadow Gemini paints on it
        }

        var bg = new bool[w * h];
        var queue = new System.Collections.Generic.Queue<int>();
        void Seed(int i) { if (!bg[i] && IsBackdrop(px[i])) { bg[i] = true; queue.Enqueue(i); } }
        for (int x = 0; x < w; x++) { Seed(x); Seed((h - 1) * w + x); }
        for (int y = 0; y < h; y++) { Seed(y * w); Seed(y * w + w - 1); }
        while (queue.Count > 0)
        {
            int i = queue.Dequeue(), x = i % w, y = i / w;
            if (x > 0) Seed(i - 1);
            if (x < w - 1) Seed(i + 1);
            if (y > 0) Seed(i - w);
            if (y < h - 1) Seed(i + w);
        }

        // white pockets the fill can't reach (backdrop seen between pillars): any enclosed patch of pure white
        // big enough not to be a highlight is backdrop too
        bool PureWhite(Color32 c)
        {
            int min = Mathf.Min(c.r, Mathf.Min(c.g, c.b)), max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            return min > 236 && max - min < 12;
        }
        var seen = new bool[w * h];
        var patch = new System.Collections.Generic.List<int>();
        for (int start = 0; start < px.Length; start++)
        {
            if (bg[start] || seen[start] || !PureWhite(px[start])) continue;
            patch.Clear();
            seen[start] = true;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(), x = i % w, y = i / w;
                patch.Add(i);
                void Try(int j) { if (!seen[j] && !bg[j] && PureWhite(px[j])) { seen[j] = true; queue.Enqueue(j); } }
                if (x > 0) Try(i - 1);
                if (x < w - 1) Try(i + 1);
                if (y > 0) Try(i - w);
                if (y < h - 1) Try(i + w);
            }
            if (patch.Count >= 300) foreach (int i in patch) bg[i] = true;
        }

        // distance (in px, up to 3) from the backdrop, for the soft rim
        const int Rim = 3;
        var dist = new int[w * h];
        for (int i = 0; i < dist.Length; i++) dist[i] = bg[i] ? 0 : Rim + 1;
        for (int pass = 0; pass < Rim; pass++)
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x;
                    if (dist[i] <= pass + 1) continue;
                    if (dist[i - 1] == pass || dist[i + 1] == pass || dist[i - w] == pass || dist[i + w] == pass) dist[i] = pass + 1;
                }

        // the backdrop becomes transparent; its grey drop shadow becomes a soft see-through shadow on the grass
        Color32 Shadow(Color32 c)
        {
            float lum = (c.r + c.g + c.b) / 765f;
            float a = Mathf.Clamp01((0.95f - lum) * 2.5f) * 0.55f;
            return a < 0.03f ? new Color32(0, 0, 0, 0) : new Color32(30, 18, 40, (byte)Mathf.RoundToInt(a * 255f));
        }

        var outPx = new Color32[px.Length];
        for (int i = 0; i < px.Length; i++)
        {
            if (bg[i]) { outPx[i] = Shadow(px[i]); continue; }
            var c = px[i];
            if (dist[i] > Rim) { outPx[i] = new Color32(c.r, c.g, c.b, 255); continue; }
            // a rim pixel is the building blended over white: alpha from how far it is from white, then un-blend
            float min = Mathf.Min(c.r, Mathf.Min(c.g, c.b)) / 255f;
            float a = Mathf.Clamp01((1f - min) / 0.55f);
            if (dist[i] > 1) a = Mathf.Max(a, dist[i] / (float)Rim);
            if (a < 0.02f) { outPx[i] = new Color32(0, 0, 0, 0); continue; }
            byte Un(byte v) => (byte)Mathf.Clamp(Mathf.RoundToInt((v / 255f - (1f - a)) / a * 255f), 0, 255);
            outPx[i] = new Color32(Un(c.r), Un(c.g), Un(c.b), (byte)Mathf.RoundToInt(a * 255f));
        }

        var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        outTex.SetPixels32(outPx);
        outTex.Apply();
        File.WriteAllBytes(dst, outTex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(outTex);
        AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
    }

    static Sprite ImportSprite(string path, float ppu, Vector2 pivot)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = ppu;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.maxTextureSize = 4096;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        settings.spriteGenerateFallbackPhysicsShape = true;
        imp.SetTextureSettings(settings);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Sprite MakeArt(string path, int w, int h, System.Func<float, float, Color> draw, float ppu, Vector2 pivot)
    {
        Directory.CreateDirectory(ArtDir);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = draw((x + 0.5f) / w, (y + 0.5f) / h);
        Outline(px, w, h, 3, new Color(0.22f, 0.1f, 0.12f, 1f));
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = ppu;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        imp.SetTextureSettings(settings);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    /// <summary>A dark line around every opaque shape (cartoon style, like the hero art).</summary>
    static void Outline(Color[] px, int w, int h, int radius, Color line)
    {
        var src = px.Select(c => c.a).ToArray();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (src[i] > 0.5f) continue;
                float best = 0f;
                for (int dy = -radius; dy <= radius && best < 1f; dy++)
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx < 0 || yy < 0 || xx >= w || yy >= h || dx * dx + dy * dy > radius * radius) continue;
                        best = Mathf.Max(best, src[yy * w + xx]);
                    }
                if (best > 0.5f) px[i] = Color.Lerp(px[i], line, 1f - src[i]);
            }
    }

    // ================================================================ drawing (u, v in 0..1, v up)

    static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

    /// <summary>
    /// The Summon Shrine: a small Hindu-style temple. A stepped stone plinth, a cream hall with pillars and a
    /// terracotta cornice, a glowing violet summoning portal in the arched doorway, a banded orange shikhara spire,
    /// a gold amalaka cap and kalasha finial, and a saffron flag.
    /// </summary>
    static Color DrawShrine(float u, float v)
    {
        float x = u - 0.5f, ax = Mathf.Abs(x);
        var none = Color.clear;

        // flag (behind the finial)
        if (u > 0.556f && u < 0.566f && v > 0.86f && v < 0.99f) return new Color(0.45f, 0.3f, 0.2f);
        {
            float fu = (u - 0.566f) / 0.11f, fv = (v - 0.94f) / 0.05f;
            float wave = 0.08f * Mathf.Sin(fu * 6f);
            if (fu > 0f && fu < 1f && fv + wave > fu * 0.5f && fv + wave < 1f - fu * 0.5f)
                return Color.Lerp(new Color(1f, 0.62f, 0.12f), new Color(1f, 0.4f, 0.05f), fu);
        }

        // kalasha finial: a gold pot with a spike
        if (Circle(u, v, 0.5f, 0.905f, 0.026f)) return Gold(u, v, 0.5f, 0.905f);
        if (v > 0.925f && v < 0.975f && ax < 0.012f * (1f - (v - 0.925f) / 0.05f)) return new Color(1f, 0.85f, 0.35f);
        // amalaka: a ribbed gold disc capping the spire
        {
            float ex = x / 0.075f, ey = (v - 0.868f) / 0.024f;
            if (ex * ex + ey * ey < 1f)
            {
                float rib = Mathf.Abs(Mathf.Sin(ex * 7f)) < 0.25f ? 0.78f : 1f;
                return Shade(Gold(u, v, 0.48f, 0.88f), rib);
            }
        }

        // shikhara spire: a beehive curve with horizontal bands
        if (v >= 0.5f && v < 0.87f)
        {
            float t = (v - 0.5f) / 0.37f;
            float half = 0.255f * Mathf.Pow(Mathf.Cos(t * Mathf.PI * 0.5f), 0.6f) + 0.02f;
            if (ax < half)
            {
                var c = new Color(0.96f, 0.6f, 0.22f);
                float band = Mathf.Repeat(t * 9f, 1f);
                if (band < 0.18f) c = new Color(0.78f, 0.4f, 0.14f);          // dark band
                else if (band < 0.3f) c = new Color(1f, 0.76f, 0.38f);        // lit ledge above it
                if (ax < 0.03f) c = Color.Lerp(c, new Color(1f, 0.85f, 0.5f), 0.45f);   // central ridge
                if (x > 0f) c = Shade(c, Mathf.Lerp(1f, 0.78f, x / half));    // shade the right side
                // a small niche with a lamp in the middle of the spire
                if (Circle(u, v, 0.5f, 0.66f, 0.04f)) c = Circle(u, v, 0.5f, 0.66f, 0.022f) ? new Color(1f, 0.9f, 0.5f) : new Color(0.45f, 0.18f, 0.1f);
                return c;
            }
        }

        // cornice: a terracotta band on top of the hall
        if (v >= 0.465f && v < 0.515f && ax < 0.32f)
        {
            var c = new Color(0.86f, 0.42f, 0.2f);
            if (v > 0.5f) c = new Color(0.98f, 0.62f, 0.3f);
            if (Mathf.Repeat(u * 30f, 1f) < 0.18f && v < 0.49f) c = Shade(c, 0.75f);   // dentils
            return c;
        }

        // the hall
        if (v >= 0.18f && v < 0.465f && ax < 0.29f)
        {
            // the doorway: an arch with a gold frame and the swirling summoning portal
            float dx = x, dy = v - 0.355f;
            bool inArch = (ax < 0.095f && v < 0.355f) || dx * dx + dy * dy < 0.095f * 0.095f;
            bool inFrame = (ax < 0.112f && v < 0.355f) || dx * dx + dy * dy < 0.112f * 0.112f;
            if (inArch) return Portal(x, v);
            if (inFrame) return Gold(u, v, 0.5f, 0.4f);

            var c = new Color(0.95f, 0.85f, 0.66f);
            foreach (float p in new[] { -0.235f, -0.155f, 0.155f, 0.235f })
            {
                float d = Mathf.Abs(x - p);
                if (d < 0.022f)
                {
                    c = new Color(0.84f, 0.7f, 0.5f);
                    if (x - p < -0.01f) c = new Color(0.97f, 0.88f, 0.7f);    // lit edge
                    if (v > 0.43f || v < 0.2f) c = new Color(0.75f, 0.58f, 0.4f);   // capital and base
                }
            }
            if (x > 0.2f) c = Shade(c, 0.9f);
            return c;
        }

        // the stepped plinth
        if (v >= 0.13f && v < 0.18f && ax < 0.35f) return Stone(u, v, 0.78f);
        if (v >= 0.075f && v < 0.13f && ax < 0.41f) return Stone(u, v, 0.7f);
        if (v >= 0.02f && v < 0.075f && ax < 0.47f) return Stone(u, v, 0.62f);
        // steps up to the door
        if (v >= 0.02f && v < 0.18f && ax < 0.12f) return Stone(u, v, 0.85f);
        return none;
    }

    static bool Circle(float u, float v, float cu, float cv, float r) => (u - cu) * (u - cu) + (v - cv) * (v - cv) < r * r;

    static Color Gold(float u, float v, float cu, float cv)
    {
        float k = Mathf.Clamp01(0.75f + (cu - u) * 3f + (v - cv) * 3f);
        return Color.Lerp(new Color(0.8f, 0.52f, 0.12f), new Color(1f, 0.9f, 0.45f), k);
    }

    static Color Stone(float u, float v, float light)
    {
        float brick = (Mathf.Repeat(u * 18f + Mathf.Floor(v * 36f) * 0.5f, 1f) < 0.06f) ? 0.82f : 1f;
        var c = new Color(0.82f, 0.7f, 0.58f) * light * brick;
        c.a = 1f;
        return c;
    }

    /// <summary>The summoning portal: a violet-to-pink swirl, bright at its heart.</summary>
    static Color Portal(float x, float v)
    {
        float dy = v - 0.3f;
        float r = Mathf.Sqrt(x * x + dy * dy) / 0.12f;
        float a = Mathf.Atan2(dy, x);
        float swirl = 0.5f + 0.5f * Mathf.Sin(a * 3f + r * 9f);
        var deep = new Color(0.28f, 0.08f, 0.55f);
        var mid = new Color(0.62f, 0.25f, 0.95f);
        var hot = new Color(1f, 0.6f, 0.95f);
        var c = Color.Lerp(deep, mid, swirl * Mathf.Clamp01(1.2f - r));
        c = Color.Lerp(c, hot, Mathf.Clamp01(1f - r * 1.6f));
        c = Color.Lerp(c, Color.white, Mathf.Clamp01(1f - r * 4f));
        c.a = 1f;
        return c;
    }

    /// <summary>The ground: a grassy oval with a stone path leading to the shrine.</summary>
    static Color DrawGround(float u, float v)
    {
        float x = (u - 0.5f) / 0.5f, y = (v - 0.5f) / 0.5f;
        float r = x * x + y * y;
        if (r > 1f) return Color.clear;
        var grass = Color.Lerp(new Color(0.42f, 0.66f, 0.32f), new Color(0.3f, 0.52f, 0.28f), Mathf.Clamp01(-y * 0.5f + r * 0.4f));
        // a little speckle
        float n = Mathf.Sin(u * 211f) * Mathf.Sin(v * 157f + u * 31f);
        if (n > 0.85f) grass = Shade(grass, 1.12f);
        // the path: flagstones from the front edge up to the shrine
        float pathHalf = Mathf.Lerp(0.07f, 0.12f, (1f - v));
        if (Mathf.Abs(u - 0.5f) < pathHalf && v < 0.55f)
        {
            float stone = (Mathf.Repeat(v * 12f, 1f) < 0.1f || Mathf.Abs(u - 0.5f) < 0.004f) ? 0.7f : 1f;
            var c = new Color(0.82f, 0.74f, 0.62f) * stone;
            c.a = 1f;
            return c;
        }
        grass.a = Mathf.Clamp01((1f - r) / 0.03f);
        return grass;
    }
}
