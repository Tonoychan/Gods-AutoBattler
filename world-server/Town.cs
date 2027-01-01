using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Phase 1 of Docs/ServerAuthority.md: the server owns the Town's buildings (levels, ruins, build timers, builders) and
/// the Academy's research (levels, the one slot, its timer). The same rules as Unity's Buildings / PlayerBuildings /
/// Research / PlayerResearch; the state is the same JSON the game saves (player_progress.buildings_json /
/// research_json), written only here. Costs come out of the server wallet.
/// The Yagna Altar's blessing is kept here too (Unity YagnaBlessings): Builder and Scholar shorten the timers started
/// under it; what Harvest, Fortune and Teacher add is still counted by the device (phase 2).
/// </summary>
static class Town
{
    // ---------------------------------------------------------------- state (Unity JsonUtility field names)

    public sealed class BuildingEntry
    {
        public string id = "";
        public int level = 1;
        public long buildEnds, buildStarts;
        public bool ruined;
        public long since;      // producers' store: the device's (phase 2), kept as it was
        public float banked;
    }

    public sealed class BuildingsState
    {
        public List<BuildingEntry> entries = [];
        public int builders = 1;
        // only carried through as the device sent them (properties: the JSON reader sets them, no CS0649)
        public long mineSince { get; set; }
        public float mineBanked { get; set; }
        public string blessing = "";   // the Yagna Altar's last one (Blessings), kept after it ends
        public long blessingStarts, blessingEnds;
        public float blessingEffect;
        /// <summary>The Gurukul's training slots and Tirtha Hall's pilgrimages: the server's since Docs/ServerRewards.md
        /// step 1 (Unity PlayerGurukul / PlayerTirtha read them from here, same field names).</summary>
        public List<GurukulSlot> gurukul = [];
        public TirthaState tirtha = new();
    }

    public sealed class GurukulSlot { public string hero = ""; public int hours; public long starts, ends; public int xp; }
    /// <summary>kind: Unity RewardKind's number (Coins 0, HeroShards 3, Food 10, Wood 11, Stone 12).</summary>
    public sealed class TirthaReward { public int kind; public int amount; public string id = ""; }
    public sealed class TirthaOffer
    {
        public string place = "";
        public int heroes, hours;
        public List<TirthaReward> rewards = [];
        public List<string> sent = [];
        public long starts, ends;
    }
    public sealed class TirthaState { public long day; public int made; public List<TirthaOffer> offers = []; }

    public sealed class ResearchEntry { public string id = ""; public int level; }

    public sealed class ResearchState
    {
        public List<ResearchEntry> levels = [];
        public string busy = "";
        public long busyStart, busyEnds;
    }

    static readonly JsonSerializerOptions Json = new() { IncludeFields = true, PropertyNameCaseInsensitive = true, NumberHandling = JsonNumberHandling.AllowReadingFromString };

    // ---------------------------------------------------------------- rules (Unity Buildings)

    public const string TownHall = "TownHall", Academy = "Academy", AllianceTower = "AllianceTower", Workshop = "Workshop";
    public static readonly string[] All = { "TownHall", "SummonShrine", "CoinMine", "Academy", "AllianceTower",
        "Farm", "LumberMill", "Quarry", "Workshop", "Storehouse", "KuberaMarket", "Gurukul", "YagnaAltar", "TirthaHall" };
    static readonly string[] Original = { "TownHall", "SummonShrine", "CoinMine", "Academy", "AllianceTower" };
    static readonly string[] Producers = { "CoinMine", "Farm", "LumberMill", "Quarry" };
    public const int MaxLevel = 25, MaxBuilders = 2, RebuildSeconds = 5, RebuildFood = 500, RebuildWood = 500;

    public readonly record struct Cost(int food, int wood, int stone);

    static int Round10(float v) => (int)MathF.Round(v / 10f) * 10;

    public static Cost UpgradeCost(string id, int toLevel)
    {
        float k = MathF.Pow(1.33f, Math.Max(0, toLevel - 2)) * (id == TownHall ? 1.5f : 1f);
        return new Cost(Round10(500f * k), Round10(500f * k), toLevel >= 5 ? Round10(400f * k) : 0);
    }

    /// <summary>Build time to reach a level, less the alliance's Swift Hands, the Workshop, the Builder blessing and the Builder research.</summary>
    public static int UpgradeSeconds(int toLevel, Ctx t) =>
        (int)MathF.Round((float)(60.0 * Math.Pow(1.507, Math.Max(0, toLevel - 2))) * t.AllianceBuildFactor * t.WorkshopFactor * t.BlessingFactor("Builder") * t.ResearchFactor("builder")
            * (1f - t.Civ.build / 100f));   // Kemet builds faster

    // the Yagna Altar (Unity YagnaBlessings), numbers from the blueprint: effect at level I, +2.5% of it a level; 4 h + 5 min a level
    static readonly Dictionary<string, (string field, float effect)> Blessings = new()
    {
        ["Harvest"] = ("harvestBonus", 0.25f), ["Builder"] = ("builderReduction", 0.15f), ["Scholar"] = ("scholarReduction", 0.15f),
        ["Teacher"] = ("teacherBonus", 0.50f), ["Fortune"] = ("fortuneBonus", 0.25f),
    };
    static float Yagna(string field, float fallback) => Blueprint.Number(fallback, "townSystems", "yagna", field);
    public static float BlessingEffect(string kind, int level)
    {
        float effect = Yagna(Blessings[kind].field, Blessings[kind].effect) * (1f + Yagna("strengthPercentPerLevel", 2.5f) / 100f * (level - 1));
        return kind is "Builder" or "Scholar" ? Math.Min(0.9f, effect) : effect;   // a build always takes some time
    }
    public static int BlessingMinutes(int level) => (int)Yagna("baseDurationMinutes", 240) + (int)Yagna("durationMinutesPerLevel", 5) * (level - 1);
    public static Cost BlessingCost(int level)
    {
        int fw = (int)Yagna("foodWoodCostPerLevel", 400) * level;
        return new(fw, fw, Round10(fw * Yagna("stoneCostFactor", 0.6667f)));
    }

