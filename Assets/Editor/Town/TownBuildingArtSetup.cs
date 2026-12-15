using System.Collections.Generic;
using System.IO;
using UnityEditor;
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

    /// <summary>How wide each building's platform is in the town, in units (the old art's sizes; new ones 3.6).</summary>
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
            var b = new TownBuildingArt.Building { id = id };
            for (int t = 0; t < 5; t++)
            {
                string src = $"{Root}/{id}/{id}_T{t + 1}_Source.png", dst = $"{Root}/{id}/{id}_T{t + 1}.png";
                if (!File.Exists(src)) continue;
                EditorUtility.DisplayProgressBar("Town Building Art", dst, done++ / 70f);
                if (!File.Exists(dst)) TownSceneBuilder.CutOutWhite(src, dst);
                var tier = new TownBuildingArt.Tier { sprite = Import(dst, Width.TryGetValue(id, out var w) ? w : 3.6f) };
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

    // ================================================================ animations per tier

    /// <summary>Each tier's animations, placed by eye on the cut-out art (1024 px, x right, y down). Buildings that
    /// aren't in the Town yet get theirs when they are added.</summary>
    static void Fx(string id, int tier, TownBuildingArt.Tier t)
    {
        var flame = new Color(1f, 0.6f, 0.15f);
        var gold = new Color(1f, 0.85f, 0.35f);
        var warm = new Color(1f, 0.75f, 0.35f);
        var violet = new Color(0.75f, 0.35f, 1f);
        var teal = new Color(0.3f, 1f, 0.9f);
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

    static void C(TownBuildingArt.Tier t, float x, float y, float w, float h, float amount, bool flag = false, float waves = 0.8f, float speed = 2.2f)
        => t.cloth.Add(new TownBuildingFx.Cloth { area = new Rect(x, y, w, h), amount = amount, flag = flag, waves = waves, speed = speed });
}
