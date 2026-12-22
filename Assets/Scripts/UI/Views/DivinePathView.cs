using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Divine Path (design boards "Divine Path" and "buying the Divine row"): the level on top, two rows of rewards that
/// scroll along the levels, and two popups. DivinePathScreen fills it in; built by HyperCasualKit.DivinePath.cs.</summary>
public class DivinePathView : MonoBehaviour
{
    public Button back;
    public TMP_Text title, timer, season;

    [Header("The level")]
    public TMP_Text level, levelText, toNext, barText;
    public UiProgressBar bar;
    public Button claimAll;

    [Header("The track")]
    public ScrollRect scroll;
    public RectTransform row;
    public DivinePathLevelView levelTemplate;
    public RewardTileView tilePrefab;
    public Image choiceArt;
    public AvatarIconView frameFace;

    [Header("Below")]
    public TMP_Text questDaily, questWeekly, eventChest;
    public Button unlock;
    public GameObject owned;

    [Header("Buying the Divine row")]
    public GameObject buyPanel;
    public Button buyClose, buy;
    public Image buyArt;
    public TMP_Text buyIntro, buyLabel, nowTitle, laterTitle;
    public RectTransform nowTiles, laterTiles;

    [Header("Choosing the hero")]
    public GameObject choicePanel;
    public Button choiceClose;
    public Button[] heroes;
    public Image[] heroArt;
    public TMP_Text[] heroNames, heroOwned;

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
