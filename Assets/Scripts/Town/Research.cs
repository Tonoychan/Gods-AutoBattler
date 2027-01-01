using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Which hero stat a research raises (All = every stat, HP included).</summary>
public enum ResearchStat { HP, Attack, Defense, Speed, Armour, Intelligence, Luck, All }

/// <summary>The Academy's three research tabs.</summary>
public enum ResearchTab { Combat, Development, Technical }

/// <summary>What a Development or Technical research changes (Combat researches raise a <see cref="ResearchStat"/>).</summary>
public enum ResearchEffect { None, BuildTime, ResearchTime, Food, Wood, Stone, PointLoot, GemShield, GemTeleport, GemHeal, GemDouse, GemMarket, GemExchange, GemArena }

/// <summary>
/// The Academy's research (design: claude.ai artifact "Academy research redesign"): three tabs of lines, each line 5
/// tiers (I-V) one every 5 Academy levels, so rows run from Academy 1 to 25. Tier N+1 needs tier N at max; a Blessing
/// tier also needs every stat of that tier at max. Combat ends at the old totals (+45% a stat, +18% all stats).
/// Bonuses are percent. All the numbers live here.
/// </summary>
public static class Research
{
    public class Node
    {
        public string id, name, line, icon, what;
        public ResearchTab tab;
        public ResearchStat stat;
        public ResearchEffect effect;
        public int tier;            // Academy level that opens it (its row, 1-25)
        public int step;            // 1-5 along its line
        public int column;          // its line's place in the tab
        public int maxLevel;
        public int percentPerLevel;
        public string[] parents;
        /// <summary>It cuts something (times, gem prices) instead of raising it.</summary>
        public bool Lowers => effect == ResearchEffect.BuildTime || effect == ResearchEffect.ResearchTime || effect >= ResearchEffect.GemShield;
    }

    public class Line
    {
        public string id, name, icon, what, bonus;
        public ResearchTab tab;
        public ResearchStat stat;
        public ResearchEffect effect;
        public int row;             // the Academy level of tier I (1-5); tier N sits 5 x (N-1) rows lower
        public int[] per;           // percent per level, tier I-V
        public int levels = 5;
        public string[] names;      // its own tier names (Blessing), else "<name> I" ...
        public int Total => per.Sum() * levels;
    }

    public const int Rows = 25, Tiers = 5;
    static readonly int[] StatPer = { 1, 1, 2, 2, 3 }, Flat = { 1, 1, 1, 1, 1 };

    static Line C(string id, string name, string icon, int row, ResearchStat stat) =>
        new Line { id = id, name = name, icon = icon, row = row, stat = stat, tab = ResearchTab.Combat, per = StatPer, what = $"{StatName(stat)} for every hero", bonus = StatName(stat) };
    static Line E(ResearchTab tab, string id, string name, string icon, int row, ResearchEffect effect, string what, string bonus) =>
        new Line { id = id, name = name, icon = icon, row = row, effect = effect, tab = tab, per = Flat, what = what, bonus = bonus };

