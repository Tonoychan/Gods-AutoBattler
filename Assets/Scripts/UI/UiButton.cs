using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A Button whose label fades with it while it can't be pressed. The fade happens in the same call that changes the
/// state (not a frame later), so lists that rebuild their buttons (the alliance panels refresh every second) never
/// flash a bright label or the normal colour before the disabled look.
/// </summary>
public class UiButton : Button
{
    [SerializeField] TMP_Text label;
    UnityEngine.Color labelColor;
    bool dimmed;

    public void SetLabel(TMP_Text text) => label = text;

    protected override void DoStateTransition(SelectionState state, bool instant)
    {
        base.DoStateTransition(state, instant);
        if (label == null) return;
        bool disabled = state == SelectionState.Disabled;
        if (disabled == dimmed) return;
        if (disabled)
        {
            labelColor = label.color;
            label.color = new UnityEngine.Color(labelColor.r, labelColor.g, labelColor.b, labelColor.a * 0.45f);
        }
        else label.color = labelColor;
        dimmed = disabled;
    }
}
