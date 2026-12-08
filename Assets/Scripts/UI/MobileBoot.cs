using UnityEngine;

/// <summary>
/// Phone-wide settings applied once at launch, before the first scene loads. Android and iOS default to 30 fps;
/// the UI animations and battles look much smoother at 60, and on low battery the OS can still throttle it.
/// </summary>
public static class MobileBoot
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        if (!Application.isMobilePlatform) return;
        QualitySettings.vSyncCount = 0;          // mobile ignores vSync; targetFrameRate is what counts
        Application.targetFrameRate = 60;
    }
}
