using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The new player's first 7 days (design board "New player 7-day tasks"): the point track with its chests and the hero
/// on top, the days on the left, the day's tasks on the right. NewPlayerScreen fills it in; built by HyperCasualKit.NewPlayer.cs.</summary>
public class NewPlayerView : MonoBehaviour
{
    [Serializable] public class DayTab { public Button button; public Image back; public TMP_Text title, count; public GameObject locked, dot; public TMP_Text dotText; }
    [Serializable] public class TaskRow { public GameObject root; public Image back, icon; public TMP_Text text, progressText, points, state; public UiProgressBar bar; public Button go, claim; }
    [Serializable] public class Chest { public GameObject root; public Button tap; public Image art; public TMP_Text points, state; public Button claim; }

    public Button back;
    public TMP_Text title, nextDay, ends;

    [Header("The track")]
    public TMP_Text points, goal;
    public UiProgressBar bar;
    public Chest[] chests;
    public Sprite[] chestArt;
    public Sprite openChest;

    [Header("The hero")]
    public Image heroArt;
    public TMP_Text heroName, heroPoints, heroState;
    public Button heroClaim, heroTap;

    [Header("Days and tasks")]
    public DayTab[] days;
    public TaskRow[] tasks;
    public PowerSurgeView.KindIcon[] icons;
    public Color dayOn, dayOpen, dayLocked, taskOpen, taskReady, taskDone;
    [Tooltip("The bolt that flies from a claimed task into the points.")] public RectTransform flyIcon;

    public CalloutView callout;

    /// <summary>Called once a second while open.</summary>
    public Action tick;
    float next;

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 1f;
        tick?.Invoke();
    }
}
