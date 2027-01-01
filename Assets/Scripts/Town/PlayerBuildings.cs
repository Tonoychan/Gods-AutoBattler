using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The Town's buildings: their rules (levels I-XI, coin costs, build times, what each level does) and the player's
/// saved state (levels, builds in progress, the Coin Mine's store). All the tuning numbers live in <see cref="Buildings"/>.
/// </summary>
public static class Buildings
{
    public const string TownHall = "TownHall", SummonShrine = "SummonShrine", CoinMine = "CoinMine",
                        Academy = "Academy", AllianceTower = "AllianceTower";
    // the 9 new buildings (Docs/TownResources.md): in the Town and upgradable; what they do comes slice by slice
    public const string Farm = "Farm", LumberMill = "LumberMill", Quarry = "Quarry", Workshop = "Workshop",
                        Storehouse = "Storehouse", KuberaMarket = "KuberaMarket", Gurukul = "Gurukul",
                        YagnaAltar = "YagnaAltar", TirthaHall = "TirthaHall";
    public static readonly string[] All = { TownHall, SummonShrine, CoinMine, Academy, AllianceTower,
                                            Farm, LumberMill, Quarry, Workshop, Storehouse, KuberaMarket, Gurukul, YagnaAltar, TirthaHall };
    /// <summary>The 5 buildings from before the update: older saves already have them built.</summary>
    public static readonly string[] Original = { TownHall, SummonShrine, CoinMine, Academy, AllianceTower };
    public static bool IsOriginal(string id) => Array.IndexOf(Original, id) >= 0;

    public const int MaxLevel = 25;
    /// <summary>Research rows: one per Academy level (Research.Rows). The Academy's cost discount stops growing at XI.</summary>
    public const int ResearchRows = Research.Rows, DiscountRows = 11;

    // ---------------------------------------------------------------- upgrade cost and time

    /// <summary>
    /// Food, Wood and Stone to upgrade a building to <paramref name="toLevel"/> (Docs/TownResources.md, draft numbers):
    /// Food = Wood = 500 x 1.33^(level - 2), Stone = 400 x 1.33^(level - 2) from level 5; the Town Hall costs 50% more.
    /// </summary>
    public static ResourceCost UpgradeCost(string id, int toLevel)
    {
        float k = Mathf.Pow(1.33f, Mathf.Max(0, toLevel - 2)) * (id == TownHall ? 1.5f : 1f);
        int Round(float v) => Mathf.RoundToInt(v / 10f) * 10;
        return new ResourceCost(Round(500f * k), Round(500f * k), toLevel >= 5 ? Round(400f * k) : 0);
    }

    /// <summary>Build time to reach <paramref name="toLevel"/>: 60 s x 1.507^(level - 2): 1 min for II, about 1 h for XII,
    /// 8 d 15 h for XXV (Docs/TownResources.md), less the alliance's, the Workshop's and the Builder blessing's cuts.</summary>
    public static int UpgradeSeconds(int toLevel) =>
        Mathf.RoundToInt((float)(60.0 * System.Math.Pow(1.507, Mathf.Max(0, toLevel - 2))) * AllianceBonus.BuildTimeFactor * WorkshopFactor * YagnaBlessings.BuildFactor * PlayerResearch.Current.Factor(ResearchEffect.BuildTime)
            * CivClient.Faster(CivClient.MyPerks.build));   // the civilization's perk (server: Town.UpgradeSeconds)

    /// <summary>The Workshop's level now (0 while it's a ruin): its cut applies to builds and research started now.</summary>
    public static int WorkshopLevel => PlayerBuildings.Current.IsRuined(Workshop) ? 0 : PlayerBuildings.Current.Level(Workshop);
    /// <summary>Multiplies build and research times: 1% less a Workshop level past I.</summary>
    public static float WorkshopFactor => 1f - WorkshopCut(WorkshopLevel) / 100f;

    // ---------------------------------------------------------------- what each building does

    /// <summary>Coins per single summon at a Summon Shrine level: 200 at I, 1.25% less each level (140 at XXV).</summary>
    public static int SummonCost(int level) => BlueprintLiveOps.SummonCost(level);
    public static float ShrineCut(int level) => 1.25f * (Mathf.Clamp(level, 1, MaxLevel) - 1);

    /// <summary>Coin Mine output: 120 coins/h at I, +108 a level (2,712/h at XXV; to retune, Docs/TownResources.md "Coins").</summary>
    public static int MineRate(int level) => Mathf.RoundToInt(
        (BlueprintLiveOps.Or(BlueprintLiveOps.CoinMine?.rateBasePerHour, 120) + BlueprintLiveOps.Or(BlueprintLiveOps.CoinMine?.ratePerLevel, 108) * (Mathf.Clamp(level, 1, MaxLevel) - 1)) * AllianceBonus.MineFactor);

