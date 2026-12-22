using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Relic Labyrinth (phase 5 design board), a page for each stage of a run: choose heroes, the map, before a fight, choose a relic,
/// the merchant, the end. RelicLabyrinthScreen fills it in; built by HyperCasualKit.RelicLabyrinth.cs.</summary>
public class RelicLabyrinthView : MonoBehaviour
{
    [Serializable] public class HealthBar { public UiProgressBar bar; public Image fill; }
    /// <summary>A hero of the run with their health.</summary>
    [Serializable] public class Mate { public GameObject root; public Button button; public AvatarIconView face; public HealthBar health; public TMP_Text fallen; public CanvasGroup fade; }
    [Serializable] public class Pick { public GameObject root; public Button button; public AvatarIconView face; public TMP_Text label, level; public GameObject tick; }
    [Serializable] public class RelicTile { public GameObject root; public Button button; public Image rim, back, icon; }
    [Serializable] public class Floor { public GameObject root; public AvatarIconView face; public TMP_Text title, sub; public RectTransform items; public CanvasGroup fade; }
    [Serializable] public class Node { public RectTransform root; public Button button; public Image ring, back, icon; public TMP_Text label; public CanvasGroup fade; }
    [Serializable] public class FloorTab { public Button button; public Image back; public TMP_Text label; }
    [Serializable] public class Rest { public GameObject root; public AvatarIconView face; public TMP_Text title, power, percent, fallen; public HealthBar health; public Button send; public CanvasGroup fade; }
    [Serializable] public class Foe { public GameObject root; public AvatarIconView face; public TMP_Text level; public HealthBar health; }
    [Serializable] public class RelicRow { public GameObject root; public RelicTile tile; public TMP_Text title, text; }
    [Serializable] public class Offer { public GameObject root; public Image rim, pill; public RelicTile tile; public TMP_Text rarity, title, text, label; public Button take; }
    [Serializable] public class Ware { public GameObject root; public RelicTile tile; public TMP_Text title, rarity, text, price; public Button buy; }

    public Button back, tokens;
    public TMP_Text title, chip, tokensText;
    public RectTransform chipBox;
    public GameObject startPage, mapPage, fightPage, relicPage, shopPage, overPage;
    public RewardTileView tilePrefab;
    public Sprite barGood, barLow, barBad;
    [Tooltip("The relics' pictures, by the name the server sends.")] public string[] iconNames;
    public Sprite[] icons;

    [Header("Choose heroes")]
    public Pick[] picks;
    public TMP_Text count, startLabel, best;
    public Button strongest, start;
    public Floor[] floors;

    [Header("The map")]
    public FloorTab[] floorTabs;
    public Sprite tabOn, tabOff;
    public TMP_Text roomNow;
    public ScrollRect mapScroll;
    [Tooltip("The scroll's content: rooms, up to three to a step, from the top.")] public RectTransform map;
    public Node[] nodes;
    public Image[] lines;
    [Tooltip("Space between two steps.")] public float stepWidth = 270f, roomSize = 132f;
    [Tooltip("fight, elite, heal, relic, shop, boss")] public Color[] roomColors;
    public Sprite[] roomIcons;
    public Color lineDone, lineNext, lineLater, ringDone, ringNext, ringLater, textNext;
    public Mate[] mapHeroes;
    public TMP_Text standing, gold;
    public RelicTile[] mapRelics;
    public Button stop;
    public TMP_Text stopLabel;

    [Header("Before a fight")]
    public MirrorBrawlView.Cell[] cells;
    public HealthBar[] cellHealth;
    public Color cellEmpty, cellTaken, cellPicked;
    public RectTransform ghost;
    public AvatarIconView ghostFace;
    public TMP_Text myPower, myFull, foePower, fightTitle, winText, noRelics;
    public Rest[] rest;
    public Foe[] foes;
    public RelicRow[] fightRelics;
    public Button fight;

    [Header("Choose a relic")]
    public Offer[] offers;
    public RelicTile[] offerRelics;

    [Header("The merchant")]
    public Ware[] wares;
    public TMP_Text shopGold, healOne, healAll, healAllText;
    public Button buyOne, buyAll, leave;
    public Mate[] shopHeroes;

    [Header("The end")]
    public TMP_Text overTitle;
    public TMP_Text overSub, overRooms, overFights, overRelicCount, overGold, overNote, overNext, takeLabel;
    public Mate[] overHeroes;
    public RelicTile[] overRelics;
    public Floor[] overFloors;
    public RectTransform overItems;
    public Button take;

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
