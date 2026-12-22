using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Battle Honors (phase 3 design board): what each map fight gives on the left, points and chests in the middle, the boards of
/// players and alliances on the right. BattleHonorsScreen fills it in; built by HyperCasualKit.BattleHonors.cs.</summary>
public class BattleHonorsView : MonoBehaviour
{
    [Serializable] public class ItemRow { public GameObject root; public Image icon; public TMP_Text text, sub, points; }

    public Button back, tokens;
    public TMP_Text title, timer, tokensText;

    [Header("What gives points")]
    public ItemRow[] items;
    public PowerSurgeView.KindIcon[] icons;
    public TMP_Text weak;

    [Header("Points and chests")]
    public TMP_Text points, toNext, place;
    public UiProgressBar bar;
    public PowerSurgeView.Chest[] chests;
    public Sprite[] chestArt;
    public Sprite openChest;
    public TMP_Text insideLabel;
    public RectTransform inside;
    public RewardTileView tilePrefab;
    [Tooltip("The last fights that gave points.")] public TMP_Text[] fights, fightPoints;
    public TMP_Text noFights;
    public Button toMap;

    [Header("Boards")]
    public Button playersTab, alliancesTab, rankRewards;
    public Image playersBack, alliancesBack;
    public TMP_Text playersLabel, alliancesLabel, emptyBoard;
    public Color tabOn, tabOff, tabOnText = Color.white, tabOffText;
    public BoardRowView rowTemplate, mine;
    public RectTransform rows;
    [Tooltip("Why the alliance gets no points from this player.")] public GameObject noteBox;
    public TMP_Text note;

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
