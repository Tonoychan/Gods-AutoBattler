using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Kingdom War (phase 5 design board): the week, an event's day, the election, the King's fighters and the result. KingdomWarScreen fills it in; built by
/// HyperCasualKit.KingdomWar.cs. The battle itself is Samudra Manthan's battlefield.</summary>
public class KingdomWarView : MonoBehaviour
{
    [Serializable] public class Banner { public TMP_Text kingdom, king, points; public Button tap; }
    [Serializable] public class DayRow { public GameObject root; public Image back; public TMP_Text day, title, sub, mine, foe, note; public GameObject share; public UiProgressBar bar; public Button action; public TMP_Text actionLabel; }
    [Serializable] public class Chest { public GameObject root; public Image back; public TMP_Text need; public RectTransform tiles; public GameObject done; }
    [Serializable] public class Candidate { public GameObject root; public Image back; public AvatarIconView face; public TMP_Text who, alliance, votes; public UiProgressBar bar; public Button vote; public Image voteBack; public TMP_Text voteLabel; }
    [Serializable] public class Hour { public GameObject root; public Button tap; public Image back; public TMP_Text text; }
    [Serializable] public class EndDay { public TMP_Text title, mine, foe; public UiProgressBar bar; }

    public Button back;
    public TMP_Text title, timer;
    public GameObject weekPage, dayPage, votePage, pickPage, endPage;
    public CalloutView callout;
    public RewardTileView tilePrefab;
    public Color card, gold, royal, good, ink, soft, pale;
    public Sprite buttonGold, buttonTeal;

    [Header("The week")]
    public Banner us;
    public Banner them;
    public DayRow[] days;
    public TMP_Text rule, blessing, todayLabel;
    public RectTransform winTiles, loseTiles, bestTiles;
    public Button today;

    [Header("A day")]
    public TMP_Text dayUs;
    public TMP_Text dayThem, dayMine, dayFoe, dayCount, dayPoints, dayFoePoints, how, soFar, soFarText, openLabel;
    public UiProgressBar dayBar;
    public Button open, claim;
    public BoardRowView rowTemplate;
    public RectTransform dayRows;
    public TMP_Text dayEmpty, chestsTitle, claimLabel;
    public Chest[] chests;

    [Header("The election")]
    public TMP_Text voteTitle;
    public Candidate[] candidates;
    public TMP_Text voteNote, noCandidates;
    public TMP_Text[] voteRules, kingRules;

    [Header("The fighters")]
    public TMP_Text pickCount;
    public TMP_Text pickSigned, subCount, hourTitle, hourText, noSigned;
    public Button fill, confirm;
    [Tooltip("The King signs up, or not.")] public Button fightToo;
    public TMP_Text fightTooLabel;
    public WarSignView signTemplate;
    public RectTransform signs;
    public Hour[] hours;

    [Header("The result")]
    public TMP_Text endTitle;
    public TMP_Text endMine, endFoe, endYou, endPlace, endBlessing, takeLabel;
    public UiProgressBar endBar;
    public EndDay[] endDays;
    public RectTransform endTiles, endRows;
    public Button take;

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
