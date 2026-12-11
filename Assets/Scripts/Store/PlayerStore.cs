using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One real-money pack in the Store: gems or coins, with a first-buy x2 ribbon on some.</summary>
public class StorePack
{
    public string id, price, tag;
    public bool gems, firstX2, best;
    public int amount, extraPercent;
    public float iconScale = 1f;
}

/// <summary>
/// The Store (Town HUD coin / gem "+"): gem packs and coin packs for real money. Purchases are MOCKED: Buy gives the
/// amount at once (wire to Google Play / App Store billing later). Remembers which packs had their first-buy x2.
/// Saved in PlayerPrefs "player.store". Amounts and prices are placeholders.
/// </summary>
[Serializable]
public class PlayerStore
{
    const string Key = "player.store";

    public List<string> firstBought = new List<string>();

    public static event Action Changed;

    static PlayerStore current;
    public static PlayerStore Current => current ??= Load();

    public static readonly StorePack[] GemPacks =
    {
        new StorePack { id = "g1", gems = true, amount = 60, price = "$0.99", firstX2 = true, iconScale = 0.6f },
        new StorePack { id = "g2", gems = true, amount = 330, price = "$4.99", firstX2 = true, extraPercent = 10, tag = "+10%", iconScale = 0.7f },
        new StorePack { id = "g3", gems = true, amount = 720, price = "$9.99", extraPercent = 20, tag = "+20%", iconScale = 0.8f },
        new StorePack { id = "g4", gems = true, amount = 1560, price = "$19.99", firstX2 = true, extraPercent = 30, tag = "+30%", iconScale = 0.88f },
        new StorePack { id = "g5", gems = true, amount = 4200, price = "$49.99", extraPercent = 40, tag = "BEST", best = true, iconScale = 0.95f },
        new StorePack { id = "g6", gems = true, amount = 9000, price = "$99.99", firstX2 = true, extraPercent = 50, tag = "+50%", iconScale = 1f },
    };

    // design board "Store": six coin packs
    public static readonly StorePack[] CoinPacks =
    {
        new StorePack { id = "c1", amount = 1000, price = "$0.99", firstX2 = true, iconScale = 0.6f },
        new StorePack { id = "c2", amount = 5500, price = "$4.99", firstX2 = true, extraPercent = 10, tag = "+10%", iconScale = 0.7f },
        new StorePack { id = "c3", amount = 12000, price = "$9.99", extraPercent = 20, tag = "+20%", iconScale = 0.8f },
        new StorePack { id = "c4", amount = 26000, price = "$19.99", firstX2 = true, extraPercent = 30, tag = "+30%", iconScale = 0.88f },
        new StorePack { id = "c5", amount = 70000, price = "$49.99", extraPercent = 40, tag = "BEST", best = true, iconScale = 0.95f },
        new StorePack { id = "c6", amount = 150000, price = "$99.99", firstX2 = true, extraPercent = 50, tag = "+50%", iconScale = 1f },
    };

    /// <summary>True while this pack still gives double on its next buy.</summary>
    public bool FirstBuyOpen(StorePack p) => p.firstX2 && !firstBought.Contains(p.id);

    /// <summary>MOCK purchase: gives the pack (doubled on a first buy) and returns what was given.</summary>
    public RewardItem Buy(StorePack p)
    {
        int n = FirstBuyOpen(p) ? p.amount * 2 : p.amount;
        if (p.firstX2 && !firstBought.Contains(p.id)) firstBought.Add(p.id);
        var inv = PlayerInventory.Current;
        if (p.gems) Gems.GrantFromPurchase(n, p.id); else inv.AddCoins(n);
        Save();
        return p.gems ? RewardItem.Gems(n) : RewardItem.Coins(n);
    }

    static PlayerStore Load()
    {
        var json = PlayerPrefs.GetString(Key, "");
        if (string.IsNullOrEmpty(json)) return new PlayerStore();
        try { return JsonUtility.FromJson<PlayerStore>(json) ?? new PlayerStore(); }
        catch { return new PlayerStore(); }
    }

    public void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        current = new PlayerStore();
        Changed?.Invoke();
    }
}
