using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Screen and list-item prefabs (see HyperCasualKit for the kit they are made from).</summary>
public static partial class HyperCasualKit
{
    const string ItemDir = "Assets/UI/Prefabs/Items";
    const string ScreensAssetPath = "Assets/Resources/UiScreens.asset";

    static readonly Vector2 TL = new Vector2(0f, 1f), TR = new Vector2(1f, 1f), BL = Vector2.zero, BR = new Vector2(1f, 0f),
                            TC = new Vector2(0.5f, 1f), BC = new Vector2(0.5f, 0f), ML = new Vector2(0f, 0.5f), MR = new Vector2(1f, 0.5f),
                            MC = new Vector2(0.5f, 0.5f);

    // ================================================================ shared

    static UiScreens Screens()
    {
        var s = AssetDatabase.LoadAssetAtPath<UiScreens>(ScreensAssetPath);
        if (s != null) return s;
        s = ScriptableObject.CreateInstance<UiScreens>();
        AssetDatabase.CreateAsset(s, ScreensAssetPath);
        return s;
    }

    /// <summary>A runtime-drawn sprite (SummonArt etc.) saved as a PNG so prefabs can use it.</summary>
    static Sprite Baked(string name, Sprite src)
    {
        Directory.CreateDirectory(IconDir);
        var path = $"{IconDir}/{name}.png";
        if (!File.Exists(path))
        {
            var r = src.textureRect;
            var tex = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
            tex.SetPixels(src.texture.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height));
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
        }
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single || imp.mipmapEnabled ||
            imp.spriteBorder != src.border)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.spriteBorder = src.border;   // keeps 9-slicing for rounded frames
            var s = new TextureImporterSettings();
            imp.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(s);
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static T SavePrefab<T>(GameObject go, string dir, string name, bool overwrite) where T : Component
    {
        Directory.CreateDirectory(dir);
        var path = $"{dir}/{name}.prefab";
        if (overwrite || !File.Exists(path))
        {
            go.name = name;
            PrefabUtility.SaveAsPrefabAsset(go, path);
        }
        Object.DestroyImmediate(go);
        return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<T>();
    }

    static bool Exists(string dir, string name) => File.Exists($"{dir}/{name}.prefab");

    static TextMeshProUGUI Label(Transform parent, string name, string text, float size, bool title, TextAlignmentOptions align, Color color,
                                 Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var t = Child(parent.gameObject, name, text, size, title, align, color);
        Pin(t.rectTransform, anchor, pos, box);
        return t;
    }

    static RectTransform Area(Transform parent, string name, float l, float t, float r, float b)
    {
        var go = NewUI(name, parent);
        var rt = (RectTransform)go.transform;
        Stretch(rt, l, t, r, b);
        return rt;
    }

    /// <summary>Full-screen root with the dark teal background and a soft glow.</summary>
    static GameObject ScreenRoot(string name, Color glow)
    {
        var root = NewUI(name);
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var bg = root.AddComponent<Image>();
        bg.color = HyperColors.ScreenBg;
        var g = NewUI("Glow", root.transform);
        Pin((RectTransform)g.transform, MC, new Vector2(-60f, -80f), new Vector2(1800f, 1300f));
        var gi = AddImage(g, Baked("Fx_Glow", SummonArt.Glow), false);
        gi.preserveAspect = false;
        gi.color = glow;
        gi.raycastTarget = false;
        return root;
    }

    /// <summary>Back button + title, top-left.</summary>
    static (Button back, TextMeshProUGUI title) Header(Transform root, string title)
    {
        var back = Kit("IconButton_Back", root);
        back.name = "Back";
        Pin((RectTransform)back.transform, TL, new Vector2(36f, -28f), new Vector2(96f, 96f));
        var t = Label(root, "Title", title, 64, true, TextAlignmentOptions.Left, TitleInk, TL, new Vector2(156f, -34f), new Vector2(600f, 84f));
        return (back.GetComponent<Button>(), t);
    }

    static RectTransform VerticalScroll(Transform parent, string name, float l, float t, float r, float b, out ScrollRect scroll)
    {
        var area = Area(parent, name, l, t, r, b);
        scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 45;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var viewport = Area(area, "Viewport", 0, 0, 0, 0);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
        var content = NewUI("Content", viewport);
        var crt = (RectTransform)content.transform;
        crt.anchorMin = new Vector2(0, 1);
        crt.anchorMax = new Vector2(1, 1);
        crt.pivot = new Vector2(0.5f, 1);
        crt.sizeDelta = Vector2.zero;
        scroll.viewport = viewport;
        scroll.content = crt;
        content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return crt;
    }

    /// <summary>A small sliced tag (e.g. "IN TEAM") using a button sprite at half border size.</summary>
    static GameObject Tag(Transform parent, string name, Sprite sprite, string text, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = NewUI(name, parent);
        Pin((RectTransform)go.transform, anchor, pos, size);
        var img = AddImage(go, sprite, true);
        img.pixelsPerUnitMultiplier = 2f;
        img.raycastTarget = false;
        var t = Child(go, "Text", text, 16, true, TextAlignmentOptions.Center, Ink);
        Stretch(t.rectTransform, 2, 0, 2, 3);
        return go;
    }

    /// <summary>A yellow outline frame over a card (selection / signature highlight).</summary>
    /// <summary>Sets a sliced image's corner radius in canvas units, so layers stacked on one outline (a fill and its frame) curve together.</summary>
    static void CornerRadius(Image img, float r)
    {
        if (img.sprite == null) return;
        img.pixelsPerUnitMultiplier = img.sprite.border.x * 100f / (img.sprite.pixelsPerUnit * Mathf.Max(1f, r));
    }

    static GameObject Highlight(Transform parent, string name)
    {
        var go = NewUI(name, parent);
        Stretch((RectTransform)go.transform, -6, -6, -6, -6);
        var img = AddImage(go, Baked("Fx_Frame", SummonArt.SoftFrame), true);
        img.color = TitleInk;
        img.raycastTarget = false;
        img.pixelsPerUnitMultiplier = 0.6f;
        return go;
    }

    [MenuItem("Tools/UI/4. Build Screen Prefabs (missing only)", priority = 4)]
    public static void BuildScreensMissing() => BuildScreens(false);

    [MenuItem("Tools/UI/Rebuild Screen Prefabs (overwrites edits)", priority = 22)]
    public static void BuildScreensAll()
    {
        if (EditorUtility.DisplayDialog("Rebuild screen prefabs", "Overwrite every screen and item prefab? Hand edits to them are lost.", "Rebuild", "Cancel"))
            BuildScreens(true);
    }

    public static void BuildScreens(bool overwrite)
    {
        BuildKit(false);
        var reg = Screens();
        BuildHeroes(reg, overwrite);
        BuildSkills(reg, overwrite);
        BuildSummon(reg, overwrite);
        BuildRewards(reg, overwrite);
        BuildQuests(reg, overwrite);
        BuildEvents(reg, overwrite);
        BuildPowerSurge(reg, overwrite);
        BuildTokenShop(reg, overwrite);
        BuildNewPlayer(reg, overwrite);
        BuildMythQuiz(reg, overwrite);
        BuildLiftGovardhan(reg, overwrite);
        BuildEventFight(reg, overwrite);
        BuildTrimurtiTower(reg, overwrite);
        BuildDivinePath(reg, overwrite);
        BuildBattleHonors(reg, overwrite);
        BuildAllianceDuel(reg, overwrite);
        BuildMokshaPatam(reg, overwrite);
        BuildKuberasWheel(reg, overwrite);
        BuildMirrorBrawl(reg, overwrite);
        BuildKurukshetraDraft(reg, overwrite);
        BuildRelicLabyrinth(reg, overwrite);
        BuildSamudraManthan(reg, overwrite);
        BuildAsuraInvasion(reg, overwrite);
        BuildBarbarianSiege(reg, overwrite);
        BuildDragonFeast(reg, overwrite);
        BuildKingdomKnockout(reg, overwrite);
        BuildKingdomWar(reg, overwrite);
        BuildBackpack(reg, overwrite);
        BuildAvatars(reg, overwrite);
        BuildBuildings(reg, overwrite);
        BuildBuildingScreens(reg, overwrite);
        BuildCampaign(reg, overwrite);
        BuildLineup(reg, overwrite);
        BuildBattle(reg, overwrite);
        BuildAlliance(reg, overwrite);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Screen prefabs built.");
    }

}