    public static int WorkshopCut(int level) => Math.Max(0, level - 1);
    public static int HelpSeconds(int towerLevel) => 60 * Math.Clamp(towerLevel, 1, MaxLevel);
    public static int MaxHelps(int towerLevel) => 4 + towerLevel;
    public static int SpeedUpGems(double secondsLeft) => secondsLeft <= 0 ? 0 : (int)MathF.Ceiling((float)(secondsLeft / 60.0));

    // ---------------------------------------------------------------- Town Hall features (Unity TownFeatures + the blueprint)

    static readonly Dictionary<string, int> LegacyTownHall = new()
    {
        ["DailyQuests"] = 2, ["Research"] = 3, ["Alliances"] = 3, ["Storehouse"] = 2, ["Workshop"] = 2, ["Gurukul"] = 3,
        ["Quarry"] = 4, ["KuberaMarket"] = 4, ["YagnaAltar"] = 5, ["TirthaHall"] = 5,
        ["Arena"] = 3, ["Tower"] = 3, ["WorldMap"] = 3, ["UnrankedPvp"] = 4, ["RankedPvp"] = 4, ["Events"] = 1,   // Unity TownFeatures.All
    };
    /// <summary>Campaign levels cleared that open a feature instead of the Town Hall (10 = stage 1-10); Unity TownFeatures.All.</summary>
    static readonly Dictionary<string, int> LegacyStage = new() { ["DailyQuests"] = 5, ["Arena"] = 10, ["WorldMap"] = 11, ["Alliances"] = 5, ["Events"] = 15 };
    /// <summary>Every feature the Town Hall's list shows (a claim for any other id is refused).</summary>
    public static bool KnownFeature(string id) => LegacyTownHall.ContainsKey(id) || Features.ContainsKey(id);
    public static bool FeatureOpenFor(GameDatabase db, string playerId, string feature) =>
        FeatureOpen(feature, BuildingLevel(db, playerId, TownHall), (db.GetProgress(playerId)?.HighestCleared ?? -1) + 1);
    /// <summary>Live, and the campaign stage reached when the feature has one, else the Town Hall level.</summary>
    static bool FeatureOpen(string feature, int townHall, int cleared) =>
        FeatureLive(feature) && (RequiredStage(feature) is > 0 and var stage ? cleared >= stage : townHall >= RequiredTownHall(feature));
    static (int version, Dictionary<string, (bool live, int townHall, int stage)> map) features = (-1, new());

    /// <summary>The blueprint's townFeatures (live, Town Hall level), as the game reads them; missing ones keep the old levels.</summary>
    static Dictionary<string, (bool live, int townHall, int stage)> Features
    {
        get
        {
            var root = Blueprint.Root;
            int version = Blueprint.Version;
            var have = features;
            if (have.version == version) return have.map;
            var map = new Dictionary<string, (bool, int, int)>();
            if (root is { } r && r.TryGetProperty("townFeatures", out var tf) && tf.TryGetProperty("features", out var list))
                foreach (var f in list.EnumerateArray())
                    if (f.TryGetProperty("id", out var id) && id.GetString() is { Length: > 0 } s)
                        map[s] = (!f.TryGetProperty("live", out var l) || l.GetBoolean(), f.TryGetProperty("townHall", out var th) ? th.GetInt32() : 0,
                                  f.TryGetProperty("stage", out var st) ? st.GetInt32() : -1);   // -1: not set, the old default
            features = (version, map);
            return map;
        }
    }

    public static int RequiredTownHall(string feature) =>
        Features.TryGetValue(feature, out var f) && f.live && f.townHall > 0 ? f.townHall : LegacyTownHall.GetValueOrDefault(feature, 1);

    /// <summary>Levels cleared that open it, 0 when the Town Hall does.</summary>
    public static int RequiredStage(string feature) =>
        Features.TryGetValue(feature, out var f) && f.stage >= 0 ? f.stage : LegacyStage.GetValueOrDefault(feature, 0);

    static bool FeatureLive(string feature) => !Features.TryGetValue(feature, out var f) || f.live;

    static string? FeatureFor(string building) => building switch
    {
        Academy => "Research", AllianceTower => "Alliances", "Quarry" => "Quarry",
        "Storehouse" or Workshop or "Gurukul" or "KuberaMarket" or "YagnaAltar" or "TirthaHall" => building,
        _ => null,
    };

    // ---------------------------------------------------------------- research nodes (Unity Research.Lines / Research.All)

    public sealed record Node(string id, string line, bool combat, int tier, int maxLevel, int percentPerLevel, string[] parents);

    static readonly int[] StatPer = { 1, 1, 2, 2, 3 }, Flat = { 1, 1, 1, 1, 1 }, BlessPer = { 1, 1, 1, 1, 2 };
    static readonly (string id, int row, bool combat, int[] per, int levels)[] Lines =
    {
        ("might", 1, true, StatPer, 5), ("vitality", 1, true, StatPer, 5), ("wisdom", 2, true, StatPer, 5), ("guard", 2, true, StatPer, 5),
        ("fortune", 3, true, StatPer, 5), ("swift", 4, true, StatPer, 5), ("armour", 4, true, StatPer, 5), ("bless", 5, true, BlessPer, 3),
        ("builder", 1, false, Flat, 5), ("scholar", 2, false, Flat, 5), ("harvest", 3, false, Flat, 5), ("timber", 3, false, Flat, 5),
        ("masonry", 4, false, Flat, 5), ("forager", 5, false, Flat, 5),
        ("shield", 1, false, Flat, 5), ("teleport", 1, false, Flat, 5), ("healer", 2, false, Flat, 5), ("fireward", 2, false, Flat, 5),
        ("kubera", 3, false, Flat, 5), ("exchange", 4, false, Flat, 5), ("arena", 5, false, Flat, 5),
    };

    public static readonly Dictionary<string, Node> Nodes = BuildNodes();

    static Dictionary<string, Node> BuildNodes()
    {
        var d = new Dictionary<string, Node>();
        var combatStats = Lines.Where(l => l.combat && l.id != "bless").Select(l => l.id).ToArray();
        foreach (var l in Lines)
            for (int k = 1; k <= 5; k++)
            {
                var parents = new List<string>();
                if (k > 1) parents.Add($"{l.id}.{k - 1}");
                if (l.id == "bless") parents.AddRange(combatStats.Select(x => $"{x}.{k}"));
                d[$"{l.id}.{k}"] = new Node($"{l.id}.{k}", l.id, l.combat, 5 * (k - 1) + l.row, l.levels, l.per[k - 1], parents.ToArray());
            }
        return d;
    }

