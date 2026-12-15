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
    public static readonly string[] All = { TownHall, SummonShrine, CoinMine, Academy, AllianceTower };

    public const int MaxLevel = 11;

    // ---------------------------------------------------------------- upgrade cost and time

    /// <summary>
    /// Food, Wood and Stone to upgrade a building to <paramref name="toLevel"/> (Docs/TownResources.md, draft numbers):
    /// Food = Wood = 500 x 1.33^(level - 2), Stone = 400 x 1.33^(level - 2) from level V; the Town Hall costs 50% more.
    /// </summary>
    public static ResourceCost UpgradeCost(string id, int toLevel)
    {
        float k = Mathf.Pow(1.33f, Mathf.Max(0, toLevel - 2)) * (id == TownHall ? 1.5f : 1f);
        int Round(float v) => Mathf.RoundToInt(v / 10f) * 10;
        return new ResourceCost(Round(500f * k), Round(500f * k), toLevel >= 5 ? Round(400f * k) : 0);
    }

    /// <summary>Build time to reach <paramref name="toLevel"/>: 1 min for II, doubling each level (about 8.5 h for XI).</summary>
    public static int UpgradeSeconds(int toLevel) => Mathf.RoundToInt(60 * (1 << Mathf.Clamp(toLevel - 2, 0, 9)) * AllianceBonus.BuildTimeFactor);

    // ---------------------------------------------------------------- what each building does

    /// <summary>Coins per single summon at a Summon Shrine level: 200 at I, 3% less each level (140 at XI).</summary>
    public static int SummonCost(int level) => Mathf.RoundToInt(200f * (1f - 0.03f * (Mathf.Clamp(level, 1, MaxLevel) - 1)));

    /// <summary>Coin Mine output: 120 coins/h at I up to 1200/h at XI.</summary>
    public static int MineRate(int level) => Mathf.RoundToInt((120 + 108 * (Mathf.Clamp(level, 1, MaxLevel) - 1)) * AllianceBonus.MineFactor);
    public const float MineStoreHours = 12f;
    public static int MineCapacity(int level) => Mathf.RoundToInt(MineRate(level) * MineStoreHours);
    /// <summary>The coin bubble shows once 10 minutes' worth is waiting.</summary>
    public static int MineReadyAmount(int level) => Mathf.Max(1, MineRate(level) / 6);

    /// <summary>One research runs at a time; the Academy's level is the highest research row (tier) that is open.</summary>
    public const int ResearchSlots = 1;
    public static int ResearchTier(int level) => Mathf.Clamp(level, 1, MaxLevel);
    public static int ResearchDiscount(int level) => 3 * (Mathf.Clamp(level, 1, MaxLevel) - 1);

    /// <summary>Alliance Tower (placeholder): minutes each ally's help takes off a build.</summary>
    public static int HelpMinutes(int level) => Mathf.Clamp(level, 1, MaxLevel);

    public static string Name(string id) => id switch
    {
        TownHall => "Town Hall",
        SummonShrine => "Summon Shrine",
        CoinMine => "Coin Mine",
        Academy => "Academy",
        AllianceTower => "Alliance Tower",
        _ => id,
    };

    public static string Description(string id) => id switch
    {
        TownHall => "The heart of your town. No other building can be higher than the Town Hall, and each level unlocks new features.",
        SummonShrine => "Summon heroes, skills and their shards with coins. Upgrading it makes every summon cheaper.",
        CoinMine => "Produces coins over time, even while you're away. Collect from its screen or the coin above it. Upgrading it digs faster and stores more.",
        Academy => "Research upgrades for all your heroes' stats. One research at a time; upgrading it opens more research and makes it cheaper. Opens at Town Hall II.",
        AllianceTower => "Your alliance's meeting place. Upgrading it makes your allies' help count for more. Opens at Town Hall III.",
        _ => "",
    };

    /// <summary>One line describing what the building does at a level.</summary>
    public static string Effect(string id, int level) => id switch
    {
        TownHall => $"Other buildings up to level {Roman(level)}",
        SummonShrine => $"Summon: {SummonCost(level)} coins  ·  x10: {SummonCost(level) * 10}",
        CoinMine => $"{MineRate(level):N0} coins/hour  ·  stores {MineCapacity(level):N0}",
        Academy => $"Research rows I-{Roman(ResearchTier(level))} open  ·  research -{ResearchDiscount(level)}% cost",
        AllianceTower => $"Each ally's help: -{HelpMinutes(level)} min build time",
        _ => "",
    };

    /// <summary>The rows of the upgrade panel's benefit table: a label and the value at a level.</summary>
    public static (string label, string value)[] Benefits(string id, int level) => id switch
    {
        TownHall => new[] { ("Building level cap", Roman(level)), ("Features unlocked", $"{TownFeatures.UnlockedAt(level)} / {TownFeatures.All.Length}") },
        SummonShrine => new[]
        {
            ("Summon x1", $"{SummonCost(level):N0}"),
            ("Summon x10", $"{SummonCost(level) * 10:N0}"),
            ("Discount", level <= 1 ? "0%" : $"-{3 * (Mathf.Clamp(level, 1, MaxLevel) - 1)}%"),
        },
        CoinMine => new[]
        {
            ("Coins per hour", $"{MineRate(level):N0}"),
            ("Storage", $"{MineCapacity(level):N0}"),
        },
        Academy => new[]
        {
            ("Research rows open", $"I-{Roman(ResearchTier(level))}"),
            ("Research discount", ResearchDiscount(level) == 0 ? "0%" : $"-{ResearchDiscount(level)}%"),
        },
        AllianceTower => new[] { ("Help per ally", $"-{HelpMinutes(level)} min") },
        _ => new (string, string)[0],
    };

    static readonly string[] Numerals = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI" };
    public static string Roman(int level) => level >= 1 && level < Numerals.Length ? Numerals[level] : level.ToString();

    /// <summary>"45s", "12m 05s", "3h 20m".</summary>
    public static string Duration(double seconds)
    {
        var s = Math.Max(0, (int)Math.Ceiling(seconds));
        if (s < 60) return $"{s}s";
        if (s < 3600) return $"{s / 60}m {s % 60:00}s";
        return $"{s / 3600}h {s / 60 % 60:00}m";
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
        public bool ruined;         // a new game starts with every building but the Town Hall in ruins
    }

    public List<Entry> entries = new List<Entry>();
    public long mineSince;          // UTC ticks the mine's current run started (at its current level)
    public float mineBanked;        // coins already mined before the last level change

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
            if (p.entries.All(e => e.id != id)) p.entries.Add(new Entry { id = id, ruined = fresh && id != Buildings.TownHall });
        if (p.mineSince == 0) p.mineSince = Now.Ticks;
        return p;
    }

    public void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        Changed?.Invoke();
        SaveSync.ScheduleProgressPush();
        SaveSync.FlushProgressPush();
    }

    public static void ApplyServer(string json)
    {
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            current = JsonUtility.FromJson<PlayerBuildings>(json) ?? new PlayerBuildings();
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
    }

    Entry Get(string id) => entries.FirstOrDefault(e => e.id == id) ?? AddEntry(id);
    Entry AddEntry(string id) { var e = new Entry { id = id }; entries.Add(e); return e; }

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
        if (!free && !PlayerInventory.Current.Spend(RebuildCost(id), "rebuild")) return NotEnough(RebuildCost(id));
        e.buildEnds = Now.AddSeconds(RebuildSeconds).Ticks;   // stays a ruin until the build finishes (Complete)
        Save();
        return null;
    }
    /// <summary>One builder: while any other building is being built or rebuilt, nothing else can start.</summary>
    public string BuilderBusy(string id)
    {
        var other = entries.FirstOrDefault(e => e.id != id && e.buildEnds > 0);
        return other != null ? $"The builder is busy with the {Buildings.Name(other.id)}" : null;
    }

    /// <summary>A ruin can't be rebuilt before the Town Hall unlocks what it holds, or while the builder is busy.</summary>
    public string LockedOrBusy(string id)
    {
        string feature = TownFeatures.ForBuilding(id);
        if (feature != null && !TownFeatures.IsUnlocked(feature)) return $"Rebuild it at Town Hall {Buildings.Roman(TownFeatures.RequiredTownHall(feature))}";
        return BuilderBusy(id);
    }

    public double BuildSecondsLeft(string id) => IsBuilding(id) ? Math.Max(0, (new DateTime(Get(id).buildEnds) - Now).TotalSeconds) : 0;
    /// <summary>0..1 progress of the current build.</summary>
    public float BuildProgress(string id)
    {
        if (!IsBuilding(id)) return 0f;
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
            return $"Needs Town Hall {Buildings.Roman(level + 1)}";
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
        return $"Not enough {c}: needs {need - inv.Amount(c.Value):N0} more";
    }

    /// <summary>True when an upgrade can start right now (the green arrow).</summary>
    public bool CanUpgrade(string id) => Blocker(id) == null && CanAfford(id);

    /// <summary>Pays and starts the build. Returns an error message, or null on success.</summary>
    public string StartUpgrade(string id)
    {
        var block = Blocker(id);
        if (block != null) return block;
        var cost = Buildings.UpgradeCost(id, Level(id) + 1);
        if (!PlayerInventory.Current.Spend(cost, "upgrade")) return NotEnough(cost);
        Get(id).buildEnds = Now.AddSeconds(Buildings.UpgradeSeconds(Level(id) + 1)).Ticks;
        Save();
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

    /// <summary>Debug: finishes every build now.</summary>
    public int FinishAll()
    {
        int n = 0;
        foreach (var e in entries.Where(e => e.buildEnds > 0)) { Complete(e); n++; }
        if (n > 0) Save();
        return n;
    }

    void Complete(Entry e)
    {
        e.buildEnds = 0;
        if (e.ruined)
        {
            e.ruined = false;   // rebuilt at level I
            if (e.id == Buildings.CoinMine) { mineBanked = 0f; mineSince = Now.Ticks; }   // mining starts now
            return;
        }
        if (e.id == Buildings.CoinMine) BankMine();   // keep what was mined at the old rate
        e.level = Mathf.Min(Buildings.MaxLevel, e.level + 1);
        PlayerXp.Add(PlayerXp.Building(e.level));
    }

    // ---------------------------------------------------------------- Coin Mine

    /// <summary>Coins waiting in the mine (capped by its store).</summary>
    public int MineStored
    {
        get
        {
            if (IsRuined(Buildings.CoinMine)) return 0;
            int level = Level(Buildings.CoinMine);
            double hours = Math.Max(0, (Now - new DateTime(mineSince)).TotalHours);
            double total = mineBanked + hours * Buildings.MineRate(level);
            return (int)Math.Min(Buildings.MineCapacity(level), Math.Floor(total));
        }
    }

    public bool MineReady => MineStored >= Buildings.MineReadyAmount(Level(Buildings.CoinMine));
    public bool MineFull => MineStored >= Buildings.MineCapacity(Level(Buildings.CoinMine));

    void BankMine()
    {
        mineBanked = MineStored;
        mineSince = Now.Ticks;
    }

    /// <summary>Moves the mined coins into the wallet. Returns how many.</summary>
    public int CollectMine()
    {
        int n = MineStored;
        mineBanked = 0f;
        mineSince = Now.Ticks;
        if (n > 0) PlayerInventory.Current.AddCoins(n);
        Save();
        if (n > 0) Quests.Report(Quests.Mine);
        return n;
    }

    /// <summary>Debug: fills the mine's store.</summary>
    public void FillMine()
    {
        mineBanked = Buildings.MineCapacity(Level(Buildings.CoinMine));
        mineSince = Now.Ticks;
        Save();
    }
}
