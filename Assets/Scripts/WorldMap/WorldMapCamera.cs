using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>
/// World Map camera: drag to pan, pinch (or mouse wheel) to zoom, kept over the map. A press that ends without
/// dragging is a tap (<see cref="Tapped"/>, world position). Presses that start on the HUD are left to the UI.
/// </summary>
[RequireComponent(typeof(Camera))]
public class WorldMapCamera : MonoBehaviour
{
    public const float MinSize = 3.5f, MaxSize = 14f;

    public event Action<Vector3> Tapped;
    /// <summary>Raised when the view moved (the HUD's coordinates follow it).</summary>
    public event Action Moved;

    Camera cam;
    Bounds world;
    bool pressing, dragging, blocked, pinching;
    Vector2 pressAt, lastPos;
    float lastPinch;
    static readonly List<RaycastResult> hits = new List<RaycastResult>();

    public Camera Cam => cam;

    public void Init(Bounds mapBounds, Vector3 lookAt, float size = 6f)
    {
        cam = GetComponent<Camera>();
        world = mapBounds;
        cam.orthographicSize = size;
        transform.position = new Vector3(lookAt.x, lookAt.y, transform.position.z);
        Clamp();
        if (!touchOn) { EnhancedTouchSupport.Enable(); touchOn = true; }
    }

    /// <summary>This camera turned touch input on (it is counted: only the one that did turns it off).</summary>
    bool touchOn;

    /// <summary>While set, the camera glides after this point (a marching squad); it stops when it returns null or the
    /// player touches, clicks or scrolls.</summary>
    public Func<Vector3?> Follow;

    void FollowStep()
    {
        var pointer = Pointer.current;
        bool touched = (pointer != null && pointer.press.wasPressedThisFrame)
                    || (Mouse.current != null && Mathf.Abs(Mouse.current.scroll.ReadValue().y) > 0.01f);
        foreach (var t in Touch.activeTouches) touched |= t.began;
        var at = touched ? null : Follow();
        if (at == null) { Follow = null; return; }
        LookAt(Vector3.Lerp(transform.position, at.Value, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime)));
    }

    public void LookAt(Vector3 p)
    {
        transform.position = new Vector3(p.x, p.y, transform.position.z);
        Clamp();
    }

    void OnDestroy() { if (touchOn) EnhancedTouchSupport.Disable(); }

    void Clamp()
    {
        float h = cam.orthographicSize, w = h * cam.aspect;
        var p = transform.position;
        p.x = Mathf.Clamp(p.x, world.min.x + w, Mathf.Max(world.min.x + w, world.max.x - w));
        p.y = Mathf.Clamp(p.y, world.min.y + h, Mathf.Max(world.min.y + h, world.max.y - h));
        transform.position = p;
        Moved?.Invoke();
    }

    void Zoom(float factor, Vector2 screenAt)
    {
        var before = cam.ScreenToWorldPoint(screenAt);
        cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * factor, MinSize, Mathf.Min(MaxSize, world.extents.y));
        var after = cam.ScreenToWorldPoint(screenAt);
        transform.position += before - after;   // zoom around the fingers / cursor
        Clamp();
    }

    void LateUpdate()
    {
        if (cam == null || !EnhancedTouchSupport.enabled) return;   // not set up yet (Init), or touch input off
        if (Follow != null) FollowStep();

        // two fingers: pinch zoom (no taps or drags until both are lifted)
        var touches = Touch.activeTouches;
        if (touches.Count >= 2)
        {
            Vector2 a = touches[0].screenPosition, b = touches[1].screenPosition;
            float d = (a - b).magnitude;
            if (!pinching) { pinching = true; lastPinch = d; dragging = true; }
            else if (d > 1f && !blocked) Zoom(lastPinch / d, (a + b) * 0.5f);
            lastPinch = d;
            return;
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && !OverUi(mouse.position.ReadValue())) Zoom(scroll > 0 ? 0.88f : 1.14f, mouse.position.ReadValue());
        }

        var pointer = Pointer.current;
        if (pointer == null) return;
        Vector2 pos = pointer.position.ReadValue();
        if (pointer.press.wasPressedThisFrame)
        {
            pressing = true;
            dragging = pinching = false;
            pressAt = lastPos = pos;
            blocked = OverUi(pos);
        }
        if (!pressing) return;
        if (!pointer.press.isPressed)
        {
            pressing = false;
            if (!dragging && !blocked && !pinching) Tapped?.Invoke(cam.ScreenToWorldPoint(pos));
            pinching = false;
            return;
        }
        if (blocked || pinching) return;
        float threshold = Mathf.Max(EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 10, Screen.dpi > 0 ? Screen.dpi * 0.08f : 12f);
        if (!dragging && (pos - pressAt).magnitude > threshold) { dragging = true; lastPos = pos; }
        if (dragging)
        {
            float perPixel = cam.orthographicSize * 2f / Mathf.Max(1, Screen.height);
            Vector2 d = (pos - lastPos) * perPixel;
            transform.position -= new Vector3(d.x, d.y, 0f);
            Clamp();
            lastPos = pos;
        }
    }

    static bool OverUi(Vector2 pos)
    {
        var es = EventSystem.current;
        if (es == null) return false;
        hits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = pos }, hits);
        return hits.Count > 0 && hits[0].module is UnityEngine.UI.GraphicRaycaster;
    }
}
