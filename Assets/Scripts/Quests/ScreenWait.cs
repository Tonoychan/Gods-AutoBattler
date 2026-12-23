using TMPro;
using UnityEngine;

/// <summary>An event screen before its first answer: an empty page, never the prefab's sample numbers.</summary>
public static class ScreenWait
{
    public static void Wait(this Transform screen, TMP_Text timer) { Contents(screen, false); timer.text = "Asking the server..."; }
    public static void Ready(this Transform screen) => Contents(screen, true);

    static void Contents(Transform screen, bool on)
    {
        var panel = screen.Find("Panel");
        if (!panel.TryGetComponent<CanvasGroup>(out var g)) g = panel.gameObject.AddComponent<CanvasGroup>();
        g.alpha = on ? 1f : 0f;
        g.blocksRaycasts = on;
    }
}
