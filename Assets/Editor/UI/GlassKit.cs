using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The "Glass" look (design canvas page G, 2026-12-27): clear frosted panels (the town blurred behind, GlassBlur) with a white edge and a top sheen,
/// gold actions, cyan timers, Exo 2 titles and Noto Sans text. Real blur, kept cheap: GlassBlur copies the main camera at
/// a quarter of the screen size only while a glass panel is showing.
/// Writes Glass_* sprites next to the parchment ones (Assets/UI/Parchment) so PImage loads them by name.
///   Tools > UI > Glass > Make Fonts and Sprites
/// </summary>
public static class GlassKit
{
    const string FontDir = "Assets/UI/Fonts";

    public static readonly Color Navy = ParchmentKit.Hex("10182A");
    public static readonly Color Gold = ParchmentKit.Hex("FFD37A");
    public static readonly Color Cyan = ParchmentKit.Hex("8BE9FF");
    public static readonly Color GoldInk = ParchmentKit.Hex("2B2416");
    /// <summary>Labels on glass: white, never faded (UX review: no faded white text).</summary>
    public static readonly Color Text = Color.white;

    public static TMP_FontAsset TitleFont => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{FontDir}/Exo2 Bold SDF.asset");
    public static TMP_FontAsset BodyFont => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{FontDir}/NotoSans SemiBold SDF.asset");
    /// <summary>Exo 2 with a soft dark shadow: labels that sit on the town art, not on glass (design: text-shadow).</summary>
    public static Material TitleShadow => AssetDatabase.LoadAssetAtPath<Material>($"{FontDir}/Exo2 Bold SDF - Shadow.mat");
    public static TMP_FontAsset BoldFont => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{FontDir}/NotoSans Bold SDF.asset");

    [MenuItem("Tools/UI/Glass/Make Fonts and Sprites", priority = 50)]
    public static void MakeAll()
    {
        MakeFonts();
        MakeMaterials();
        MakeSprites();
        AssetDatabase.SaveAssets();
        Debug.Log("Glass kit: Exo 2 / Noto Sans fonts and Glass_* sprites ready.");
    }

    static void MakeFonts()
    {
        MakeShadowMaterial();
        var nunito = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{FontDir}/Nunito Black SDF.asset");
        foreach (var (ttf, name) in new[] { ("Exo2/Exo2-700.ttf", "Exo2 Bold SDF"), ("NotoSans/NotoSans-600.ttf", "NotoSans SemiBold SDF"), ("NotoSans/NotoSans-700.ttf", "NotoSans Bold SDF") })
        {
            var fa = ParchmentKit.Font($"{FontDir}/{ttf}", name);
            // the Latin subsets have no arrows or rupee: Nunito fills in (the tracker's "Town Hall → V")
            fa.fallbackFontAssetTable ??= new System.Collections.Generic.List<TMP_FontAsset>();
            if (nunito != null && !fa.fallbackFontAssetTable.Contains(nunito))
            {
                fa.fallbackFontAssetTable.Add(nunito);
                EditorUtility.SetDirty(fa);
            }
        }
    }

    static void MakeShadowMaterial()
    {
        var exo = ParchmentKit.Font($"{FontDir}/Exo2/Exo2-700.ttf", "Exo2 Bold SDF");
        string path = $"{FontDir}/Exo2 Bold SDF - Shadow.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool made = mat == null;
        if (made) mat = new Material(exo.material);
        mat.SetTexture(ShaderUtilities.ID_MainTex, exo.atlasTexture);
        mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        // the design's text-shadow 0 1px 3px rgba(0,0,0,.9): a wide, soft dark halo so labels read on the bright town
        mat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 1f));
        mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
        mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.4f);
        mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.65f);
        mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.6f);
        // and a thin dark edge: the halo alone is faint at 22 px
        mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
        mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.3f);
        mat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.15f);
        mat.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
        if (made) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
    }

    public const string MaterialDir = "Assets/Resources/Glass";
    /// <summary>The frosted material for glass Images (shader UI/Glass: the blurred town behind, from GlassBlur).</summary>
    public static Material Frosted => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/GlassUI.mat");

    static void MakeMaterials()
    {
        System.IO.Directory.CreateDirectory(MaterialDir);
        void M(string name, string shader)
        {
            string path = $"{MaterialDir}/{name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogError("Glass kit: shader not found: " + shader); return; }
            AssetDatabase.CreateAsset(new Material(sh), path);
        }
        M("GlassUI", "UI/Glass");
        // smoked, not coloured: the town behind at 20% in linear colour, which reads as the design's half-bright smoked glass (the design's light dark veil) so white text reads
        var frosted = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/GlassUI.mat");
        if (frosted != null) { frosted.SetFloat("_Darken", 0.2f); EditorUtility.SetDirty(frosted); }
        M("GlassBlurPass", "Hidden/GlassBlurPass");
    }

    static void MakeSprites()
    {
        // clear glass, no colour (user, 2026-12-27): a faint white frost, a white edge and a soft top sheen; the blurred,
        // darkened town behind comes from the UI/Glass material
        Glass("Glass_Panel", 128, 128, 18, 2, 0.55f);
        Glass("Glass_Pill", 96, 64, 30, 2, 0.55f);
        Glass("Glass_Bar", 128, 128, 2, 2, 0.5f);      // top and bottom bars: square ends (they run off the screen)
        Glass("Glass_Round", 128, 128, 60, 2, 0.6f);
        Glass("Glass_Bright", 128, 128, 60, 4, 0.9f);  // the World button
        // the one main action per screen (UX review): gold, dark text (an ordinary opaque button, not glass)
        ParchmentKit.WriteBox("Glass_Gold", new ParchmentKit.Box { radius = 14, border = 2, top = ParchmentKit.Hex("FFECC0"), bottom = ParchmentKit.Hex("F6C04E"), borderColor = ParchmentKit.Hex("FFF3D6"), highlight = new Color(1f, 1f, 1f, 0.4f) });
    }

    /// <summary>A frosted glass sprite: white with low alpha inside (more at the top), a white edge line and a sheen band
    /// along the top. The UI/Glass shader treats any alpha above ~5% as inside, so the frost never drops below 6%.</summary>
    static void Glass(string name, int W, int H, float radius, float edgeWidth, float edgeAlpha)
    {
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            float fx = x + 0.5f - W / 2f, fy = y + 0.5f - H / 2f;
            float d = ParchmentKit.RoundBox(fx, fy, W / 2f - 0.5f, H / 2f - 0.5f, radius);
            float cover = Mathf.Clamp01(0.5f - d);
            if (cover <= 0f) { px[y * W + x] = Color.clear; continue; }
            float t = (y + 0.5f) / H;                                   // 0 bottom, 1 top
            float frost = Mathf.Lerp(0.06f, 0.2f, t);   // the design: white 22% at the top to 6%
            float sheen = Mathf.Clamp01(1f - (H - (y + 0.5f)) / Mathf.Max(8f, radius * 0.8f)) * 0.22f;
            float edge = Mathf.Clamp01(edgeWidth + 0.5f + d) * edgeAlpha;   // the last edgeWidth px inside the shape
            float a = Mathf.Max(Mathf.Max(frost, frost + sheen), edge);
            px[y * W + x] = new Color(1f, 1f, 1f, a * cover);
        }
        float border = Mathf.Min(radius + edgeWidth + 2f, Mathf.Min(W, H) / 2f - 1f);
        ParchmentKit.Save(name, W, H, px, new Vector4(border, border, border, border));
    }
}