    // ---------------------------------------------------------------- producers (Coin Mine, Farm, Lumber Mill, Quarry)

    public static readonly string[] Producers = { CoinMine, Farm, LumberMill, Quarry };
    public static bool IsProducer(string id) => Array.IndexOf(Producers, id) >= 0;
    public static SaveSync.Currency Produces(string id) => id switch
    {
        Farm => SaveSync.Currency.Food, LumberMill => SaveSync.Currency.Wood, Quarry => SaveSync.Currency.Stone, _ => SaveSync.Currency.Coins,
    };
    /// <summary>"coins", "Food"...: what a producer makes, for its texts.</summary>
    public static string Product(string id) => IsProducer(id) && id != CoinMine ? Produces(id).ToString() : "coins";
    public static int ProduceRate(string id, int level) => Mathf.RoundToInt(PlainRate(id, level) * (1f + LiveEvents.Blessing / 100f) * CivClient.More(CivOutput(id)));
    /// <summary>The civilization's resource perk on a producer, percent (server: Town.Ctx.CivOutput).</summary>
    static int CivOutput(string id) { var p = CivClient.MyPerks; return id switch { Farm => p.food, LumberMill => p.wood, Quarry => p.stone, _ => p.coins }; }
    static int PlainRate(string id, int level) => id switch
    {
        Farm => Boost(FoodRate(level), ResearchEffect.Food), LumberMill => Boost(WoodRate(level), ResearchEffect.Wood),
        Quarry => Boost(StoneRate(level), ResearchEffect.Stone), _ => MineRate(level),
    };
    static int Boost(int rate, ResearchEffect e) => Mathf.RoundToInt(rate * PlayerResearch.Current.Factor(e));   // Development research
    /// <summary>A producer holds this many hours of output (the Storehouse's level; 12 h without it).</summary>
    public static float ProducerHours => PlayerBuildings.Current.IsRuined(Storehouse) ? 12f : StoreHours(PlayerBuildings.Current.Level(Storehouse));
    public static int Capacity(string id, int level) => Mathf.RoundToInt(ProduceRate(id, level) * ProducerHours);
    /// <summary>The bubble over a producer shows once 10 minutes' worth is waiting.</summary>
    public static int ReadyAmount(string id, int level) => Mathf.Max(1, ProduceRate(id, level) / 6);

    /// <summary>One research runs at a time; the Academy's level is the highest research row (tier) that is open.</summary>
    public const int ResearchSlots = 1;
    public static int ResearchTier(int level) => Mathf.Clamp(level, 1, ResearchRows);
    public static int ResearchDiscount(int level) => 3 * (Mathf.Clamp(level, 1, DiscountRows) - 1);

    /// <summary>Alliance Tower (placeholder): minutes each ally's help takes off a build.</summary>
    public static int HelpMinutes(int level) => Mathf.Clamp(level, 1, MaxLevel);

    /// <summary>The planned XXV-level numbers (Docs/TownResources.md) read at a level: <paramref name="from"/> at I,
    /// <paramref name="to"/> at XXV.</summary>
    static int Span(int level, float from, float to) => Mathf.RoundToInt(from + (to - from) * (Mathf.Max(1, level) - 1) / 24f);
    public static int FoodRate(int level) => Span(level, 300, 10000);
    public static int WoodRate(int level) => Span(level, 300, 10000);
    public static int StoneRate(int level) => Span(level, 200, 8000);
    public static float StoreHours(int level) => 12f + 0.5f * (Mathf.Max(1, level) - 1);