    public static Cost ResearchCost(Node n, int toLevel, int academyLevel)
    {
        float k = n.tier * toLevel * (1f - 3 * (Math.Clamp(academyLevel, 1, 11) - 1) / 100f);
        return new Cost(Round10(300f * k), Round10(300f * k), n.tier >= 5 ? Round10(250f * k) : 0);
    }

    public static int ResearchSeconds(Node n, int toLevel, Ctx t) =>
        (int)MathF.Round(600 * n.tier * toLevel * t.WorkshopFactor * t.BlessingFactor("Scholar") * t.ResearchFactor("scholar")
            * (1f - t.Civ.research / 100f));   // Hellas researches faster

    // ---------------------------------------------------------------- one player's Town, loaded for an action

    public sealed class Ctx
    {
        public BuildingsState b = new();
        public ResearchState r = new();
        public float AllianceBuildFactor = 1f;   // Swift Hands: 3% less a level
        public long Now = DateTime.UtcNow.Ticks;

        public BuildingEntry Get(string id)
        {
            var e = b.entries.FirstOrDefault(x => x.id == id);
            if (e == null) b.entries.Add(e = new BuildingEntry { id = id, ruined = !Original.Contains(id) });
            return e;
        }
        public int Level(string id) => Math.Clamp(Get(id).level, 1, MaxLevel);
        public bool Ruined(string id) => Get(id).ruined;

        // ---- producers on the server (Docs/ServerRewards.md step 1; Unity Buildings.ProduceRate / Capacity, PlayerBuildings.Stored)
        /// <summary>The kingdom war winners' blessing, percent more production (Unity LiveEvents.Blessing).</summary>
        public float KingdomBlessing;
        /// <summary>The alliance's Golden Veins research (Unity AllianceBonus.MineFactor).</summary>
        public float MineFactor = 1f;
        public float OutputFactor(string line) => 1f + Nodes.Values.Where(n => n.line == line).Sum(n => ResearchLevel(n.id) * n.percentPerLevel) / 100f;
        internal static int Span(int level, float from, float to) => (int)MathF.Round(from + (to - from) * (Math.Max(1, level) - 1) / 24f);
        int PlainRate(string id, int level) => id switch
        {
            "Farm" => (int)MathF.Round(Span(level, 300, 10000) * OutputFactor("harvest")),
            "LumberMill" => (int)MathF.Round(Span(level, 300, 10000) * OutputFactor("timber")),
            "Quarry" => (int)MathF.Round(Span(level, 200, 8000) * OutputFactor("masonry")),
            _ => (int)MathF.Round((Blueprint.Number(120, "townSystems", "coinMine", "rateBasePerHour")
                + Blueprint.Number(108, "townSystems", "coinMine", "ratePerLevel") * (Math.Clamp(level, 1, MaxLevel) - 1)) * MineFactor),
        };
        public int ProduceRate(string id, int level) => (int)MathF.Round(PlainRate(id, level) * (1f + KingdomBlessing / 100f) * (1f + CivOutput(id) / 100f));
        /// <summary>The civilization's resource perk on this producer, percent.</summary>
        int CivOutput(string id) => id switch { "Farm" => Civ.food, "LumberMill" => Civ.wood, "Quarry" => Civ.stone, _ => Civ.coins };
        /// <summary>The player's civilization perks (all zero before they chose one).</summary>
        public CivPerks Civ = new();
        float ProducerHours => Ruined("Storehouse") ? 12f : 12f + 0.5f * (Level("Storehouse") - 1);
        public int Capacity(string id, int level) => (int)MathF.Round(ProduceRate(id, level) * ProducerHours);
        /// <summary>The Yagna Altar's Fortune (Coin Mine) or Harvest (the others) while it overlapped this run.</summary>
        double YagnaExtra(string id, long from, int rate)
        {
            if (b.blessing != (id == "CoinMine" ? "Fortune" : "Harvest")) return 0;
            long s = Math.Max(from, b.blessingStarts), e = Math.Min(Now, b.blessingEnds);
            return e <= s ? 0 : TimeSpan.FromTicks(e - s).TotalHours * rate * b.blessingEffect;
        }
        /// <summary>What is waiting in a producer, capped by its store.</summary>
        public int Stored(string id)
        {
            if (!Producers.Contains(id) || Ruined(id)) return 0;
            var e = Get(id);
            int level = Level(id), rate = ProduceRate(id, level);
            double hours = e.since == 0 ? 0 : Math.Max(0, TimeSpan.FromTicks(Now - e.since).TotalHours);
            double total = e.banked + hours * rate + (e.since == 0 ? 0 : YagnaExtra(id, e.since, rate));
            return (int)Math.Min(Capacity(id, level), Math.Floor(total));
        }
        void Bank(BuildingEntry e) { e.banked = Stored(e.id); e.since = Now; }
        public bool Building(string id) => Get(id).buildEnds > 0;
        public float WorkshopFactor => 1f - WorkshopCut(Ruined(Workshop) ? 0 : Level(Workshop)) / 100f;
        /// <summary>A build or research started now under this blessing: 0.85 for 15% less time.</summary>
        public float BlessingFactor(string kind) => b.blessing == kind && b.blessingEnds > Now ? 1f - b.blessingEffect : 1f;
        /// <summary>This blessing's strength while it runs, else 0 (Unity YagnaBlessings.Now01).</summary>
        public float BlessingNow(string kind) => b.blessing == kind && b.blessingEnds > Now ? b.blessingEffect : 0f;
        public int ResearchLevel(string id) => r.levels.FirstOrDefault(x => x.id == id)?.level ?? 0;
        bool Maxed(Node n) => ResearchLevel(n.id) >= n.maxLevel;
        /// <summary>A Development line's time cut as a factor: 0.88 for 12%.</summary>
        public float ResearchFactor(string line) =>
            1f - Nodes.Values.Where(n => n.line == line).Sum(n => ResearchLevel(n.id) * n.percentPerLevel) / 100f;
        public int Cleared;   // campaign levels cleared
        public bool FeatureOpen(string feature) => Town.FeatureOpen(feature, Level(TownHall), Cleared);

