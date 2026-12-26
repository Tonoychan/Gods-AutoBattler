using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// The parchment UI look (Design canvas "Gods AutoBattler – Kingshot-style UI sketch"): fonts and the flat
/// 9-sliced sprites every screen is built from. Sizes are for the 2400x1080 reference resolution.
///   Tools > UI > Parchment > Make Fonts and Sprites  (safe to rerun: rewrites the sprites, keeps the fonts)
/// Output: Assets/UI/Parchment/*.png, Assets/UI/Fonts/LilitaOne SDF.asset, Nunito SDF.asset (+ materials).
/// </summary>
public static class ParchmentKit
{
    public const string Dir = "Assets/UI/Parchment";
    const string FontDir = "Assets/UI/Fonts";

    // ------------------------------------------------------------------ palette (matches the Kit board)
    public static readonly Color Frame = Hex("5B4636");
    public static readonly Color Parchment = Hex("EFE3CF");
    public static readonly Color Card = Hex("FBF6EC");
    public static readonly Color Ink = Hex("3B2A1E");
    public static readonly Color InkSoft = Hex("6B5240");
    public static readonly Color Line = Hex("D8C4A4");
    public static readonly Color Teal = Hex("2FB5BE");
    public static readonly Color Gold = Hex("F5A623");
    public static readonly Color Alert = Hex("E0443A");

    public static Color Hex(string h) => ColorUtility.TryParseHtmlString("#" + h, out var c) ? c : Color.magenta;

    [MenuItem("Tools/UI/Parchment/Make Fonts and Sprites", priority = 30)]
    public static void MakeAll()
    {
        Directory.CreateDirectory(Dir);
        MakeFonts();
        int n = MakeSprites();
        AssetDatabase.SaveAssets();
        Debug.Log($"Parchment kit: fonts ready, {n} sprites written to {Dir}.");
    }

    // ================================================================== fonts

    const string Chars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~·×÷…—–•°±²³½éèêëáàâäíìîïóòôöúùûüñçÉÁÍÓÚÑ€£¥₹";

    public static TMP_FontAsset TitleFont => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{FontDir}/LilitaOne SDF.asset");
    public static TMP_FontAsset BodyFont => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{FontDir}/Nunito SDF.asset");
    public static Material TitleOutlined => AssetDatabase.LoadAssetAtPath<Material>($"{FontDir}/LilitaOne SDF - Outlined.mat");

