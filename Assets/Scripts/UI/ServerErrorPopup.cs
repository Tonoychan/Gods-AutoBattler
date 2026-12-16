using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the server error popup over everything, in whatever scene is open, until Restart is tapped. Only one at a time.
/// </summary>
public static class ServerErrorPopup
{
    static GameObject shown;

    public static void Show(System.Action restart)
    {
        if (shown != null) return;
        var prefab = UiScreens.Instance != null ? UiScreens.Instance.serverError : null;
        if (prefab == null) { Debug.LogError("ServerErrorPopup: no prefab; restarting"); restart(); return; }

        shown = new GameObject("ServerError", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Object.DontDestroyOnLoad(shown);
        var canvas = shown.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;   // over every screen and the scene transition
        var scaler = shown.GetComponent<CanvasScaler>();   // same as the game's canvases
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            // the Input System's module: the project has the old Input API switched off (StandaloneInputModule throws there)
            shown.AddComponent<UnityEngine.EventSystems.EventSystem>().gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

        var v = Object.Instantiate(prefab, shown.transform, false);
        UiKit.Stretch((RectTransform)v.transform);
        v.restart.onClick.AddListener(() =>
        {
            Object.Destroy(shown);
            shown = null;
            restart();
        });
    }
}