        string? BuilderBusy(string id)
        {
            var others = b.entries.Where(e => e.id != id && e.buildEnds > 0).ToList();
            if (others.Count < Math.Max(1, b.builders)) return null;
            return b.builders <= 1 ? "The builder is busy" : "Both builders are busy";
        }

        /// <summary>Finishes builds and research whose time is up (as the game's Tick).</summary>
        public void Tick()
        {
            foreach (var e in b.entries.Where(e => e.buildEnds > 0 && e.buildEnds <= Now))
            {
                e.buildEnds = e.buildStarts = 0;
                if (e.ruined) { e.ruined = false; if (Producers.Contains(e.id)) { e.banked = 0; e.since = Now; } }
                else
                {
                    if (Producers.Contains(e.id)) Bank(e);   // what it made so far at the old rate, as on the device
                    e.level = Math.Min(MaxLevel, e.level + 1);
                }
            }
            if (r.busy.Length > 0 && Now >= r.busyEnds)
            {
                if (Nodes.TryGetValue(r.busy, out var n))
                {
                    var e = r.levels.FirstOrDefault(x => x.id == n.id);
                    if (e == null) r.levels.Add(e = new ResearchEntry { id = n.id });
                    e.level = Math.Min(n.maxLevel, e.level + 1);
                }
                r.busy = "";
                r.busyStart = r.busyEnds = 0;
            }
        }

        public string? UpgradeBlocker(string id)
        {
            if (!All.Contains(id)) return "Unknown building";
            if (Ruined(id)) return "Rebuild it first";
            if (Building(id)) return "Already upgrading";
            if (BuilderBusy(id) is { } busy) return busy;
            int level = Level(id);
            if (level >= MaxLevel) return "Max level";
            if (id != TownHall && level + 1 > Level(TownHall)) return $"Needs Town Hall {level + 1}";
            return null;
        }

        public string? RebuildBlocker(string id)
        {
            if (!All.Contains(id)) return "Unknown building";
            if (!Ruined(id)) return "Not a ruin";
            if (Building(id)) return "Already rebuilding";
            if (FeatureFor(id) is { } f && !FeatureOpen(f)) return $"Rebuild it at Town Hall {RequiredTownHall(f)}";
            return BuilderBusy(id);
        }

        public string? ResearchBlocker(Node n)
        {
            if (!FeatureOpen("Research")) return $"Research opens at Town Hall {RequiredTownHall("Research")}";
            if (Ruined(Academy)) return "Rebuild the Academy first";
            if (Maxed(n)) return "Already at max level";
            if (n.tier > Level(Academy)) return $"Needs Academy {n.tier}";
            if (n.parents.Select(p => Nodes[p]).FirstOrDefault(p => !Maxed(p)) is { } p) return $"Needs {p.id} at max level";
            if (r.busy == n.id) return "Already researching";
            if (r.busy.Length > 0) return "The research slot is busy";
            return null;
        }
    }

    // ---------------------------------------------------------------- loading and saving

    public static string NewBuildingsJson() =>
        JsonSerializer.Serialize(new BuildingsState { entries = All.Select(id => new BuildingEntry { id = id, ruined = id != TownHall }).ToList() }, Json);

    public static string NewResearchJson() => JsonSerializer.Serialize(new ResearchState(), Json);

    static readonly object Lock = new();

    static Ctx Load(GameDatabase db, string playerId, GameDatabase.ProgressSnapshot p)
    {
        var t = new Ctx { Cleared = p.HighestCleared + 1, Civ = Civilizations.PerksOf(db, playerId) };
        try { t.b = JsonSerializer.Deserialize<BuildingsState>(p.BuildingsJson, Json) ?? new(); } catch (JsonException) { }
        try { t.r = JsonSerializer.Deserialize<ResearchState>(p.ResearchJson, Json) ?? new(); } catch (JsonException) { }
        t.b.entries ??= [];
        t.r.levels ??= [];
        t.r.busy ??= "";
        if (t.b.entries.Count == 0) t.b = JsonSerializer.Deserialize<BuildingsState>(NewBuildingsJson(), Json)!;
        foreach (var id in All) t.Get(id);
        t.b.builders = Math.Clamp(t.b.builders, 1, MaxBuilders);
        Migrate(t.r);
        t.AllianceBuildFactor = 1f - 0.03f * AllianceResearch(db, playerId, "swift");
        t.MineFactor = 1f + 0.04f * AllianceResearch(db, playerId, "veins");
        t.KingdomBlessing = KingdomWar.Blessed(db, DateTime.UtcNow) ? KingdomWar.BlessingPercent : 0;
        return t;
    }

    static int AllianceResearch(GameDatabase db, string playerId, string id)
    {
        var m = db.GetAllianceMember(playerId);
        if (m == null) return 0;
        return db.GetAllianceShared(m.AllianceId).research.FirstOrDefault(x => x.id == id)?.level ?? 0;
    }

    static void Save(GameDatabase db, string playerId, Ctx t) =>
        db.SetTown(playerId, JsonSerializer.Serialize(t.b, Json), JsonSerializer.Serialize(t.r, Json));

    /// <summary>Loads the player's Town, finishes what is due, runs the action, saves. Returns the action's error
    /// (null = done) or "not_ready" before the progress is seeded.</summary>
    public static string? Act(GameDatabase db, string playerId, Func<Ctx, string?> action)
    {
        lock (Lock)
        {
            var p = db.GetProgress(playerId);
            if (p == null) return "not_ready";
            var t = Load(db, playerId, p.Value);
            t.Tick();
            var err = action(t);
            t.Tick();   // a speed-up or help that ends a timer finishes it now
            Save(db, playerId, t);
            return err;
        }
    }

    /// <summary>Finishes what is due (before a read: the progress the game gets is never behind).</summary>
    public static void Refresh(GameDatabase db, string playerId) => Act(db, playerId, _ => null);

    /// <summary>Research levels (id, level) the server owns, for the research bonuses and server fights.</summary>
    public static List<(string id, int level)> ResearchLevels(GameDatabase db, string playerId)
    {
        var p = db.GetProgress(playerId);
        if (p == null) return [];
        var t = Load(db, playerId, p.Value);
        return t.r.levels.Select(x => (x.id, x.level)).ToList();
    }

