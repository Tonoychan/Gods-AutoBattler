using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The tutorial overlay: dims the screen except a round spot over one target, points at it, and lets only that spot
/// be tapped. Vishvakarma talks from the bottom-left. With no target the whole screen is the tap.
/// </summary>
public class OnboardingOverlay
{
    const int Tex = 512;   // dim texture size; the dim image spans ~2x the screen so the hole can sit anywhere
    readonly RectTransform canvasRoot;
    readonly OnboardingView v;
    Action onTap;
    int shown;   // bumps on every Show / Block / Hide: a delayed step that is no longer current doesn't appear
    Vector2 pointerHome, pointerHome2;
    float pointerBob = 1f, pointerBob2 = 1f;   // +1: arrow above the target pointing down; -1: below it pointing up
    RectTransform ring2, pointer2;             // a second mark, made on first use (ShowBoth)
    readonly Vector2 guidePos, bubblePos;

    public bool IsOpen => v.gameObject.activeSelf;
    /// <summary>The speech bubble (what coins fly out of) and how long a step waits before it shows.</summary>
    public RectTransform Bubble => v.bubble;
    public float StepDelay => v.stepDelay;

    public OnboardingOverlay(RectTransform canvasRoot)
    {
        this.canvasRoot = canvasRoot;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.onboarding, canvasRoot, false);
        v.name = "Onboarding";
        UiKit.Stretch((RectTransform)v.transform);
        v.ring.sprite = MakeSprite(r => Mathf.Clamp01(1f - Mathf.Abs(r - Tex * 0.44f) / 10f));
        v.catcher.onClick.AddListener(() => { var a = onTap; onTap = null; a?.Invoke(); });
        if (v.skip != null) v.skip.onClick.AddListener(() => Skip?.Invoke());
        v.tick = Tick;
        guidePos = v.guide.rectTransform.anchoredPosition;
        bubblePos = v.bubble.anchoredPosition;
        v.stepDelay = BlueprintOnboarding.StepDelaySeconds;
        BlueprintOnboarding.ApplyGuidePortrait(v.guide);
        v.gameObject.SetActive(false);
    }

    /// <summary>Vishvakarma and his bubble sit bottom-left, or bottom-right when the target is on the left half or under them.</summary>
    void PlaceGuide(Rect? target)
    {
        var g = v.guide.rectTransform;
        var guideRect = new Rect(guidePos, new Vector2(g.sizeDelta.x * 0.8f, g.sizeDelta.y));   // the art is narrower than its box
        var bubbleRect = new Rect(bubblePos, v.bubble.sizeDelta);
        // opposite the target: a target on the left half puts him on the right (user: at any screen width, not only when they touch)
        bool right = target is Rect t && (t.center.x < canvasRoot.rect.width * 0.5f || guideRect.Overlaps(t) || bubbleRect.Overlaps(t));
        foreach (var (rt, pos) in new[] { (g, guidePos), (v.bubble, bubblePos) })
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(right ? 1f : 0f, 0f);
            rt.anchoredPosition = new Vector2(right ? -pos.x : pos.x, pos.y);
        }
        // on the right he is mirrored so he still faces his bubble; the flip turns him about the pivot (his right
        // edge), so slide him back by his width
        g.localScale = new Vector3(right ? -1f : 1f, 1f, 1f);
        if (right) g.anchoredPosition -= new Vector2(g.sizeDelta.x, 0f);
    }

    /// <summary>
    /// Shows a step after the view's stepDelay (taps are blocked meanwhile). target: a rect in canvas units (bottom-left
    /// origin), worked out when the step appears; null makes the whole screen the tap.
    /// </summary>
    public void Show(string message, Func<Rect?> target, Action tap, bool tapAnywhere = false)
    {
        Block();
        int id = shown;
        v.StartCoroutine(ShowLater(id, message, target, tap, tapAnywhere));
    }

    IEnumerator ShowLater(int id, string message, Func<Rect?> target, Action tap, bool tapAnywhere)
    {
        if (v.stepDelay > 0f) yield return new WaitForSecondsRealtime(v.stepDelay);
        if (id != shown) yield break;
        Canvas.ForceUpdateCanvases();
        Apply(message, target?.Invoke(), tap, tapAnywhere);
    }

    /// <summary>Points at two things at once (both rings lit, both pointers); any tap continues.</summary>
    public void ShowBoth(string message, Func<Rect?> a, Func<Rect?> b, Action tap)
    {
        Block();
        int id = shown;
        v.StartCoroutine(ShowBothLater(id, message, a, b, tap));
    }

    IEnumerator ShowBothLater(int id, string message, Func<Rect?> a, Func<Rect?> b, Action tap)
    {
        if (v.stepDelay > 0f) yield return new WaitForSecondsRealtime(v.stepDelay);
        if (id != shown) yield break;
        Canvas.ForceUpdateCanvases();
        Rect? ra = a?.Invoke(), rb = b?.Invoke();
        if (ra is not Rect r1 || rb is not Rect r2) { Apply(message, ra ?? rb, tap, true); yield break; }
        // the dim's one hole covers both; the second ring and pointer copy the first
        var both = Rect.MinMaxRect(Mathf.Min(r1.xMin, r2.xMin), Mathf.Min(r1.yMin, r2.yMin), Mathf.Max(r1.xMax, r2.xMax), Mathf.Max(r1.yMax, r2.yMax));
        Apply(message, both, tap, true);
        PlaceGuide(null);   // the joined spot covers both sides; on the left the bubble stays clear of the right-hand mark
        v.bubble.anchoredPosition += new Vector2(-120f, 200f);   // up and left, off a building low in the middle (Academy)
        Mark(v.ring.rectTransform, v.pointer, r1, out pointerHome, out pointerBob);
        if (ring2 == null)
        {
            ring2 = (RectTransform)UnityEngine.Object.Instantiate(v.ring.gameObject, v.ring.transform.parent, false).transform;
            pointer2 = (RectTransform)UnityEngine.Object.Instantiate(v.pointer.gameObject, v.pointer.transform.parent, false).transform;
            ring2.SetSiblingIndex(v.ring.transform.GetSiblingIndex() + 1);
        }
        Mark(ring2, pointer2, r2, out pointerHome2, out pointerBob2);
        v.pointer.gameObject.SetActive(true);
        ring2.gameObject.SetActive(true);
        pointer2.gameObject.SetActive(true);
        Tick();
    }

    void Mark(RectTransform ring, RectTransform pointer, Rect t, out Vector2 home, out float bob)
    {
        ring.anchorMin = ring.anchorMax = pointer.anchorMin = pointer.anchorMax = Vector2.zero;
        ring.anchoredPosition = t.center;
        ring.sizeDelta = t.size * 1.15f * 1.1f;
        bool nearTop = t.yMax + 150f > canvasRoot.rect.height;
        bob = nearTop ? -1f : 1f;
        home = new Vector2(t.center.x, nearTop ? t.yMin - 70f : t.yMax + 70f);
        pointer.localEulerAngles = new Vector3(0f, 0f, nearTop ? -90f : 90f);
    }

    /// <summary>Only blocks taps: nothing drawn (a fight the player just watches).</summary>
    public void Block()
    {
        shown++;
        onTap = null;
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Parts(false);
    }

    void Parts(bool on)
    {
        foreach (var go in new GameObject[] { v.dim.gameObject, v.ring.gameObject, v.pointer.gameObject, v.catcher.gameObject, v.guide.gameObject, v.bubble.gameObject })
            go.SetActive(on);
        if (ring2 != null) { ring2.gameObject.SetActive(false); pointer2.gameObject.SetActive(false); }   // only ShowBoth lights them
    }

    /// <summary>What Skip does, and when it shows (null: never, as in the Lineup and Battle scenes).</summary>
    public Action Skip;
    public Func<bool> CanSkip;

    /// <summary>The Skip button's text ("Skip", then "Tap again" to confirm).</summary>
    public void SkipLabel(string text) { if (v.skipLabel != null) v.skipLabel.text = text; }

    void Apply(string message, Rect? target, Action tap, bool tapAnywhere)
    {
        Parts(true);
        if (v.skip != null) { v.skip.gameObject.SetActive(Skip != null && (CanSkip?.Invoke() ?? true)); v.skip.transform.SetAsLastSibling(); }
        onTap = tap;
        v.transform.SetAsLastSibling();
        v.text.text = message;
        v.hint.gameObject.SetActive(target == null || tapAnywhere);
        PlaceGuide(target);
        var catcher = (RectTransform)v.catcher.transform;
        var dim = v.dim.rectTransform;
        var ring = v.ring.rectTransform;
        float span = Mathf.Max(canvasRoot.rect.width, canvasRoot.rect.height) * 2.2f;
        dim.sizeDelta = new Vector2(span, span);
        dim.anchorMin = dim.anchorMax = ring.anchorMin = ring.anchorMax = catcher.anchorMin = catcher.anchorMax = Vector2.zero;
        if (target is Rect t)
        {
            var size = t.size * 1.15f;
            float hole = Mathf.Max(size.x, size.y) * 0.5f / span * Tex;   // in texels
            SetDim(hole);
            dim.anchoredPosition = ring.anchoredPosition = catcher.anchoredPosition = t.center;
            ring.sizeDelta = size * 1.1f;
            catcher.sizeDelta = t.size;
            bool nearTop = t.yMax + 150f > canvasRoot.rect.height;
            pointerBob = nearTop ? -1f : 1f;
            pointerHome = new Vector2(t.center.x, nearTop ? t.yMin - 70f : t.yMax + 70f);
            v.pointer.localEulerAngles = new Vector3(0f, 0f, nearTop ? -90f : 90f);
            v.ring.gameObject.SetActive(true);
            v.pointer.gameObject.SetActive(!tapAnywhere);
            if (!tapAnywhere) KeepBubbleOffPointer();
            if (tapAnywhere)   // the spot is only shown: any tap continues
            {
                catcher.anchorMin = Vector2.zero; catcher.anchorMax = Vector2.one;
                catcher.sizeDelta = Vector2.zero; catcher.anchoredPosition = Vector2.zero;
            }
        }
        else
        {
            SetDim(0f);
            dim.anchoredPosition = canvasRoot.rect.size * 0.5f;
            catcher.anchorMin = Vector2.zero; catcher.anchorMax = Vector2.one;
            catcher.sizeDelta = Vector2.zero; catcher.anchoredPosition = Vector2.zero;
            v.ring.gameObject.SetActive(false);
            v.pointer.gameObject.SetActive(false);
        }
        Tick();
    }

    /// <summary>The bubble moves up (or down) out of the arrow's way, so the arrow over a low button stays visible (user).</summary>
    void KeepBubbleOffPointer()
    {
        var b = RectOf(v.bubble);
        var s = v.pointer.rect.size;   // turned 90 degrees: width and height swap
        var p = new Rect(pointerHome - new Vector2(s.y, s.x) * 0.5f, new Vector2(s.y, s.x));
        if (pointerBob > 0f) p.yMax += 14f; else p.yMin -= 14f;   // its bob
        if (!b.Overlaps(p)) return;
        float dy = pointerBob > 0f ? p.yMax + 10f - b.yMin : p.yMin - 10f - b.yMax;
        v.bubble.anchoredPosition += new Vector2(0f, dy);
    }

    void SetDim(float hole)
    {
        if (v.dim.sprite != null) UnityEngine.Object.Destroy(v.dim.sprite.texture);
        v.dim.sprite = MakeSprite(r => hole <= 0f ? 0.82f : Mathf.SmoothStep(0f, 0.82f, Mathf.InverseLerp(hole - 3f, hole + 6f, r)));
    }

    public void Hide() { shown++; onTap = null; v.gameObject.SetActive(false); }

    /// <summary>Pulses the ring and bobs the pointer.</summary>
    public void Tick()
    {
        if (!IsOpen) return;
        float s = Mathf.Sin(Time.unscaledTime * 6f);
        v.ring.color = new Color(1f, 0.83f, 0.42f, 0.65f + 0.35f * s);
        v.pointer.anchorMin = v.pointer.anchorMax = Vector2.zero;
        v.pointer.anchoredPosition = pointerHome + new Vector2(0f, 14f * pointerBob * Mathf.Abs(s));
        if (ring2 != null && ring2.gameObject.activeSelf)
        {
            ring2.GetComponent<UnityEngine.UI.Image>().color = v.ring.color;
            pointer2.anchoredPosition = pointerHome2 + new Vector2(0f, 14f * pointerBob2 * Mathf.Abs(s));
        }
    }

    /// <summary>A UI element's rect in canvas units.</summary>
    public Rect RectOf(RectTransform rt)
    {
        var c = new Vector3[4];
        rt.GetWorldCorners(c);
        var cam = rt.GetComponentInParent<Canvas>().renderMode == RenderMode.ScreenSpaceOverlay ? null : Camera.main;
        return ScreenRect(RectTransformUtility.WorldToScreenPoint(cam, c[0]), RectTransformUtility.WorldToScreenPoint(cam, c[2]));
    }

    /// <summary>A world-space object's bounds (e.g. a building's collider) in canvas units.</summary>
    public Rect RectOf(Bounds b)
    {
        var cam = Camera.main;
        return ScreenRect(cam.WorldToScreenPoint(b.min), cam.WorldToScreenPoint(b.max));
    }

    Rect ScreenRect(Vector2 a, Vector2 b)
    {
        float k = canvasRoot.GetComponentInParent<Canvas>().scaleFactor;
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x) / k, Mathf.Min(a.y, b.y) / k, Mathf.Max(a.x, b.x) / k, Mathf.Max(a.y, b.y) / k);
    }

    static Sprite MakeSprite(Func<float, float> alphaAtRadius)
    {
        var t = new Texture2D(Tex, Tex, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[Tex * Tex];
        for (int y = 0; y < Tex; y++)
            for (int x = 0; x < Tex; x++)
            {
                float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(Tex * 0.5f, Tex * 0.5f));
                px[y * Tex + x] = new Color32(255, 255, 255, (byte)(255 * alphaAtRadius(r)));
            }
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, Tex, Tex), new Vector2(0.5f, 0.5f));
    }
}
