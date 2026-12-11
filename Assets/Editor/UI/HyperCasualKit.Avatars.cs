using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Avatar icons (hero face over a scenic backdrop), the Profile popup, and the backdrop assignment.</summary>
public static partial class HyperCasualKit
{
    const string BackdropDir = "Assets/CaptainCatSparrow/Portraits_1/Backgrounds";

    /// <summary>Which CaptainCatSparrow backdrop (Background_N.png) sits behind each hero's face, by theme.</summary>
    static readonly Dictionary<string, int> Backdrops = new Dictionary<string, int>
    {
        { "Agni", 11 }, { "Annapurna", 4 }, { "Bhudevi", 13 }, { "Brahma", 1 }, { "Chandra", 8 }, { "Durga", 16 },
        { "Ganesha", 2 }, { "Ganga", 5 }, { "Hanuman", 14 }, { "Indra", 19 }, { "Kali", 9 }, { "Kamadeva", 20 },
        { "Kartik", 7 }, { "Krishna", 4 }, { "Kubera", 17 }, { "Lakshmi", 18 }, { "Parvati", 13 }, { "Radha", 20 },
        { "Rama", 2 }, { "Rukmini", 1 }, { "Saraswati", 14 }, { "Shiva", 3 }, { "Sita", 5 }, { "Surya", 17 },
        { "Varuna", 15 }, { "Vayu", 14 }, { "Vishnu", 12 }, { "Vishvakarma", 11 }, { "Yama", 6 }, { "Yamuna", 15 },
    };

    [MenuItem("Tools/UI/5. Assign Avatar Backdrops (empty only)", priority = 5)]
    public static void AssignBackdropsMissing() => AssignBackdrops(false);

    [MenuItem("Tools/UI/Reassign All Avatar Backdrops", priority = 23)]
    public static void AssignBackdropsAll()
    {
        if (EditorUtility.DisplayDialog("Avatar backdrops", "Replace every hero's avatar backdrop with the default pick?", "Replace", "Cancel"))
            AssignBackdrops(true);
    }

    public static int AssignBackdrops(bool overwrite)
    {
        int set = 0;
        foreach (var h in GameCatalog.Instance.heroes)
        {
            if (h == null || (h.avatarBackground != null && !overwrite)) continue;
            int n = Backdrops.TryGetValue(h.name, out var i) ? i : 1 + Mathf.Abs(h.name.GetHashCode()) % 20;
            var path = $"{BackdropDir}/Background_{n}.png";
            if (!File.Exists(path)) continue;
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single || imp.maxTextureSize != 256)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.maxTextureSize = 256;      // shown at most ~260 px on screen
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
            h.avatarBackground = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            EditorUtility.SetDirty(h);
            set++;
        }
        AssetDatabase.SaveAssets();
        return set;
    }

    // ---------------------------------------------------------------- prefabs

    static void BuildAvatars(UiScreens reg, bool overwrite)
    {
        AssignBackdrops(false);
        reg.avatarIcon = AvatarIconPrefab(overwrite);
        reg.avatarTile = SavePrefab<AvatarTileView>(MakeAvatarTile(), ItemDir, "AvatarTile", overwrite);
        reg.profile = SavePrefab<ProfileView>(MakeProfile(), ScreenDir, "Profile", overwrite);
    }

    static AvatarIconView AvatarIconPrefab(bool overwrite = false)
    {
        if (!overwrite && Exists(ItemDir, "AvatarIcon"))
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{ItemDir}/AvatarIcon.prefab").GetComponent<AvatarIconView>();
        return SavePrefab<AvatarIconView>(MakeAvatarIcon(), ItemDir, "AvatarIcon", true);
    }

    static GameObject NestItem(Component prefab, Transform parent, string name)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, parent);
        go.name = name;
        return go;
    }

    static GameObject MakeAvatarIcon()
    {
        var go = NewUI("AvatarIcon");
        Size(go, 128f, 128f);
        var v = go.AddComponent<AvatarIconView>();
        // crisp rounded mask, set just inside the outline so no picture shows past its edge
        var maskImg = AddImage(go, ParchmentKit.S("Avatar_Mask"), true);
        maskImg.pixelsPerUnitMultiplier = 1.4f;       // same scale as the outline so the corners line up
        maskImg.color = new Color(0.48f, 0.36f, 0.27f);
        maskImg.raycastTarget = false;
        go.AddComponent<Mask>().showMaskGraphic = true;

        var bg = NewUI("Backdrop", go.transform);
        Stretch((RectTransform)bg.transform, 0, 0, 0, 0);
        v.background = AddImage(bg, null, false);
        v.background.raycastTarget = false;
        var face = NewUI("Face", go.transform);
        Stretch((RectTransform)face.transform, 4, 6, 4, 0);
        v.face = AddImage(face, null, false);
        v.face.preserveAspect = true;
        v.face.raycastTarget = false;
        v.initial = PText(go.transform, "Initial", "?", 64, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.initial.rectTransform, 8, 8, 8, 12);
        v.initial.enableAutoSizing = true;
        v.initial.fontSizeMin = 20;
        v.initial.fontSizeMax = 110;
        var lockGo = NewUI("Lock", go.transform);
        var lr = (RectTransform)lockGo.transform;
        lr.anchorMin = new Vector2(0.3f, 0.3f);
        lr.anchorMax = new Vector2(0.7f, 0.7f);
        lr.offsetMin = lr.offsetMax = Vector2.zero;
        var li = AddImage(lockGo, UiTheme.Instance.lockIcon, false);
        li.raycastTarget = false;
        v.lockIcon = lockGo;
        lockGo.SetActive(false);
        var frame = NewUI("Frame", go.transform);
        Stretch((RectTransform)frame.transform, 0, 0, 0, 0);
        v.frame = AddImage(frame, ParchmentKit.S("Avatar_Ring"), true);
        v.frame.pixelsPerUnitMultiplier = 1.4f;       // ~4 px outline and ~11 px corners on a 128 px avatar
        v.frame.color = new Color(0.23f, 0.16f, 0.12f);
        v.frame.raycastTarget = false;
        return go;
    }

    // MakeAvatarTile / MakeProfile: HyperCasualKit.Profile.cs (parchment)
}