    /// <summary>A building's level on the server (1 when unknown or ruined counts as 1, as the game's Level()).</summary>
    public static int BuildingLevel(GameDatabase db, string playerId, string id)
    {
        var p = db.GetProgress(playerId);
        return p == null ? 1 : Load(db, playerId, p.Value).Level(id);
    }

    /// <summary>The building is there: not a ruin (a rebuilt one counts once it is finished).</summary>
    public static bool Stands(GameDatabase db, string playerId, string id) =>
        db.GetProgress(playerId) is { } p && !Load(db, playerId, p).Ruined(id);

    /// <summary>When this build or research started (ticks), null when it isn't running on the server (alliance help requests are only for real jobs).</summary>
    public static long? Started(GameDatabase db, string playerId, string kind, string target)
    {
        var p = db.GetProgress(playerId);
        if (p == null) return null;
        var t = Load(db, playerId, p.Value);
        t.Tick();
        if (kind == "build") return All.Contains(target) && t.Building(target) ? t.Get(target).buildStarts : null;
        return t.r.busy == target ? t.r.busyStart : null;
    }

    // ---------------------------------------------------------------- actions

    /// <summary>Moves what a producer made into the server wallet (it was the device's, Docs/ServerRewards.md). How much, of what.</summary>
    public static (string? error, int amount, string kind) Collect(GameDatabase db, string playerId, string id)
    {
        int n = 0;
        string kind = id switch { "Farm" => "food", "LumberMill" => "wood", "Quarry" => "stone", _ => "coins" };
        var err = Act(db, playerId, t =>
        {
            if (!Producers.Contains(id)) return "Not a producer";
            if (t.Ruined(id)) return "Rebuild it first";
            n = t.Stored(id);
            var e = t.Get(id);
            e.banked = 0;
            e.since = t.Now;
            if (n > 0) { db.Grant(playerId, kind, n); QuestRewards.Count(db, playerId, QuestRewards.Mine); }
            return null;
        });
        return (err, err == null ? n : 0, kind);
    }

    // ---- Kubera's Market and the coin top-up on the server (Docs/ServerRewards.md step 1; Unity KuberaMarket, Gems)
    static float Market(string field, float fallback) => Blueprint.Number(fallback, "townSystems", "kuberaMarket", field);
    public static int MarketBack(int level) => Ctx.Span(level, Market("tradeBackPercentAtLevel1", 50), Market("tradeBackPercentAtMaxLevel", 75));
    public static int MarketLimit(int level) => Ctx.Span(level, Market("dailyLimitAtLevel1", 5000), Market("dailyLimitAtMaxLevel", 100000));
    static readonly int[] PackGems = { 10, 50, 200 };   // Unity KuberaMarket.PackGems
    static int ResearchGems(Ctx t, string line, int gems) => gems <= 0 ? 0 : Math.Max(1, (int)MathF.Ceiling(gems * t.ResearchFactor(line) - 0.0001f));
    static string? Resource(string k) => k is "food" or "wood" or "stone" ? k : null;
    static (int f, int w, int s) Bundle(string k, int n) => k == "food" ? (n, 0, 0) : k == "wood" ? (0, n, 0) : (0, 0, n);

    /// <summary>Gives one resource for another at the Market's rate, within the day's limit (the player's day). How much came back.</summary>
    public static (string? error, int amount) MarketTrade(GameDatabase db, string playerId, string from, string to, int give, int tzMinutes)
    {
        int got = 0;
        var err = Act(db, playerId, t =>
        {
            if (Resource(from) == null || Resource(to) == null) return "Pick two resources";
            if (from == to) return "Pick two different resources";
            if (!t.FeatureOpen("KuberaMarket") || t.Ruined("KuberaMarket")) return "Kubera's Market isn't open";
            if ((from == "stone" || to == "stone") && !t.FeatureOpen("Quarry")) return "Stone opens with the Quarry";
            if (give <= 0) return "Choose how much to give";
            int level = t.Level("KuberaMarket");
            got = (int)Math.Floor(give * (MarketBack(level) / 100f));
            string day = "market:" + EventClock.Now.AddMinutes(Math.Clamp(tzMinutes, -14 * 60, 14 * 60)).ToString("yyyy-MM-dd");
            if (db.EventStanding(day, playerId).score + got > MarketLimit(level)) return "That's more than today's limit";
            var (f, w, s) = Bundle(from, give);
            if (!db.SpendBundle(playerId, f, w, s, 0).ok) return $"Not enough {from}";
            db.Grant(playerId, to, got);
            db.AddEventScore(day, playerId, got, EventClock.Now);
            return null;
        });
        return (err, err == null ? got : 0);
    }

    /// <summary>A Food / Wood / Stone pack for gems (no limit), the price less the Kubera research.</summary>
    public static (string? error, int amount) MarketBuy(GameDatabase db, string playerId, string kind, int pack)
    {
        int n = 0;
        var err = Act(db, playerId, t =>
        {
            if (Resource(kind) == null || pack < 0 || pack >= PackGems.Length) return "Unknown pack";
            if (!t.FeatureOpen("KuberaMarket") || t.Ruined("KuberaMarket")) return "Kubera's Market isn't open";
            if (kind == "stone" && !t.FeatureOpen("Quarry")) return "Stone opens with the Quarry";
            n = (kind == "stone" ? 800 : 1000) * PackGems[pack] / 10;
            if (!db.Spend(playerId, "gems", ResearchGems(t, "kubera", PackGems[pack])).ok) return "Not enough gems";
            db.Grant(playerId, kind, n);
            return null;
        });
        return (err, err == null ? n : 0);
    }

    /// <summary>Gems for the coins still missing to <paramref name="coinsNeeded"/> (Unity Gems.TryRefillCoins): the
    /// blueprint's coins a gem, the gems less the Exchange research. How many coins it gave.</summary>
    public static (string? error, int amount) GemsToCoins(GameDatabase db, string playerId, int coinsNeeded)
    {
        int coins = 0;
        var err = Act(db, playerId, t =>
        {
            int shortfall = Math.Clamp(coinsNeeded, 0, 100_000_000) - (db.GetWallet(playerId)?.Coins ?? 0);
            if (shortfall <= 0) return null;
            int perGem = (int)Blueprint.Number(500, "progression", "coinsPerGem");   // Unity Gems.LegacyCoinsPerGem
            int baseGems = Math.Max(1, (int)Math.Ceiling(shortfall / (double)perGem));
            if (!db.Spend(playerId, "gems", ResearchGems(t, "exchange", baseGems)).ok) return "Not enough gems";
            coins = baseGems * perGem;
            db.Grant(playerId, "coins", coins);
            return null;
        });
        return (err, err == null ? coins : 0);
    }

