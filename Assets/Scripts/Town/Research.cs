using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Which hero stat a research raises (All = every stat, HP included).</summary>
public enum ResearchStat { HP, Attack, Defense, Speed, Armour, Intelligence, Luck, All }

/// <summary>
/// The Academy's research tree (design "A · Temple tree"): 24 hero-stat researches in 11 rows, one row per Academy
/// level. A research needs its row's Academy level and every parent at max level. Bonuses are percent, for every
/// hero. All the numbers live here.
/// </summary>
public static class Research
{
    public class Node
    {
        public string id, name;
        public ResearchStat stat;
        public int tier;            // Academy level that opens it (its row, 1-11)
        public int column;          // 0 left, 1 middle, 2 right
        public int maxLevel;
        public int percentPerLevel;
        public string[] parents;
    }

    static Node N(string id, string name, ResearchStat stat, int tier, int column, int max, int per, params string[] parents) =>
        new Node { id = id, name = name, stat = stat, tier = tier, column = column, maxLevel = max, percentPerLevel = per, parents = parents };

    public static readonly Node[] All =
    {
        N("might1", "Might I", ResearchStat.Attack, 1, 0, 5, 2),
        N("vit1", "Vitality I", ResearchStat.HP, 1, 2, 5, 2),
        N("wis1", "Wisdom I", ResearchStat.Intelligence, 2, 0, 5, 2, "might1"),
        N("fort1", "Fortune I", ResearchStat.Luck, 2, 1, 5, 2, "might1", "vit1"),
        N("guard1", "Guard I", ResearchStat.Defense, 2, 2, 5, 2, "vit1"),
        N("swift1", "Swiftness I", ResearchStat.Speed, 3, 0, 5, 2, "might1"),
        N("arm1", "Armour I", ResearchStat.Armour, 3, 2, 5, 2, "guard1"),
        N("bless1", "Blessing I", ResearchStat.All, 4, 1, 3, 1, "swift1", "fort1", "arm1"),
        N("might2", "Might II", ResearchStat.Attack, 5, 0, 5, 3, "bless1"),
        N("vit2", "Vitality II", ResearchStat.HP, 5, 2, 5, 3, "bless1"),
        N("wis2", "Wisdom II", ResearchStat.Intelligence, 6, 0, 5, 3, "might2"),
        N("fort2", "Fortune II", ResearchStat.Luck, 6, 1, 5, 3, "might2", "vit2"),
        N("guard2", "Guard II", ResearchStat.Defense, 6, 2, 5, 3, "vit2"),
        N("swift2", "Swiftness II", ResearchStat.Speed, 7, 0, 5, 3, "wis2"),
        N("arm2", "Armour II", ResearchStat.Armour, 7, 2, 5, 3, "guard2"),
        N("bless2", "Blessing II", ResearchStat.All, 8, 1, 3, 2, "swift2", "fort2", "arm2"),
        N("might3", "Might III", ResearchStat.Attack, 9, 0, 5, 4, "bless2"),
        N("vit3", "Vitality III", ResearchStat.HP, 9, 2, 5, 4, "bless2"),
        N("wis3", "Wisdom III", ResearchStat.Intelligence, 10, 0, 5, 4, "might3"),
        N("fort3", "Fortune III", ResearchStat.Luck, 10, 1, 5, 4, "might3", "vit3"),
        N("guard3", "Guard III", ResearchStat.Defense, 10, 2, 5, 4, "vit3"),
        N("swift3", "Swiftness III", ResearchStat.Speed, 11, 0, 5, 4, "wis3"),
        N("ascend", "Divine Ascension", ResearchStat.All, 11, 1, 3, 3, "fort3"),
        N("arm3", "Armour III", ResearchStat.Armour, 11, 2, 5, 4, "guard3"),
    };

    public static Node Get(string id) => All.FirstOrDefault(n => n.id == id);

    public static string StatName(ResearchStat s) => s switch
    {
        ResearchStat.HP => "Max HP",
        ResearchStat.All => "All stats",
        _ => s.ToString(),
    };

    /// <summary>Coins for the next level (base 300 x row x level, less the Academy's discount).</summary>
    /// <summary>Food = Wood = 300 x row x level, Stone = 250 x row x level from row V; less the Academy discount.</summary>
    public static ResourceCost Cost(Node n, int toLevel, int academyLevel)
    {
        float k = n.tier * toLevel * (1f - Buildings.ResearchDiscount(academyLevel) / 100f);
        int Round(float v) => Mathf.RoundToInt(v / 10f) * 10;
        return new ResourceCost(Round(300f * k), Round(300f * k), n.tier >= 5 ? Round(250f * k) : 0);
    }

    /// <summary>Seconds for the next level: 10 minutes x row x level, less the Workshop's cut.</summary>
    public static int Seconds(Node n, int toLevel) => Mathf.RoundToInt(600 * n.tier * toLevel * Buildings.WorkshopFactor * YagnaBlessings.ResearchFactor);
}

/// <summary>The player's research, saved on the device: each research's level and the one in progress (one slot).</summary>
[Serializable]
public class PlayerResearch
{
    const string Key = "player.research";

    [Serializable]
    public class Entry { public string id; public int level; }

    public List<Entry> levels = new List<Entry>();
    public string busy = "";        // the research in progress, "" = slot free
    public long busyStart, busyEnds; // UTC ticks

    static PlayerResearch current;
    public static PlayerResearch Current => current ??= Load();
    public static event Action Changed;

    static DateTime Now => DateTime.UtcNow;

