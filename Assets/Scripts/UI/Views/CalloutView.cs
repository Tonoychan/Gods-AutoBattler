using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A dark speech bubble that points at the button that caused a message, and hides itself after a few seconds.
/// No button given: it hangs at the top middle of its parent. Built by HyperCasualKit.PCallout.
/// </summary>
public class CalloutView : MonoBehaviour
{
    public TMP_Text message;
    [Tooltip("The pointer (points down at the button; flipped when the bubble sits below).")] public RectTransform tail;
    public float seconds = 2.8f;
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
        const float gap = 22f, margin = 16f;
        if (at == null)
        {
            c.pivot = new Vector2(0.5f, 1f);
            c.localPosition = new Vector3(area.center.x, area.yMax - 130f, 0f);
            tail.gameObject.SetActive(false);
            return;
        }
        var corners = new Vector3[4];
        at.GetWorldCorners(corners);
        Vector2 top = parent.InverseTransformPoint((corners[1] + corners[2]) * 0.5f);
        Vector2 bottom = parent.InverseTransformPoint((corners[0] + corners[3]) * 0.5f);
        bool above = top.y + gap + h < area.yMax - margin;   // no room above: hang it below the button
        var point = above ? top : bottom;
        float x = Mathf.Clamp(point.x, area.xMin + margin + w / 2f, area.xMax - margin - w / 2f);
        c.pivot = new Vector2(0.5f, above ? 0f : 1f);
        c.localPosition = new Vector3(x, point.y + (above ? gap : -gap), 0f);
        tail.gameObject.SetActive(true);
        tail.anchorMin = tail.anchorMax = new Vector2(0.5f, above ? 0f : 1f);
        tail.anchoredPosition = new Vector2(Mathf.Clamp(point.x - x, -w / 2f + 30f, w / 2f - 30f), above ? -10f : 10f);
        tail.localEulerAngles = new Vector3(0f, 0f, above ? 0f : 180f);
    }

    public void Hide() => gameObject.SetActive(false);

    void Update()
    {
        if (Time.unscaledTime > until) Hide();
    }
}