    // ---- the Gurukul and Tirtha Hall on the server (Docs/ServerRewards.md step 1; Unity PlayerGurukul, PlayerTirtha)
    static float Gurukul(string field, float fallback) => Blueprint.Number(fallback, "townSystems", "gurukul", field);
    static int GurukulSlots(int level) => Math.Min((int)Gurukul("maxSlots", 4), 1 + (level >= 8 ? 1 : 0) + (level >= 15 ? 1 : 0) + (level >= 22 ? 1 : 0));
    static readonly int[] TrainingHours = { 1, 4, 8 };
    static List<GurukulSlot> Slots(Ctx t) { while (t.b.gurukul.Count < 4) t.b.gurukul.Add(new()); return t.b.gurukul; }
    static bool Training(Ctx t, string hero) => Slots(t).Any(s => s.hero == hero);
    static bool Away(Ctx t, string hero) => t.b.tirtha.offers.Any(o => o.ends > 0 && o.sent.Contains(hero));

    /// <summary>Starts training: Food now, the XP fixed now (the Gurukul's bonus, the Yagna Teacher), paid when it ends.</summary>
    public static string? GurukulStart(GameDatabase db, string playerId, int slot, string hero, int hours) => Act(db, playerId, t =>
    {
        if (!t.FeatureOpen("Gurukul") || t.Ruined("Gurukul")) return "The Gurukul isn't open";
        int level = t.Level("Gurukul");
        if (slot < 0 || slot >= GurukulSlots(level)) return "That slot isn't open";
        if (!TrainingHours.Contains(hours)) return "Pick 1, 4 or 8 hours";
        var slots = Slots(t);
        if (slots[slot].hero.Length > 0) return "This slot is busy";
        if (!db.OwnsHero(playerId, hero)) return "You don't own this hero";
        if (Training(t, hero)) return "Already training";
        if (Away(t, hero)) return "On a pilgrimage";
        var p = db.GetHeroes(playerId)?.Progress.FirstOrDefault(x => x.Hero == hero) ?? default;
        if (p.Hero == hero && p.Level >= HeroProgression.LevelCap(p.Rarity)) return "Already at max level: star it up first";
        int food = (int)Gurukul("foodPerHour", 900) * hours;
        if (!db.SpendBundle(playerId, food, 0, 0, 0).ok) return "Not enough Food";
        float teacher = 1f + t.BlessingNow("Teacher");
        float rate = Gurukul("xpPerHour", 250) * (1f + MathF.Round(Gurukul("bonusPercentPerLevel", 5) * (level - 1)) / 100f) * teacher;
        slots[slot] = new GurukulSlot { hero = hero, hours = hours, starts = t.Now, ends = t.Now + TimeSpan.FromHours(hours).Ticks, xp = (int)MathF.Round(rate * hours) };
        QuestRewards.Count(db, playerId, QuestRewards.Train);
        return null;
    });

    public static string? GurukulClaim(GameDatabase db, string playerId, int slot) => Act(db, playerId, t =>
    {
        var slots = Slots(t);
        if (slot < 0 || slot >= slots.Count || slots[slot].hero.Length == 0) return "Nothing is training there";
        var s = slots[slot];
        if (t.Now < s.ends) return "Still training";
        db.AddXp(playerId, s.hero, s.xp);
        slots[slot] = new GurukulSlot();
        return null;
    });

    static readonly string[] Places = { "Kashi", "Haridwar", "Rameswaram", "Puri", "Kedarnath", "Dwarka", "Badrinath", "Prayag" };
    static readonly int[] HourChoices = { 1, 2, 4, 6, 8 };
    static int TirthaOffers(int level) => Math.Clamp((int)Blueprint.Number(3, "townSystems", "tirtha", "offersPerDayAtLevel1"), 1, 5)
        + (level >= 9 ? 1 : 0) + (level >= 17 ? 1 : 0) + (level >= 25 ? 1 : 0);

    /// <summary>The day's list (the player's day): made from the day, the same all day; those on the road or waiting stay.</summary>
    static void TirthaRoll(Ctx t, int tzMinutes)
    {
        var s = t.b.tirtha;
        long today = DateTime.UtcNow.AddMinutes(Math.Clamp(tzMinutes, -14 * 60, 14 * 60)).Date.Ticks;
        int want = TirthaOffers(t.Level("TirthaHall"));
        if (s.day != today) { s.offers.RemoveAll(o => o.ends == 0); s.day = today; s.made = s.offers.Count; }
        else if (s.made >= want) return;
        var rng = new Random((int)(today / TimeSpan.TicksPerDay) * 31 + s.made);
        while (s.made < want) { s.offers.Add(TirthaMake(t, rng)); s.made++; }
    }

    static TirthaOffer TirthaMake(Ctx t, Random rng)
    {
        int level = t.Level("TirthaHall");
        var o = new TirthaOffer
        {
            place = Places.Where(p => t.b.tirtha.offers.All(x => x.place != p)).OrderBy(_ => rng.Next()).FirstOrDefault() ?? Places[0],
            heroes = 1 + rng.Next(3),
            hours = HourChoices[rng.Next(HourChoices.Length)],
        };
        int perHour = 700 + 80 * (Math.Max(1, level) - 1);
        int Round(float v) => (int)MathF.Round(v / 100f) * 100;
        var kinds = new List<int> { 10, 11 };   // Food, Wood
        if (t.FeatureOpen("Quarry")) kinds.Add(12);   // Stone
        foreach (var k in kinds.OrderBy(_ => rng.Next()).Take(2))
            o.rewards.Add(new TirthaReward { kind = k, amount = Round(perHour * o.hours * (k == 12 ? 0.7f : 1f)) });
        if (rng.Next(2) == 0) o.rewards.Add(new TirthaReward { kind = 0, amount = Round(200 * o.hours * (1f + 0.1f * (level - 1))) });
        else if (o.hours >= 6 && ServerRewards.LiveHeroes() is { Count: > 0 } heroes)
            o.rewards.Add(new TirthaReward { kind = 3, amount = o.hours >= 8 ? 3 : 2, id = heroes[rng.Next(heroes.Count)] });
        return o;
    }

