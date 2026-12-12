using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Writes Screens/SceneTransition: its own overlay canvas (on top of every scene) with two cloud banks and the loading line.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Scene Transition", priority = 50)]
    public static void RebuildSceneTransition()
    {
        var reg = Screens();
        reg.sceneTransition = SavePrefab<SceneTransitionView>(MakeSceneTransition(), ScreenDir, "SceneTransition", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Scene transition rebuilt.");
    }

    static GameObject MakeSceneTransition()
    {
        var root = new GameObject("SceneTransition", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var v = root.AddComponent<SceneTransitionView>();
        v.canvas = root.GetComponent<Canvas>();
        v.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        v.canvas.sortingOrder = 1000;
        v.canvas.enabled = false;   // shown only during a transition
        var sc = root.GetComponent<CanvasScaler>();   // same as the scene canvases
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var cloud = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Loading/CloudBank.png");
        RectTransform Bank(string name, bool mirror)
        {
            var go = NewUI(name, root.transform);
            var rt = (RectTransform)go.transform;
            Stretch(rt, 0, 0, 0, 0);
            var img = go.AddComponent<Image>();
            img.sprite = cloud;
            img.raycastTarget = true;   // no taps reach the scene while it changes
            if (mirror) rt.localScale = new Vector3(-1f, 1f, 1f);
            rt.anchoredPosition = new Vector2(mirror ? 4000f : -4000f, 0f);   // parked off screen
            return rt;
        }
        v.left = Bank("CloudLeft", false);
        v.right = Bank("CloudRight", true);

        v.loading = NewUI("Loading", root.transform);
        Pin((RectTransform)v.loading.transform, BR, new Vector2(-36f, 24f), new Vector2(620f, 150f));
        v.label = PText(v.loading.transform, "Label", "Loading....", 52, ParchmentKit.Ink, TextAlignmentOptions.BottomRight, PFont.Title, BR, new Vector2(-150f, 10f), new Vector2(460f, 80f));
        var hero = NewUI("Hero", v.loading.transform);
        Pin((RectTransform)hero.transform, BR, Vector2.zero, new Vector2(136f, 150f));
        v.hero = hero.AddComponent<Image>();
        v.hero.preserveAspect = true;
        v.hero.raycastTarget = false;
        v.loading.SetActive(false);
        return root;
    }
}
