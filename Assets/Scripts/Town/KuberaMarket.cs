using System;
using UnityEngine;

/// <summary>
/// Kubera's Market (Docs/TownResources.md): trade one resource for another at the Market's rate (50% back at I,
/// 75% at XXV) up to a daily "received" limit, or buy Food / Wood / Stone packs with gems (no limit).
/// The day's received total is saved on the device and resets with the daily quests (local midnight).
/// </summary>
public static class KuberaMarket
{
    const string Key = "player.market";

    public static readonly SaveSync.Currency[] Resources = { SaveSync.Currency.Food, SaveSync.Currency.Wood, SaveSync.Currency.Stone };

    /// <summary>Gem packs per resource (approved board "Buy with gems"): amounts for 10 / 50 / 200 gems.</summary>
    public static readonly int[] PackGems = { 10, 50, 200 };
    /// <summary>A pack's gem price after the Kubera research.</summary>
    public static int PackPrice(int i) => Research.Gems(ResearchEffect.GemMarket, PackGems[i]);
    public static int PackAmount(SaveSync.Currency c, int i) => (c == SaveSync.Currency.Stone ? 800 : 1000) * PackGems[i] / 10;

    public static int Level => PlayerBuildings.Current.Level(Buildings.KuberaMarket);
    /// <summary>Share of what you give that comes back: 0.50 at I up to 0.75 at XXV.</summary>
    public static float Rate(int level) => Buildings.MarketBack(level) / 100f;
    public static int Limit(int level) => Buildings.MarketLimit(level);

    /// <summary>Stone can be traded or bought only once the Quarry is open.</summary>
    public static bool Open(SaveSync.Currency c) => c != SaveSync.Currency.Stone || TownFeatures.IsUnlocked(TownFeatures.Quarry);
    public static string StoneLocked => $"Stone opens with the Quarry (Town Hall {TownFeatures.RequiredTownHall(TownFeatures.Quarry)})";

    [Serializable]
    class State { public long day; public int received; }

    static State Load()
    {
        State s = null;
        try { s = JsonUtility.FromJson<State>(PlayerPrefs.GetString(Key, "")); } catch { }
        s ??= new State();
        long today = GameClock.Now.Date.Ticks;
        if (s.day != today) { s.day = today; s.received = 0; }
        return s;
    }

    static void Save(State s) { PlayerPrefs.SetString(Key, JsonUtility.ToJson(s)); PlayerPrefs.Save(); }

    /// <summary>Received from trades today.</summary>
    public static int ReceivedToday => Load().received;
    public static DateTime ResetsAt => Quests.NextReset(QuestTab.Daily, GameClock.Now);

    public static int Get(int give, int level) => Mathf.FloorToInt(give * Rate(level));

    /// <summary>The most that can be given now (by 100s): what you own, capped by what's left of today's limit.</summary>
    public static int MaxGive(SaveSync.Currency from, int level)
    {
        int left = Mathf.Max(0, Limit(level) - ReceivedToday);
        int byLimit = Mathf.FloorToInt(left / Rate(level));
        return Mathf.Max(0, Mathf.Min(PlayerInventory.Current.Amount(from), byLimit) / 100 * 100);
    }

    /// <summary>Gives <paramref name="give"/> of one resource for another. Returns an error, or null.</summary>
    public static string Trade(SaveSync.Currency from, SaveSync.Currency to, int give)
    {
        if (from == to) return "Pick two different resources";
        if (!Open(from) || !Open(to)) return StoneLocked;
        if (give <= 0) return "Choose how much to give";
        int level = Level, got = Get(give, level);
        var s = Load();
        if (s.received + got > Limit(level)) return "That's more than today's limit";
        var inv = PlayerInventory.Current;
        if (inv.Amount(from) < give) return $"Not enough {from}";
        // shown at once; the server makes the trade (its rate, its daily limit) and its answer sets the wallet
        if (!SaveSync.Predict(() => inv.Spend(Cost(from, give), "market_trade") && Added(to, got))) return $"Not enough {from}";
        s.received += got;
        Save(s);
        SaveSync.SendTown("/town/market-trade", SaveSync.Kind(from), SaveSync.Kind(to), amount: give);
        return null;
    }

    /// <summary>Buys pack <paramref name="i"/> of a resource with gems. Returns an error, or null.</summary>
    public static string Buy(SaveSync.Currency c, int i)
    {
        if (!Open(c)) return StoneLocked;
        var inv = PlayerInventory.Current;
        if (inv.gems < PackPrice(i)) return $"Not enough gems: needs {RewardItem.Short(PackPrice(i) - inv.gems)} more";
        if (!SaveSync.Predict(() => inv.SpendGems(PackPrice(i)) && Added(c, PackAmount(c, i)))) return "Not enough gems";
        SaveSync.SendTown("/town/market-buy", kind: SaveSync.Kind(c), amount: i);   // the server sells the pack
        return null;
    }

    static bool Added(SaveSync.Currency c, int n) { PlayerInventory.Current.AddResource(c, n, "market"); return true; }

    static ResourceCost Cost(SaveSync.Currency c, int n) => c switch
    {
        SaveSync.Currency.Food => new ResourceCost(n, 0, 0),
        SaveSync.Currency.Wood => new ResourceCost(0, n, 0),
        _ => new ResourceCost(0, 0, n),
    };

    public static void ResetAll() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); }
}
