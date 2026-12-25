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
    [Tooltip("Size of each reward icon shown after the text.")] public float rewardSize = 72f;
    float until;
    readonly System.Collections.Generic.List<GameObject> slots = new System.Collections.Generic.List<GameObject>();

    public void Say(string msg, RectTransform at = null) => Say(msg, at, null);

    /// <summary>The message followed by reward icons (the shared reward tile), so rewards aren't spelled out as text.</summary>
    public void Say(string msg, RectTransform at, System.Collections.Generic.IList<RewardItem> rewards)
    {
        var c = (RectTransform)transform;
        var parent = (RectTransform)c.parent;
        message.text = msg;
        ShowRewards(rewards);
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

    void ShowRewards(System.Collections.Generic.IList<RewardItem> rewards)
    {
        int n = rewards?.Count ?? 0;
        var tilePrefab = UiScreens.Instance != null ? UiScreens.Instance.rewardTile : null;
        if (tilePrefab == null) n = 0;
        if (n > 0 && TryGetComponent<HorizontalLayoutGroup>(out var row)) { row.spacing = 14f; row.childAlignment = TextAnchor.MiddleCenter; }
        while (slots.Count < n)
        {
            var slot = new GameObject("Reward", typeof(RectTransform), typeof(LayoutElement));
            slot.transform.SetParent(transform, false);
            var le = slot.GetComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = rewardSize;
            var tile = Instantiate(tilePrefab, slot.transform, false);
            var rt = (RectTransform)tile.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.localScale = Vector3.one * (rewardSize / Mathf.Max(1f, rt.rect.width));
            slots.Add(slot);
        }
        for (int i = 0; i < slots.Count; i++)
        {
            slots[i].SetActive(i < n);
            if (i < n) slots[i].GetComponentInChildren<RewardTileView>(true).Show(rewards[i]);
        }
    }

    void ShowTail(bool on)
    {
        if (tail != null) tail.gameObject.SetActive(on);
        if (tailBack != null) tailBack.gameObject.SetActive(on);
    }

    public void Hide() => gameObject.SetActive(false);

    bool pinned, pinRight;

    /// <summary>
    /// A marker that stays: on a copy made a child of what it marks (Instantiate(callout, target)), above it, the tail
    /// pointing down at it, bobbing a little; it never hides and lets taps through. The "YOU" on the Trimurti tower,
    /// Moksha Patam's board and the Relic Labyrinth's map.
    /// </summary>
    public void Pin(string msg, float scale = 0.7f, bool right = false)
    {
        pinned = true;
        pinRight = right;
        message.text = msg;
        ShowRewards(null);
        gameObject.SetActive(true);
        var c = (RectTransform)transform;
        // above what it marks, or right of it (in a list row, where above would cover the row before)
        c.anchorMin = c.anchorMax = right ? new Vector2(1f, 0.5f) : new Vector2(0.5f, 1f);
        c.pivot = right ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0f);
        c.localScale = Vector3.one * scale;
        c.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(c);
        ShowTail(true);
        foreach (var t in new[] { tail, tailBack })
        {
            if (t == null) continue;
            t.anchorMin = t.anchorMax = right ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0f);
            t.anchoredPosition = right ? new Vector2(edgeInset, 0f) : new Vector2(0f, edgeInset);
            t.localEulerAngles = new Vector3(0f, 0f, right ? -90f : 0f);   // the tail points down; turned, it points left
        }
        foreach (var g in GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        Update();
    }

    void Update()
    {
        if (pinned)
        {
            float bob = gap + Mathf.Sin(Time.unscaledTime * 3f) * 5f;
            ((RectTransform)transform).anchoredPosition = pinRight ? new Vector2(bob, 0f) : new Vector2(0f, bob);
            return;
        }
        if (Time.unscaledTime > until) Hide();
    }
}
