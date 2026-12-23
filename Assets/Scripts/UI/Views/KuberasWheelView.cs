using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Kubera's Wheel (event 31; board "Kubera's Wheel" on the phase 5 canvas): the wheel, its chests on the right, all chances in a popup.
/// KuberasWheelScreen fills it in and turns the wheel; built by HyperCasualKit.KuberasWheel.cs.</summary>
public class KuberasWheelView : MonoBehaviour
{
    [Serializable] public class Slice { public Image icon; public TMP_Text amount; }
    [Serializable] public class ChestRow { public GameObject root; public Image back; public TMP_Text label, state; public RectTransform tiles; public Button claim; }
    [Serializable] public class OddsRow { public Image back, icon; public TMP_Text label, note, chance; }

    public Button back, tokens;
    public TMP_Text title, timer, tokensText;

    [Header("The wheel")]
    [Tooltip("Where the wheel may be; it shrinks to fit.")] public RectTransform room;
    public RectTransform frame;
    [Tooltip("What turns: the first slice is at the top, the others follow clockwise.")] public RectTransform wheel;
    public Slice[] slices;
    public TMP_Text gain;
    public Button spin, spinMany;
    public TMP_Text spinLabel, spinManyLabel;
    [Tooltip("The token beside the price.")] public GameObject spinToken;

    [Header("Chests")]
    public TMP_Text spins;
    public TMP_Text toNext;
    public UiProgressBar bar;
    public ChestRow[] chests;
    public Color reached, notReached;
    public RewardTileView tilePrefab;

    [Header("About it")]
    public TMP_Text rules;
    public Button chances;
    public GameObject odds;
    public Button oddsClose;
    public OddsRow[] oddsRows;

    [Tooltip("Coins, gems, hero shards, skill shards, the jackpot.")] public Sprite coins;
    public Sprite gems, heroShard, skillShard, pot;
    [Tooltip("Common, rare, epic, divine.")] public Sprite[] chestArt;
    public CalloutView callout;

    /// <summary>Called once a second while open.</summary>
    public Action tick;
    float nextTick;

    void OnRectTransformDimensionsChange() => Fit();
    void OnEnable() => Fit();

    void Fit()
    {
        if (room == null || frame == null) return;
        var r = room.rect;
        if (r.width <= 0f || r.height <= 0f) return;
        frame.localScale = Vector3.one * Mathf.Min(1f, r.width / frame.rect.width, r.height / frame.rect.height);
    }

    void Update()
    {
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 1f;
        tick?.Invoke();
    }
}
