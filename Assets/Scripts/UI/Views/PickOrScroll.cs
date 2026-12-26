using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// On a card in a scrolling strip (the Lineup roster): a drag along the strip scrolls it, a drag across it picks the card
/// up (began / moved / ended), so heroes can be dragged onto the grid without losing the scrolling.
/// </summary>
public class PickOrScroll : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public ScrollRect scroll;
    public Action<PointerEventData> began, moved, ended;
    /// <summary>False: every drag scrolls (e.g. while a tutorial waits for taps).</summary>
    public Func<bool> canPick = () => true;
    bool picking;

    public void OnInitializePotentialDrag(PointerEventData e) { if (scroll != null) scroll.OnInitializePotentialDrag(e); }

    public void OnBeginDrag(PointerEventData e)
    {
        var d = e.delta;
        bool along = scroll != null && (scroll.horizontal ? Mathf.Abs(d.x) >= Mathf.Abs(d.y) : Mathf.Abs(d.y) >= Mathf.Abs(d.x));
        picking = !along && canPick();
        if (picking) began?.Invoke(e);
        else if (scroll != null) scroll.OnBeginDrag(e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (picking) moved?.Invoke(e);
        else if (scroll != null) scroll.OnDrag(e);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (picking) { picking = false; ended?.Invoke(e); }
        else if (scroll != null) scroll.OnEndDrag(e);
    }
}
