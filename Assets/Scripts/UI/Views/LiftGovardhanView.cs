using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Lift Govardhan (design board "Lift Govardhan"): Krishna under the hill, which rises with the kingdom's meter, and the
/// four gifts. LiftGovardhanScreen fills it in; built by HyperCasualKit.LiftGovardhan.cs.</summary>
public class LiftGovardhanView : MonoBehaviour
{
    [Serializable] public class Tier { public GameObject root; public Image line, back; public TMP_Text percent, state; public RectTransform tiles; }

    public Button close;
    public TMP_Text title, timer, message;
    public GameObject content;

    [Header("The hill")]
    [Tooltip("Krishna with the hill on his finger.")] public RectTransform hill;
    [Tooltip("Its height at 0% and at 100%.")] public float hillLow, hillHigh;
    public UiProgressBar bar;
    public TMP_Text barText;

    [Header("Gifts")]
    public Tier[] tiers;
    public Color doneBack, doneLine, nextBack, nextLine, laterBack, laterLine;
    public TMP_Text mine, toHelper;
    public RectTransform helperTiles;
    public RewardTileView tilePrefab;

    /// <summary>Called once a second while open.</summary>
    public Action tick;
    float nextTick;

    void Update()
    {
        // the hill follows the bar as it slides
        float y = Mathf.Lerp(hillLow, hillHigh, bar.Value);
        hill.anchoredPosition = new Vector2(hill.anchoredPosition.x, Mathf.Lerp(hill.anchoredPosition.y, y, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime)));
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 1f;
        tick?.Invoke();
    }
}
