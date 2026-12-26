using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Beside a Button: tells a tap from a hold. The Button's own onClick isn't used, as it also comes after a hold.</summary>
public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    const float HoldSeconds = 0.5f;

    public Button button;
    public Action tapped, held;
    float downAt = -1f;

    public void OnPointerDown(PointerEventData e) { if (button.IsInteractable()) downAt = Time.unscaledTime; }
    public void OnPointerExit(PointerEventData e) => downAt = -1f;
    public void OnPointerUp(PointerEventData e)
    {
        if (downAt < 0f) return;
        downAt = -1f;
        tapped?.Invoke();
    }

    void OnDisable() => downAt = -1f;

    /// <summary>Forget the press: a drag started on it (no tap and no hold after it).</summary>
    public void Cancel() => downAt = -1f;

    void Update()
    {
        if (downAt < 0f || Time.unscaledTime - downAt < HoldSeconds) return;
        downAt = -1f;
        held?.Invoke();
    }
}