    static string? TirthaOpen(Ctx t) => !t.FeatureOpen("TirthaHall") || t.Ruined("TirthaHall") ? "Tirtha Hall isn't open" : null;

    /// <summary>The day's pilgrimages, made now if they aren't yet.</summary>
    public static string? TirthaList(GameDatabase db, string playerId, int tzMinutes) => Act(db, playerId, t =>
        TirthaOpen(t) ?? Do(() => TirthaRoll(t, tzMinutes)));

    public static string? TirthaSend(GameDatabase db, string playerId, int offer, List<string> heroes, int tzMinutes) => Act(db, playerId, t =>
    {
        if (TirthaOpen(t) is { } no) return no;
        TirthaRoll(t, tzMinutes);
        var list = t.b.tirtha.offers;
        if (offer < 0 || offer >= list.Count) return "That pilgrimage isn't on the list";
        var o = list[offer];
        if (o.ends > 0) return "Already on the road";
        if (heroes.Count != o.heroes || heroes.Any(string.IsNullOrEmpty)) return $"Choose {o.heroes} hero{(o.heroes == 1 ? "" : "es")}";
        if (heroes.Distinct().Count() != heroes.Count) return "Each hero can go once";
        if (heroes.Any(h => !db.OwnsHero(playerId, h))) return "You don't own this hero";
        if (heroes.Any(h => Away(t, h))) return "A hero is already on a pilgrimage";
        if (heroes.Any(h => Training(t, h))) return "A hero is training at the Gurukul";
        o.sent = heroes.ToList();
        o.starts = t.Now;
        o.ends = t.Now + TimeSpan.FromHours(o.hours).Ticks;
        QuestRewards.Count(db, playerId, QuestRewards.Pilgrim);
        return null;
    });

    public static string? TirthaClaim(GameDatabase db, string playerId, int offer) => Act(db, playerId, t =>
    {
        var list = t.b.tirtha.offers;
        if (offer < 0 || offer >= list.Count || list[offer].ends == 0) return "That pilgrimage isn't on the road";
        var o = list[offer];
        if (t.Now < o.ends) return "Still on the road";
        foreach (var r in o.rewards)
            switch (r.kind)
            {
                case 0: db.Grant(playerId, "coins", r.amount); break;
                case 3: if (r.id.Length > 0) db.GrantShards(playerId, r.id, r.amount); break;
                case 10: db.Grant(playerId, "food", r.amount); break;
                case 11: db.Grant(playerId, "wood", r.amount); break;
                case 12: db.Grant(playerId, "stone", r.amount); break;
            }
        list.RemoveAt(offer);
        return null;
    });

    static string? Do(Action a) { a(); return null; }

    /// <summary>Heroes training at the Gurukul or on a pilgrimage now: they sit the campaign out (Unity HeroDuties.IsBusy).</summary>
    public static HashSet<string> BusyHeroes(GameDatabase db, string playerId)
    {
        var busy = new HashSet<string>();
        Act(db, playerId, t =>
        {
            foreach (var s in t.b.gurukul) if (s.hero.Length > 0) busy.Add(s.hero);
            foreach (var o in t.b.tirtha.offers) if (o.ends > 0) busy.UnionWith(o.sent);
            return null;
        });
        return busy;
    }

    public static string? Upgrade(GameDatabase db, string playerId, string id) => Act(db, playerId, t =>
    {
        if (t.UpgradeBlocker(id) is { } err) return err;
        int to = t.Level(id) + 1;
        var c = UpgradeCost(id, to);
        if (!db.SpendBundle(playerId, c.food, c.wood, c.stone, 0).ok) return "Not enough resources";
        var e = t.Get(id);
        e.buildStarts = t.Now;
        e.buildEnds = t.Now + TimeSpan.FromSeconds(UpgradeSeconds(to, t)).Ticks;
        Activity.Report(db, playerId, Activity.Build, to);
        return null;
    });

    public static string? Rebuild(GameDatabase db, string playerId, string id) => Act(db, playerId, t =>
    {
        if (t.RebuildBlocker(id) is { } err) return err;
        // the tutorial's first step rebuilds the Summon Shrine for free; it is a ruin only in a new game, so this happens once
        bool free = id == "SummonShrine";
        if (!free && !db.SpendBundle(playerId, RebuildFood, RebuildWood, 0, 0).ok) return "Not enough resources";
        var e = t.Get(id);
        e.buildStarts = t.Now;
        e.buildEnds = t.Now + TimeSpan.FromSeconds(RebuildSeconds).Ticks;   // stays a ruin until it finishes
        Activity.Report(db, playerId, Activity.Build);
        return null;
    });

    public static string? StartResearch(GameDatabase db, string playerId, string nodeId) => Act(db, playerId, t =>
    {
        if (!Nodes.TryGetValue(nodeId ?? "", out var n)) return "Unknown research";
        if (t.ResearchBlocker(n) is { } err) return err;
        int to = t.ResearchLevel(n.id) + 1;
        var c = ResearchCost(n, to, t.Level(Academy));
        if (!db.SpendBundle(playerId, c.food, c.wood, c.stone, 0).ok) return "Not enough resources";
        t.r.busy = n.id;
        t.r.busyStart = t.Now;
        t.r.busyEnds = t.Now + TimeSpan.FromSeconds(ResearchSeconds(n, to, t)).Ticks;
        Activity.Report(db, playerId, Activity.Research, n.id[^1] - '0');   // "might.3": tier 3
        return null;
    });

