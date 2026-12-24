using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The Gurukul (Docs/TownResources.md): heroes train for XP while you're away. Pick a hero and 1 / 4 / 8 hours, pay Food
/// up front, claim the XP when it ends. Slots: 1, +1 at VIII, XV, XXII. The hero is NOT locked (it can still fight).
/// XP per hour: a fixed 250 (user 2026-12-17: a share of the next level felt too small), x the Gurukul bonus
/// (+5% a level past I) and the Yagna Teacher blessing. Saved on the device ("player.gurukul").
/// </summary>
[Serializable]
public class PlayerGurukul
{
    const string Key = "player.gurukul";
    public static readonly int[] Hours = { 1, 4, 8 };
    /// <summary>Placeholder (board note): Food per training hour.</summary>
    public static int FoodPerHour => BlueprintLiveOps.Gurukul?.foodPerHour > 0 ? BlueprintLiveOps.Gurukul.foodPerHour : 900;
    public const int MaxSlots = 4;
    /// <summary>XP per training hour before bonuses (8 h at Gurukul I = 2,000 XP).</summary>
    public static int XpPerHour => BlueprintLiveOps.Gurukul?.xpPerHour > 0 ? BlueprintLiveOps.Gurukul.xpPerHour : 250;

    [Serializable]
    public class Slot
    {
        public string hero = "";
        public int hours;
        public long starts, ends;   // UTC ticks
        public int xp;              // fixed when training starts
        public bool Busy => !string.IsNullOrEmpty(hero);
    }

    public List<Slot> slots = new List<Slot>();

    public static event Action Changed;
    static PlayerGurukul current;
    public static PlayerGurukul Current => current ??= Load();
    static DateTime Now => DateTime.UtcNow;

    static PlayerGurukul Load()
    {
        PlayerGurukul g = null;
        try { g = JsonUtility.FromJson<PlayerGurukul>(PlayerPrefs.GetString(Key, "")); } catch { }
        g ??= new PlayerGurukul();
        while (g.slots.Count < MaxSlots) g.slots.Add(new Slot());
        return g;
    }

    void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static int Level => PlayerBuildings.Current.Level(Buildings.Gurukul);
    public static int OpenSlots => Buildings.GurukulSlots(Level);
    public static int BonusPercent(int level) => Mathf.RoundToInt(BlueprintLiveOps.Or(BlueprintLiveOps.Gurukul?.bonusPercentPerLevel, 5f) * (Mathf.Max(1, level) - 1));
    /// <summary>The level at which slot <paramref name="i"/> (0-based) opens.</summary>
    public static int SlotOpensAt(int i) => i switch { 0 => 1, 1 => 8, 2 => 15, _ => 22 };

    /// <summary>XP a hero would get from <paramref name="hours"/> of training started now.</summary>
    public static int XpFor(string hero, int hours)
    {
        float rate = XpPerHour * (1f + BonusPercent(Level) / 100f) * YagnaBlessings.TeacherFactor;
        return Mathf.RoundToInt(rate * hours);
    }

    public static int Cost(int hours) => FoodPerHour * hours;

    public bool IsTraining(string hero) => slots.Any(s => s.hero == hero);
    public bool Ready(int i) => slots[i].Busy && Now.Ticks >= slots[i].ends;
    public double SecondsLeft(int i) => Math.Max(0, (new DateTime(slots[i].ends) - Now).TotalSeconds);
    public float Progress(int i)
    {
        var s = slots[i];
        if (!s.Busy) return 0f;
        return Mathf.Clamp01((float)((Now.Ticks - s.starts) / (double)Math.Max(1, s.ends - s.starts)));
    }
    public bool AnyReady => Enumerable.Range(0, OpenSlots).Any(Ready);

    /// <summary>Pays and starts training in slot <paramref name="i"/>. Returns an error, or null.</summary>
    public string Start(int i, string hero, int hours)
    {
        if (i < 0 || i >= OpenSlots) return $"Opens at Gurukul level {SlotOpensAt(i)}";
        if (slots[i].Busy) return "This slot is busy";
        if (!PlayerInventory.Current.OwnsHero(hero)) return "You don't own this hero";
        if (IsTraining(hero)) return "Already training";
        if (PlayerTirtha.Current.IsAway(hero)) return "On a pilgrimage";
        if (PlayerHeroes.Current.AtCap(hero)) return "Already at max level: star it up first";
        var cost = new ResourceCost(Cost(hours), 0, 0);
        // shown at once; the server takes the Food, fixes the XP and pays it (Docs/ServerRewards.md)
        if (!SaveSync.Predict(() => PlayerInventory.Current.Spend(cost, "gurukul"))) return PlayerBuildings.NotEnough(cost);
        slots[i] = new Slot { hero = hero, hours = hours, starts = Now.Ticks, ends = Now.AddHours(hours).Ticks, xp = XpFor(hero, hours) };
        Save();
        SaveSync.SendTown("/town/gurukul-start", hero, amount: i, hours: hours);
        Quests.Report(Quests.Train);
        WorldServer.ReportActivity("trainHours", hours);
        return null;
    }

    /// <summary>Gives a finished slot's XP to its hero and frees the slot. Returns the XP given (0 if not ready).</summary>
    public int Claim(int i)
    {
        if (!Ready(i)) return 0;
        var s = slots[i];
        int xp = s.xp;
        SaveSync.PredictHeroes(() => PlayerHeroes.Current.AddXp(s.hero, xp));   // the server pays the XP itself
        slots[i] = new Slot();
        Save();
        SaveSync.SendTown("/town/gurukul-claim", amount: i);
        return xp;
    }

    /// <summary>Debug: every training finishes now.</summary>
    public void FinishAll()
    {
        foreach (var s in slots) if (s.Busy) s.ends = Now.Ticks;
        Save();
    }

    public static void ResetAll() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); current = null; }

    /// <summary>The server's slots (it runs the Gurukul when signed in).</summary>
    public static void ApplyServer(List<Slot> fromServer)
    {
        var g = Current;
        g.slots = new List<Slot>(fromServer);
        while (g.slots.Count < MaxSlots) g.slots.Add(new Slot());
        for (int i = 0; i < g.slots.Count; i++) g.slots[i] ??= new Slot();
        g.Save();
    }
}
