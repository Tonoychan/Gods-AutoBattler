using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Kurukshetra Draft (phase 4 design board), a page for each stage of a run: start, pick a hero, the run, after a win, the end.
/// KurukshetraDraftScreen fills it in; built by HyperCasualKit.KurukshetraDraft.cs.</summary>
public class KurukshetraDraftView : MonoBehaviour
{
    /// <summary>What a run pays at some wins.</summary>
    [Serializable] public class PrizeRow { public GameObject root; public Image rim, back; public TMP_Text label, note; public RectTransform items; }
    /// <summary>Wins and losses as dots.</summary>
    [Serializable] public class Record { public Image[] wins, losses; public GameObject[] winMarks, lossMarks; public TMP_Text winText, lossText; }
    [Serializable] public class PickCard { public Image picture, roleBack; public TMP_Text role, title, attack, skill, text, label; public Button pick; }
    [Serializable] public class ShopCard { public GameObject root; public Image rim, back, picture; public TMP_Text kind, title, text, label; public Button take; }
    /// <summary>A hero of the team; every page uses the parts it has.</summary>
    [Serializable] public class Mate
    {
        public Button button;
        public Image back, roleBack;
        public AvatarIconView face;
        public TMP_Text title, role, empty;
        public Image[] stars, icons;
        public Button[] slots;
        public CanvasGroup fade;
    }

    public Button back, tokens;
    public TMP_Text title, chip, tokensText;
    public RectTransform chipBox;
    public GameObject startPage, pickPage, runPage, shopPage, overPage;
    public Sprite starOn, starOff, gold, teal;

    [Header("Start")]
    public Image[] posers;
    public Button start;
    public TMP_Text startLabel, price, free, best;
    public PrizeRow[] startPrizes;

    [Header("Pick a hero")]
    public PickCard[] picks;
    public Mate[] picked;
    public TMP_Text hint;

    [Header("The run")]
    public MirrorBrawlView.Cell[] cells;
    public Color cellEmpty, cellTaken, cellPicked;
    public RectTransform ghost;
    public AvatarIconView ghostFace;
    public Record record;
    public AvatarIconView foeFace;
    public TMP_Text foeName, foeSub;
    public Button fight;
    public Mate[] team;
    public PrizeRow[] runPrizes;
    public Button stop;
    public TMP_Text stopLabel;

    [Header("After a win")]
    public ShopCard[] shop;
    public TMP_Text who;
    public Mate[] takers;
    public Button confirm;

    [Header("The end")]
    public TMP_Text overWins;
    public TMP_Text overSub, overNote, nextTitle, nextNote, again;
    public Record overRecord;
    public Mate[] overTeam;
    public RectTransform reward, nextReward;
    public Button take;

    public Color rowNormal, rowNow, rimNormal, rimNow, mateNormal, matePicked, mateText, matePickedText;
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
