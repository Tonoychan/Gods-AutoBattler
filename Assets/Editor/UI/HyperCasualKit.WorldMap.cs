using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// The World Map: Screens/WorldMapHud.prefab (parchment look) and Assets/Scenes/WorldMap.unity.
///   Tools > UI > Parchment > Rebuild World Map
/// </summary>
public static partial class HyperCasualKit
{
    const string WorldMapScene = "Assets/Scenes/WorldMap.unity";

    [MenuItem("Tools/UI/Parchment/Rebuild World Map", priority = 60)]
    public static void RebuildWorldMap()
    {
        BuildKit(false);
        Directory.CreateDirectory(ScreenDir);
        var path = $"{ScreenDir}/WorldMapHud.prefab";
        var root = MakeWorldMapHud();
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        BuildWorldMapScene(path);
    }

    static GameObject MakeWorldMapHud()
    {
        var t = UiTheme.Instance;
        var root = NewUI("WorldMapHud");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var view = root.AddComponent<WorldMapHudView>();
        var so = new SerializedObject(view);
        void Ref(string field, Object value) => so.FindProperty(field).objectReferenceValue = value;

        // ---------------------------------------------------------------- player (top left), as on the Town HUD
        var icon = NestItem(AvatarIconPrefab(), root.transform, "Avatar");
        Pin((RectTransform)icon.transform, TL, new Vector2(24f, -20f), new Vector2(116f, 116f));
        var avatarHit = icon.GetComponent<Image>();
        avatarHit.raycastTarget = true;
        Ref("profile", PTap(icon, avatarHit, null, 1.04f));
        Ref("avatarIcon", icon.GetComponent<AvatarIconView>());
        var namePill = PImage(root.transform, "Name", "Card_Outlined", TL, new Vector2(152f, -22f), new Vector2(300f, 46f));
        var name = PText(namePill.transform, "Text", "Player", 24, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
        Stretch(name.rectTransform, 12, 0, 12, 2);
        Ref("playerName", name);
        var powerPill = PImage(root.transform, "Power", "Pill_Dark", TL, new Vector2(152f, -76f), new Vector2(300f, 50f));
        var bolt = NewUI("Bolt", powerPill.transform);
        Pin((RectTransform)bolt.transform, ML, new Vector2(14f, 0f), new Vector2(36f, 36f));
        var bi = AddImage(bolt, HudIcon("Bolt"), false);
        bi.color = ParchmentKit.Hex("9FE0FF");
        bi.raycastTarget = false;
        var power = PText(powerPill.transform, "Value", "0", 28, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(power.rectTransform, 60, 0, 14, 3);
        Ref("power", power);

        // ---------------------------------------------------------------- server + tile (top middle)
        var coordPill = PImage(root.transform, "Coords", "Pill_Dark", TC, new Vector2(0f, -24f), new Vector2(420f, 56f));
        var coords = PText(coordPill.transform, "Text", "Server #1 · X 0 · Y 0", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(coords.rectTransform, 12, 0, 12, 3);
        Ref("coords", coords);

        // ---------------------------------------------------------------- gems + coins (top right)
        void Currency(string field, string label, Sprite sprite, float x)
        {
            var pill = PImage(root.transform, label, "Pill_Dark", TR, new Vector2(x, -24f), new Vector2(250f, 58f));
            var ic = NewUI("Icon", pill.transform);
            Pin((RectTransform)ic.transform, ML, new Vector2(8f, 0f), new Vector2(44f, 44f));
            AddImage(ic, sprite, false).raycastTarget = false;
            var v = PText(pill.transform, "Value", "0", 28, Color.white, TextAlignmentOptions.Left, PFont.Black);
            Stretch(v.rectTransform, 62, 0, 12, 3);
            Ref(field, v);
        }
        Currency("gems", "Gems", t.gemIcon != null ? t.gemIcon : GameIcon("GemPile"), -24f);
        Currency("coins", "Coins", t.coinIcon, -286f);

        // ---------------------------------------------------------------- My Castle + Town (bottom right)
        var mine = PImage(root.transform, "MyCastle", "Button_Square", BR, new Vector2(-226f, 24f), new Vector2(132f, 132f), true);
        var mi = NewUI("Icon", mine.transform);
        Pin((RectTransform)mi.transform, MC, new Vector2(0f, 12f), new Vector2(76f, 76f));
        AddImage(mi, HudIcon("Eye"), false).raycastTarget = false;
        PText(mine.transform, "Label", "My Castle", 24, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 6f), new Vector2(170f, 32f));
        Ref("myCastle", PTap(mine.gameObject, mine, null, 1.05f));

        var town = PImage(root.transform, "Town", "Button_Gold", BR, new Vector2(-24f, 24f), new Vector2(180f, 170f), true);
        var ti = NewUI("Icon", town.transform);
        Pin((RectTransform)ti.transform, TC, new Vector2(0f, -10f), new Vector2(104f, 96f));
        AddImage(ti, GameIcon("Nav_Campaign"), false).raycastTarget = false;
        PText(town.transform, "Label", "Town", 38, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 22f), new Vector2(180f, 46f));
        Ref("town", PTap(town.gameObject, town, null, 1.05f));

        // ---------------------------------------------------------------- info card (bottom middle)
        var card = PImage(root.transform, "Card", "Panel", BC, new Vector2(0f, 24f), new Vector2(760f, 250f), true);
        Ref("card", card.gameObject);
        var pic = PImage(card.transform, "IconBack", "Card", ML, new Vector2(26f, 6f), new Vector2(190f, 190f));
        CornerRadius(pic, 18f);
        var picIcon = NewUI("Icon", pic.transform);
        Stretch((RectTransform)picIcon.transform, 10, 10, 10, 10);
        var cardIcon = AddImage(picIcon, null, false);
        cardIcon.raycastTarget = false;
        Ref("cardIcon", cardIcon);
        var title = PText(card.transform, "Title", "Name", 36, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Title);
        Stretch(title.rectTransform, 236, 26, 80, 180);
        Ref("cardTitle", title);
        var sub = PText(card.transform, "Sub", "Kind", 24, ParchmentKit.Hex("8A5A2B"), TextAlignmentOptions.TopLeft, PFont.Black);
        Stretch(sub.rectTransform, 236, 72, 30, 146);
        Ref("cardSub", sub);
        var body = PText(card.transform, "Body", "Details", 23, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Body);
        Stretch(body.rectTransform, 236, 108, 230, 30);
        Ref("cardBody", body);
        (var act, var actLabel) = PButton(card.transform, "Action", "Button_Teal", "Enter", 30, BR, new Vector2(-28f, 30f), new Vector2(200f, 84f));
        Ref("cardAction", act);
        Ref("cardActionLabel", actLabel);
        var close = PImage(card.transform, "Close", "Button_Square", TR, new Vector2(-14f, -14f), new Vector2(60f, 60f), true);
        var ci = NewUI("Icon", close.transform);
        Stretch((RectTransform)ci.transform, 14, 14, 14, 14);
        AddImage(ci, t.closeIcon, false).raycastTarget = false;
        Ref("cardClose", PTap(close.gameObject, close, null, 1.06f));

        so.ApplyModifiedPropertiesWithoutUndo();
        return root;
    }

    static void BuildWorldMapScene(string hudPath)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var hud = AssetDatabase.LoadAssetAtPath<GameObject>(hudPath).GetComponent<WorldMapHudView>();   // after NewScene: it unloads assets loaded before it

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.2f, 0.3f, 0.16f);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        var mapCam = camGo.AddComponent<WorldMapCamera>();

