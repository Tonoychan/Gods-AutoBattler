using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Alliance Duel (phase 3 design board): both alliances and their points on top, the week's days under them, then what scores
/// today, the player's own points and chests, and the rewards. AllianceDuelScreen fills it in; built by HyperCasualKit.AllianceDuel.cs.</summary>
public class AllianceDuelView : MonoBehaviour
{
    [Serializable] public class Side { public EmblemView emblem; public TMP_Text name, score; }
    [Serializable] public class Day { public Button button; public Image back; public GameObject today; public TMP_Text weekday, text; }

    public Button back, tokens;
    public TMP_Text title, timer, tokensText;

    [Header("The two alliances")]
    public Side mine;
    public Side foe;
    public TMP_Text daysWon, daysWonLabel;
    [Tooltip("Our share of both scores.")] public UiProgressBar share;
    [Tooltip("The days, then the one with the result.")] public Day[] days;
    public Color wonColor, lostColor, todayColor, otherColor;

    [Header("What scores today")]
    public TMP_Text theme;
    public TMP_Text yesterday;
    public BattleHonorsView.ItemRow[] items;
    public PowerSurgeView.KindIcon[] icons;

    [Header("The player's part")]
    public TMP_Text part;
    public TMP_Text cap;
    public UiProgressBar bar;
    public PowerSurgeView.Chest[] chests;
    public Sprite[] chestArt;
    public Sprite openChest;
    [Tooltip("Why the player's points don't count.")] public GameObject noteBox;
    public TMP_Text note;

    [Header("Rewards")]
    public RectTransform dayTiles;
    public RectTransform wonTiles, lostTiles;
    public RewardTileView tilePrefab;

    public CalloutView callout;

    /// <summary>Called once a second while open.</summary>
    public Action tick;
    float nextTick;

    void Update()
    {
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 1f;
        tick?.Invoke();
    }
}
