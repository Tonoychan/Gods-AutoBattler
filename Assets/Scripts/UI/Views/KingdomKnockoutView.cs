using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Kingdom Knockout (phase 6 design board): sign-up, the next opponent, the bracket of the last 16, a match with its bets, my bets and the laurel shop.
/// KingdomKnockoutScreen fills it in; built by HyperCasualKit.KingdomKnockout.cs.</summary>
public class KingdomKnockoutView : MonoBehaviour
{
    [Serializable] public class TeamCard { public GameObject root; public AvatarIconView face; public TMP_Text who, sub, power; public AvatarIconView[] heroes; }
    [Serializable] public class DayRow { public GameObject root; public Image back; public TMP_Text time, title, note; }
    [Serializable] public class PrizeRow { public GameObject root; public TMP_Text title; public RectTransform tiles; }
    [Serializable] public class PastRow { public GameObject root; public TMP_Text title, text, state; public Button watch; }
    [Serializable] public class Seat { public Image back; public CanvasGroup fade; public AvatarIconView face; public TMP_Text seed, who, state; }
    /// <summary>One match of the bracket. wires: what leads on to the next round.</summary>
    [Serializable] public class Match { public GameObject root; public Button tap; public Seat a, b; public Image[] wires; }
    [Serializable] public class Side { public Button tap; public Image back; public TMP_Text who, sub, odds; }
    [Serializable] public class Item { public GameObject root; public CanvasGroup fade; public TMP_Text title, text, stock, price; public RectTransform slot; public Button buy; public Image buyImage; public GameObject coin; }

    public Button back, laurels;
    public TMP_Text title, timer, laurelsText;
    public GameObject signPage, duelPage, treePage, matchPage, betsPage, shopPage;
    public CalloutView callout;
    public RewardTileView tilePrefab;
    public Color card, mine, won, lost, soon;

    [Header("Sign up")]
    public TMP_Text teamTitle, teamPower, signNote, signLabel;
    public AvatarIconView[] team;
    public Button change, sign;
    public TMP_Text[] rules;
    public DayRow[] day;
    public PrizeRow[] prizes;

    [Header("Your next opponent")]
    public TeamCard duelMe, duelFoe;
    public TMP_Text duelWait, duelTitle, duelSub, duelNote, duelStill;
    public Button duelChange;
    public PastRow[] past;

    [Header("The last 16")]
    [Tooltip("Round of 16 (8), quarterfinals (4), semifinals (2), final, third place.")] public Match[] tree;
    public TMP_Text listTitle, listSub, nextTitle, nextWho, nextSub, nextLabel;
    public KnockoutRowView listTemplate;
    public RectTransform list;
    public GameObject nextBox;
    public AvatarIconView nextFace;
    public Button next, treeTeam, treeBets;

    [Header("A match")]
    public TeamCard matchA, matchB;
    public GameObject betBox, resultBox;
    public TMP_Text betTitle, betCloses, betAmount, betGain, betLabel, betRules, resultTitle, resultSub;
    public Side sideA, sideB;
    public RectTransform splitA;
    public Button less, more, most, bet, watch, matchTeam;
    public Color sideOn, sideOff;

    [Header("My bets")]
    public TMP_Text betsSub, noBets, prophetsNote;
    public KnockoutRowView betTemplate;
    public RectTransform bets, prophets;
    public BoardRowView prophetTemplate;
    public Button prophetRewards, openShop;

    [Header("Laurel shop")]
    public Item[] items;
    public TMP_Text shopMessage;
    public TMP_Text[] shopRules;
    public Sprite buyOn, buyOff;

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
