using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

/// <summary>
/// Sets up the Hyper Casual UI look and builds the UI prefabs from it.
///   1. Set Up Theme: 9-slice borders on the pack's sprites, the BoldPixels font asset and its materials, the HUD
///      icons baked to PNGs, and Resources/UiTheme pointed at all of it (code-built screens pick it up at once).
///   2. Build Kit Prefabs: buttons, panels, slots, pills, bars in Assets/UI/Prefabs/Kit.
///   3. Build Town HUD: Assets/UI/Prefabs/Screens/TownHud.prefab, assigned to the Town scene's TownController.
/// Prefabs that already exist are left alone (they are yours to edit) unless you pick a Rebuild item.
/// </summary>
public static partial class HyperCasualKit
{
    const string Pack = "Assets/Hyper_Casual_UI/Sprites/";
    const string KitDir = "Assets/UI/Prefabs/Kit";
    const string ScreenDir = "Assets/UI/Prefabs/Screens";
    const string IconDir = "Assets/UI/Icons";
    const string FontDir = "Assets/UI/Fonts";
    const string FontPath = FontDir + "/BoldPixels SDF.asset";
    const string TitleMatPath = FontDir + "/BoldPixels SDF - Title.mat";
    const string BodyMatPath = FontDir + "/BoldPixels SDF - Body.mat";
    const string TownScene = "Assets/Scenes/Town.unity";

    public static readonly Color Ink = HyperColors.Text;
    public static readonly Color TitleInk = HyperColors.Title;
    public static readonly Color Shade = HyperColors.Shade;

    // sprite -> 9-slice border (left, bottom, right, top) in source pixels
    static readonly Dictionary<string, Vector4> Slices = new Dictionary<string, Vector4>
    {
        { "Buttons/empty_buttons/orange.png", new Vector4(24, 22, 24, 22) },
        { "Buttons/empty_buttons/PURPLE.png", new Vector4(24, 22, 24, 22) },
        { "Buttons/empty_buttons/green.png", new Vector4(24, 22, 24, 22) },
        { "Buttons/empty_buttons/blue.png", new Vector4(24, 22, 24, 22) },
        { "Buttons/empty_buttons/yellow.png", new Vector4(24, 22, 24, 22) },
        { "Buttons/empty_buttons/light red.png", new Vector4(24, 22, 24, 22) },
        { "Buttons/empty_buttons/GREY.png", new Vector4(24, 22, 24, 22) },
        { "Panel_Sprites/Settings pannel.png", new Vector4(40, 40, 40, 40) },
        { "Panel_Sprites/Rectangle 356.png", new Vector4(30, 30, 30, 30) },
        { "Panel_Sprites/Rectangle 363.png", new Vector4(20, 20, 20, 20) },
        { "Panel_Sprites/profile placeeholder.png", new Vector4(22, 22, 22, 22) },
        { "Panel_Sprites/HUD Pannel (1).png", new Vector4(40, 40, 40, 40) },
        { "Panel_Sprites/Rectangle 358.png", new Vector4(11, 11, 11, 11) },
        { "Buttons/empty_buttons/lightgrey.png", new Vector4(24, 22, 24, 22) },
    };

    static Sprite P(string rel) => AssetDatabase.LoadAssetAtPath<Sprite>(Pack + rel);

    // ================================================================ 1. theme

    [MenuItem("Tools/UI/1. Set Up Hyper Casual Theme", priority = 1)]
    public static void SetUpTheme()
    {
        SliceSprites();
        var font = MakeFont(out var titleMat, out var bodyMat);
        var icons = BakeHudIcons();

        var theme = UiTheme.Instance;
        Undo.RecordObject(theme, "Hyper Casual theme");
        theme.panelSprite = P("Panel_Sprites/Settings pannel.png");
        theme.violetSprite = P("Buttons/empty_buttons/PURPLE.png");
        theme.orangeSprite = P("Buttons/empty_buttons/orange.png");
        theme.greenSprite = P("Buttons/empty_buttons/green.png");
        theme.blueSprite = P("Buttons/empty_buttons/blue.png");
        theme.yellowSprite = P("Buttons/empty_buttons/yellow.png");
        theme.redSprite = P("Buttons/empty_buttons/light red.png");
        theme.greySprite = P("Buttons/empty_buttons/GREY.png");
        theme.softPanelSprite = P("Panel_Sprites/Rectangle 356.png");
        theme.rowSprite = P("Panel_Sprites/Rectangle 363.png");
        theme.slotSprite = P("Panel_Sprites/profile placeeholder.png");
        theme.pillSprite = P("Panel_Sprites/HUD Pannel (1).png");
        theme.barSprite = P("Panel_Sprites/Rectangle 358.png");
        theme.barFillSprite = P("Buttons/empty_buttons/yellow.png");
        theme.coinIcon = GameIcon("Coin");   // the pack's 32 px coin blurred when scaled up
        theme.settingsIcon = P("Icons/setting.png");
        theme.storeIcon = P("Icons/shop.png");
        theme.backIcon = P("Icons/Back (1).png");
        theme.closeIcon = P("Icons/Close.png");
        theme.lockIcon = P("Icons/lock.png");
        theme.starIcon = P("Icons/star golden.png");
        theme.infoIcon = P("Icons/Info.png");
        // code-built text (toasts, map labels) uses the parchment fonts like the prefab screens
        theme.titleFont = ParchmentKit.TitleFont;
        theme.titleMaterial = ParchmentKit.TitleOutlined;
        theme.bodyFont = BlackFont;
        theme.bodyMaterial = BlackFont.material;
        EditorUtility.SetDirty(theme);
        AssetDatabase.SaveAssets();
        Debug.Log($"Hyper Casual theme set up: {Slices.Count} sprites sliced, font {font.name}, {icons.Count} HUD icons baked.");
    }