    public static readonly Line[] Lines =
    {
        C("might", "Might", "Might", 1, ResearchStat.Attack),
        C("vitality", "Vitality", "Vitality", 1, ResearchStat.HP),
        C("wisdom", "Wisdom", "Wisdom", 2, ResearchStat.Intelligence),
        C("guard", "Guard", "Guard", 2, ResearchStat.Defense),
        C("fortune", "Fortune", "Fortune", 3, ResearchStat.Luck),
        C("swift", "Swiftness", "Swiftness", 4, ResearchStat.Speed),
        C("armour", "Armour", "Armour", 4, ResearchStat.Armour),
        new Line { id = "bless", name = "Blessing", icon = "Blessing", row = 5, stat = ResearchStat.All, tab = ResearchTab.Combat, per = new[] { 1, 1, 1, 1, 2 }, levels = 3,
                   what = "Every stat for every hero", bonus = "All stats", names = new[] { "Blessing I", "Blessing II", "Blessing III", "Blessing IV", "Divine Ascension" } },

        E(ResearchTab.Development, "builder", "Builder", "Builder", 1, ResearchEffect.BuildTime, "Every building upgrade is faster", "Build time"),
        E(ResearchTab.Development, "scholar", "Scholar", "Scholar", 2, ResearchEffect.ResearchTime, "Every research is faster", "Research time"),
        E(ResearchTab.Development, "harvest", "Harvest", "Harvest", 3, ResearchEffect.Food, "The Farm makes more Food", "Food output"),
        E(ResearchTab.Development, "timber", "Timber", "Timber", 3, ResearchEffect.Wood, "The Lumber Mill makes more Wood", "Wood output"),
        E(ResearchTab.Development, "masonry", "Masonry", "Masonry", 4, ResearchEffect.Stone, "The Quarry makes more Stone", "Stone output"),
        E(ResearchTab.Development, "forager", "Forager", "Forager", 5, ResearchEffect.PointLoot, "More Food, Wood and Stone from World Map resource points", "Point loot"),

        E(ResearchTab.Technical, "shield", "Shield", "Shield", 1, ResearchEffect.GemShield, "A castle shield costs fewer gems", "Shield gems"),
        E(ResearchTab.Technical, "teleport", "Teleport", "Teleport", 1, ResearchEffect.GemTeleport, "Teleporting costs fewer gems", "Teleport gems"),
        E(ResearchTab.Technical, "healer", "Healer", "Healer", 2, ResearchEffect.GemHeal, "Healing a down hero costs fewer gems", "Heal gems"),
        E(ResearchTab.Technical, "fireward", "Fire Ward", "FireWard", 2, ResearchEffect.GemDouse, "Putting out a burning castle costs fewer gems", "Put-out gems"),
        E(ResearchTab.Technical, "kubera", "Kubera", "Kubera", 3, ResearchEffect.GemMarket, "Kubera's Market packs cost fewer gems", "Market gems"),
        E(ResearchTab.Technical, "exchange", "Exchange", "Exchange", 4, ResearchEffect.GemExchange, "Topping up coins with gems costs fewer gems", "Top-up gems"),
        E(ResearchTab.Technical, "arena", "Arena", "Arena", 5, ResearchEffect.GemArena, "The extra Arena fight costs fewer gems", "Extra fight gems"),
    };

    static readonly string[] Roman = { "I", "II", "III", "IV", "V" };
    public static string TierName(int step) => Roman[Mathf.Clamp(step, 1, Tiers) - 1];

    public static readonly Node[] All = Build();

    static Node[] Build()
    {
        var list = new List<Node>();
        foreach (var tab in new[] { ResearchTab.Combat, ResearchTab.Development, ResearchTab.Technical })
        {
            var lines = Lines.Where(l => l.tab == tab).ToArray();
            for (int c = 0; c < lines.Length; c++)
            {
                var l = lines[c];
                for (int k = 1; k <= Tiers; k++)
                {
                    var parents = new List<string>();
                    if (k > 1) parents.Add($"{l.id}.{k - 1}");
                    if (l.id == "bless") parents.AddRange(lines.Where(x => x.id != "bless").Select(x => $"{x.id}.{k}"));
                    list.Add(new Node
                    {
                        id = $"{l.id}.{k}", name = l.names != null ? l.names[k - 1] : $"{l.name} {Roman[k - 1]}", line = l.id, icon = l.icon, what = l.what,
                        tab = tab, stat = l.stat, effect = l.effect, tier = 5 * (k - 1) + l.row, step = k, column = c,
                        maxLevel = l.levels, percentPerLevel = l.per[k - 1], parents = parents.ToArray(),
                    });
                }
            }
        }
        return list.ToArray();
    }

    public static Node Get(string id)
    {
        foreach (var n in All) if (n.id == id) return n;
        return null;
    }
    public static Line LineOf(Node n) => Lines.First(l => l.id == n.line);
    public static Line[] LinesOf(ResearchTab tab) => Lines.Where(l => l.tab == tab).ToArray();
    public static string TabName(ResearchTab t) => t.ToString();

    public static string StatName(ResearchStat s) => s switch
    {
        ResearchStat.HP => "Max HP",
        ResearchStat.All => "All stats",
        _ => s.ToString(),
    };

