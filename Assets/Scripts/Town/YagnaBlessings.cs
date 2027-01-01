using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The Yagna Altar's timed blessings (Docs/TownResources.md), only one active at a time (user 2026-12-19;
/// a save from before that keeps the ones it has until they end):
/// Harvest (+25% Food, Wood, Stone made), Builder (-15% on builds started), Scholar (-15% on research started),
/// Teacher (+50% Gurukul XP on training started), Fortune (+25% Coin Mine output).
/// Altar level: effect x (1 + 2.5% a level past I), length 4 h + 5 min a level past I. Cost grows with the level.
/// The effect and the end are fixed when offered. Online the server takes the cost and keeps the blessing (world-server
/// Town.Bless), so its build and research timers use it; the device's copy is "player.yagna".
/// </summary>
[Serializable]
public class YagnaBlessings
{
    const string Key = "player.yagna";
    public enum Kind { Harvest, Builder, Scholar, Teacher, Fortune }
    public static readonly Kind[] All = { Kind.Harvest, Kind.Builder, Kind.Scholar, Kind.Teacher, Kind.Fortune };

    [Serializable]
    public class Active { public Kind kind; public long starts, ends; public float effect; }
    public List<Active> active = new List<Active>();

    public static event Action Changed;
    static YagnaBlessings current;
    public static YagnaBlessings Current => current ??= Load();
    static DateTime Now => DateTime.UtcNow;

    static YagnaBlessings Load()
    {
        YagnaBlessings y = null;
        try { y = JsonUtility.FromJson<YagnaBlessings>(PlayerPrefs.GetString(Key, "")); } catch { }
        return y ?? new YagnaBlessings();
    }

    void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // ---------------------------------------------------------------- rules

    public static int Level => PlayerBuildings.Current.Level(Buildings.YagnaAltar);
    // numbers from the blueprint (admin page, Town systems); the world server's Town.Bless uses the same
    static ServerYagnaConfig Cfg => BlueprintLiveOps.Yagna;
    public static float Strength(int level) => 1f + BlueprintLiveOps.Or(Cfg?.strengthPercentPerLevel, 2.5f) / 100f * (Mathf.Max(1, level) - 1);
    public static int Minutes(int level) => (int)((BlueprintLiveOps.Or(Cfg?.baseDurationMinutes, 240) + BlueprintLiveOps.Or(Cfg?.durationMinutesPerLevel, 5) * (Mathf.Max(1, level) - 1))
        * (1 + CivClient.MyPerks.yagna / 100.0));   // the civilization's perk (server: Town blessing length)
    static float BaseEffect(Kind k) => k switch
    {
        Kind.Builder => BlueprintLiveOps.Or(Cfg?.builderReduction, 0.15f), Kind.Scholar => BlueprintLiveOps.Or(Cfg?.scholarReduction, 0.15f),
        Kind.Teacher => BlueprintLiveOps.Or(Cfg?.teacherBonus, 0.50f), Kind.Harvest => BlueprintLiveOps.Or(Cfg?.harvestBonus, 0.25f),
        _ => BlueprintLiveOps.Or(Cfg?.fortuneBonus, 0.25f),
    };
    /// <summary>The share it adds (Harvest, Teacher, Fortune) or takes off (Builder, Scholar) at an Altar level.</summary>
    public static float Effect(Kind k, int level) => Cuts(k) ? Mathf.Min(0.9f, BaseEffect(k) * Strength(level)) : BaseEffect(k) * Strength(level);
    public static bool Cuts(Kind k) => k is Kind.Builder or Kind.Scholar;

    /// <summary>Placeholder cost (board note: 6,000 / 6,000 / 4,000 at XV): Food = Wood = 400 x level, Stone two thirds of that.</summary>
    public static ResourceCost Cost(int level)
    {
        int fw = BlueprintLiveOps.Or(Cfg?.foodWoodCostPerLevel, 400) * Mathf.Max(1, level);
        return new ResourceCost(fw, fw, Mathf.RoundToInt(fw * BlueprintLiveOps.Or(Cfg?.stoneCostFactor, 0.6667f) / 10f) * 10);
    }

    public static string Name(Kind k) => k.ToString();
    public static string Text(Kind k) => k switch
    {
        Kind.Harvest => "Food, Wood and Stone made",
        Kind.Builder => "time on builds you start now",
        Kind.Scholar => "time on research you start now",
        Kind.Teacher => "XP on training you start now",
        _ => "Coin Mine output",
    };
    public static string Big(Kind k, float effect) => $"{(Cuts(k) ? "-" : "+")}{Mathf.RoundToInt(effect * 100f)}%";

