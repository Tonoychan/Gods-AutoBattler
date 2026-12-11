using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// An on/off switch: a rounded track with a knob that slides across and a track colour that eases between off and
/// on. Tap flips it and calls Changed. Built by HyperCasualKit.PToggle.
/// </summary>
public class UiToggle : MonoBehaviour
{
    public Button button;
    public Image track;
    public RectTransform knob;
    public Color offColor = new Color(0.85f, 0.77f, 0.64f), onColor = new Color(0.18f, 0.71f, 0.75f);
    [Tooltip("Knob x when off / on (anchored to the track's middle).")] public float offX = -26f, onX = 26f;
    public float seconds = 0.15f;

    public event Action<bool> Changed;
    bool value;
    float shown;   // 0 off .. 1 on

    public bool Value
    {
        get => value;
        set { this.value = value; if (!isActiveAndEnabled) Snap(); }
    }

    /// <summary>Sets it without the slide (the panel just opened).</summary>
    public void SetInstant(bool on) { value = on; Snap(); }

    void Awake() { if (button != null) button.onClick.AddListener(() => { value = !value; Changed?.Invoke(value); }); }
    void OnEnable() => Snap();

    void Snap() { shown = value ? 1f : 0f; Apply(); }

    void Update()
    {
        float target = value ? 1f : 0f;
        if (Mathf.Approximately(shown, target)) return;
        shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, seconds));
        Apply();
    }

    void Apply()
    {
        float t = Mathf.SmoothStep(0f, 1f, shown);
        if (knob != null) knob.anchoredPosition = new Vector2(Mathf.Lerp(offX, onX, t), knob.anchoredPosition.y);
        if (track != null) track.color = Color.Lerp(offColor, onColor, t);
    }
}