    /// <summary>Raid-safe: this much of a resource can never be taken by a World Map raid (Storehouse level; 0 = ruined
    /// or not built = level I's amount). Food / Wood 10,000 at I up to 600,000 at XXV, Stone 8,000 up to 480,000.
    /// Same numbers on the server (world-server WorldCastleRules.RaidSafe).</summary>
    public static int RaidSafe(SaveSync.Currency c, int storehouseLevel) => c == SaveSync.Currency.Stone
        ? Span(storehouseLevel, 8000, 480000) : Span(storehouseLevel, 10000, 600000);
    /// <summary>A raid takes this share of what is above the raid-safe amount, up to RaidCap of each resource.</summary>
    public const float RaidSlice = 0.05f;
    public const int RaidCap = 50000;
    public static int StorehouseLevel => PlayerBuildings.Current.IsRuined(Storehouse) ? 1 : PlayerBuildings.Current.Level(Storehouse);
    /// <summary>What a raid would take of a resource now.</summary>
    public static int RaidTake(SaveSync.Currency c, int have) =>
        Mathf.Min(RaidCap, Mathf.RoundToInt(Mathf.Max(0, have - RaidSafe(c, StorehouseLevel)) * RaidSlice));
    public static int WorkshopCut(int level) => Mathf.Max(0, level - 1);
    public static int MarketBack(int level) => Span(level, BlueprintLiveOps.Or(BlueprintLiveOps.Market?.tradeBackPercentAtLevel1, 50), BlueprintLiveOps.Or(BlueprintLiveOps.Market?.tradeBackPercentAtMaxLevel, 75));
    public static int MarketLimit(int level) => Span(level, BlueprintLiveOps.Or(BlueprintLiveOps.Market?.dailyLimitAtLevel1, 5000), BlueprintLiveOps.Or(BlueprintLiveOps.Market?.dailyLimitAtMaxLevel, 100000));
    public static int GurukulSlots(int level) => Mathf.Min(BlueprintLiveOps.Or(BlueprintLiveOps.Gurukul?.maxSlots, PlayerGurukul.MaxSlots),
        1 + (level >= 8 ? 1 : 0) + (level >= 15 ? 1 : 0) + (level >= 22 ? 1 : 0));
    public static int TirthaOffers(int level) => Mathf.Clamp(BlueprintLiveOps.Or(BlueprintLiveOps.Tirtha?.offersPerDayAtLevel1, 3), 1, 5) + (   // 8 places at most
        level >= 9 ? 1 : 0) + (level >= 17 ? 1 : 0) + (level >= 25 ? 1 : 0);

    public static string Name(string id) => id switch
    {
        TownHall => "Town Hall",
        SummonShrine => "Summon Shrine",
        CoinMine => "Coin Mine",
        Academy => "Academy",
        AllianceTower => "Alliance Tower",
        Farm => "Farm",
        LumberMill => "Lumber Mill",
        Quarry => "Quarry",
        Workshop => "Vishvakarma's Workshop",
        Storehouse => "Storehouse",
        KuberaMarket => "Kubera's Market",
        Gurukul => "Gurukul",
        YagnaAltar => "Yagna Altar",
        TirthaHall => "Tirtha Hall",
        _ => id,
    };

    public static string Description(string id) => id switch
    {
        TownHall => "The heart of your town. No other building can be higher than the Town Hall, and each level unlocks new features.",
        SummonShrine => "Summon heroes, skills and their shards with coins. Upgrading it makes every summon cheaper.",
        CoinMine => "Produces coins over time, even while you're away. Collect from its screen or the coin above it. Upgrading it digs faster and stores more.",
        Academy => "Research upgrades for all your heroes' stats. One research at a time; upgrading it opens more research and makes it cheaper. Opens at Town Hall 2.",
        AllianceTower => "Your alliance's meeting place. Upgrading it makes your allies' help count for more. Opens at Town Hall 3.",
        Farm => "Grows Food over time, even while you're away, for buildings and research. Collect from its screen or the bubble above it. Upgrading it grows more.",
        LumberMill => "Cuts Wood over time, even while you're away, for buildings and research. Collect from its screen or the bubble above it. Upgrading it cuts more.",
        Quarry => "Cuts Stone over time, even while you're away, for buildings from level 5 and deeper research. Opens at Town Hall 4. Upgrading it cuts more.",
        Workshop => "Vishvakarma's craftsmen speed up every build and research you start. Opens at Town Hall 2.",
        Storehouse => "Lets your Coin Mine, Farm, Lumber Mill and Quarry hold more, and keeps some of your Food, Wood and Stone safe from raids. Opens at Town Hall 2.",
        KuberaMarket => "Trade one resource for another, or buy them with gems. Opens at Town Hall 4.",
        Gurukul => "Train heroes for XP while you're away; they can still fight. Opens at Town Hall 3.",
        YagnaAltar => "Offer resources to the sacred fire for a timed blessing. Opens at Town Hall 5.",
        TirthaHall => "Send heroes to holy places for rewards each day; they can still fight. Opens at Town Hall 5.",
        _ => "",
    };

