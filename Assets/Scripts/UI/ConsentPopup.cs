using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Asks once (first launch, before the tutorial) whether the game may send usage data and crash reports (Firebase).
/// Nothing is sent before the answer; Settings can change it later (Tracking.Consent).
/// </summary>
public static class ConsentPopup
{
    static GameObject shown;
    public static bool IsOpen => shown != null;   // tutorials wait for the answer

    public static void ShowIfNeeded()
    {
        if (Tracking.Consent != Tracking.ConsentState.Unasked || shown != null) return;
        var prefab = UiScreens.Instance != null ? UiScreens.Instance.consent : null;
        if (prefab == null) return;   // no prompt built: stays unasked, nothing is sent

        shown = new GameObject("Consent", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Object.DontDestroyOnLoad(shown);
        var canvas = shown.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 4900;   // over the Town and the tutorial, under a server error
        var scaler = shown.GetComponent<CanvasScaler>();   // same as the game's canvases
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            shown.AddComponent<UnityEngine.EventSystems.EventSystem>().gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

        var v = Object.Instantiate(prefab, shown.transform, false);
        UiKit.Stretch((RectTransform)v.transform);
        void Answer(bool yes)
        {
            Tracking.Consent = yes ? Tracking.ConsentState.Allowed : Tracking.ConsentState.Declined;
            Object.Destroy(shown);
            shown = null;
            PhoneNotifications.AskOnceAfterTutorial();   // one question at a time (only once the tutorial is done)
        }
        v.allow.onClick.AddListener(() => Answer(true));
        v.decline.onClick.AddListener(() => Answer(false));
    }
}
