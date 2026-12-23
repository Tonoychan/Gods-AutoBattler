using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Dragon Feast (phase 6 design board): the dragon on the left, the own attacks and the chests in the middle, the kingdom's board on the
/// right. DragonFeastScreen fills it in; built by HyperCasualKit.DragonFeast.cs.</summary>
public class DragonFeastView : MonoBehaviour
{
    [Serializable] public class Attack { public GameObject root, empty; public Image back; public AvatarIconView face; public TMP_Text damage, best; }
    [Serializable] public class ChestRow { public GameObject root; public Image back; public TMP_Text need, state; public RectTransform tiles; }

    public Button back, tokens, go, rankRewards;
    public TMP_Text title, timer, tokensText, goLabel;
    public Image dragon;
    public TMP_Text dragonName, skill;

    public TMP_Text left;
    public Attack[] attacks;
    public Color attackOff, attackBest;
    public ChestRow[] chests;
    public Color chestOff, chestReached;
    public RewardTileView tilePrefab;

    public BoardRowView rowTemplate, mine;
    public RectTransform rows;
    public TMP_Text emptyBoard;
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
