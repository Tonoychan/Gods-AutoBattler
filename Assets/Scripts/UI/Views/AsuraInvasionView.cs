using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Asura Invasion (phase 3 design board): what happens on the left, the event days and the start time in the middle, the player's
/// chests and the week's alliances on the right. AsuraInvasionScreen fills it in; built by HyperCasualKit.AsuraInvasion.cs.</summary>
public class AsuraInvasionView : MonoBehaviour
{
    [Serializable] public class Slot { public Button button; public Image back; public TMP_Text text, sub; }

    public Button back, tokens;
    public TMP_Text title, timer, tokensText;

    [Header("What happens")]
    [Tooltip("Left, right, then the one in front.")] public Image[] demons;
    public TMP_Text[] steps, stepSubs;

    [Header("When it starts")]
    public TMP_Text midTitle, midSub, ownTime, footer, big, bigSub;
    public Slot[] days;
    public GameObject times;
    public Slot[] slots;
    public GameObject noteBox;
    public TMP_Text note;
    public Button start;
    public TMP_Text startLabel;
    public Color slotOff = Color.white, slotOn, dayOff, dayOn;

    [Header("Chests and the board")]
    public TMP_Text score;
    public PowerSurgeView.Chest[] chests;
    public Sprite[] chestArt;
    public Sprite openChest;
    public BoardRowView rowTemplate, mine;
    public RectTransform rows;
    public TMP_Text emptyBoard;
    public Button rankRewards;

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
