using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Tells when something is dragged, beside a Button that takes the taps.</summary>
public class DragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public Action<PointerEventData> began, moved, ended;

    public void OnBeginDrag(PointerEventData e) => began?.Invoke(e);
    public void OnDrag(PointerEventData e) => moved?.Invoke(e);
    public void OnEndDrag(PointerEventData e) => ended?.Invoke(e);
}
