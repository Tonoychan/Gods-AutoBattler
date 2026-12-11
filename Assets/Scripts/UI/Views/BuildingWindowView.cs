using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared parts of a building's own screen (a parchment popup with a title, a level line and a close button).</summary>
public class BuildingWindowView : MonoBehaviour
{
    [Tooltip("Null in the parchment popup: only the X closes it.")] public Button dim;
    public Button close;
    public RectTransform window;
    public TMP_Text title, subtitle;
    public CalloutView callout;
}
