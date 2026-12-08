using UnityEngine;

/// <summary>
/// Scales a backdrop sprite (uniformly, from its built size) so it always covers the camera's view, on any screen
/// shape: no bare edges on 20:9 phones or 4:3 tablets. Never shrinks it below the size it was placed at.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class BackdropCover : MonoBehaviour
{
    SpriteRenderer sr;
    Vector3 baseScale;
    int lastW, lastH;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        baseScale = transform.localScale;
    }

    void LateUpdate()
    {
        if (Screen.width == lastW && Screen.height == lastH) return;
        lastW = Screen.width;
        lastH = Screen.height;
        Fit();
    }

    /// <summary>Fits now (call after changing the sprite).</summary>
    public void Fit()
    {
        var cam = Camera.main;
        if (cam == null || sr == null || sr.sprite == null) return;
        transform.localScale = baseScale;
        Vector2 size = sr.bounds.size;
        float viewH = cam.orthographicSize * 2f, viewW = viewH * cam.aspect;
        float k = Mathf.Max(1f, viewW / Mathf.Max(0.01f, size.x), viewH / Mathf.Max(0.01f, size.y));
        transform.localScale = baseScale * k;   // grows from the sprite's pivot (the art's centre)
    }
}