    /// <summary>"+3%" or "−3%" for a node's bonus.</summary>
    public static string Pct(Node n, int percent) => percent == 0 ? "0%" : (n.Lowers ? "−" : "+") + percent + "%";

    /// <summary>Food = Wood = 300 x row x level, Stone = 250 x row x level from row V; less the Academy discount.</summary>
    public static ResourceCost Cost(Node n, int toLevel, int academyLevel)
    {
        float k = n.tier * toLevel * (1f - Buildings.ResearchDiscount(academyLevel) / 100f);
        int Round(float v) => Mathf.RoundToInt(v / 10f) * 10;
        return new ResourceCost(Round(300f * k), Round(300f * k), n.tier >= 5 ? Round(250f * k) : 0);
    }

    /// <summary>Seconds for the next level: 10 minutes x row x level, less the Workshop, Yagna and the Scholar line.</summary>
    public static int Seconds(Node n, int toLevel) =>
        Mathf.RoundToInt(600 * n.tier * toLevel * Buildings.WorkshopFactor * YagnaBlessings.ResearchFactor * PlayerResearch.Current.Factor(ResearchEffect.ResearchTime)
            * CivClient.Faster(CivClient.MyPerks.research));   // the civilization's perk (server: Town.ResearchSeconds)

    /// <summary>A gem price after its Technical line: rounded up, never below 1 (nothing becomes free).</summary>
    public static int Gems(ResearchEffect e, int gems) =>
        gems <= 0 ? 0 : Mathf.Max(1, Mathf.CeilToInt(gems * PlayerResearch.Current.Factor(e) - 0.0001f));