    /// <summary>One line describing what the building does at a level.</summary>
    public static string Effect(string id, int level) => id switch
    {
        TownHall => $"Other buildings up to level {level}",
        SummonShrine => $"Summon: {SummonCost(level)} coins  ·  x10: {SummonCost(level) * 10}",
        CoinMine => $"{RewardItem.Short(MineRate(level))} coins/hour  ·  stores {RewardItem.Short(Capacity(id, level))}",
        Academy => $"Research rows 1-{ResearchTier(level)} open  ·  research -{ResearchDiscount(level)}% cost",
        AllianceTower => $"Each ally's help: -{HelpMinutes(level)} min build time",
        Farm or LumberMill or Quarry => $"{RewardItem.Short(ProduceRate(id, level))} {Product(id)}/hour  ·  stores {RewardItem.Short(Capacity(id, level))}",
        Workshop => $"Build and research time -{WorkshopCut(level)}%",
        Storehouse => $"Producers store {StoreHours(level):0.#} h",
        KuberaMarket => $"Trades give {MarketBack(level)}% back  ·  {RewardItem.Short(MarketLimit(level))} a day",
        Gurukul => $"{GurukulSlots(level)} training slot{(GurukulSlots(level) == 1 ? "" : "s")}  ·  +{PlayerGurukul.BonusPercent(level)}% XP",
        YagnaAltar => $"Blessings last {Duration(60 * YagnaBlessings.Minutes(level))}  ·  strength +{Mathf.RoundToInt((YagnaBlessings.Strength(level) - 1f) * 100f)}%",
        TirthaHall => $"{TirthaOffers(level)} pilgrimages a day",
        _ => "",
    };

    /// <summary>The rows of the upgrade panel's benefit table: a label and the value at a level.</summary>
    public static (string label, string value)[] Benefits(string id, int level) => id switch
    {
        TownHall => new[] { ("Building level cap", level.ToString()), ("Features unlocked", $"{TownFeatures.UnlockedAt(level)} / {TownFeatures.All.Length}") },
        SummonShrine => new[]
        {
            ("Summon x1", $"{RewardItem.Short(SummonCost(level))}"),
            ("Summon x10", $"{RewardItem.Short(SummonCost(level) * 10)}"),
            ("Discount", level <= 1 ? "0%" : $"-{ShrineCut(level):0.##}%"),
        },
        CoinMine => new[]
        {
            ("Coins per hour", $"{RewardItem.Short(MineRate(level))}"),
            ("Storage", $"{RewardItem.Short(Capacity(id, level))}"),
        },
        Academy => new[]
        {
            ("Research rows open", $"1-{ResearchTier(level)}"),
            ("Research discount", ResearchDiscount(level) == 0 ? "0%" : $"-{ResearchDiscount(level)}%"),
        },
        AllianceTower => new[] { ("Help per ally", $"-{HelpMinutes(level)} min") },
        Farm or LumberMill or Quarry => new[]
        {
            ($"{Product(id)} per hour", $"{RewardItem.Short(ProduceRate(id, level))}"),
            ("Storage", $"{RewardItem.Short(Capacity(id, level))}"),
        },
        Workshop => new[]
        {
            ("Build time", Percent(-WorkshopCut(level))),
            ("Research time", Percent(-WorkshopCut(level))),
            ("A 10h build takes", Duration(36000 * (1f - WorkshopCut(level) / 100f))),
        },
        Storehouse => StoreRows(level),
        KuberaMarket => new[] { ("Trade rate", $"{MarketBack(level)}%"), ("Daily limit", $"{RewardItem.Short(MarketLimit(level))}") },
        Gurukul => new[] { ("Training slots", $"{GurukulSlots(level)}"), ("XP bonus", $"+{PlayerGurukul.BonusPercent(level)}%") },
        YagnaAltar => new[]
        {
            ("Blessing length", Duration(60 * YagnaBlessings.Minutes(level))),
            ("Strength", $"+{Mathf.RoundToInt((YagnaBlessings.Strength(level) - 1f) * 1000f) / 10f}%"),
        },
        TirthaHall => new[] { ("Pilgrimages a day", $"{TirthaOffers(level)}") },
        _ => new (string, string)[0],
    };

    static string Percent(int p) => p == 0 ? "0%" : $"{p}%";

    /// <summary>The Storehouse's rows: its hours, then what the producers hold at that many hours (their levels now).</summary>
    static (string, string)[] StoreRows(int level)
    {
        var pb = PlayerBuildings.Current;
        string Holds(string id) => $"{RewardItem.Short(Mathf.RoundToInt(ProduceRate(id, pb.Level(id)) * StoreHours(level)))}";
        var rows = new List<(string, string)> { ("Storage time", $"{StoreHours(level):0.#}h") };
        if (pb.Level(Farm) == pb.Level(LumberMill)) rows.Add(("Farm and Lumber Mill hold", Holds(Farm)));
        else { rows.Add(("Farm holds", Holds(Farm))); rows.Add(("Lumber Mill holds", Holds(LumberMill))); }
        if (TownFeatures.IsUnlocked(TownFeatures.Quarry)) rows.Add(("Quarry holds", Holds(Quarry)));
        rows.Add(("Raid-safe Food & Wood / Stone", $"{RewardItem.Short(RaidSafe(SaveSync.Currency.Food, level))} / {RewardItem.Short(RaidSafe(SaveSync.Currency.Stone, level))}"));
        return rows.ToArray();
    }


