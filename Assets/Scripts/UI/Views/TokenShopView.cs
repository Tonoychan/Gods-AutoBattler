using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The token shop (design board "Token shop"): eight items, their stock this week, and the Sunday warning.
/// TokenShopScreen fills it in; built by HyperCasualKit.TokenShop.cs.</summary>
public class TokenShopView : MonoBehaviour
{
    [Serializable] public class Item
    {
        public GameObject root;
        public CanvasGroup group;
        public TMP_Text title, stock, price;
        public RectTransform slot;
        [Tooltip("In place of the reward tile for a chest.")] public GameObject chest;
        public Button buy;
        public Image buyImage;
        public GameObject token;
        [NonSerialized] public RewardTileView tile;
    }

    public Button back, laurels;
    public TMP_Text timer, tokens, warning, message;
    public GameObject warningRoot;
    public RectTransform grid;
    public Item[] items;
    public RewardTileView tilePrefab;
    public Sprite buyOn, buyOff;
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
