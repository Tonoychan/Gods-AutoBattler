using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One event on the Events calendar: its face and name, and a bar from its first day to its last.</summary>
public class CalendarRowView : MonoBehaviour
{
    public Image stripe, tint, art;
    public TMP_Text title;
    [Tooltip("The bar's x anchors are the days it covers (0..1 over the shown days).")]
    public RectTransform bar;
    public Button barButton;
    public Image barImage;
    public TMP_Text barText;
}