    /// <summary>"45s", "12m 05s", "3h 20m", "2d 12h".</summary>
    public static string Duration(double seconds)
    {
        var s = Math.Max(0, (int)Math.Ceiling(seconds));
        if (s < 60) return $"{s}s";
        if (s < 3600) return $"{s / 60}m {s % 60:00}s";
        if (s < 86400) return $"{s / 3600}h {s / 60 % 60:00}m";
        return $"{s / 86400}d {s / 3600 % 24}h";
    }
}

/// <summary>The player's buildings, saved on the device: levels, builds in progress and the Coin Mine's store.</summary>
[Serializable]
public class PlayerBuildings
{
    const string Key = "player.buildings";

    [Serializable]
    public class Entry
    {
        public string id;
        public int level = 1;
        public long buildEnds;      // UTC ticks when the build finishes; 0 = not building
        public long buildStarts;    // UTC ticks the build started (0 in older saves: progress is worked out from the level)
        public bool ruined;         // a new game starts with every building but the Town Hall in ruins
        public long since;          // producers: UTC ticks the current run started (at the current level)
        public float banked;        // producers: what was made before the last level change
    }

    public List<Entry> entries = new List<Entry>();
    /// <summary>Builders owned: 1 free, a 2nd from the Store's builder pack (Docs/TownResources.md, "Builders").
    /// shortcut: kept in this save, which the server only copies; check the purchase on the server when billing is real.</summary>
    public int builders = 1;
    public const int MaxBuilders = 2;
    // older saves kept the Coin Mine's run here; moved onto its entry (since / banked) when loaded
    public long mineSince;
    public float mineBanked;
    // the server's Yagna blessing, sent with its buildings (YagnaBlessings.ApplyServer); unused on the device's own save
    public string blessing;
    public long blessingStarts, blessingEnds;
    public float blessingEffect;

    /// <summary>Raised after any change (an upgrade started or finished, coins collected).</summary>
    public static event Action Changed;

    static PlayerBuildings current;
    public static PlayerBuildings Current => current ??= Load();

    static DateTime Now => DateTime.UtcNow;

    static PlayerBuildings Load()
    {
        PlayerBuildings p = null;
        var json = PlayerPrefs.GetString(Key, "");
        if (!string.IsNullOrEmpty(json))
        {
            try { p = JsonUtility.FromJson<PlayerBuildings>(json); } catch { p = null; }
        }
        bool fresh = p == null;
        p ??= new PlayerBuildings();
        foreach (var id in Buildings.All)
            if (p.entries.All(e => e.id != id))
                p.entries.Add(new Entry { id = id, ruined = id != Buildings.TownHall && (fresh || !Buildings.IsOriginal(id)) });
        p.MoveMine();
        return p;
    }

    /// <summary>An older save's Coin Mine run moves onto its entry; a producer without a run starts one now.</summary>
    void MoveMine()
    {
        var mine = Get(Buildings.CoinMine);
        if (mine.since == 0 && mineSince != 0) { mine.since = mineSince; mine.banked = mineBanked; }
        mineSince = 0; mineBanked = 0f;
        foreach (var id in Buildings.Producers) { var e = Get(id); if (e.since == 0) e.since = Now.Ticks; }
    }

