using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

/// <summary>
/// A building in the Town you can tap (a world sprite with a 2D collider; the camera needs a Physics2DRaycaster).
/// It breathes gently (a slow, tiny stretch), swells a little under the pointer and bounces when tapped;
/// tapping it runs onClick (e.g. open the gacha). Scaling is from the pivot, the middle of its footprint.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class TownBuilding : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public string id = "SummonShrine";
    public string displayName = "Summon Shrine";
    public UnityEvent onClick = new UnityEvent();

    [SerializeField] float hoverScale = 1.06f;
    [SerializeField] float pressScale = 0.97f;
    [Tooltip("Idle breathing: how much taller the building gets at its peak (0.01 = 1%).")]
    [SerializeField] float breathe = 0.01f;
    [SerializeField] float breatheSpeed = 1.4f;

    Vector3 baseScale;
    float target = 1f, current = 1f;
    bool hover;
    float phase, bounceAt = -10f, bounceSize = 0.07f, bounceTime = 0.45f;
    SpriteRenderer sr;

    void Awake()
    {
        baseScale = transform.localScale;
        sr = GetComponent<SpriteRenderer>();
        phase = Random.value * 10f;   // buildings don't breathe in step
    }

    void Update()
    {
        current = Mathf.MoveTowards(current, target, Time.unscaledDeltaTime * 1.5f);
        float t = Time.unscaledTime;
        // breathing: a little taller and a touch narrower, and back
        float b = Mathf.Sin(t * breatheSpeed + phase) * breathe;
        // tap bounce: squash, stretch, settle (about 0.45 s)
        float bt = t - bounceAt, squash = 0f;
        if (bt < bounceTime) squash = Mathf.Sin(bt / bounceTime * Mathf.PI * 2f) * bounceSize * (1f - bt / bounceTime);
        float sy = 1f + b - squash, sx = 1f - b * 0.5f + squash * 0.6f;
        transform.localScale = new Vector3(baseScale.x * current * sx, baseScale.y * current * sy, baseScale.z);
        if (sr != null) sr.color = hover ? new Color(1.08f, 1.05f, 1f) : Color.white;
    }

    /// <summary>A build just finished: a bigger, slower squash-and-stretch than a tap.</summary>
    public void Celebrate() { bounceAt = Time.unscaledTime; bounceSize = 0.12f; bounceTime = 0.6f; }

    public void OnPointerEnter(PointerEventData e) { hover = true; target = hoverScale; }
    public void OnPointerExit(PointerEventData e) { hover = false; target = 1f; }
    public void OnPointerDown(PointerEventData e) { target = pressScale; }
    public void OnPointerUp(PointerEventData e) { target = hover ? hoverScale : 1f; }

    public void OnPointerClick(PointerEventData e)
    {
        if (TownCamera.Dragged) return;   // the press panned the map: not a tap
        bounceAt = Time.unscaledTime; bounceSize = 0.07f; bounceTime = 0.45f;
        var lib = BattleFxLibrary.Instance;
        BattleSfx.Play(lib != null ? lib.uiClick : null);
        onClick?.Invoke();
    }
}
