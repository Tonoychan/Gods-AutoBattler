using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Events (opened from the Town's Events button): tabs along the top, as on the Quests screen. Calendar is the
/// Daily Sign-in (Design board "Calendar"), Live the running events. EventsScreen fills
/// it in. Built by Tools > UI > Parchment > Rebuild Events Screen.
/// </summary>
public class EventsView : MonoBehaviour
{
    public Button back;
    [Tooltip("Events, PvP or Calendar: the screen shows one group of tabs (EventsScreen).")] public TMP_Text title;
    [Tooltip("Countdown at the top right (Calendar tab only).")]
    public GameObject timerPill;
    public TMP_Text timer;

    [Header("Tabs (Live, Calendar, Arena, Unranked, Ranked)")]
    public Button[] tabs;
    public Image[] tabImages;
    public TMP_Text[] tabLabels;
    public GameObject[] tabBadges;
    [Tooltip("One page per tab.")]
    public GameObject[] pages;
    public Sprite tabOn, tabOff;
    public Color tabOnText = new Color(0.29f, 0.21f, 0.15f), tabOffText = Color.white;

    public LiveEventsView live;
    [Tooltip("The player's event tokens on the Live tab: opens the token shop.")] public Button tokens;
    public TMP_Text tokensText;

    [Header("Calendar: the month's hero")]
    public Image heroArt;
    public TMP_Text heroTag, heroName, heroNote, progressText, makeUpNote;
    public UiProgressBar progress;

    [Header("Calendar: days")]
    public GridLayoutGroup grid;
    public CalendarDayView dayPrefab;
    public RewardTileView tilePrefab;
    [Range(0.3f, 1f)] public float tileScale = 0.78f;

    [Header("Arena, Unranked, Ranked pages")]
    public ArenaPageView arena;
    public PvpPageView unranked, ranked;

    public CalloutView callout;

    /// <summary>Called once a second while open (the countdown).</summary>
    public Action tick;
    float next;

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 1f;
        tick?.Invoke();
    }
}