    public void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        Changed?.Invoke();
        SaveSync.ScheduleProgressPush();
        SaveSync.FlushProgressPush();
    }

    /// <summary>The server's buildings replace the device's (the server owns them, Docs/ServerAuthority.md), except:
    /// the producers' stores stay the device's (phase 2), and a build the server already finished is finished here
    /// on the next Tick, so it still gets its effect, toast and XP.</summary>
    public static void ApplyServer(string json)
    {
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            var server = JsonUtility.FromJson<PlayerBuildings>(json) ?? new PlayerBuildings();
            var old = current;
            if (old != null)
                foreach (var e in server.entries)
                {
                    var mine = old.entries.FirstOrDefault(x => x.id == e.id);
                    if (mine == null) continue;
                    e.since = mine.since;
                    e.banked = mine.banked;
                    bool finishedThere = mine.buildEnds > 0 && e.buildEnds == 0
                                      && (mine.ruined ? !e.ruined : !e.ruined && e.level == mine.level + 1);
                    if (finishedThere) { e.level = mine.level; e.ruined = mine.ruined; e.buildStarts = mine.buildStarts; e.buildEnds = Math.Min(mine.buildEnds, Now.Ticks); }
                }
            YagnaBlessings.ApplyServer(server.blessing, server.blessingStarts, server.blessingEnds, server.blessingEffect);
            current = server;
            current.MoveMine();
            json = JsonUtility.ToJson(current);
            PlayerPrefs.SetString(Key, json);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
        catch (System.Exception e) { Debug.LogWarning("PlayerBuildings.ApplyServer: " + e.Message); }
    }

    /// <summary>Wipes every building back to level I (debug reset).</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        current = null;
        Changed?.Invoke();
        SaveSync.SendTown("/debug/town", action: "reset-buildings");
    }

    // a plain loop: the Town asks this for every building many times a frame (LINQ's closure was garbage each call; profiler 2026-12-27)
    Entry Get(string id)
    {
        for (int i = 0; i < entries.Count; i++) if (entries[i].id == id) return entries[i];
        return AddEntry(id);
    }
    // a save from before the 9 new buildings (also the server's copy) gets them as ruins
    Entry AddEntry(string id) { var e = new Entry { id = id, ruined = !Buildings.IsOriginal(id) }; entries.Add(e); return e; }

    public int Level(string id) => Mathf.Clamp(Get(id).level, 1, Buildings.MaxLevel);
    public bool IsBuilding(string id) => Get(id).buildEnds > 0;
    public bool IsRuined(string id) => Get(id).ruined;

    /// <summary>Food and Wood to rebuild a ruined building (the level II bundle without the Town Hall's extra).</summary>
    public static ResourceCost RebuildCost(string id) => new ResourceCost(500, 500);
    public const int RebuildSeconds = 5;

    /// <summary>Rebuilds a ruined building at level I. Returns an error message, or null on success.</summary>
    public string Rebuild(string id, bool free = false)
    {
        var e = Get(id);
        if (!e.ruined) return null;
        if (e.buildEnds > 0) return "Already rebuilding";
        var block = LockedOrBusy(id);
        if (block != null) return block;
        if (!free && !SaveSync.Predict(() => PlayerInventory.Current.Spend(RebuildCost(id), "rebuild"))) return NotEnough(RebuildCost(id));
        e.buildEnds = Now.AddSeconds(RebuildSeconds).Ticks;   // stays a ruin until the build finishes (Complete)
        e.buildStarts = Now.Ticks;
        Save();
        SaveSync.SendTown("/town/rebuild", id);   // the server's rebuild (and its cost) is the one that counts
        return null;
    }
    /// <summary>Builds (and rebuilds) running now.</summary>
    public int BusyBuilders => entries.Count(e => e.buildEnds > 0);

    /// <summary>As many builds at once as builders owned: null when one is free for this building.</summary>
    public string BuilderBusy(string id)
    {
        if (BuildersFree(id)) return null;
        return builders <= 1 ? $"The builder is busy with the {Buildings.Name(entries.First(e => e.id != id && e.buildEnds > 0).id)}" : "Both builders are busy";
    }

    /// <summary>A builder is free for this building (no list, no words: asked every frame).</summary>
    bool BuildersFree(string id)
    {
        int busy = 0;
        for (int i = 0; i < entries.Count; i++) if (entries[i].id != id && entries[i].buildEnds > 0) busy++;
        return busy < Mathf.Max(1, builders);
    }

    /// <summary>The Store's builder pack: one more builder, for good.</summary>
    public void AddBuilder()
    {
        builders = Mathf.Min(MaxBuilders, Mathf.Max(1, builders) + 1);
        Save();
        SaveSync.SendTown("/town/add-builder");
    }

    /// <summary>A ruin can't be rebuilt before the Town Hall unlocks what it holds, or while the builder is busy.</summary>
    public string LockedOrBusy(string id)
    {
        string feature = TownFeatures.ForBuilding(id);
        if (feature != null && !TownFeatures.IsUnlocked(feature)) return $"Rebuild it at {TownFeatures.Requirement(feature)}";
        return BuilderBusy(id);
    }

    public double BuildSecondsLeft(string id) => IsBuilding(id) ? Math.Max(0, (new DateTime(Get(id).buildEnds) - Now).TotalSeconds) : 0;
    /// <summary>0..1 progress of the current build.</summary>
    public float BuildProgress(string id)
    {
        if (!IsBuilding(id)) return 0f;
        var b = Get(id);
        // the build's own start and end: a time cut that changes later (a blessing ending) doesn't move the bar
        if (b.buildStarts > 0 && b.buildEnds > b.buildStarts)
            return Mathf.Clamp01((float)((Now.Ticks - b.buildStarts) / (double)(b.buildEnds - b.buildStarts)));
        float total = IsRuined(id) ? RebuildSeconds : Buildings.UpgradeSeconds(Level(id) + 1);
        return Mathf.Clamp01(1f - (float)BuildSecondsLeft(id) / total);
    }

    /// <summary>Why the building can't be upgraded now, or null if it can (coins aside, see <see cref="CanAfford"/>).</summary>
    public string Blocker(string id)
    {
        int level = Level(id);
        if (IsRuined(id)) return "Rebuild it first";
        if (IsBuilding(id)) return "Already upgrading";
        var busy = BuilderBusy(id);
        if (busy != null) return busy;
        if (level >= Buildings.MaxLevel) return "Max level";
        if (id != Buildings.TownHall && level + 1 > Level(Buildings.TownHall))
            return $"Needs Town Hall {level + 1}";
        return null;
    }

    public bool CanAfford(string id) => PlayerInventory.Current.CanAfford(Buildings.UpgradeCost(id, Level(id) + 1));

    /// <summary>"Not enough Wood: needs 1,200 more" for the first resource the bundle is short of.</summary>
    public static string NotEnough(ResourceCost cost)
    {
        var inv = PlayerInventory.Current;
        var c = inv.Short(cost);
        if (c == null) return null;
        int need = c == SaveSync.Currency.Food ? cost.food : c == SaveSync.Currency.Wood ? cost.wood : cost.stone;
        return $"Not enough {c}: needs {RewardItem.Short(need - inv.Amount(c.Value))} more";
    }

    /// <summary>True when an upgrade can start right now (the green arrow).</summary>
    public bool CanUpgrade(string id)
    {
        // Blocker's rules without its messages: the Town asks every frame for every building's arrow
        int level = Level(id);
        if (IsRuined(id) || IsBuilding(id) || !BuildersFree(id) || level >= Buildings.MaxLevel) return false;
        if (id != Buildings.TownHall && level + 1 > Level(Buildings.TownHall)) return false;
        return CanAfford(id);
    }

    /// <summary>Pays and starts the build. Returns an error message, or null on success.</summary>
    public string StartUpgrade(string id)
    {
        var block = Blocker(id);
        if (block != null) return block;
        var cost = Buildings.UpgradeCost(id, Level(id) + 1);
        if (!SaveSync.Predict(() => PlayerInventory.Current.Spend(cost, "upgrade"))) return NotEnough(cost);
        Get(id).buildEnds = Now.AddSeconds(Buildings.UpgradeSeconds(Level(id) + 1)).Ticks;
        Get(id).buildStarts = Now.Ticks;
        Save();
        SaveSync.SendTown("/town/upgrade", id);
        Quests.Report(Quests.Upgrade);
        return null;
    }

    /// <summary>Finishes builds whose time is up. Returns the names of the buildings that just levelled up.</summary>
    public List<string> Tick()
    {
        List<string> done = null;
        foreach (var e in entries)
        {
            if (e.buildEnds <= 0 || e.buildEnds > Now.Ticks) continue;
            Complete(e);
            (done ??= new List<string>()).Add(e.id);
        }
        if (done != null) Save();
        return done;
    }

    /// <summary>Cuts time off a running build (alliance help). Returns false if it isn't building.</summary>
    public bool SpeedUp(string id, int seconds)
    {
        var e = Get(id);
        if (e.buildEnds <= 0) return false;
        e.buildEnds -= TimeSpan.FromSeconds(seconds).Ticks;
        Save();
        return true;
    }

    /// <summary>Ends a running build now for gems (1 a minute left, as Research); the next Tick finishes it. Returns an error, or null.</summary>
    public string SpeedUpWithGems(string id)
    {
        if (!IsBuilding(id)) return "Nothing is being built";
        int gems = Research.SpeedUpGems(BuildSecondsLeft(id));
        if (!SaveSync.Predict(() => PlayerInventory.Current.SpendGems(gems))) return $"Needs {gems} gems";
        Get(id).buildEnds = Now.Ticks;   // Tick completes it, with the Town's finish effect and toast
        Save();
        SaveSync.SendTown("/town/speedup", id, "build");
        return null;
    }

    /// <summary>Debug: finishes every build now.</summary>
    public int FinishAll()
    {
        int n = 0;
        foreach (var e in entries.Where(e => e.buildEnds > 0)) { Complete(e); n++; }
        if (n > 0) Save();
        SaveSync.SendTown("/debug/town", action: "finish");   // a Development server only
        return n;
    }

    /// <summary>Debug: every building built (ruins rebuilt), no build running, at the max level. Returns how many changed.</summary>
    public int MaxAll()
    {
        int n = 0;
        foreach (var id in Buildings.All)
        {
            var e = Get(id);
            if (!e.ruined && e.buildEnds == 0 && e.level >= Buildings.MaxLevel) continue;
            if (Buildings.IsProducer(id))
            {
                if (e.ruined || e.since == 0) { e.banked = 0f; e.since = Now.Ticks; }
                else Bank(e);   // keep what was made at the old rate
            }
            e.ruined = false;
            e.buildEnds = 0;
            e.buildStarts = 0;
            e.level = Buildings.MaxLevel;
            n++;
        }
        if (n > 0) Save();
        SaveSync.SendTown("/debug/town", action: "max");
        return n;
    }

    void Complete(Entry e)
    {
        e.buildEnds = 0;
        e.buildStarts = 0;
        if (e.ruined)
        {
            e.ruined = false;   // rebuilt at level I
            if (Buildings.IsProducer(e.id)) { e.banked = 0f; e.since = Now.Ticks; }   // producing starts now
            return;
        }
        if (Buildings.IsProducer(e.id)) Bank(e);   // keep what was made at the old rate
        e.level = Mathf.Min(Buildings.MaxLevel, e.level + 1);
        PlayerXp.Add(PlayerXp.Building(e.level));
    }

    // ---------------------------------------------------------------- producers (Coin Mine, Farm, Lumber Mill, Quarry)

    /// <summary>What is waiting in a producer (capped by its store).</summary>
    public int Stored(string id)
    {
        if (!Buildings.IsProducer(id) || IsRuined(id)) return 0;
        var e = Get(id);
        int level = Level(id);
        double hours = e.since == 0 ? 0 : Math.Max(0, (Now - new DateTime(e.since)).TotalHours);
        int rate = Buildings.ProduceRate(id, level);
        double total = e.banked + hours * rate + (e.since == 0 ? 0 : YagnaBlessings.ExtraOutput(id, e.since, Now.Ticks, rate));
        return (int)Math.Min(Buildings.Capacity(id, level), Math.Floor(total));
    }

    public bool Ready(string id) => Stored(id) >= Buildings.ReadyAmount(id, Level(id));
    public bool Full(string id) => Stored(id) >= Buildings.Capacity(id, Level(id));

    void Bank(Entry e)
    {
        e.banked = Stored(e.id);
        e.since = Now.Ticks;
    }

    /// <summary>Banks every producer's run so far (before a Harvest / Fortune blessing is replaced).</summary>
    public void BankProducers()
    {
        foreach (var id in Buildings.Producers) if (!IsRuined(id)) Bank(Get(id));
        Save();
    }

    /// <summary>Moves what a producer made into the wallet. Returns how much.</summary>
    public int Collect(string id)
    {
        int n = Stored(id);
        var e = Get(id);
        e.banked = 0f;
        e.since = Now.Ticks;
        if (n > 0)
        {
            var inv = PlayerInventory.Current;
            // shown at once; the server works out and pays the real amount (its answer replaces the wallet), so no grant is sent
            SaveSync.Predict(() =>
            {
                switch (Buildings.Produces(id))
                {
                    case SaveSync.Currency.Food: inv.Grant(new ResourceCost(n, 0), "harvest"); break;
                    case SaveSync.Currency.Wood: inv.Grant(new ResourceCost(0, n), "harvest"); break;
                    case SaveSync.Currency.Stone: inv.Grant(new ResourceCost(0, 0, n), "harvest"); break;
                    default: inv.AddCoins(n); break;
                }
                return true;
            });
        }
        Save();
        SaveSync.SendTown("/town/collect", id);   // Docs/ServerRewards.md: the server's store and payout are the ones that count
        if (n > 0) Quests.Report(Quests.Mine);   // any producer counts ("Collect from a producer")
        return n;
    }

    /// <summary>Debug: fills every producer's store.</summary>
    public void FillProducers()
    {
        foreach (var id in Buildings.Producers)
        {
            var e = Get(id);
            e.banked = Buildings.Capacity(id, Level(id));
            e.since = Now.Ticks;
        }
        Save();
    }
}