    /// <summary>Gems to finish the running research now: 1 a minute left, rounded up.</summary>
    public static int SpeedUpGems(double secondsLeft) => secondsLeft <= 0 ? 0 : Mathf.CeilToInt((float)(secondsLeft / 60.0));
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
        var r = (string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<PlayerResearch>(json)) ?? new PlayerResearch();
        if (r.Migrate()) { PlayerPrefs.SetString(Key, JsonUtility.ToJson(r)); PlayerPrefs.Save(); }   // pushed with the next progress change
        return r;
    }

    // the old 24-node tree (Academy I-XI): id, its new line, percent a level
    static readonly (string id, string line, int per)[] OldTree =
    {
        ("might1", "might", 2), ("might2", "might", 3), ("might3", "might", 4), ("vit1", "vitality", 2), ("vit2", "vitality", 3), ("vit3", "vitality", 4),
        ("wis1", "wisdom", 2), ("wis2", "wisdom", 3), ("wis3", "wisdom", 4), ("guard1", "guard", 2), ("guard2", "guard", 3), ("guard3", "guard", 4),
        ("fort1", "fortune", 2), ("fort2", "fortune", 3), ("fort3", "fortune", 4), ("swift1", "swift", 2), ("swift2", "swift", 3), ("swift3", "swift", 4),
        ("arm1", "armour", 2), ("arm2", "armour", 3), ("arm3", "armour", 4), ("bless1", "bless", 1), ("bless2", "bless", 2), ("ascend", "bless", 3),
    };

    /// <summary>An old-tree save becomes the new lines with at least the same bonus (a research in progress counts as done).
    /// Returns true if anything changed.</summary>
    public bool Migrate()
    {
        bool IsOld(string id) => OldTree.Any(o => o.id == id);
        if (!levels.Any(e => IsOld(e.id)) && !IsOld(busy ?? "")) return false;
        var pct = new Dictionary<string, int>();
        foreach (var (id, line, per) in OldTree)
        {
            int lv = Level(id) + (busy == id ? 1 : 0);
            pct[line] = pct.GetValueOrDefault(line) + lv * per;
        }
        if (IsOld(busy ?? "")) { busy = ""; busyStart = busyEnds = 0; }
        levels.RemoveAll(e => IsOld(e.id));
        foreach (var kv in pct)
        {
            int left = kv.Value;
            foreach (var n in Research.All.Where(x => x.line == kv.Key).OrderBy(x => x.step))
            {
                int lv = 0;
                while (left > 0 && lv < n.maxLevel) { lv++; left -= n.percentPerLevel; }   // rounds up: nobody loses bonus
                if (lv > 0) levels.Add(new Entry { id = n.id, level = lv });
                if (left <= 0) break;
            }
        }
        return true;
    }

    public void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        Changed?.Invoke();
        SaveSync.ScheduleProgressPush();
        SaveSync.FlushProgressPush();
    }

    /// <summary>The server's research replaces the device's (the server owns it, Docs/ServerAuthority.md); a research the
    /// server already finished is finished here on the next Tick, so it still gets its toast and XP.</summary>
    public static void ApplyServer(string json)
    {
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            var server = JsonUtility.FromJson<PlayerResearch>(json) ?? new PlayerResearch();
            server.Migrate();
            var old = current;
            if (old != null && old.IsBusy && !server.IsBusy && server.Level(old.busy) == old.Level(old.busy) + 1)
            {
                var e = server.levels.First(x => x.id == old.busy);
                e.level--;
                server.busy = old.busy;
                server.busyStart = old.busyStart;
                server.busyEnds = Math.Min(old.busyEnds, Now.Ticks);
            }
            current = server;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(current));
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
        SaveSync.SendTown("/debug/town", action: "reset-research");
    }

    // plain loops here: every production rate and stat asks these, many times a frame (LINQ's closures were garbage; profiler 2026-12-27)
    public int Level(string id)
    {
        for (int i = 0; i < levels.Count; i++) if (levels[i].id == id) return levels[i].level;
        return 0;
    }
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
        if (!TownFeatures.IsUnlocked(TownFeatures.Research)) return $"Research opens at {TownFeatures.Requirement(TownFeatures.Research)}";
        if (IsMaxed(n)) return "Already at max level";
        if (n.tier > Academy) return $"Needs Academy {n.tier}";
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
        if (!SaveSync.Predict(() => PlayerInventory.Current.Spend(cost, "research"))) return PlayerBuildings.NotEnough(cost);
        busy = n.id;
        busyStart = Now.Ticks;
        busyEnds = Now.AddSeconds(Research.Seconds(n, to)).Ticks;
        Save();
        SaveSync.SendTown("/research/start", n.id);   // the server's research (and its cost) is the one that counts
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
    public Research.Node FinishNow()
    {
        SaveSync.SendTown("/debug/town", action: "finish");   // a Development server only
        return IsBusy ? Complete() : null;
    }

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
            if (n.tab == ResearchTab.Combat && (n.stat == stat || (n.stat == ResearchStat.All && stat != ResearchStat.All)))
                total += Level(n.id) * n.percentPerLevel;
        return total + AllianceBonus.StatPercent(stat);
    }

    /// <summary>Total percent of a Development or Technical effect (Builder -12% returns 12).</summary>
    public int EffectPercent(ResearchEffect effect)
    {
        if (effect == ResearchEffect.None) return 0;
        int total = 0;
        foreach (var n in Research.All)
            if (n.effect == effect) total += Level(n.id) * n.percentPerLevel;
        return total;
    }

    /// <summary>Multiplier for an effect: 0.88 for a 12% cut, 1.12 for 12% more.</summary>
    public float Factor(ResearchEffect effect)
    {
        Research.Node n = null;
        foreach (var x in Research.All) if (x.effect == effect) { n = x; break; }
        if (n == null) throw new System.InvalidOperationException("No research for " + effect);   // as First() did
        float p = EffectPercent(effect) / 100f;
        return n.Lowers ? 1f - p : 1f + p;
    }

    /// <summary>Finishes the running research now for gems (1 a minute left). Returns an error, or null.</summary>
    public string SpeedUpWithGems()
    {
        if (!IsBusy) return "Nothing is being researched";
        int gems = Research.SpeedUpGems(SecondsLeft);
        if (!SaveSync.Predict(() => PlayerInventory.Current.SpendGems(gems))) return $"Needs {gems} gems";
        SaveSync.SendTown("/town/speedup", kind: "research");
        Complete();
        return null;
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
