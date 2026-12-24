using System;
using UnityEngine;

/// <summary>
/// Premium currency (Gems): earn from rewards, IAP, and top-tier PvP / Arena payouts; spend in the store or to top up soft currency.
/// </summary>
public static class Gems
{
    /// <summary>How many coins one gem buys when refilling a shortage.</summary>
    public const int LegacyCoinsPerGem = 500;
    public static int CoinsPerGem => BlueprintLiveOps.CoinsPerGem;

    /// <summary>Gems granted for IAP packs (call from the store when billing is wired).</summary>
    public static void GrantFromPurchase(int amount, string productId = null)
    {
        if (amount <= 0) return;
        PlayerInventory.Current.AddGems(amount, Purchase(productId));
    }

    /// <summary>The reason a store purchase sends; the server refuses it when mock purchases are off (Docs/ServerRewards.md).</summary>
    public static string Purchase(string productId) => "mock_purchase:" + (string.IsNullOrEmpty(productId) ? "store" : productId);

    /// <summary>Gems on first clear of a chapter's final stage (area boss).</summary>
    /// <summary>Gems for the first clear of any level: a few on every level, more on an area's last (boss) level.</summary>
    public static int ChapterFirstClearGems(int levelIndex) => BlueprintLiveOps.ChapterFirstClearGems(levelIndex);

    public const int LevelFirstClearGems = 5;

    public static bool IsChapterBossLevel(int levelIndex) => BlueprintLiveOps.IsChapterBossLevel(levelIndex);

    /// <summary>Gems needed to cover a coin shortfall (at least 1 gem when shortfall &gt; 0).</summary>
    public static int GemsForCoinShortfall(int shortfall) => Research.Gems(ResearchEffect.GemExchange, BaseGems(shortfall));
    static int BaseGems(int shortfall) => shortfall <= 0 ? 0 : Mathf.Max(1, Mathf.CeilToInt(shortfall / (float)CoinsPerGem));
    /// <summary>Coins a refill for this shortfall gives (the Exchange research cuts the gems, not the coins).</summary>
    public static int CoinsForShortfall(int shortfall) => CoinsFromGems(BaseGems(shortfall));

    /// <summary>Coins granted when spending <paramref name="gemCost"/> gems in a refill.</summary>
    public static int CoinsFromGems(int gemCost) => gemCost * CoinsPerGem;

    /// <summary>
    /// If the player lacks <paramref name="coinsNeeded"/> coins, opens the gem refill popup on <paramref name="canvas"/>.
    /// Returns true when they already have enough coins or successfully refilled.
    /// </summary>
    public static bool EnsureCoins(int coinsNeeded, RectTransform canvas, Action onFilled = null)
    {
        var inv = PlayerInventory.Current;
        if (inv.coins >= coinsNeeded) return true;
        if (canvas == null) return false;
        CurrencyRefillPrompt.Open(canvas, CurrencyRefillPrompt.Kind.Coins, coinsNeeded, onFilled);
        return false;
    }

    /// <summary>Spends gems and credits coins so the player can afford <paramref name="coinsNeeded"/>.</summary>
    public static bool TryRefillCoins(int coinsNeeded)
    {
        var inv = PlayerInventory.Current;
        if (inv.coins >= coinsNeeded) return true;
        int shortfall = coinsNeeded - inv.coins;
        int cost = GemsForCoinShortfall(shortfall);
        // shown at once; the server makes the exchange (its wallet, its rate) and its answer sets the wallet
        if (!SaveSync.Predict(() => { if (!inv.SpendGems(cost)) return false; inv.AddCoins(CoinsForShortfall(shortfall)); return true; })) return false;
        SaveSync.SendTown("/town/gems-to-coins", amount: coinsNeeded);
        return inv.coins >= coinsNeeded;
    }
}