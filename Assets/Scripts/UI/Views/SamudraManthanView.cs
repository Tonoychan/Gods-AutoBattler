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
    [Serializable] public class Squad { public GameObject root; public Button edit, action; public AvatarIconView face; public TMP_Text title, status, label; public Image actionBack; }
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
    public ScrollRect scroll;
    [Tooltip("The map, 2400 x 1080, scaled to the screen.")] public RectTransform map;
    public RectTransform ways, places, squadsLayer;
    public Image road;
    public ManthanSiteView baseSite, building, temple, depot;
    public ManthanSquadView squad;
    public Button pot;
    public EmblemView fieldMine, fieldFoe;
    public TMP_Text fieldMineName, fieldMineScore, fieldFoeName, fieldFoeScore, clock, phase, points;
    public News[] news;
    public GameObject bar, small;
    public Squad[] squads;
    public RectTransform smallMap, smallView;
    public Image smallDot;

    [Header("A place's card")]
    public GameObject card;
    public Button cardClose;
    public Image cardArt, cardOwnerBack;
    public TMP_Text cardTitle, cardOwner, boxA, boxAValue, boxB, boxBValue, inside;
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