    static void MakeFonts()
    {
        var lilita = Font($"{FontDir}/LilitaOne/LilitaOne-Regular.ttf", "LilitaOne SDF");
        Font($"{FontDir}/Nunito/Nunito-ExtraBold.ttf", "Nunito SDF");
        Font($"{FontDir}/Nunito/Nunito-Black.ttf", "Nunito Black SDF");
        // white title text with a dark brown outline and a hard drop shadow (the sketch's .ol style)
        var path = $"{FontDir}/LilitaOne SDF - Outlined.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
        {
            var mat = new Material(lilita.material);
            mat.SetTexture(ShaderUtilities.ID_MainTex, lilita.atlasTexture);
            mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
            mat.SetColor(ShaderUtilities.ID_OutlineColor, Ink);
            mat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.1f);
            mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            mat.SetColor(ShaderUtilities.ID_UnderlayColor, Ink);
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.9f);
            mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.3f);
            mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
            AssetDatabase.CreateAsset(mat, path);
        }
    }

    internal static TMP_FontAsset Font(string ttfPath, string name)
    {
        string path = $"{FontDir}/{name}.asset";
        var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (fa != null) return fa;
        var ttf = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
        if (ttf == null) throw new FileNotFoundException(ttfPath);
        // 90 pt sampling and 9 px padding: room for the thick outline without clipping
        fa = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, GlyphRenderMode.SDFAA, 2048, 1024, AtlasPopulationMode.Dynamic, true);
        fa.name = name;
        AssetDatabase.CreateAsset(fa, path);
        fa.atlasTextures[0].name = name + " Atlas";
        AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
        fa.material.name = name + " Material";
        AssetDatabase.AddObjectToAsset(fa.material, fa);
        fa.TryAddCharacters(Chars);
        EditorUtility.SetDirty(fa);
        return fa;
    }

    // ================================================================== sprites

    /// <summary>A rounded box: optional drop shadow below, border, vertical gradient fill, top highlight.</summary>
    internal class Box
    {
        public int w = 128, h = 128, radius = 24, border, shadow;
        public Color top, bottom, borderColor, shadowColor = Color.clear, highlight = Color.clear;
        public bool roundBottom = true;   // false: tabs (square bottom corners)
    }

    static int MakeSprites()
    {
        int n = 0;
        void B(string name, Box b) { WriteBox(name, b); n++; }

        // surfaces
        B("Frame", new Box { radius = 0, top = Frame, bottom = Frame });
        B("Panel", new Box { radius = 32, top = Parchment, bottom = Parchment, highlight = Hex("FFF8EA") });
        B("Card", new Box { radius = 22, top = Card, bottom = Card });
        B("Card_Outlined", new Box { radius = 22, border = 4, top = Card, bottom = Card, borderColor = Line });
        B("Card_Highlight", new Box { radius = 22, border = 4, top = Hex("FFF4D6"), bottom = Hex("FFF4D6"), borderColor = Hex("F2D27A") });
        B("Tile", new Box { radius = 28, border = 4, shadow = 8, top = Hex("F2D6AD"), bottom = Hex("E2B981"), borderColor = Hex("C9A57C"), shadowColor = Hex("B58A63") });
        B("Pill_Dark", new Box { radius = 30, w = 96, h = 64, top = new Color(0.16f, 0.12f, 0.09f, 0.8f), bottom = new Color(0.16f, 0.12f, 0.09f, 0.8f) });
        // solid: for HUD pills over the World Map, where map labels behind would show through the 80% one
        B("Pill_DarkSolid", new Box { radius = 30, w = 96, h = 64, top = new Color(0.16f, 0.12f, 0.09f, 1f), bottom = new Color(0.16f, 0.12f, 0.09f, 1f) });
        B("Chip", new Box { radius = 18, top = Hex("C2AB8C"), bottom = Hex("C2AB8C") });
        B("Input", new Box { radius = 20, border = 4, top = Card, bottom = Card, borderColor = Line });

        // buttons
        B("Button_Teal", new Box { radius = 24, border = 6, shadow = 8, top = Hex("7FE6EA"), bottom = Hex("24A0AA"), borderColor = Hex("1F6F78"), shadowColor = Hex("17545B"), highlight = new Color(1, 1, 1, 0.35f) });
        B("Button_Gold", new Box { radius = 24, border = 6, shadow = 8, top = Hex("FFD877"), bottom = Hex("F5A623"), borderColor = Hex("9A5A12"), shadowColor = Hex("7A440C"), highlight = new Color(1, 1, 1, 0.35f) });
        B("Button_Grey", new Box { radius = 20, border = 4, shadow = 6, top = Hex("7D8794"), bottom = Hex("4E5763"), borderColor = Hex("2A2F36"), shadowColor = Hex("23272d") });
        B("Button_Red", new Box { radius = 24, border = 6, shadow = 8, top = Hex("F0604A"), bottom = Hex("C0392B"), borderColor = Hex("7A1F14"), shadowColor = Hex("5c170f") });
        B("Button_Disabled", new Box { radius = 20, border = 4, top = Hex("D8C9B0"), bottom = Hex("D8C9B0"), borderColor = Hex("B9A789") });
        B("Button_Square", new Box { radius = 24, border = 4, shadow = 6, top = Hex("F6ECDB"), bottom = Hex("EAD9BE"), borderColor = Hex("8A6A4C"), shadowColor = Frame });
        B("Button_Brown", new Box { radius = 20, border = 4, top = Hex("7A5D45"), bottom = Hex("7A5D45"), borderColor = Hex("F6ECDB") });

        // tabs and toggles
        B("Tab_Active", new Box { radius = 24, roundBottom = false, top = Parchment, bottom = Parchment });
        B("Tab_Inactive", new Box { radius = 24, roundBottom = false, top = Hex("C9A57C"), bottom = Hex("B58E66") });
        B("Toggle_Track", new Box { radius = 20, top = Line, bottom = Line });
        B("Toggle_On", new Box { radius = 16, top = Card, bottom = Card });

        // bars and badges
        B("Bar_Track", new Box { radius = 20, w = 96, h = 48, border = 4, top = Hex("3D2E22"), bottom = Hex("3D2E22"), borderColor = InkSoft });
        B("Bar_Track_Light", new Box { radius = 12, w = 64, h = 32, top = Line, bottom = Line });
        B("Bar_Fill_Green", new Box { radius = 16, w = 64, h = 40, top = Hex("7FE3A8"), bottom = Hex("4BC07F") });
        B("Bar_Fill_Gold", new Box { radius = 16, w = 64, h = 40, top = Hex("FFD877"), bottom = Hex("F5A623") });
        B("Bar_Fill_Blue", new Box { radius = 16, w = 64, h = 40, top = Hex("6FD3FF"), bottom = Hex("2F8FD0") });
        B("Bar_Fill_Red", new Box { radius = 16, w = 64, h = 40, top = Hex("FF8A7A"), bottom = Hex("C8323A") });
        B("Badge", new Box { radius = 22, w = 48, h = 48, border = 4, top = Alert, bottom = Alert, borderColor = Color.white });
        B("Badge_Up", new Box { radius = 12, w = 48, h = 48, border = 4, top = Hex("3D9A5A"), bottom = Hex("3D9A5A"), borderColor = Hex("B9F5C8") });
        B("Role_Badge", new Box { radius = 14, w = 52, h = 52, border = 4, top = Hex("2F4F7A"), bottom = Hex("2F4F7A"), borderColor = Hex("CFE3FF") });

        // rarity frames (hero cards, item slots)
        // the game's own rarity colours (Progression.RarityColor), so cards match every other rarity text and badge
        foreach (Rarity r in Enum.GetValues(typeof(Rarity)))
        {
            var c = Progression.RarityColor(r);
            B("Rarity_" + r, new Box { radius = 24, border = 6, top = Color.Lerp(c, Color.white, 0.2f), bottom = Color.Lerp(c, Color.black, 0.35f),
                                       borderColor = Color.Lerp(c, Color.white, 0.6f) });
        }

        // shapes that aren't boxes
        // the back arrow wears the title text's look: dark outline and a hard drop shadow
        WriteShadowed("BackArrow", 124, 96, (x, y) => BackArrowSdf(x, y), Hex("8CE8E4"), Hex("4FC4C4"), Ink, 6f, 7f); n++;
        WriteShadowed("Star", 72, 76, (x, y) => StarSdf(x, y, 30f), Hex("FFE680"), Hex("F5A623"), Ink, 5f, 4f); n++;
        WriteShadowed("Star_Off", 72, 76, (x, y) => StarSdf(x, y, 30f), Hex("8A7560"), Hex("6B5240"), Ink, 5f, 4f); n++;
        WriteShape("Caret", 48, 28, 0, (x, y) => Mathf.Max(y - 12f, (Mathf.Abs(x) - 0.833f * y - 10f) * 0.77f), Hex("3D2E22"), Hex("3D2E22"), 0f); n++;
        B("Outline", new Box { radius = 16, border = 4, top = Color.clear, bottom = Color.clear, borderColor = Hex("8A6A4C") });
        WriteShape("Arrow", 108, 76, 0, BackArrowSdf, Color.white, Color.white, 0f); n++;   // tint it; points left
        WriteShape("Hex", 128, 116, 0, HexSdf, Hex("B58A63"), Hex("8A6A4C"), 0f); n++;
        WriteShape("Circle", 64, 64, 0, (x, y) => Mathf.Sqrt(x * x + y * y) - 30f, Color.white, Color.white, 0f); n++;
        WriteShape("CardFade", 16, 64, 0, null, Color.clear, Color.clear, 0f, fade: true); n++;
        MakeRays(); n++;
        return n;
    }

    /// <summary>Signed distance to a rounded box centred at 0 (half size hx, hy).</summary>
    internal static float RoundBox(float x, float y, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(x) - hx + r, qy = Mathf.Abs(y) - hy + r;
        float outside = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0));
        return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    static float Cover(float d) => Mathf.Clamp01(0.5f - d);

    static Color Over(Color under, Color over, float a)
    {
        a *= over.a;
        float outA = a + under.a * (1 - a);
        if (outA <= 0f) return Color.clear;
        var c = (over * a + under * under.a * (1 - a)) / outA;
        c.a = outA;
        return c;
    }

    internal static void WriteBox(string name, Box b)
    {
        int W = b.w, H = b.h;
        var px = new Color[W * H];
        float body = H - b.shadow;            // the box's own height; the shadow shows below it
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            // pixel centre; y up, box occupies [shadow, H]
            float fx = x + 0.5f, fy = y + 0.5f;
            float cx = fx - W / 2f;
            Color c = Color.clear;
            float D(float top, float bottom)
            {
                float hy = (top - bottom) / 2f, cy = fy - (top + bottom) / 2f;
                // tabs: plain square corners in the lower half
                if (!b.roundBottom && cy < 0) return Mathf.Max(Mathf.Abs(cx) - W / 2f, -cy - hy);
                return RoundBox(cx, cy, W / 2f, hy, b.radius);
            }
            if (b.shadow > 0) c = Over(c, b.shadowColor, Cover(D(H - b.shadow, 0)));
            float outer = D(H, b.shadow);
            if (b.border > 0) c = Over(c, b.borderColor, Cover(outer));
            float inner = b.border > 0 ? outer + b.border : outer;
            float t = Mathf.Clamp01((fy - b.shadow) / Mathf.Max(1f, body));
            var fill = Color.Lerp(b.bottom, b.top, t);
            c = Over(c, fill, Cover(inner));
            if (b.top.a == 0f && b.bottom.a == 0f) c.a *= 1f - Cover(inner);   // frame only: hollow inside
            if (b.highlight.a > 0f)
            {
                // a soft band along the top inside edge
                float band = Mathf.Clamp01(1f - (H - fy - b.border) / Mathf.Max(6f, b.radius * 0.6f));
                c = Over(c, b.highlight, Cover(inner) * band * 0.9f);
            }
            px[y * W + x] = c;
        }
        float bord = b.radius + b.border + 2;
        Save(name, W, H, px, new Vector4(bord, bord + b.shadow, bord, bord));
    }

    static void WriteShape(string name, int W, int H, int pad, Func<float, float, float> sdf, Color fill, Color edge, float edgeWidth, bool fade = false)
    {
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            if (fade) { float a = (1f - (y + 0.5f) / H); px[y * W + x] = new Color(0.12f, 0.08f, 0.05f, 0.8f * a); continue; }
            float d = sdf(x + 0.5f - W / 2f, y + 0.5f - H / 2f);
            Color c = Color.clear;
            if (edgeWidth > 0) c = Over(c, edge, Cover(d));
            c = Over(c, fill, Cover(d + edgeWidth));
            px[y * W + x] = c;
        }
        Save(name, W, H, px, Vector4.zero);
    }

    /// <summary>A shape with a vertical gradient fill, an outline and a hard drop shadow (outline colour) below.</summary>
    static void WriteShadowed(string name, int W, int H, Func<float, float, float> sdf, Color top, Color bottom, Color edge, float edgeWidth, float drop)
    {
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            // shape centred in the area above the shadow
            float fx = x + 0.5f - W / 2f, fy = y + 0.5f - (H + drop) / 2f;
            float d = sdf(fx, fy);
            float ds = sdf(fx, fy + drop);
            Color c = Over(Color.clear, edge, Cover(ds));
            c = Over(c, edge, Cover(d));
            float t = Mathf.Clamp01((fy + H / 2f) / H);
            c = Over(c, Color.Lerp(bottom, top, t), Cover(d + edgeWidth));
            px[y * W + x] = c;
        }
        Save(name, W, H, px, Vector4.zero);
    }

    /// <summary>A five-pointed star pointing up, outer radius r (Inigo Quilez's sdStar5), slightly rounded.</summary>
    static float StarSdf(float x, float y, float r)
    {
        const float rf = 0.5f;
        var k1 = new Vector2(0.809016994f, -0.587785252f);
        var k2 = new Vector2(-k1.x, k1.y);
        var p = new Vector2(Mathf.Abs(x), y);
        p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
        p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
        p.x = Mathf.Abs(p.x);
        p.y -= r;
        var ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
        float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
        return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y) - 2f;
    }

    static float HexSdf(float x, float y)
    {
        // flat-topped hexagon, half width 60
        const float r = 56f;
        x = Mathf.Abs(x); y = Mathf.Abs(y);
        return Mathf.Max(y - r * 0.866f, (x * 0.866f + y * 0.5f) - r * 0.866f);
    }

    static float BackArrowSdf(float x, float y)
    {
        // arrow pointing left: a triangle head and a shaft
        float shaft = RoundBox(x - 14f, y, 34f, 14f, 6f);
        // head: triangle with tip at (-50,0), base at x=-6 from y=-34..34
        float hx = x + 50f;
        float head = Mathf.Max(-hx, Mathf.Max(x + 6f, Mathf.Abs(y) - hx * 0.77f));
        return Mathf.Min(shaft, head * 0.8f);
    }

    internal static void Save(string name, int W, int H, Color[] px, Vector4 border)
    {
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        string path = $"{Dir}/{name}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        var s = new TextureImporterSettings();
        imp.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect;
        imp.SetTextureSettings(s);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.spriteBorder = border;
        imp.SaveAndReimport();
    }

    /// <summary>White light rays fading out from the centre (tint and turn it: the Rewards popup's backdrop).</summary>
    public static Sprite MakeRays()
    {
        const int N = 512, Count = 18;
        var px = new Color[N * N];
        for (int y = 0; y < N; y++)
        for (int x = 0; x < N; x++)
        {
            float dx = x + 0.5f - N / 2f, dy = y + 0.5f - N / 2f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) / (N / 2f);
            float f = Mathf.Repeat(Mathf.Atan2(dy, dx) / (2f * Mathf.PI) * Count, 1f);
            float ray = Mathf.Clamp01((0.22f - Mathf.Abs(f - 0.5f)) * 30f);
            // fade out at the rim, and near the centre where the thin ray tips would alias
            float fade = Mathf.Pow(Mathf.Clamp01(1f - r), 1.4f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.06f, 0.3f, r));
            px[y * N + x] = new Color(1f, 1f, 1f, ray * fade);
        }
        Save("Rays", N, N, px, Vector4.zero);
        return S("Rays");
    }

    public static Sprite S(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Dir}/{name}.png");
}
