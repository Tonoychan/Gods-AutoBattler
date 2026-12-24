using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Events group of the Events screen (canvas "Events: tabs + calendar"): a strip of tabs, Calendar first and
/// then one per event; Calendar shows the coming days, an event's tab its card. Built by HyperCasualKit.LiveEvents.cs
/// (Rebuild Events Screen); LiveEventsPage fills it in.</summary>
public class LiveEventsView : MonoBehaviour
{
    [Tooltip("The open event's card (its On, Coming or Locked look).")] public EventCardView headline;
    public TMP_Text empty;
    public Sprite openButton, soonButton, tabOn, tabOff;

    [Header("Tab strip")]
    public ScrollRect tabScroll;
    public RectTransform tabContent;
    [Tooltip("Inactive template, cloned per tab.")] public EventTabView tabTemplate;
    [Tooltip("Gold arrow at the strip's end: the next tab.")] public Button nextTab;

    [Header("An event's tab: beside its card, what it is (EventInfo)")]
    public TMP_Text infoTitle, whenText, whoText, levelText, howText, rewardsText;

    [Header("Pages")]
    public GameObject calendar, eventPage;

    [Header("Calendar")]
    public TMP_Text calendarSub;
    [Tooltip("Day headers, week labels and the today column: their x anchors are set to the days they cover.")]
    public RectTransform days, weeks;
    public TMP_Text dayTemplate, weekTemplate;
    public RectTransform todayColumn;
    public RectTransform rows;
    [Tooltip("Inactive template, cloned per event.")] public CalendarRowView rowTemplate;
}