    /// <summary>Finishes a build ("build", building id) or the research ("research") now for gems: 1 a minute left.</summary>
    public static string? SpeedUp(GameDatabase db, string playerId, string kind, string? id) => Act(db, playerId, t =>
    {
        bool build = kind == "build";
        if (build && (id == null || !All.Contains(id) || !t.Building(id))) return "Nothing is being built";
        if (!build && t.r.busy.Length == 0) return "Nothing is being researched";
        long ends = build ? t.Get(id!).buildEnds : t.r.busyEnds;
        int gems = SpeedUpGems((ends - t.Now) / (double)TimeSpan.TicksPerSecond);
        if (gems > 0 && !db.SpendBundle(playerId, 0, 0, 0, gems).ok) return $"Needs {gems} gems";
        if (build) t.Get(id!).buildEnds = t.Now; else t.r.busyEnds = t.Now;
        return null;
    });

    /// <summary>An ally helped: the owner's build or research loses the owner's Alliance Tower minutes.</summary>
    public static void Help(GameDatabase db, string ownerId, string kind, string target) => Act(db, ownerId, t =>
    {
        long cut = TimeSpan.FromSeconds(HelpSeconds(t.Level(AllianceTower))).Ticks;
        if (kind == "build" && All.Contains(target) && t.Building(target)) t.Get(target).buildEnds -= cut;
        else if (kind == "research" && t.r.busy == target) t.r.busyEnds -= cut;
        return null;
    });

    /// <summary>Offers for a blessing at the Yagna Altar: one at a time, its strength and end fixed now.</summary>
    public static string? Bless(GameDatabase db, string playerId, string kind) => Act(db, playerId, t =>
    {
        if (!Blessings.ContainsKey(kind)) return "Unknown blessing";
        if (t.Ruined("YagnaAltar")) return "Rebuild it first";
        if (t.b.blessingEnds > t.Now) return "One blessing at a time";
        int level = t.Level("YagnaAltar");
        var c = BlessingCost(level);
        if (!db.SpendBundle(playerId, c.food, c.wood, c.stone, 0).ok) return "Not enough resources";
        t.b.blessing = kind;
        t.b.blessingStarts = t.Now;
        t.b.blessingEnds = t.Now + TimeSpan.FromMinutes(BlessingMinutes(level) * (1 + t.Civ.yagna / 100.0)).Ticks;   // Bharata's last longer
        t.b.blessingEffect = BlessingEffect(kind, level);
        QuestRewards.Count(db, playerId, QuestRewards.Bless);
        return null;
    });

    /// <summary>The Store's builder pack. shortcut: the purchase is a mock until billing is real; check its receipt then.</summary>
    public static string? AddBuilder(GameDatabase db, string playerId) => Act(db, playerId, t =>
    {
        if (t.b.builders >= MaxBuilders) return "You have every builder";
        t.b.builders++;
        return null;
    });

    /// <summary>Development only: the game's debug menu (finish every build and research, max every building, resets).</summary>
    public static string? Debug(GameDatabase db, string playerId, string action) => Act(db, playerId, t =>
    {
        switch (action)
        {
            case "finish":
                foreach (var e in t.b.entries.Where(e => e.buildEnds > 0)) e.buildEnds = t.Now;
                if (t.r.busy.Length > 0) t.r.busyEnds = t.Now;
                return null;
            case "max":
                foreach (var e in t.b.entries) { e.ruined = false; e.buildEnds = e.buildStarts = 0; e.level = MaxLevel; }
                return null;
            case "reset-buildings":
                t.b = JsonSerializer.Deserialize<BuildingsState>(NewBuildingsJson(), Json)!;
                return null;
            case "reset-research":
                t.r = new ResearchState();
                return null;
            case "fill":   // every producer's store full
                foreach (var id in Producers.Where(p => !t.Ruined(p))) { var e = t.Get(id); e.banked = t.Capacity(id, t.Level(id)); e.since = t.Now; }
                return null;
            case "duties":   // Gurukul trainings done, pilgrims back: the player claims them
                foreach (var g in t.b.gurukul.Where(g => g.ends > t.Now)) g.ends = t.Now;
                foreach (var o in t.b.tirtha.offers.Where(o => o.sent.Count > 0 && o.ends > t.Now)) o.ends = t.Now;
                return null;
            default:
                return "Unknown action";
        }
    });

    // ---------------------------------------------------------------- old saves

    // the old 24-node tree (Unity PlayerResearch.OldTree): id, its new line, percent a level
    static readonly (string id, string line, int per)[] OldTree =
    {
        ("might1", "might", 2), ("might2", "might", 3), ("might3", "might", 4), ("vit1", "vitality", 2), ("vit2", "vitality", 3), ("vit3", "vitality", 4),
        ("wis1", "wisdom", 2), ("wis2", "wisdom", 3), ("wis3", "wisdom", 4), ("guard1", "guard", 2), ("guard2", "guard", 3), ("guard3", "guard", 4),
        ("fort1", "fortune", 2), ("fort2", "fortune", 3), ("fort3", "fortune", 4), ("swift1", "swift", 2), ("swift2", "swift", 3), ("swift3", "swift", 4),
        ("arm1", "armour", 2), ("arm2", "armour", 3), ("arm3", "armour", 4), ("bless1", "bless", 1), ("bless2", "bless", 2), ("ascend", "bless", 3),
    };

    /// <summary>An old-tree research save becomes the new lines with at least the same bonus (Unity PlayerResearch.Migrate).</summary>
    static void Migrate(ResearchState r)
    {
        bool IsOld(string id) => OldTree.Any(o => o.id == id);
        if (!r.levels.Any(e => IsOld(e.id)) && !IsOld(r.busy)) return;
        int Lv(string id) => r.levels.FirstOrDefault(e => e.id == id)?.level ?? 0;
        var pct = new Dictionary<string, int>();
        foreach (var (id, line, per) in OldTree) pct[line] = pct.GetValueOrDefault(line) + (Lv(id) + (r.busy == id ? 1 : 0)) * per;
        if (IsOld(r.busy)) { r.busy = ""; r.busyStart = r.busyEnds = 0; }
        r.levels.RemoveAll(e => IsOld(e.id));
        foreach (var kv in pct)
        {
            int left = kv.Value;
            foreach (var n in Nodes.Values.Where(x => x.line == kv.Key).OrderBy(x => x.tier))
            {
                int lv = 0;
                while (left > 0 && lv < n.maxLevel) { lv++; left -= n.percentPerLevel; }
                if (lv > 0) r.levels.Add(new ResearchEntry { id = n.id, level = lv });
                if (left <= 0) break;
            }
        }
    }
}
