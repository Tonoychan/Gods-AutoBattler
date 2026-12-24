using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One event on the Live tab, as the large card or a row. LiveEventsPage fills it in.</summary>
public class EventCardView : MonoBehaviour
{
    [Tooltip("Takes the event's colour.")] public Image tint;
    public Image art;
    public TMP_Text title, sub, timer, status;
    [Tooltip("Hidden while the event has no progress to show.")] public UiProgressBar bar;
    public TMP_Text barText;
    public Button open;
    public Image openImage;
    public TMP_Text openLabel;
    public GameObject badge;
    public TMP_Text badgeText;
    [Header("State look (On now, Coming, Locked)")]
    public Image tagBg;
    public TMP_Text tagText;
    public GameObject timerPill, lockIcon;
}
