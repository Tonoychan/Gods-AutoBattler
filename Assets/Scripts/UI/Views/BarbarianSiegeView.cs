using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Barbarian Siege (phase 6 design board): the page before and after it (start time, chests, the kingdom's board) and the page while it
/// runs (the next wave, my defence, who still stands). BarbarianSiegeScreen fills it in; built by HyperCasualKit.BarbarianSiege.cs.</summary>
public class BarbarianSiegeView : MonoBehaviour
{
    [Serializable] public class Slot { public Button button; public Image back; public TMP_Text text; }
    [Serializable] public class ChestRow { public GameObject root; public Image back; public TMP_Text wave, state; public RectTransform tiles; public Button claim; }

    public Button back, tokens, switchPage;
    public TMP_Text title, timer, tokensText, switchLabel;
    public GameObject mainPage, livePage;

    [Header("When it starts")]
    public TMP_Text whenTitle, whenSub, big, bigSub, startLabel;
    public GameObject times;
    public Slot[] slots;
    public Color slotOff, slotOn;
    public Button start;
    public TMP_Text[] rules;

    [Header("Chests")]
    public TMP_Text chestsSub, coins;
    public ChestRow[] chests;
    public Color chestOff, chestReached;
    public RewardTileView tilePrefab;

    [Header("The kingdom's board")]
    public BoardRowView rowTemplate, mine;
    public RectTransform rows;
    public TMP_Text emptyBoard;
    public Button rankRewards;

    [Header("While it runs")]
    public TMP_Text wave, clock, progress;
    public UiProgressBar bar;
    public AvatarIconView[] foes, team;
    public TMP_Text foePower, teamPower, last, fallen;
    public Button change;
    public TMP_Text standing, total, totalCoins;
    public SiegeMemberView memberTemplate;
    public RectTransform members;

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
