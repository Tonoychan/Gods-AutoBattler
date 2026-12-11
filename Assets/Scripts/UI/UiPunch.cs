using UnityEngine;

/// <summary>
/// A quick "pop" (scale up and settle back) to show that something just changed, e.g. a hero landing on a Lineup cell.
/// Put it on a child that no UiButtonFx scales. <see cref="Play"/> adds the component on first use.
/// </summary>
public class UiPunch : MonoBehaviour
{
    const float Seconds = 0.28f, Peak = 1.18f;
    float t = -1f;

    public static void Play(Transform target)
    {
        if (target == null) return;
        var p = target.GetComponent<UiPunch>();
        if (p == null) p = target.gameObject.AddComponent<UiPunch>();
        p.t = 0f;
        p.enabled = true;
    }

    void Update()
    {
        if (t < 0f) { enabled = false; return; }
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / Seconds);
        // up and back down; eased so the rise is quicker than the settle
        float s = 1f + (Peak - 1f) * Mathf.Sin(Mathf.Sqrt(k) * Mathf.PI);
        transform.localScale = Vector3.one * s;
        if (k >= 1f) { transform.localScale = Vector3.one; t = -1f; enabled = false; }
    }

    void OnDisable()
    {
        transform.localScale = Vector3.one;
        t = -1f;
    }
}