    static PlayerResearch Load()
    {
        var json = PlayerPrefs.GetString(Key, "");
        var r = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<PlayerResearch>(json);
        return r ?? new PlayerResearch();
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
            current = JsonUtility.FromJson<PlayerResearch>(json) ?? new PlayerResearch();
            PlayerPrefs.SetString(Key, json);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
        catch (System.Exception e) { Debug.LogWarning("PlayerResearch.ApplyServer: " + e.Message); }
    }

    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
        current = new PlayerResearch();
        Changed?.Invoke();
    }

    public int Level(string id) => levels.FirstOrDefault(e => e.id == id)?.level ?? 0;
    public bool IsMaxed(Research.Node n) => Level(n.id) >= n.maxLevel;
    public bool IsBusy => !string.IsNullOrEmpty(busy);
    public double SecondsLeft => IsBusy ? Math.Max(0, (new DateTime(busyEnds) - Now).TotalSeconds) : 0;
    public float Progress => IsBusy && busyEnds > busyStart ? Mathf.Clamp01((float)((Now.Ticks - busyStart) / (double)(busyEnds - busyStart))) : 0f;

    static int Academy => PlayerBuildings.Current.Level(Buildings.Academy);

    /// <summary>Its row is open and every parent is maxed.</summary>
    public bool IsUnlocked(Research.Node n) =>
        n.tier <= Academy && n.parents.All(p => IsMaxed(Research.Get(p)));

    /// <summary>Why the next level can't start, or null if it can.</summary>
    public string Blocker(Research.Node n)
    {
        if (!TownFeatures.IsUnlocked(TownFeatures.Research)) return $"Research opens at Town Hall {Buildings.Roman(TownFeatures.RequiredTownHall(TownFeatures.Research))}";
        if (IsMaxed(n)) return "Already at max level";
        if (n.tier > Academy) return $"Needs Academy {Buildings.Roman(n.tier)}";
        var p = n.parents.Select(Research.Get).FirstOrDefault(x => !IsMaxed(x));
        if (p != null) return $"Needs {p.name} at max level";
        if (busy == n.id) return "Already researching";
        if (IsBusy) return $"The research slot is busy ({Research.Get(busy)?.name})";
        var need = Research.Cost(n, Level(n.id) + 1, Academy);
        if (!PlayerInventory.Current.CanAfford(need)) return PlayerBuildings.NotEnough(need);
        return null;
    }

    /// <summary>Pays and starts the next level. Returns an error, or null.</summary>
    public string Start(Research.Node n)
    {
        var err = Blocker(n);
        if (err != null) return err;
        int to = Level(n.id) + 1;
        var cost = Research.Cost(n, to, Academy);
        if (!PlayerInventory.Current.Spend(cost, "research")) return PlayerBuildings.NotEnough(cost);
        busy = n.id;
        busyStart = Now.Ticks;
        busyEnds = Now.AddSeconds(Research.Seconds(n, to)).Ticks;
        Save();
        Quests.Report(Quests.Research);
        return null;
    }

    /// <summary>Finishes the research once its time is up. Returns the node that finished, or null.</summary>
    public Research.Node Tick()
    {
        if (!IsBusy || Now.Ticks < busyEnds) return null;
        return Complete();
    }

    /// <summary>Cuts time off the research in progress (alliance help). Returns false if nothing is running.</summary>
    public bool SpeedUp(string id, int seconds)
    {
        if (busy != id || !IsBusy) return false;
        busyEnds -= TimeSpan.FromSeconds(seconds).Ticks;
        Save();
        return true;
    }

    /// <summary>Debug: finish the research in progress now.</summary>
    public Research.Node FinishNow() => IsBusy ? Complete() : null;

    Research.Node Complete()
    {
        var n = Research.Get(busy);
        busy = "";
        busyStart = busyEnds = 0;
        if (n != null)
        {
            var e = levels.FirstOrDefault(x => x.id == n.id);
            if (e == null) levels.Add(e = new Entry { id = n.id });
            e.level = Mathf.Min(n.maxLevel, e.level + 1);
            PlayerXp.Add(PlayerXp.Research(e.level));
        }
        Save();
        return n;
    }

    /// <summary>Total percent bonus research gives a stat (its own researches plus the All-stats ones).</summary>
    public int Percent(ResearchStat stat)
    {
        int total = 0;
        foreach (var n in Research.All)
            if (n.stat == stat || (n.stat == ResearchStat.All && stat != ResearchStat.All))
                total += Level(n.id) * n.percentPerLevel;
        return total + AllianceBonus.StatPercent(stat);
    }

    /// <summary>Base stats x the level/rarity factor x (1 + research %), rounded once so small bonuses still count.</summary>
    public HeroStats Stats(HeroStats b, float factor)
    {
        // double maths as Progression.Stats (same result in the editor, on phones and on the server)
        int S(int v, ResearchStat st) => Mathf.RoundToInt((float)(v * (double)factor * (1.0 + (double)Percent(st) / 100.0)));
        return new HeroStats(S(b.attack, ResearchStat.Attack), S(b.defense, ResearchStat.Defense), S(b.speed, ResearchStat.Speed),
                             S(b.armour, ResearchStat.Armour), S(b.intelligence, ResearchStat.Intelligence), S(b.luck, ResearchStat.Luck));
    }

    public int Hp(int baseHp, float factor) => Mathf.RoundToInt((float)(baseHp * (double)factor * (1.0 + (double)Percent(ResearchStat.HP) / 100.0)));
}
