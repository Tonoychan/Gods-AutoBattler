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

    /// <summary>Starts fitting to the given background (its bounds are what may be shown).</summary>
    public void Init(SpriteRenderer background)
    {
        cam = GetComponent<Camera>();
        world = background.bounds;
        Fit(true);
    }

    void Fit(bool recentre)
    {
        lastW = Screen.width;
        lastH = Screen.height;
        // the largest view that still lies inside the art: fit the tighter of height and width
        cam.orthographicSize = Mathf.Min(world.extents.y, world.extents.x / Mathf.Max(0.01f, cam.aspect));
        // start with the art's bottom edge on the bar's top edge, so the bottom buildings' names are clear of the bar
        // (the strip lost at the top is under the HUD's top row anyway); Clamp keeps it inside the allowed range
        if (recentre) transform.position = new Vector3(world.center.x, world.min.y + cam.orthographicSize * (1f - 2f * BottomCover), transform.position.z);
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

    static bool OverUi(Vector2 pos)
    {
        var es = EventSystem.current;
        if (es == null) return false;
        hits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = pos }, hits);
        return hits.Count > 0 && hits[0].module is UnityEngine.UI.GraphicRaycaster;
    }
}
