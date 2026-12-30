using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Turns the drawn building tiers (Assets/Art/Buildings/&lt;Id&gt;/&lt;Id&gt;_T1_Source.png ... _T5_Source.png, Gemini on
/// white) into the Town's sprites and Resources/TownBuildingArt: each is cut out (TownSceneBuilder.CutOutWhite) to
/// &lt;Id&gt;_T1.png ..., imported at 1024 px with its pivot on the middle of its platform and sized so the platform
/// keeps the building's width in the town in every tier; the tier's animations come from <see cref="Fx"/>.
/// Tools > Gods > Town Building Art (cuts out only images not cut yet; delete a _T#.png to redo it).
/// </summary>
public static class TownBuildingArtSetup
{
    const string Root = "Assets/Art/Buildings";
    const string AssetPath = "Assets/Resources/TownBuildingArt.asset";
    const int ImportSize = 1024;

    /// <summary>How wide each building's platform is in the town, in units (the old art's sizes; new ones 4.4).</summary>
    static readonly Dictionary<string, float> Width = new Dictionary<string, float>
    {
        { "TownHall", 5.6f }, { "SummonShrine", 3.6f }, { "CoinMine", 3.6f }, { "Academy", 4.0f }, { "AllianceTower", 2.8f },
    };

    [MenuItem("Tools/Gods/Town Building Art", false, 61)]
    public static void Build()
    {
        var art = AssetDatabase.LoadAssetAtPath<TownBuildingArt>(AssetPath);
        if (art == null)
        {
            art = ScriptableObject.CreateInstance<TownBuildingArt>();
            AssetDatabase.CreateAsset(art, AssetPath);
        }
        art.buildings.Clear();
        int done = 0;
        foreach (var dir in Directory.GetDirectories(Root))
        {
            string id = Path.GetFileName(dir);
            if (id.StartsWith("_")) continue;   // _Parts: the moving-part sheets, not a building
            var b = new TownBuildingArt.Building { id = id };
            for (int t = 0; t < 5; t++)
            {
                string src = $"{Root}/{id}/{id}_T{t + 1}_Source.png", dst = $"{Root}/{id}/{id}_T{t + 1}.png";
                if (!File.Exists(src)) continue;
                EditorUtility.DisplayProgressBar("Town Building Art", dst, done++ / 70f);
                if (!File.Exists(dst)) TownSceneBuilder.CutOutWhite(src, dst);
                var tier = new TownBuildingArt.Tier { sprite = Import(dst, Width.TryGetValue(id, out var w) ? w : 4.4f) };
                Fx(id, t, tier);
                b.tiers[t] = tier;
            }
            art.buildings.Add(b);
        }
        EditorUtility.ClearProgressBar();
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssets();
        Debug.Log($"Town building art: {art.buildings.Count} buildings, {done} tiers.");
    }

    /// <summary>
    /// Imports a cut-out tier. The platform is found as the widest row of solid pixels in the image's lower part
    /// (its left and right corners): that row's middle is the pivot and its width is <paramref name="width"/> units.
    /// </summary>
    static Sprite Import(string path, float width)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        int w = tex.width, h = tex.height;
        var px = tex.GetPixels32();
        Object.DestroyImmediate(tex);
        int top = 0;                                       // rows run bottom-up
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (px[y * w + x].a > 200) { top = y; break; }
        int bestRow = 0, bestL = 0, bestR = 0;
        for (int y = 0; y < top * 0.55f; y++)
        {
            int l = -1, r = -1;
            for (int x = 0; x < w; x++)
                if (px[y * w + x].a > 200) { if (l < 0) l = x; r = x; }
            if (l >= 0 && r - l > bestR - bestL) { bestRow = y; bestL = l; bestR = r; }
        }

        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = (bestR - bestL) / width;   // source pixels: Unity rescales it for the 1024 import
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.maxTextureSize = ImportSize;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = new Vector2((bestL + bestR) * 0.5f / w, bestRow / (float)h);
        settings.spriteGenerateFallbackPhysicsShape = true;
        imp.SetTextureSettings(settings);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ================================================================ moving-part sheets

    const string PartsRoot = "Assets/Art/Buildings/_Parts";

    /// <summary>
    /// Moving parts drawn by Gemini (Assets/Art/Buildings/_Parts/&lt;name&gt;.png: 4 x 2 frames on flat green) become
    /// Resources/TownBuildingFx/&lt;name&gt;.png: green keyed out, every frame cut to the box all frames share (so they
    /// stay aligned), in a 4 x 2 grid, sliced &lt;name&gt;_0 ... with the pivot in the middle. Placed with Sheet(...) below.
    /// </summary>
    [MenuItem("Tools/Gods/Town Building Part Sheets", false, 62)]
    public static void ImportPartSheets()
    {
        if (!Directory.Exists(PartsRoot)) { Debug.LogWarning($"No {PartsRoot}"); return; }
        string outDir = $"Assets/Resources/{TownBuildingFx.SheetFolder}";
        Directory.CreateDirectory(outDir);
        int n = 0;
        foreach (var src in Directory.GetFiles(PartsRoot, "*.png"))
        {
            const int cols = 4, rows = 2;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(src));
            var px = tex.GetPixels32();
            int W = tex.width, H = tex.height, cw = W / cols, ch = H / rows;
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                int g = c.g - Mathf.Max(c.r, c.b);                       // how green: background and its fringe
                if (g > 60) px[i] = new Color32(0, 0, 0, 0);
                else if (g > 20) px[i] = new Color32(c.r, (byte)Mathf.Max(c.r, c.b), c.b, (byte)(255 * (60 - g) / 40));
            }
            // the box all frames share, in cell coordinates
            int x0 = cw, y0 = ch, x1 = -1, y1 = -1;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                if (px[y * W + x].a > 40) { int lx = x % cw, ly = y % ch; x0 = Mathf.Min(x0, lx); x1 = Mathf.Max(x1, lx); y0 = Mathf.Min(y0, ly); y1 = Mathf.Max(y1, ly); }
            if (x1 < 0) { Debug.LogWarning($"{src}: empty"); continue; }
            int fw = x1 - x0 + 1, fh = y1 - y0 + 1;
            var outTex = new Texture2D(fw * cols, fh * rows, TextureFormat.RGBA32, false);
            var o = new Color32[outTex.width * outTex.height];
            for (int f = 0; f < cols * rows; f++)
            {
                int cx = (f % cols) * cw, cy = (rows - 1 - f / cols) * ch;   // frame 1 = top-left (textures are bottom-up)
                int ox = (f % cols) * fw, oy = (rows - 1 - f / cols) * fh;
                for (int y = 0; y < fh; y++) for (int x = 0; x < fw; x++) o[(oy + y) * outTex.width + ox + x] = px[(cy + y0 + y) * W + cx + x0 + x];
            }
            outTex.SetPixels32(o); outTex.Apply();
            string name = Path.GetFileNameWithoutExtension(src), dst = $"{outDir}/{name}.png";
            File.WriteAllBytes(dst, outTex.EncodeToPNG());
            Object.DestroyImmediate(tex); Object.DestroyImmediate(outTex);
            AssetDatabase.ImportAsset(dst);
            var imp = (TextureImporter)AssetImporter.GetAtPath(dst);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Multiple;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 4096;
            imp.npotScale = TextureImporterNPOTScale.None;
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dp = factory.GetSpriteEditorDataProviderFromObject(imp);
            dp.InitSpriteEditorDataProvider();
            var rects = new List<SpriteRect>();
            for (int f = 0; f < cols * rows; f++)
                rects.Add(new SpriteRect { name = $"{name}_{f}", rect = new Rect((f % cols) * fw, (rows - 1 - f / cols) * fh, fw, fh),
                    alignment = SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f), spriteID = GUID.Generate() });
            dp.SetSpriteRects(rects.ToArray());
            dp.GetDataProvider<ISpriteNameFileIdDataProvider>()?.SetNameFileIdPairs(
                rects.ConvertAll(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            dp.Apply();
            imp.SaveAndReimport();
            n++;
        }
        Debug.Log($"Town building part sheets: {n} imported to {outDir}.");
    }

    // ================================================================ animations per tier

    /// <summary>Each tier's animations, placed by eye on the cut-out art (1024 px, x right, y down).</summary>
    static void Fx(string id, int tier, TownBuildingArt.Tier t)
    {
        var flame = new Color(1f, 0.6f, 0.15f);
        var gold = new Color(1f, 0.85f, 0.35f);
        var warm = new Color(1f, 0.75f, 0.35f);
        var violet = new Color(0.75f, 0.35f, 1f);
        var teal = new Color(0.3f, 1f, 0.9f);
        var water = new Color(0.75f, 0.95f, 1f);
        var G = TownBuildingFx.Kind.Glow; var F = TownBuildingFx.Kind.Flame; var S = TownBuildingFx.Kind.Glint;
        var M = TownBuildingFx.Kind.Motes; var W = TownBuildingFx.Kind.Swirl;
        switch (id + tier)
        {
            case "TownHall0": E(t, G, 380, 630, 0.6f, warm, 0.8f); break;
            case "TownHall1": E(t, G, 392, 624, 0.6f, warm, 0.8f); C(t, 352, 198, 60, 40, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "TownHall2":
                E(t, G, 382, 640, 0.6f, warm, 0.8f); E(t, S, 532, 280, 0.6f, gold, 0.5f);
                E(t, S, 252, 310, 0.2f, gold, 0.3f); E(t, S, 792, 300, 0.2f, gold, 0.3f);
                C(t, 324, 555, 20, 60, 2f);
                break;
            case "TownHall3":
                E(t, G, 388, 640, 0.6f, warm, 0.8f); E(t, S, 538, 270, 0.7f, gold, 0.6f);
                E(t, F, 172, 536, 0.22f, flame, 1f); E(t, F, 778, 570, 0.22f, flame, 1f);
                break;
            case "TownHall4":
                E(t, G, 384, 640, 0.7f, warm, 0.8f); E(t, G, 514, 230, 1.6f, gold, 0.6f); E(t, S, 514, 240, 0.9f, gold, 1f);
                E(t, M, 514, 420, 3f, gold, 3f);
                break;

            case "SummonShrine0": Portal(t, 444, 596, 0.6f); C(t, 550, 88, 70, 36, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "SummonShrine1": Portal(t, 450, 600, 0.7f); C(t, 546, 128, 80, 34, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "SummonShrine2":
                Portal(t, 452, 640, 0.8f); C(t, 552, 88, 70, 36, 3f, flag: true, waves: 1.2f, speed: 4f);
                E(t, F, 312, 710, 0.2f, flame, 1f); E(t, F, 562, 700, 0.2f, flame, 1f);
                break;
            case "SummonShrine3":
                Portal(t, 458, 600, 0.8f); C(t, 548, 80, 80, 40, 3f, flag: true, waves: 1.2f, speed: 4f);
                E(t, F, 228, 660, 0.2f, flame, 1f); E(t, F, 768, 740, 0.2f, flame, 1f);
                break;
            case "SummonShrine4":
                Portal(t, 464, 580, 0.9f); C(t, 554, 96, 80, 34, 3f, flag: true, waves: 1.2f, speed: 4f);
                E(t, S, 574, 300, 0.6f, gold, 0.8f); E(t, M, 574, 360, 1.5f, gold, 1.5f);
                break;

            case "CoinMine0": E(t, S, 390, 620, 0.3f, gold, 1f); E(t, S, 230, 580, 0.2f, gold, 0.5f); break;
            case "CoinMine1": E(t, S, 376, 620, 0.35f, gold, 1.2f); E(t, M, 376, 610, 0.3f, gold, 1.5f); E(t, S, 662, 480, 0.3f, gold, 0.5f); break;
            case "CoinMine2":
                E(t, S, 382, 620, 0.35f, gold, 1.2f); E(t, M, 382, 610, 0.3f, gold, 2f);
                E(t, S, 452, 360, 1.5f, gold, 1.5f); E(t, S, 232, 620, 0.2f, gold, 0.6f); E(t, F, 502, 550, 0.2f, flame, 1f);
                break;
            case "CoinMine3":
                E(t, S, 388, 610, 0.4f, gold, 1.2f); E(t, M, 388, 600, 0.35f, gold, 2f); E(t, S, 728, 400, 2f, gold, 2f);
                break;
            case "CoinMine4":
                E(t, S, 384, 600, 0.4f, gold, 1.5f); E(t, S, 524, 700, 0.5f, gold, 1.2f); E(t, M, 450, 640, 0.8f, gold, 3f);
                E(t, S, 704, 440, 2f, gold, 2.5f);
                break;

            case "Academy0": E(t, S, 210, 510, 0.15f, gold, 0.3f); E(t, G, 470, 430, 0.3f, teal, 1f); C(t, 840, 196, 60, 36, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "Academy1": E(t, G, 476, 470, 0.5f, teal, 1f); E(t, S, 216, 510, 0.15f, gold, 0.3f); C(t, 712, 186, 80, 36, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "Academy2": Lotus(t, 468, 530, 1f); E(t, S, 222, 510, 0.15f, gold, 0.3f); E(t, S, 750, 195, 0.3f, gold, 0.5f); break;
            case "Academy3": Lotus(t, 508, 530, 1f); E(t, S, 208, 510, 0.15f, gold, 0.3f); E(t, S, 758, 195, 0.3f, gold, 0.5f); break;
            case "Academy4":
                Lotus(t, 474, 510, 1.1f); E(t, S, 204, 510, 0.15f, gold, 0.3f); E(t, S, 744, 195, 0.35f, gold, 0.6f);
                C(t, 784, 186, 60, 36, 3f, flag: true, waves: 1.2f, speed: 4f);
                break;

            case "AllianceTower0": E(t, S, 464, 320, 0.3f, gold, 0.5f); break;
            case "AllianceTower1": E(t, S, 466, 320, 0.3f, gold, 0.6f); C(t, 370, 400, 36, 92, 3f); C(t, 476, 400, 36, 90, 3f); break;
            case "AllianceTower2":
                E(t, S, 462, 270, 0.35f, gold, 0.6f); E(t, S, 462, 160, 0.3f, gold, 0.4f);
                C(t, 360, 350, 40, 140, 3f); C(t, 470, 460, 36, 90, 3f); C(t, 550, 400, 36, 130, 3f); C(t, 640, 350, 36, 130, 3f);
                break;
            case "AllianceTower3":
                E(t, S, 458, 320, 0.35f, gold, 0.6f); E(t, S, 514, 190, 0.4f, gold, 0.5f);
                C(t, 358, 390, 36, 110, 3f); C(t, 468, 460, 36, 110, 3f); C(t, 560, 450, 36, 110, 3f); C(t, 644, 400, 36, 110, 3f);
                break;
            case "AllianceTower4":
                E(t, S, 474, 300, 0.35f, gold, 0.6f); E(t, G, 524, 180, 1.2f, gold, 0.6f); E(t, S, 524, 180, 0.5f, gold, 0.8f);
                C(t, 344, 380, 36, 120, 3f); C(t, 464, 450, 36, 110, 3f); C(t, 554, 430, 36, 110, 3f); C(t, 654, 380, 36, 120, 3f);
                break;

            // the 9 buildings added 2026-12-16: placed from the cut-out art (2026-12-30): water glints, flames, flags, gold
            case "Farm0": E(t, S, 600, 610, 0.25f, water, 1.2f); E(t, S, 660, 670, 0.25f, water, 1.2f); break;
            case "Farm1": E(t, S, 620, 600, 0.25f, water, 1.2f); E(t, S, 700, 680, 0.25f, water, 1.2f); break;
            case "Farm2": E(t, S, 590, 610, 0.25f, water, 1.2f); E(t, S, 650, 660, 0.25f, water, 1.2f); C(t, 110, 432, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "Farm3": E(t, S, 585, 610, 0.25f, water, 1.2f); E(t, S, 640, 660, 0.25f, water, 1.2f); C(t, 88, 424, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); E(t, S, 462, 252, 0.35f, gold, 0.6f); break;
            case "Farm4": E(t, S, 610, 600, 0.25f, water, 1.2f); E(t, S, 680, 660, 0.25f, water, 1.2f); C(t, 104, 428, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); E(t, S, 362, 162, 0.35f, gold, 0.6f); break;
            case "LumberMill0": P(t, "Water", 722, 662, 62, 12f); E(t, S, 720, 690, 0.25f, water, 1.2f); E(t, S, 880, 600, 0.25f, water, 1.2f); break;
            case "LumberMill1": P(t, "Water", 700, 672, 62, 12f); E(t, S, 700, 700, 0.25f, water, 1.2f); E(t, S, 880, 600, 0.25f, water, 1.2f); C(t, 494, 132, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "LumberMill2": P(t, "Water", 680, 672, 62, 12f); E(t, S, 680, 700, 0.25f, water, 1.2f); E(t, S, 860, 610, 0.25f, water, 1.2f); C(t, 164, 306, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 524, 126, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 734, 236, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "LumberMill3": P(t, "Water", 660, 672, 62, 12f); E(t, S, 660, 700, 0.25f, water, 1.2f); E(t, S, 840, 610, 0.25f, water, 1.2f); C(t, 144, 306, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 474, 126, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 724, 236, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); E(t, S, 582, 122, 0.35f, gold, 0.6f); break;
            case "LumberMill4": P(t, "Water", 680, 672, 62, 12f); E(t, S, 680, 700, 0.25f, water, 1.2f); E(t, S, 860, 610, 0.25f, water, 1.2f); C(t, 704, 236, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); E(t, S, 572, 112, 0.35f, gold, 0.6f); E(t, S, 202, 272, 0.25f, gold, 0.6f); break;
            case "Quarry0": E(t, S, 852, 516, 0.25f, water, 1.2f); break;
            case "Quarry1": E(t, S, 642, 612, 0.25f, water, 1.2f); C(t, 144, 456, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "Quarry2": C(t, 124, 406, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 60, 476, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 724, 126, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); E(t, S, 722, 262, 0.35f, gold, 0.6f); break;
            case "Quarry3": C(t, 104, 406, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 40, 486, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 704, 126, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); E(t, S, 702, 272, 0.35f, gold, 0.6f); break;
            case "Quarry4": C(t, 74, 406, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 544, 166, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); E(t, S, 472, 92, 0.35f, gold, 0.6f); E(t, S, 692, 172, 0.3f, gold, 0.6f); break;
            case "Workshop0": P(t, "Fire", 716, 566, 26, 12f); E(t, G, 716, 584, 0.48f, warm, 1.0f); break;
            case "Workshop1": P(t, "Fire", 716, 566, 26, 12f); E(t, G, 716, 584, 0.48f, warm, 1.0f); break;
            case "Workshop2": P(t, "Fire", 704, 562, 26, 12f); E(t, G, 704, 580, 0.48f, warm, 1.0f); C(t, 500, 440, 26, 60, 2f); break;
            case "Workshop3": P(t, "Fire", 696, 562, 26, 12f); E(t, G, 696, 580, 0.48f, warm, 1.0f); E(t, S, 582, 172, 0.35f, gold, 0.6f); break;
            case "Workshop4": P(t, "Fire", 676, 562, 26, 12f); E(t, G, 676, 580, 0.48f, warm, 1.0f); E(t, S, 572, 162, 0.35f, gold, 0.6f); C(t, 600, 440, 30, 70, 2f); break;
            case "Storehouse0": E(t, S, 522, 702, 0.25f, gold, 0.6f); break;
            case "Storehouse1": E(t, S, 522, 702, 0.25f, gold, 0.6f); break;
            case "Storehouse2": E(t, S, 512, 692, 0.25f, gold, 0.6f); E(t, G, 176, 472, 0.35f, warm, 1.0f); break;
            case "Storehouse3": E(t, S, 502, 702, 0.3f, gold, 0.6f); E(t, S, 532, 152, 0.35f, gold, 0.6f); break;
            case "Storehouse4": E(t, S, 422, 652, 0.35f, gold, 0.6f); E(t, M, 422, 640, 0.4f, gold, 2.0f); E(t, S, 532, 162, 0.35f, gold, 0.6f); C(t, 564, 56, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 374, 106, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "KuberaMarket0": E(t, S, 492, 642, 0.25f, gold, 0.6f); break;
            case "KuberaMarket1": E(t, S, 560, 610, 0.25f, gold, 0.6f); C(t, 632, 500, 110, 60, 2f); break;
            case "KuberaMarket2": E(t, S, 752, 602, 0.3f, gold, 0.6f); E(t, S, 512, 142, 0.35f, gold, 0.6f); E(t, G, 112, 502, 0.35f, warm, 1.0f); break;
            case "KuberaMarket3": E(t, S, 752, 602, 0.3f, gold, 0.6f); E(t, S, 522, 172, 0.35f, gold, 0.6f); E(t, G, 96, 502, 0.35f, warm, 1.0f); C(t, 684, 196, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "KuberaMarket4": E(t, S, 732, 592, 0.35f, gold, 0.6f); E(t, M, 732, 580, 0.4f, gold, 2.0f); E(t, S, 512, 172, 0.35f, gold, 0.6f); break;
            case "Gurukul0": P(t, "Fire", 525, 598, 42, 12f); P(t, "Smoke", 530, 535, 48, 8f); E(t, G, 525, 618, 0.55f, warm, 1.0f); E(t, S, 532, 742, 0.25f, water, 1.2f); break;
            case "Gurukul1": P(t, "Fire", 525, 598, 42, 12f); P(t, "Smoke", 530, 535, 48, 8f); E(t, G, 525, 614, 0.55f, warm, 1.0f); E(t, S, 522, 742, 0.25f, water, 1.2f); break;
            case "Gurukul2": P(t, "Fire", 525, 598, 42, 12f); P(t, "Smoke", 530, 535, 48, 8f); E(t, G, 524, 612, 0.55f, warm, 1.0f); E(t, S, 492, 742, 0.25f, water, 1.2f); break;
            case "Gurukul3": P(t, "Fire", 525, 598, 42, 12f); P(t, "Smoke", 530, 535, 48, 8f); E(t, G, 524, 612, 0.55f, warm, 1.0f); E(t, S, 492, 742, 0.25f, water, 1.2f); C(t, 314, 106, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 144, 306, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "Gurukul4": P(t, "Fire", 525, 598, 42, 12f); P(t, "Smoke", 530, 535, 48, 8f); E(t, G, 526, 612, 0.55f, warm, 1.0f); E(t, S, 512, 742, 0.25f, water, 1.2f); C(t, 104, 306, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "YagnaAltar0": P(t, "Fire", 489, 500, 85, 12f); P(t, "Smoke", 500, 420, 80, 8f); E(t, G, 489, 536, 1.32f, warm, 1.0f); E(t, M, 489, 520, 0.5f, flame, 2.5f); C(t, 564, 366, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "YagnaAltar1": P(t, "Fire", 477, 500, 80, 12f); P(t, "Smoke", 490, 420, 80, 8f); E(t, G, 477, 536, 1.21f, warm, 1.0f); E(t, M, 477, 520, 0.5f, flame, 2.5f); C(t, 804, 226, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "YagnaAltar2": P(t, "Fire", 480, 512, 62, 12f); E(t, G, 480, 538, 1.1f, warm, 1.0f); E(t, M, 480, 522, 0.5f, flame, 2.5f); C(t, 504, 72, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 224, 212, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 784, 220, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "YagnaAltar3": P(t, "Fire", 480, 512, 62, 12f); E(t, G, 480, 538, 1.1f, warm, 1.0f); E(t, M, 480, 522, 0.5f, flame, 2.5f); C(t, 198, 206, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 764, 216, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "YagnaAltar4": P(t, "Fire", 480, 512, 62, 12f); E(t, G, 480, 538, 1.1f, warm, 1.0f); E(t, M, 480, 522, 0.5f, flame, 2.5f); C(t, 204, 206, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 764, 216, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "TirthaHall0": E(t, S, 782, 722, 0.25f, water, 1.2f); E(t, S, 740, 700, 0.25f, water, 1.2f); break;
            case "TirthaHall1": E(t, S, 772, 712, 0.25f, water, 1.2f); E(t, S, 730, 690, 0.25f, water, 1.2f); C(t, 204, 336, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "TirthaHall2": E(t, S, 732, 702, 0.25f, water, 1.2f); E(t, F, 692, 682, 0.15f, flame, 1.0f); E(t, F, 782, 702, 0.15f, flame, 1.0f); C(t, 184, 346, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); break;
            case "TirthaHall3": E(t, S, 752, 702, 0.25f, water, 1.2f); E(t, S, 710, 690, 0.25f, water, 1.2f); C(t, 184, 346, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); C(t, 374, 166, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); E(t, S, 532, 132, 0.35f, gold, 0.6f); break;
            case "TirthaHall4": E(t, S, 752, 692, 0.25f, water, 1.2f); E(t, S, 712, 680, 0.25f, water, 1.2f); C(t, 174, 346, 46, 30, 3f, flag: true, waves: 1.2f, speed: 4f); E(t, S, 532, 132, 0.35f, gold, 0.6f); break;
        }

        void Portal(TownBuildingArt.Tier p, float x, float y, float size)
        {
            E(p, G, x, y, size, violet, 1.2f);
            E(p, W, x, y, size * 0.35f, new Color(0.85f, 0.55f, 1f), 1f);
            E(p, M, x, y + 40, 0.3f, new Color(0.85f, 0.6f, 1f), 3f);
        }

        void Lotus(TownBuildingArt.Tier p, float x, float y, float size)
        {
            E(p, G, x, y, size, teal, 1f);
            E(p, M, x, y + 30, 0.4f, new Color(0.5f, 1f, 0.95f), 2.5f);
        }
    }

    static void E(TownBuildingArt.Tier t, TownBuildingFx.Kind kind, float x, float y, float size, Color color, float rate)
        => t.effects.Add(new TownBuildingFx.Effect { kind = kind, at = new Vector2(x, y), size = size, color = color, rate = rate });

    /// <summary>A moving part (Resources/TownBuildingFx/&lt;sheet&gt;) centred on x, y, <paramref name="widthPx"/> source pixels wide.</summary>
    static void P(TownBuildingArt.Tier t, string sheet, float x, float y, float widthPx, float fps = 10f, bool flip = false)
        => t.effects.Add(new TownBuildingFx.Effect { kind = TownBuildingFx.Kind.Sheet, sheet = sheet, at = new Vector2(x, y),
            size = widthPx / t.sprite.pixelsPerUnit, rate = fps, flip = flip, color = Color.white });

    static void C(TownBuildingArt.Tier t, float x, float y, float w, float h, float amount, bool flag = false, float waves = 0.8f, float speed = 2.2f)
        => t.cloth.Add(new TownBuildingFx.Cloth { area = new Rect(x, y, w, h), amount = amount, flag = flag, waves = waves, speed = speed });
}
