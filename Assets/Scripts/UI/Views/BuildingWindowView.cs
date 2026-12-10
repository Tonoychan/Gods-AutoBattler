using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared parts of a building's own screen (a framed popup with a title, a level line and a close button).</summary>
public class BuildingWindowView : MonoBehaviour
{
    public Button dim, close;
    public RectTransform window;
    public TMP_Text title, subtitle;
}
