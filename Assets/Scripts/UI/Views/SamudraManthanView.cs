using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Samudra Manthan (phase 5 design board): sign-up with votes, the call to battle, the battlefield with a place's card, and the
/// result. SamudraManthanScreen fills it in; built by HyperCasualKit.SamudraManthan.cs.</summary>
public class SamudraManthanView : MonoBehaviour
{
    [Serializable] public class Slot { public Button button; public Image ring, back; public TMP_Text time, votes, tag; public UiProgressBar bar; public Image tagBack; public Button set; }
    [Serializable] public class Battle { public GameObject root; public Button select; public TMP_Text day, note, joined; public Slot[] slots; public Button action; public Image actionBack; public TMP_Text actionLabel; }
    [Serializable] public class Row { public GameObject root; public Image back; public AvatarIconView face; public TMP_Text rank, name, value; public UiProgressBar bar; }
    [Serializable] public class Side { public EmblemView emblem; public TMP_Text name, tag, power, players, best; public AvatarIconView[] faces; }
    [Serializable] public class MarchRow { public GameObject root; public Button tap, cancel; public AvatarIconView face; public TMP_Text title, time; public UiProgressBar bar; public Image fill; }
    [Serializable] public class Pick { public GameObject root; public Button button; public Image back; public AvatarIconView face; public TMP_Text title, status; public CanvasGroup fade; }
    [Serializable] public class News { public GameObject root; public Image dot; public TMP_Text text; }

    [Header("Header and panel, not on the battlefield")]
    public GameObject frame;
    public Button back, tokens;
    public TMP_Text title, chip, tokensText;
    public GameObject signPage, callPage, endPage, fieldPage;
    public RewardTileView tilePrefab;
    public Sprite gold, teal, grey;
    public Color cardColor, goldColor, us, them, nobody, mineRing;

    [Header("Sign-up")]
    public TMP_Text signTitle;
    public TMP_Text signSub, closes, closesHint, teamTitle, teamPower, teamNote;
    public Battle[] battles;
    [Tooltip("Copied for everybody who joined.")] public ManthanMemberView memberRow;
    public RectTransform winTiles, loseTiles, bestTiles, tookTiles;
    public Button how;

    [Header("The call")]
    public Side mine;
    public Side foe;
    public TMP_Text callLabel, callClock, here;
    public Button enter;

    [Header("Result")]
    public TMP_Text endHead;
    public TMP_Text endScore, mineName, mineScore, foeName, foeScore;
    public Row[] mineRows, foeRows;
    public TMP_Text[] did;
    public RectTransform endTiles;
    public GameObject bestBox;
    public TMP_Text bestText, xp, next;
    public Button take;
    public TMP_Text takeLabel;

    [Header("Battlefield")]
    public Button fieldBack;
    public ManthanMapView map;
    public ManthanGround ground, ourZone, theirZone;
    public RectTransform ways, places, squadsLayer;
    public ManthanSiteView castle, temple, pot;
    public ManthanSquadView squad;
    [Tooltip("Marks the tapped field.")] public RectTransform spot;
    [Tooltip("Temples by size and pots by size: how large they stand.")] public Vector3 templeSizes, potSizes;
    public EmblemView fieldMine, fieldFoe;
    public TMP_Text fieldMineName, fieldMineScore, fieldFoeName, fieldFoeScore, clock, phase, points, pointsFrom;
    public GameObject newsBox, hint;
    [Tooltip("Kingdom War: how the whole war stands.")] public GameObject warPill;
    public TMP_Text warText;
    public News[] news;

    [Header("Marches")]
    public GameObject marches;
    public TMP_Text marchCount;
    public MarchRow[] marchRows;
    public Sprite barGood, barBad;

    [Header("Leaderboard")]
    public GameObject board;
    public Button boardTab;
    public RectTransform boardArrow;
    public TMP_Text boardCount;
    public ManthanMemberView boardRow;

    [Header("Chat")]
    public Button chatStrip;
    public TMP_Text chatLines;
    public GameObject chatBig;
    public Button chatClose, chatSend;
    public TMP_InputField chatInput;
    public ScrollRect chatScroll;
    public ManthanLineView chatRow;

    [Header("The small map")]
    public GameObject small;
    public RectTransform smallMap, smallView;
    public Image smallDot;

    [Header("An empty field")]
    public GameObject tileCard;
    public TMP_Text tileTitle;
    public Button tileClose, tileShare, tileTroops, tileTeleport;
    public GameObject shareCard;
    public TMP_Text shareTitle;
    public TMP_InputField shareInput;
    public Button shareClose, shareSend;

    [Header("A card: castle, temple, pot, field")]
    public GameObject card;
    public Button cardClose;
    public Image cardArt, cardOwnerBack;
    public TMP_Text cardTitle, cardOwner, boxA, boxAValue, boxB, boxBValue, inside, cardNote, sendTitle;
    public GameObject cardNoteBox;
    public Row[] insideRows;
    public Pick[] picks;
    public Button march, call;
    public TMP_Text marchLabel;
    public Image marchBack;

    public CalloutView callout;

    /// <summary>Called every frame while open.</summary>
    public Action frameTick;
    void Update() => frameTick?.Invoke();
}
