using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Scrollable battle log. Follows new lines while you're at the bottom; if you scroll up to read,
/// it stays where you are.
/// </summary>
public class BattleLog : MonoBehaviour
{
    [SerializeField] TMP_Text text;
    [SerializeField] ScrollRect scrollRect;
    [SerializeField, Min(10)] int maxLines = 500;

    readonly List<string> lines = new List<string>();
    /// <summary>Every line so far (the result screen lays them out as round cards).</summary>
    public IReadOnlyList<string> Lines => lines;

    public void Add(string line)
    {
        bool follow = IsAtBottom();
        lines.Add(line);
        if (lines.Count > maxLines) lines.RemoveRange(0, lines.Count - maxLines);
        Rebuild(follow);
    }

    // the panel may be hidden while the fight runs: when it opens it shows the fight from its first line (user);
    // scrolled to the bottom it follows new lines again
    void OnEnable() => ToTop();

    public void Clear()
    {
        lines.Clear();
        ToTop();
    }

    void ToTop()
    {
        Rebuild(false);
        if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
    }

    bool IsAtBottom()
    {
        if (scrollRect == null || scrollRect.content == null) return true;
        var content = scrollRect.content.rect.height;
        var view = scrollRect.viewport != null ? scrollRect.viewport.rect.height : content;
        return content <= view + 1f || scrollRect.verticalNormalizedPosition <= 0.02f;
    }

    void Rebuild(bool scrollToBottom)
    {
        if (text != null) text.text = string.Join("\n", lines);
        if (scrollRect == null) return;
        LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);
        if (scrollToBottom) scrollRect.verticalNormalizedPosition = 0f;
    }
}
