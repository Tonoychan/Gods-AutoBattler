using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Makes a button feel alive: grows a little on hover, squishes when pressed, springs back, and plays the
/// UI hover / click sounds of the BattleFxLibrary. Optional idle pulse to draw the eye (e.g. the FIGHT button).
/// Runs on unscaled time, so it behaves the same at every battle speed.
/// Writes the scale only while it is still moving, so resting buttons don't make the canvas rebuild every frame
/// (a real cost on phones).
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UiButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    [SerializeField] float hoverScale = 1.06f;
    [SerializeField] float pressScale = 0.93f;
    [SerializeField] float speed = 18f;
    [Tooltip("Gentle breathing while the button is clickable and nobody is hovering it.")]
    [SerializeField] bool idlePulse;
    [SerializeField] float pulseAmount = 0.035f;
    [SerializeField] float pulseSpeed = 3f;
    [SerializeField] bool sounds = true;

    Selectable selectable;
    Vector3 baseScale = Vector3.one;
    bool hover, pressed;
    float scale = 1f;
    TMP_Text label;
    Color labelColor;
    bool? wasInteractable;

    bool Interactable => selectable == null || selectable.IsInteractable();

    /// <summary>How much it grows on hover (e.g. 1.03 for cards in a scrolling grid, so they stay inside it).</summary>
    public float HoverScale { get => hoverScale; set => hoverScale = value; }

    /// <summary>Fades the button's own label while it can't be pressed, so a disabled button reads as disabled.</summary>
    public void DimLabelWhenDisabled(TMP_Text text)
    {
        label = text;
        wasInteractable = null;
    }

    void Awake()
    {
        selectable = GetComponent<Selectable>();
        baseScale = transform.localScale;
    }

    void OnDisable()
    {
        hover = pressed = false;
        scale = 1f;
        transform.localScale = baseScale;
    }

    void Update()
    {
        bool on = Interactable;
        if (label != null && wasInteractable != on)
        {
            if (!on)
            {
                labelColor = label.color;
                label.color = new Color(labelColor.r, labelColor.g, labelColor.b, labelColor.a * 0.45f);
            }
            else if (wasInteractable == false) label.color = labelColor;
            wasInteractable = on;
        }

        float target = 1f;
        if (on)
        {
            if (pressed) target = pressScale;
            else if (hover) target = hoverScale;
            else if (idlePulse) target = 1f + pulseAmount * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed));
        }
        if (Mathf.Abs(scale - target) < 0.0005f)
        {
            if (scale == target) return;   // at rest: touch nothing
            scale = target;
        }
        else scale = Mathf.Lerp(scale, target, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
        transform.localScale = baseScale * scale;
    }

    public void OnPointerEnter(PointerEventData e)
    {
        // touch screens send enter with every tap: no hover sound there, the click sound follows anyway
        hover = true;
        if (sounds && Interactable && !Application.isMobilePlatform) BattleSfx.PlayUi(Lib != null ? Lib.uiHover : null);
    }

    public void OnPointerExit(PointerEventData e) { hover = false; pressed = false; }
    public void OnPointerDown(PointerEventData e) { if (Interactable) pressed = true; }

    public void OnPointerUp(PointerEventData e)
    {
        if (pressed) scale = hoverScale + (hoverScale - 1f) * 0.8f;   // little overshoot on release
        pressed = false;
        if (Application.isMobilePlatform) hover = false;   // a finger lifting is no hover: don't stay grown
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (sounds && Interactable) BattleSfx.PlayUi(Lib != null ? Lib.uiClick : null);
    }

    static BattleFxLibrary Lib => BattleFxLibrary.Instance;
}
