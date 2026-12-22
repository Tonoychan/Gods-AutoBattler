using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>An event that is one fight (Boss Rush, Tandava): the enemy on the left, the best result, its chests and Fight in the
/// middle, the board on the right. EventFightScreen fills it in; built by HyperCasualKit.EventFight.cs.</summary>
public class EventFightView : MonoBehaviour
{
    public Button back;
    public TMP_Text title, timer;

    [Header("The enemy")]
    [Tooltip("Takes the event's colour.")] public Image tint;
    [Tooltip("One enemy: a boss.")] public Image boss;
    [Tooltip("Several: back row first.")] public Image[] foes;
    public TMP_Text foeName, foeLevel, rule, about, next;
    public GameObject ruleBox;

    [Header("The result")]
    public TMP_Text best, toNext, last;
    public PowerSurgeView.Chest[] chests;
    public Sprite[] chestArt;
    public Sprite openChest;
    public UiProgressBar bar;
    public TMP_Text insideLabel;
    public RectTransform inside;
    public RewardTileView tilePrefab;
    public Button team, fight;
    public TMP_Text fightLabel;

    [Header("The board")]
    public TMP_Text boardTitle, emptyBoard;
    public BoardRowView rowTemplate, mine;
    public RectTransform rows;
    public Button rankRewards;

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
