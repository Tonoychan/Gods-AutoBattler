using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>The battlefield under the finger: drag to move, pinch or wheel to zoom, a tap on empty ground. What stands on the map takes its own
/// taps; drags that start on it arrive here too.</summary>
public class ManthanMapView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler, IScrollHandler, IPointerClickHandler
{
    [Tooltip("The whole map, its middle at its pivot.")] public RectTransform content;
    public float minScale = 0.16f, maxScale = 1.3f;

    /// <summary>A tap on the ground, in the map's own units.</summary>
    public Action<Vector2> tapped;
    public Action moved;

    readonly Dictionary<int, Vector2> fingers = new Dictionary<int, Vector2>();
    Vector2 glideTo;
    bool gliding;

    RectTransform View => (RectTransform)transform;
    public float Scale => content.localScale.x;

    public void OnPointerDown(PointerEventData e) { fingers[e.pointerId] = e.position; gliding = false; }
    public void OnPointerUp(PointerEventData e) => fingers.Remove(e.pointerId);
    void OnDisable() { fingers.Clear(); gliding = false; }
    public void OnBeginDrag(PointerEventData e) { fingers[e.pointerId] = e.position; gliding = false; }

    public void OnDrag(PointerEventData e)
    {
        if (fingers.Count > 1 && fingers.ContainsKey(e.pointerId))
        {
            Vector2 other = default;
            foreach (var f in fingers) if (f.Key != e.pointerId) { other = f.Value; break; }
            float was = Vector2.Distance(fingers[e.pointerId], other), now = Vector2.Distance(e.position, other);
            if (was > 1f) Zoom(now / was, (e.position + other) / 2f, e.pressEventCamera);
        }
        fingers[e.pointerId] = e.position;
        var canvas = GetComponentInParent<Canvas>();
        content.anchoredPosition += e.delta / (canvas != null ? canvas.scaleFactor : 1f) / Mathf.Max(1, fingers.Count);
        Clamp();
    }

    public void OnScroll(PointerEventData e) => Zoom(e.scrollDelta.y > 0f ? 1.12f : 1f / 1.12f, e.position, e.enterEventCamera);

    public void OnPointerClick(PointerEventData e)
    {
        if (e.dragging || !RectTransformUtility.ScreenPointToLocalPointInRectangle(content, e.position, e.pressEventCamera, out var at)) return;
        tapped?.Invoke(at);
    }

    void Zoom(float by, Vector2 screen, Camera cam)
    {
        gliding = false;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(View, screen, cam, out var at);
        float scale = Mathf.Clamp(Scale * by, minScale, maxScale);
        content.anchoredPosition = at + (content.anchoredPosition - at) * (scale / Scale);   // what is under the fingers stays there
        content.localScale = new Vector3(scale, scale, 1f);
        Clamp();
    }

    /// <summary>Puts a point of the map at a place of the screen (0, 0 = its middle).</summary>
    public void LookAt(Vector2 point, float scale = 0f, Vector2 at = default, bool glide = false)
    {
        if (scale > 0f) content.localScale = new Vector3(scale, scale, 1f);
        glideTo = at - point * Scale;
        gliding = glide;
        if (glide) return;
        content.anchoredPosition = glideTo;
        Clamp();
    }

    /// <summary>The part of the map in view, in its own units.</summary>
    public Rect Seen()
    {
        var size = View.rect.size / Scale;
        return new Rect(-content.anchoredPosition / Scale - size / 2f, size);
    }

    void Update()
    {
        if (!gliding) return;
        content.anchoredPosition = Vector2.Lerp(content.anchoredPosition, glideTo, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));
        if (Vector2.Distance(content.anchoredPosition, glideTo) < 2f) gliding = false;
        moved?.Invoke();
    }

    void Clamp()
    {
        // the middle of the screen stays over the diamond's box
        var half = content.rect.size * Scale / 2f;
        content.anchoredPosition = new Vector2(Mathf.Clamp(content.anchoredPosition.x, -half.x, half.x), Mathf.Clamp(content.anchoredPosition.y, -half.y, half.y));
        moved?.Invoke();
    }
}