        // UI: the same canvas setup as the Town
        var canvasGo = new GameObject("Canvas", typeof(RectTransform));
        canvasGo.layer = 5;
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvasGo.AddComponent<GraphicRaycaster>();
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();

        var map = new GameObject("WorldMap").AddComponent<WorldMapController>();
        var so = new SerializedObject(map);
        so.FindProperty("canvasRoot").objectReferenceValue = canvasGo.transform;
        so.FindProperty("hudPrefab").objectReferenceValue = hud;
        so.FindProperty("mapCamera").objectReferenceValue = mapCam;
        Sprite Art(string file) => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Town/{file}.png");
        so.FindProperty("castleSprite").objectReferenceValue = Art("TownHall");
        so.FindProperty("coinPointSprite").objectReferenceValue = Art("CoinMine");
        var b = so.FindProperty("buildingSprites");
        b.arraySize = 4;
        b.GetArrayElementAtIndex(0).objectReferenceValue = GameIcon("Tile_Temples");
        b.GetArrayElementAtIndex(1).objectReferenceValue = GameIcon("Tile_Temples");
        b.GetArrayElementAtIndex(2).objectReferenceValue = Art("SummonShrine");
        b.GetArrayElementAtIndex(3).objectReferenceValue = Art("Academy");
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, WorldMapScene);
        if (!EditorBuildSettings.scenes.Any(s => s.path == WorldMapScene))
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(WorldMapScene, true)).ToArray();
        Debug.Log("World Map built: " + WorldMapScene);
    }
}
