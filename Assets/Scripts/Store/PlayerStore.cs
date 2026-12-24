using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One real-money pack in the Store: gems, coins, Town resources or a builder, with a first-buy x2 ribbon on some.</summary>
public class StorePack
{
    public string id, price, tag;
    public bool gems, firstX2, best;
    public int amount, extraPercent;
    public float iconScale = 1f;
    /// <summary>Resources tab: what the pack gives (amount is the biggest part, for the card).</summary>
    public ResourceCost resources;
    /// <summary>The builder pack: a 2nd builder, bought once.</summary>
    public bool builder;
    /// <summary>Card text instead of the amount ("30,000 each", "2nd builder").</summary>
    public string label;
    /// <summary>The card's picture: 0 Food, 1 Wood, 2 Stone, 3 bundle, 4 builder (DealsView.resourceIcons).</summary>
    public int icon;
    /// <summary>Coins and gems that come with a resource or builder pack, as a gift.</summary>
    public int giftCoins, giftGems;
    public bool IsResources => !resources.IsFree;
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

    // Deals > Resources (placeholder prices; user 2026-12-17): small / medium / large of each resource, a big bundle and
    // the builder pack, each with coins and gems as a gift; first buy x2 on the small packs. The Deals grid fills two
    // rows of six: Food then Stone on top, Wood then the bundle and the builder underneath
    static StorePack Res(string id, int icon, string size, ResourceCost r, int amount, string price, int coins, int gems, bool first = false, string tag = null) =>
        new StorePack { id = id, icon = icon, label = size, resources = r, amount = amount, price = price, giftCoins = coins, giftGems = gems, firstX2 = first, tag = tag };
    public static readonly StorePack[] ResourcePacks =
    {
        Res("r_food_s", 0, "Small", new ResourceCost(10000, 0, 0), 10000, "$0.99", 500, 10, true),
        Res("r_food_m", 0, "Medium", new ResourceCost(55000, 0, 0), 55000, "$4.99", 3000, 60, tag: "+10%"),
        Res("r_food_l", 0, "Large", new ResourceCost(120000, 0, 0), 120000, "$9.99", 7000, 150, tag: "+20%"),
        Res("r_stone_s", 2, "Small", new ResourceCost(0, 0, 8000), 8000, "$0.99", 500, 10, true),
        Res("r_stone_m", 2, "Medium", new ResourceCost(0, 0, 44000), 44000, "$4.99", 3000, 60, tag: "+10%"),
        Res("r_stone_l", 2, "Large", new ResourceCost(0, 0, 96000), 96000, "$9.99", 7000, 150, tag: "+20%"),
        Res("r_wood_s", 1, "Small", new ResourceCost(0, 10000, 0), 10000, "$0.99", 500, 10, true),
        Res("r_wood_m", 1, "Medium", new ResourceCost(0, 55000, 0), 55000, "$4.99", 3000, 60, tag: "+10%"),
        Res("r_wood_l", 1, "Large", new ResourceCost(0, 120000, 0), 120000, "$9.99", 7000, 150, tag: "+20%"),
        Res("r_bundle", 3, "Builder's bundle", new ResourceCost(130000, 130000, 104000), 130000, "$19.99", 15000, 400, tag: "BEST"),
        new StorePack { id = "builder", builder = true, icon = 4, label = "2nd builder", price = "$4.99", giftGems = 100 },
    };

    /// <summary>True once the builder pack can't be bought again (both builders owned).</summary>
    public static bool BuilderOwned => PlayerBuildings.Current.builders >= PlayerBuildings.MaxBuilders;

    /// <summary>True while this pack still gives double on its next buy.</summary>
    public bool FirstBuyOpen(StorePack p) => p.firstX2 && !firstBought.Contains(p.id);

    /// <summary>Signed in, the server sells the pack and pays (Docs/ServerRewards.md step 6); offline as before.</summary>
    public async System.Threading.Tasks.Task<List<RewardItem>> BuyAsync(StorePack p)
    {
        if (!Account.SignedIn) return Buy(p);
        var got = await PlayerDeals.ServerAsync("/store/buy", "store", p.id);
        if (got != null && p.builder) await SaveSync.RefreshTownAsync();   // the server added the builder
        return got;
    }

    /// <summary>MOCK purchase: gives the pack (doubled on a first buy) and returns what was given.</summary>
    public List<RewardItem> Buy(StorePack p)
    {
        var got = new List<RewardItem>();
        bool twice = FirstBuyOpen(p);
        if (p.firstX2 && !firstBought.Contains(p.id)) firstBought.Add(p.id);
        var inv = PlayerInventory.Current;
        if (p.builder)
        {
            if (!BuilderOwned) PlayerBuildings.Current.AddBuilder();
        }
        else if (p.IsResources)
        {
            var r = twice ? p.resources * 2f : p.resources;
            inv.Grant(r, Gems.Purchase(p.id));
            if (r.food > 0) got.Add(RewardItem.Of(SaveSync.Currency.Food, r.food));
            if (r.wood > 0) got.Add(RewardItem.Of(SaveSync.Currency.Wood, r.wood));
            if (r.stone > 0) got.Add(RewardItem.Of(SaveSync.Currency.Stone, r.stone));
        }
        else
        {
            int n = twice ? p.amount * 2 : p.amount;
            if (p.gems) Gems.GrantFromPurchase(n, p.id); else inv.AddCoins(n, Gems.Purchase(p.id));
            got.Add(p.gems ? RewardItem.Gems(n) : RewardItem.Coins(n));
        }
        // the gift that comes with a resource or builder pack
        if (p.giftCoins > 0) { inv.AddCoins(p.giftCoins, Gems.Purchase(p.id)); got.Add(RewardItem.Coins(p.giftCoins)); }
        if (p.giftGems > 0) { Gems.GrantFromPurchase(p.giftGems, p.id); got.Add(RewardItem.Gems(p.giftGems)); }
        Save();
        return got;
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
