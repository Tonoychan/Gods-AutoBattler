using UnityEngine;

/// <summary>A gentle pulse on the slot a tap will fill (Mirror Brawl's team page): on while enabled, back to size off.</summary>
public class SlotPulse : MonoBehaviour
{
    void Update() => transform.localScale = Vector3.one * (1f + 0.06f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)));
    void OnDisable() => transform.localScale = Vector3.one;
}