    static void SliceSprites()
    {
        foreach (var kv in Slices)
        {
            var path = Pack + kv.Key;
            if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) { Debug.LogWarning("Missing sprite " + path); continue; }
            var s = new TextureImporterSettings();
            imp.ReadTextureSettings(s);
            bool changed = imp.textureType != TextureImporterType.Sprite || imp.spriteBorder != kv.Value || s.spriteMeshType != SpriteMeshType.FullRect || imp.mipmapEnabled;
            if (!changed) continue;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = false;
            imp.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(s);
            imp.spriteBorder = kv.Value;
            imp.SaveAndReimport();
        }
    }

    static TMP_FontAsset MakeFont(out Material titleMat, out Material bodyMat)
    {
        Directory.CreateDirectory(FontDir);
        var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (fa == null)
        {
            var ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/BoldPixels/Assets/font/BoldPixels.ttf");
            // 64 = 4x the font's 16 px grid; dynamic so any new character still renders
            fa = TMP_FontAsset.CreateFontAsset(ttf, 64, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = "BoldPixels SDF";
            AssetDatabase.CreateAsset(fa, FontPath);
            fa.atlasTextures[0].name = "BoldPixels SDF Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            fa.material.name = "BoldPixels SDF Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            fa.TryAddCharacters(" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~·×÷…—–★☆•°±²³½éèêëáàâäíìîïóòôöúùûüñçÉÁÍÓÚÑ€£¥");
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
        }

        titleMat = MakeMaterial(fa, TitleMatPath, outline: 0.18f, underlay: 0.75f);
        bodyMat = MakeMaterial(fa, BodyMatPath, outline: 0f, underlay: 0.6f);
        return fa;
    }

    static Material MakeMaterial(TMP_FontAsset fa, string path, float outline, float underlay)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(fa.material);
        mat.SetTexture(ShaderUtilities.ID_MainTex, fa.atlasTexture);
        if (outline > 0f)
        {
            mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, outline);
            mat.SetColor(ShaderUtilities.ID_OutlineColor, Shade);
        }
        if (underlay > 0f)
        {
            // hard drop shadow, down and to the right, like pixel-art text
            mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            mat.SetColor(ShaderUtilities.ID_UnderlayColor, Shade);
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, underlay);
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -underlay);
            mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
            mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0f);
        }
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    /// <summary>The line icons HudIcons draws at runtime, saved as PNGs so prefabs can reference them.</summary>
    static Dictionary<string, Sprite> BakeHudIcons()
    {
        Directory.CreateDirectory(IconDir);
        var src = new Dictionary<string, Sprite>
        {
            { "Bolt", HudIcons.Bolt }, { "Swords", HudIcons.Swords }, { "Heroes", HudIcons.Heroes },
            { "Skills", HudIcons.Skills }, { "Backpack", HudIcons.Backpack }, { "Lineup", HudIcons.Lineup },
        };
        var result = new Dictionary<string, Sprite>();
        foreach (var kv in src)
        {
            var path = $"{IconDir}/Hud_{kv.Key}.png";
            if (!File.Exists(path))
            {
                var s = kv.Value;
                var r = s.textureRect;
                var tex = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
                tex.SetPixels(s.texture.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height));
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single || imp.mipmapEnabled)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;   // the project default slices new sprites into pieces
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
            result[kv.Key] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return result;
    }

    static Sprite HudIcon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{IconDir}/Hud_{name}.png");

    // ================================================================ 2. kit prefabs

    [MenuItem("Tools/UI/2. Build Kit Prefabs (missing only)", priority = 2)]
    public static void BuildKitMissing() => BuildKit(false);

    [MenuItem("Tools/UI/Rebuild Kit Prefabs (overwrites edits)", priority = 20)]
    public static void BuildKitAll()
    {
        if (EditorUtility.DisplayDialog("Rebuild kit prefabs", "Overwrite every prefab in " + KitDir + "? Hand edits to them are lost.", "Rebuild", "Cancel"))
            BuildKit(true);
    }

    static void BuildKit(bool overwrite)
    {
        var t = UiTheme.Instance;
        if (t.titleFont == null || t.slotSprite == null) SetUpTheme();
        Directory.CreateDirectory(KitDir);
        int made = 0;

        void Save(string name, System.Func<GameObject> build)
        {
            var path = $"{KitDir}/{name}.prefab";
            if (!overwrite && File.Exists(path)) return;
            var go = build();
            go.name = name;
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            made++;
        }

        Save("Button_Orange", () => MakeButton(t.orangeSprite, "BUTTON"));
        Save("Button_Purple", () => MakeButton(t.violetSprite, "BUTTON"));
        Save("Button_Green", () => MakeButton(t.greenSprite, "BUTTON"));
        Save("Button_Blue", () => MakeButton(t.blueSprite, "BUTTON"));
        Save("Button_Yellow", () => MakeButton(t.yellowSprite, "BUTTON"));
        Save("Button_Red", () => MakeButton(t.redSprite, "BUTTON"));
        Save("Button_Grey", () => MakeButton(t.greySprite, "BUTTON"));
        Save("IconButton_Back", () => MakeIconButton(t.backIcon, 96));
        Save("IconButton_Close", () => MakeIconButton(t.closeIcon, 96));
        Save("IconButton_Settings", () => MakeIconButton(t.settingsIcon, 96));
        Save("IconButton_Info", () => MakeIconButton(t.infoIcon, 64));
        Save("Panel", () => MakeSurface(t.panelSprite, new Vector2(640, 480), true));
        Save("Panel_Soft", () => MakeSurface(t.softPanelSprite, new Vector2(400, 300), true));
        Save("Row", () => MakeSurface(t.rowSprite, new Vector2(480, 96), true));
        Save("Slot", MakeSlot);
        Save("Pill", MakePill);
        Save("ProgressBar", MakeBar);
        Save("Dot", () =>
        {
            var go = NewUI("Dot");
            Size(go, 28, 28);
            AddImage(go, P("Panel_Sprites/2 lvl.png"), false).raycastTarget = false;
            return go;
        });
        Save("Text_Title", () => { var go = NewUI("Text_Title"); Size(go, 400, 72); AddText(go, "TITLE", 64, true, TextAlignmentOptions.Left, TitleInk); return go; });
        Save("Text_Body", () => { var go = NewUI("Text_Body"); Size(go, 400, 40); AddText(go, "Body text", 32, false, TextAlignmentOptions.Left, Ink); return go; });

        AssetDatabase.SaveAssets();
        Debug.Log($"Kit prefabs: {made} written to {KitDir}.");
    }

    // ---------------------------------------------------------------- builders

    static GameObject NewUI(string name, Transform parent = null)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }

    static RectTransform Size(GameObject go, float w, float h)
    {
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    static Image AddImage(GameObject go, Sprite s, bool sliced)
    {
        var img = go.AddComponent<Image>();
        img.sprite = s;
        if (sliced && s != null && s.border != Vector4.zero) img.type = Image.Type.Sliced;
        else img.preserveAspect = true;
        return img;
    }

    public static TextMeshProUGUI AddText(GameObject go, string text, float size, bool title, TextAlignmentOptions align, Color color)
    {
        var t = UiTheme.Instance;
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = title ? t.titleFont : t.bodyFont;
        tmp.fontSharedMaterial = title ? t.titleMaterial : t.bodyMaterial;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        return tmp;
    }

    static TextMeshProUGUI Child(GameObject parent, string name, string text, float size, bool title, TextAlignmentOptions align, Color color)
    {
        var go = NewUI(name, parent.transform);
        return AddText(go, text, size, title, align, color);
    }

    static void Stretch(RectTransform rt, float l, float t, float r, float b)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
    }

    static void Pin(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static UiButton AddButton(GameObject go, Graphic target, TMP_Text label)
    {
        var b = go.AddComponent<UiButton>();
        b.targetGraphic = target;
        var c = b.colors;
        c.disabledColor = new Color(0.45f, 0.45f, 0.5f, 0.75f);
        c.fadeDuration = 0f;
        b.colors = c;
        if (label != null)
        {
            var so = new SerializedObject(b);
            so.FindProperty("label").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        go.AddComponent<UiButtonFx>();
        return b;
    }

    static GameObject MakeButton(Sprite sprite, string label)
    {
        var go = NewUI("Button");
        Size(go, 280, 88);
        var img = AddImage(go, sprite, true);
        var text = Child(go, "Label", label, 32, true, TextAlignmentOptions.Center, Ink);
        Stretch(text.rectTransform, 16, 6, 16, 12);
        AddButton(go, img, text);
        return go;
    }

    static GameObject MakeIconButton(Sprite icon, float size)
    {
        var go = NewUI("IconButton");
        Size(go, size, size);
        var img = AddImage(go, icon, false);
        AddButton(go, img, null);
        return go;
    }

    static GameObject MakeSurface(Sprite sprite, Vector2 size, bool raycast)
    {
        var go = NewUI("Surface");
        Size(go, size.x, size.y);
        AddImage(go, sprite, true).raycastTarget = raycast;
        return go;
    }

    static GameObject MakeSlot()
    {
        var go = MakeSurface(UiTheme.Instance.slotSprite, new Vector2(112, 112), false);
        var icon = NewUI("Icon", go.transform);
        Stretch((RectTransform)icon.transform, 12, 12, 12, 12);
        var img = AddImage(icon, UiTheme.Instance.starIcon, false);
        img.raycastTarget = false;
        return go;
    }

    static GameObject MakePill()
    {
        var go = MakeSurface(UiTheme.Instance.pillSprite, new Vector2(320, 88), true);
        var icon = NewUI("Icon", go.transform);
        Pin((RectTransform)icon.transform, new Vector2(0f, 0.5f), new Vector2(-12f, 0f), new Vector2(72, 72));
        AddImage(icon, UiTheme.Instance.coinIcon, false).raycastTarget = false;
        var value = Child(go, "Value", "0", 40, true, TextAlignmentOptions.Left, Ink);
        Stretch(value.rectTransform, 76, 4, 20, 10);
        return go;
    }

    static GameObject MakeBar()
    {
        var go = MakeSurface(UiTheme.Instance.barSprite, new Vector2(320, 32), false);
        var fill = NewUI("Fill", go.transform);
        var frt = (RectTransform)fill.transform;
        frt.anchorMin = new Vector2(0f, 0f);
        frt.anchorMax = new Vector2(0.5f, 1f);
        frt.offsetMin = new Vector2(3f, 3f);
        frt.offsetMax = new Vector2(-3f, -3f);
        var img = AddImage(fill, UiTheme.Instance.barFillSprite, true);
        img.raycastTarget = false;
        img.pixelsPerUnitMultiplier = 2f;   // the fill sprite's rounded ends, at half size, fit a thin bar
        var bar = go.AddComponent<UiProgressBar>();
        var so = new SerializedObject(bar);
        so.FindProperty("fill").objectReferenceValue = frt;
        so.ApplyModifiedPropertiesWithoutUndo();
        return go;
    }

    // ================================================================ 3. Town HUD

    static GameObject Kit(string name, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{KitDir}/{name}.prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        return go;
    }

    [MenuItem("Tools/UI/3. Build Town HUD Prefab", priority = 3)]   // MakeTownHud: HyperCasualKit.TownHud.cs
    public static void BuildTownHudMissing() => BuildTownHud(false);

    [MenuItem("Tools/UI/Rebuild Town HUD Prefab (overwrites edits)", priority = 21)]
    public static void BuildTownHudAll()
    {
        if (EditorUtility.DisplayDialog("Rebuild Town HUD", "Overwrite TownHud.prefab? Hand edits to it are lost.", "Rebuild", "Cancel"))
            BuildTownHud(true);
    }

    public static void BuildTownHud(bool overwrite)
    {
        BuildKit(false);
        Directory.CreateDirectory(ScreenDir);
        var path = $"{ScreenDir}/TownHud.prefab";
        if (overwrite || !File.Exists(path))
        {
            var root = MakeTownHud();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }
        AssignToTownScene(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<TownHudView>());
    }

    static void AssignToTownScene(TownHudView prefab)
    {
        var scene = SceneManager.GetSceneByPath(TownScene);
        bool wasOpen = scene.isLoaded;
        if (!wasOpen) scene = EditorSceneManager.OpenScene(TownScene, OpenSceneMode.Additive);
        var town = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TownController>(true)).FirstOrDefault();
        if (town == null) { Debug.LogError("No TownController in " + TownScene); return; }
        var so = new SerializedObject(town);
        var prop = so.FindProperty("hudPrefab");
        if (prop.objectReferenceValue != prefab)
        {
            prop.objectReferenceValue = prefab;
            so.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        Debug.Log("Town HUD prefab assigned to the Town scene.");
    }
}
