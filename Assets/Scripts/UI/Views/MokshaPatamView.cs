using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Moksha Patam (phase 3 design board): thirty squares around the dice, ways to get dice and the lap chests on the right.
/// MokshaPatamScreen fills it in and moves the piece; built by HyperCasualKit.MokshaPatam.cs.</summary>
public class MokshaPatamView : MonoBehaviour
{
    [Serializable]
    public class Square
    {
        public RectTransform root;
        public Button tap;
        public Image back, band, icon, arrow;
        public TMP_Text title, amount;
    }
    [Serializable] public class DiceRow { public Button button; public TMP_Text text, amount; }
    [Serializable] public class LapRow { public GameObject root; public Image back; public TMP_Text label; public RectTransform tiles; }

    public Button back, tokens;
    public TMP_Text title, timer, tokensText;

    [Header("The board")]
    [Tooltip("Where the board may be; it shrinks to fit.")] public RectTransform room;
    public RectTransform board;
    [Tooltip("Start first, then the way the piece goes.")] public Square[] squares;
    public RectTransform piece;
    public AvatarIconView avatar;
    public Color plainColor = Color.white, specialColor, virtueColor, viceColor, hereColor, virtueInk, viceInk;
    [Tooltip("By kind: coins, resources, gems, tokens, shards.")] public Color coinBand, resourceBand, gemBand, tokenBand, shardBand;
    public Sprite coins, gems, heroShard, skillShard;
    [Tooltip("Common, rare, epic, divine.")] public Sprite[] chests;

    [Header("The dice")]
    public RectTransform die;
    [Tooltip("Top left, top right, middle left, centre, middle right, bottom left, bottom right.")] public GameObject[] pips;
    public TMP_Text head, sub, gain, rollLabel;
    public Button roll;
    public HoldButton hold;

    [Header("Get more dice")]
    public DiceRow quests;
    public DiceRow eventChests, withTokens, withGems;
    public TMP_Text leftovers;

    [Header("Lap chests")]
    public LapRow[] laps;
    public Color lapNow, lapLater;
    public RewardTileView tilePrefab;

    public CalloutView callout;

    /// <summary>Called once a second while open.</summary>
    public Action tick;
    float nextTick;

    static readonly int[][] Faces = { new[] { 3 }, new[] { 0, 6 }, new[] { 0, 3, 6 }, new[] { 0, 1, 5, 6 }, new[] { 0, 1, 3, 5, 6 }, new[] { 0, 1, 2, 4, 5, 6 } };

    /// <summary>1-6.</summary>
    public void ShowFace(int n)
    {
        var on = Faces[Mathf.Clamp(n, 1, 6) - 1];
        for (int i = 0; i < pips.Length; i++) pips[i].SetActive(Array.IndexOf(on, i) >= 0);
    }

    void OnRectTransformDimensionsChange() => Fit();
    void OnEnable() => Fit();

    /// <summary>A wide phone has room for the whole board, a tablet doesn't.</summary>
    void Fit()
    {
        if (room == null || board == null) return;
        var r = room.rect;
        if (r.width <= 0f || r.height <= 0f) return;
        board.localScale = Vector3.one * Mathf.Min(1f, r.width / board.rect.width, r.height / board.rect.height);
    }

    void Update()
    {
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 1f;
        tick?.Invoke();
    }
}
