using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Power Surge (design board "Power Surge"): the days along the top, what scores today on the left, the chests in the
/// middle, the boards on the right. PowerSurgeScreen fills it in; built by HyperCasualKit.PowerSurge.cs.</summary>
public class PowerSurgeView : MonoBehaviour
{
    [Serializable] public class DayTab { public Image back; public TMP_Text title, sub; }
    [Serializable] public class ItemRow { public GameObject root; public Image icon; public TMP_Text text, points; public Button go; }
    [Serializable] public class Chest { public GameObject root; public Button tap; public Image art; public TMP_Text points, state; public Button claim; }
    [Serializable] public class KindIcon { public string kind; public Sprite icon; }

    public Button back;
    public TMP_Text title, timer;
    public DayTab[] days;
    public Color dayDone, dayNow, dayLater, dayNowText = Color.white, dayText;

    [Header("What scores today")]
    public TMP_Text theme, nextTheme;
    public ItemRow[] items;
    public KindIcon[] icons;

    [Header("Chests")]
    public TMP_Text points, toNext;
    public UiProgressBar bar;
    public Chest[] chests;
    [Tooltip("Closed chests, small to big; then the open one.")] public Sprite[] chestArt;
    public Sprite openChest;
    public TMP_Text insideLabel;
    public RectTransform inside;
    public RewardTileView tilePrefab;

    [Header("Boards")]
    public Button todayTab, totalTab, rankRewards;
    public Image todayBack, totalBack;
    public TMP_Text todayLabel, totalLabel, emptyBoard;
    public Color tabOn, tabOff, tabOnText = Color.white, tabOffText;
    public BoardRowView rowTemplate, mine;
    public RectTransform rows;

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