    // ---------------------------------------------------------------- state

    public Active Of(Kind k) => active.FirstOrDefault(a => a.kind == k && a.ends > Now.Ticks);
    public bool IsActive(Kind k) => Of(k) != null;
    /// <summary>The blessing burning now (the longest-lasting, should an older save have several), or null.</summary>
    public Active Burning => active.Where(a => a.ends > Now.Ticks).OrderByDescending(a => a.ends).FirstOrDefault();
    public double SecondsLeft(Kind k) { var a = Of(k); return a == null ? 0 : Math.Max(0, (new DateTime(a.ends) - Now).TotalSeconds); }
    public float Left01(Kind k) { var a = Of(k); return a == null ? 0f : (float)((a.ends - Now.Ticks) / (double)Math.Max(1, a.ends - a.starts)); }

    /// <summary>Pays and starts a blessing. Returns an error, or null.</summary>
    public string Offer(Kind k)
    {
        if (Burning is { } b) return b.kind == k ? "Already active" : $"One blessing at a time: {Name(b.kind)} lasts {Buildings.Duration(SecondsLeft(b.kind))} more";
        int level = Level;
        var cost = Cost(level);
        if (!SaveSync.Predict(() => PlayerInventory.Current.Spend(cost, "yagna"))) return PlayerBuildings.NotEnough(cost);
        // a producer keeps what an older blessing of this kind made before it is replaced
        if (k is Kind.Harvest or Kind.Fortune) PlayerBuildings.Current.BankProducers();
        active.RemoveAll(a => a.kind == k);
        active.Add(new Active { kind = k, starts = Now.Ticks, ends = Now.AddMinutes(Minutes(level)).Ticks, effect = Effect(k, level) });
        Save();
        SaveSync.SendTown("/town/bless", kind: k.ToString());   // the server's blessing (and its cost) is the one that counts
        Quests.Report(Quests.Bless);
        return null;
    }

    /// <summary>The server's blessing replaces a burning one of the device's. Ended ones stay: a producer still counts
    /// what they made until it is collected.</summary>
    public static void ApplyServer(string kind, long starts, long ends, float effect)
    {
        var y = Current;
        long now = Now.Ticks;
        bool has = Enum.TryParse(kind, out Kind k) && ends > 0;
        if (has ? y.active.Any(a => a.kind == k && a.starts == starts && a.ends == ends) && y.active.Count(a => a.ends > now) <= 1
                : y.active.All(a => a.ends <= now)) return;
        y.active.RemoveAll(a => a.ends > now || has && a.kind == k);
        if (has) y.active.Add(new Active { kind = k, starts = starts, ends = ends, effect = effect });
        y.Save();
    }

    // ---------------------------------------------------------------- what the game reads

    static float Now01(Kind k) => Current.Of(k)?.effect ?? 0f;
    /// <summary>Multiplies the time of a build started now (Builder).</summary>
    public static float BuildFactor => 1f - Now01(Kind.Builder);
    /// <summary>Multiplies the time of research started now (Scholar).</summary>
    public static float ResearchFactor => 1f - Now01(Kind.Scholar);
    /// <summary>Multiplies Gurukul XP of training started now (Teacher).</summary>
    public static float TeacherFactor => 1f + Now01(Kind.Teacher);

    /// <summary>Extra output a producer made between two times: its rate x the blessing's effect, for the hours the
    /// blessing (Harvest for Farm / Mill / Quarry, Fortune for the Coin Mine) overlapped them.</summary>
    public static double ExtraOutput(string producer, long from, long to, int rate)
    {
        // a plain loop: the Town asks every frame for every producer's bubble (LINQ's closure was garbage each call; profiler 2026-12-27)
        var kind = producer == Buildings.CoinMine ? Kind.Fortune : Kind.Harvest;
        var list = Current.active;
        Active a = null;
        for (int i = 0; i < list.Count; i++) if (list[i].kind == kind) { a = list[i]; break; }
        if (a == null) return 0;
        long s = Math.Max(from, a.starts), e = Math.Min(to, a.ends);
        return e <= s ? 0 : TimeSpan.FromTicks(e - s).TotalHours * rate * a.effect;
    }

    public static void ResetAll() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); current = null; }
}
