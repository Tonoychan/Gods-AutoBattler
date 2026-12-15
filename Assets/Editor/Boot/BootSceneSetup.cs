using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the Boot scene (camera, canvas, Bootstrap) and puts it first in the build. In the editor, pressing Play with
/// the Town open starts from Boot, the same way a build starts; other scenes still play on their own.
/// Tools > Gods > Start Game (Ctrl+Shift+Alt+P) starts from Boot whatever scene is open.
/// </summary>
[InitializeOnLoad]
public static class BootSceneSetup
{
    const string Path = "Assets/Scenes/" + Bootstrap.Scene + ".unity";

    static bool startGame;   // set by Start Game for the next Play only

    static BootSceneSetup() => EditorApplication.playModeStateChanged += s =>
    {
        if (s != PlayModeStateChange.ExitingEditMode) return;
        bool fromBoot = startGame || EditorSceneManager.GetActiveScene().name == GameScenes.Town;
        startGame = false;
        EditorSceneManager.playModeStartScene = fromBoot ? AssetDatabase.LoadAssetAtPath<SceneAsset>(Path) : null;
    };

    /// <summary>Plays the game the way a build starts (Boot, then the Town), whatever scene is open; the open scenes stay as they are.</summary>
    [MenuItem("Tools/Gods/Start Game %#&p", false, 0)]
    static void StartGame()
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }   // the same item stops it
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Path) == null) Build();
        startGame = true;
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Tools/Gods/Build Boot Scene")]
    public static void Build()
    {
        // made next to the open scenes (nothing of theirs is saved or closed), then closed again
        var previous = EditorSceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        EditorSceneManager.SetActiveScene(scene);

        var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
        cam.tag = "MainCamera";
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;

        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();   // same as the Town's
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        new GameObject("Bootstrap", typeof(Bootstrap));
        EditorSceneManager.SaveScene(scene, Path);
        if (previous.IsValid()) EditorSceneManager.SetActiveScene(previous);
        EditorSceneManager.CloseScene(scene, true);

        var list = EditorBuildSettings.scenes.Where(s => s.path != Path).ToList();
        list.Insert(0, new EditorBuildSettingsScene(Path, true));
        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log("Boot scene built and set first in the build.");
    }
}
