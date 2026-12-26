using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using System.Collections.Generic;

/// <summary>
/// Fits the Town camera to the background so it always fills the screen, whatever the aspect: phones wider than the
/// art (20:9) and tablets narrower than it (4:3) crop it instead of showing bars. The cropped part is reached by
/// dragging the map with a finger or the mouse; a drag never counts as tapping a building.
/// </summary>
[RequireComponent(typeof(Camera))]
public class TownCamera : MonoBehaviour
{
    /// <summary>True from the moment the current press turned into a drag until the next press:
    /// TownBuilding ignores the click that ends a drag.</summary>
    public static bool Dragged { get; private set; }

    /// <summary>Part of the screen height the HUD's bottom bar covers: the camera may pan this much past the art's
    /// bottom edge, so buildings at the bottom of the map (the Academy) can be brought up above the bar. What shows
    /// past the edge is behind the bar.</summary>
    public static float BottomCover = 128f / 1080f;

    Camera cam;
    Bounds world;
    int lastW, lastH;
    bool pressing, dragging, blocked;
    Vector2 pressAt, lastPos;
    float threshold;
    static readonly List<RaycastResult> hits = new List<RaycastResult>();

    Vector2? focus;

    /// <summary>Starts fitting to the given background (its bounds are what may be shown), looking at
    /// <paramref name="lookAt"/> (default: the art's centre).</summary>
    public void Init(SpriteRenderer background, Vector2? lookAt = null)
    {
        cam = GetComponent<Camera>();
        world = background.bounds;
        focus = lookAt;
        Fit(true);
    }

    /// <summary>The usual view: half the screen height in world units (the old Town's whole map); zoom goes from
    /// <see cref="CloseView"/> out to the whole art.</summary>
    public const float NormalView = 7.5f, CloseView = 4f;   // 7.5: the five middle buildings fit between the HUD bars

    /// <summary>The widest view that still lies inside the art.</summary>
    float FarView => Mathf.Min(world.extents.y, world.extents.x / Mathf.Max(0.01f, cam.aspect));

    void Fit(bool recentre)
    {
        lastW = Screen.width;
        lastH = Screen.height;
        cam.orthographicSize = recentre ? Mathf.Min(NormalView, FarView) : Mathf.Clamp(cam.orthographicSize, Mathf.Min(CloseView, FarView), FarView);
        // start centred on the art: Summon Shrine, Town Hall, Alliance Tower and Coin Mine in view, the Academy a drag away.
        // Clamp keeps it inside the allowed range
        if (recentre)
        {
            // the bottom bar is taller than the top HUD: look a little below the focus so it sits mid-way between them
            Vector2 f = focus ?? (Vector2)world.center;
            transform.position = new Vector3(f.x, f.y - cam.orthographicSize * 0.08f, transform.position.z);
        }
        Clamp();
        threshold = Mathf.Max(EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 10, Screen.dpi > 0 ? Screen.dpi * 0.08f : 12f);
    }

    void Clamp()
    {
        float h = cam.orthographicSize, w = h * cam.aspect;
        var p = transform.position;
        p.x = Mathf.Clamp(p.x, world.min.x + w, Mathf.Max(world.min.x + w, world.max.x - w));
        float below = 2f * h * BottomCover;
        p.y = Mathf.Clamp(p.y, world.min.y + h - below, Mathf.Max(world.min.y + h - below, world.max.y - h));
        transform.position = p;
    }

    void LateUpdate()
    {
        if (cam == null) return;
        if (Screen.width != lastW || Screen.height != lastH) Fit(false);   // rotation, window resize

        Zoom();
        var pointer = Pointer.current;
        if (pointer == null) return;
        Vector2 pos = pointer.position.ReadValue();

        if (pointer.press.wasPressedThisFrame)
        {
            pressing = true;
            dragging = false;
            Dragged = false;
            pressAt = lastPos = pos;
            blocked = OverUi(pos);   // drags that start on the HUD or an open screen don't move the map
        }
        if (!pressing) return;
        if (!pointer.press.isPressed) { pressing = dragging = false; return; }
        if (blocked) return;

        if (!dragging && (pos - pressAt).magnitude > threshold) { dragging = true; Dragged = true; lastPos = pos; }
        if (dragging)
        {
            // screen pixels to world units: the view is 2 * orthographicSize tall
            float perPixel = cam.orthographicSize * 2f / Mathf.Max(1, Screen.height);
            Vector2 d = (pos - lastPos) * perPixel;
            transform.position -= new Vector3(d.x, d.y, 0f);
            Clamp();
            lastPos = pos;
        }
    }

    float pinchStart, sizeAtPinch;

    /// <summary>Two fingers pinch, or the mouse wheel: between a close view and the whole town (not over the HUD).</summary>
    void Zoom()
    {
        float size = cam.orthographicSize;
        var touches = Touchscreen.current;
        if (touches != null && touches.touches.Count >= 2 && touches.touches[0].isInProgress && touches.touches[1].isInProgress)
        {
            float d = (touches.touches[0].position.ReadValue() - touches.touches[1].position.ReadValue()).magnitude;
            if (pinchStart <= 0f) { pinchStart = d; sizeAtPinch = size; }
            else size = sizeAtPinch * pinchStart / Mathf.Max(1f, d);
            pressing = dragging = false;   // a pinch is no drag and no tap
            Dragged = true;
        }
        else
        {
            pinchStart = 0f;
            var mouse = Mouse.current;
            // the wheel first: the over-the-UI raycast only when it turns (it ran every frame, with garbage; profiler 2026-12-27)
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            if (Mathf.Abs(wheel) > 0.01f && !OverUi(mouse.position.ReadValue())) size *= wheel > 0 ? 0.9f : 1.1f;
        }
        size = Mathf.Clamp(size, Mathf.Min(CloseView, FarView), FarView);
        if (!Mathf.Approximately(size, cam.orthographicSize)) { cam.orthographicSize = size; Clamp(); }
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
