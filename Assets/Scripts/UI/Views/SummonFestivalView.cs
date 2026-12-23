using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The summon festival's part of the Summon screen (phase 6 design board): the banner tabs, the hero with its chances on the left and the
/// rewards on the right, the page for the hero's arrival and the popup with every chance. SummonFestivalPage fills it in; built by
/// HyperCasualKit.SummonFestival.cs.</summary>
public class SummonFestivalView : MonoBehaviour
{
    [Serializable] public class ChanceRow { public TMP_Text label, value, sub; }
    [Serializable] public class RewardRow { public GameObject root, taken; public Image back; public TMP_Text summons; public RectTransform tiles; public Button claim; }
    [Serializable] public class OddsRow { public TMP_Text label, sub, festival, normal; }

    [Header("Tabs (hidden without a festival)")]
    public GameObject tabs;
    public Button festivalTab, normalTab;
    public Image festivalBack, normalBack;
    public TMP_Text festivalName, festivalEnds;
    public Color tabOn, tabOff;

    [Header("The festival's banner")]
    public GameObject page;
    [Tooltip("What the normal banner shows instead.")] public GameObject[] normalOnly;
    public Image hero;
    public TMP_Text heroName, calling, about;
    [Tooltip("The hero, any other hero, hero shards.")] public ChanceRow[] chances;
    public TMP_Text sureLabel, left;
    public UiProgressBar bar;
    public Button allChances, pullOne, pullTen;
    public TMP_Text pullOneLabel, pullTenLabel;

    [Header("Rewards")]
    public TMP_Text count;
    public RewardRow[] rewards;
    public RewardTileView tilePrefab;
    public Color rowTaken, rowReady, rowLocked;

    [Header("The hero comes")]
    [Tooltip("The usual results, hidden meanwhile.")] public GameObject cards;
    public GameObject win;
    public TMP_Text winTitle, winName;
    public Image winHero;
    public GameObject alsoLabel;
    public RectTransform also;
    public Button done, again;

    [Header("All chances")]
    public GameObject odds;
    public Button oddsClose;
    [Tooltip("In the server's order: hero, others, skill, heroShards, skillShards.")] public OddsRow[] oddsRows;
    public TMP_Text oddsNote;

    public CalloutView callout;
}
