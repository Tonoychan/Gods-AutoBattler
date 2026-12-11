using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A dark speech bubble that points at the button that caused a message, and hides itself after a few seconds.
/// No button given: it hangs at the top middle of its parent. Built by HyperCasualKit.PCallout.
/// It stays inside the row the button sits in (when that row is wide enough), else inside the screen.
/// </summary>
public class CalloutView : MonoBehaviour
{
    public TMP_Text message;
    [Tooltip("The pointer's fill, drawn over the bubble's outline so the two join (points down; flipped when the bubble sits below).")]
    public RectTransform tail;
    [Tooltip("The pointer's outline, drawn behind the bubble. Moved and flipped with the tail.")]
    public RectTransform tailBack;
    public float seconds = 2.8f;
    [Tooltip("How far the drawn bubble edge sits inside the rect (the sprite's empty border): the pointer is centred on it.")]
    public float edgeInset = 15f;
    [Tooltip("Space between the rect edge and the button.")]
    public float gap = 12f;
    float until;

    public void Say(string msg, RectTransform at = null)
    {
        var c = (RectTransform)transform;
        var parent = (RectTransform)c.parent;
        message.text = msg;
        gameObject.SetActive(true);
        c.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(c);
        until = Time.unscaledTime + seconds;

        var area = parent.rect;
        float w = c.rect.width, h = c.rect.height;
        const float margin = 16f;
        if (at == null)
        {
            c.pivot = new Vector2(0.5f, 1f);
            c.localPosition = new Vector3(area.center.x, area.yMax - 130f, 0f);
            ShowTail(false);
            return;
        }
        var corners = new Vector3[4];
        at.GetWorldCorners(corners);
        Vector2 top = parent.InverseTransformPoint((corners[1] + corners[2]) * 0.5f);
        Vector2 bottom = parent.InverseTransformPoint((corners[0] + corners[3]) * 0.5f);
        bool above = top.y + gap + h < area.yMax - margin;   // no room above: hang it below the button
        var point = above ? top : bottom;

        // keep it within the row the button sits in (a details panel's content), lined up with what is drawn
        // there, so it does not hang past the panel: the span of the row's visible children
        float minX = area.xMin + margin, maxX = area.xMax - margin;
        if (at.parent is RectTransform row)
        {
            float l = float.MaxValue, r = float.MinValue;
            foreach (Transform child in row)
            {
                if (!child.gameObject.activeSelf || child == transform) continue;
                ((RectTransform)child).GetWorldCorners(corners);
                l = Mathf.Min(l, parent.InverseTransformPoint(corners[0]).x);
                r = Mathf.Max(r, parent.InverseTransformPoint(corners[2]).x);
            }
            l -= edgeInset; r += edgeInset;   // the drawn edge sits edgeInset inside the rect
            if (r - l >= w) { minX = Mathf.Max(minX, l); maxX = Mathf.Min(maxX, r); }
        }
        float x = maxX - minX >= w ? Mathf.Clamp(point.x, minX + w / 2f, maxX - w / 2f) : (minX + maxX) / 2f;

        c.pivot = new Vector2(0.5f, above ? 0f : 1f);
        c.localPosition = new Vector3(x, point.y + (above ? gap : -gap), 0f);
        ShowTail(true);
        float tx = Mathf.Clamp(point.x - x, -w / 2f + 60f, w / 2f - 60f);
        foreach (var t in new[] { tail, tailBack })
        {
            if (t == null) continue;
            t.anchorMin = t.anchorMax = new Vector2(0.5f, above ? 0f : 1f);
            t.anchoredPosition = new Vector2(tx, above ? edgeInset : -edgeInset);
            t.localEulerAngles = new Vector3(0f, 0f, above ? 0f : 180f);
        }
    }

    void ShowTail(bool on)
    {
        if (tail != null) tail.gameObject.SetActive(on);
        if (tailBack != null) tailBack.gameObject.SetActive(on);
    }

    public void Hide() => gameObject.SetActive(false);

    void Update()
    {
        if (Time.unscaledTime > until) Hide();
    }
}
