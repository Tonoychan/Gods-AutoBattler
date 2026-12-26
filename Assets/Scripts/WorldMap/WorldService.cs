using System;
using System.Linq;
using UnityEngine;

/// <summary>The World Map's data and rules. Offline it is <see cref="LocalWorldService"/> (bots); the server replaces it later.</summary>
public interface IWorldService
{
    WorldState State { get; }
    MapCastle Player { get; }
    MapCastle Castle(string id);
    MapSite Site(string id);

    /// <summary>Squads the player may march with (Town Hall level).</summary>
    int MarchSlots { get; }
    Squad Squad(int index);
    /// <summary>Saves a squad's team; heroes already in another squad are dropped from it.</summary>
    void SaveSquad(int index, PlayerLineup lineup);
    /// <summary>The squad's heroes that are not down.</summary>
    System.Collections.Generic.List<LineupEntry> Ready(int index);
    int SquadPower(int index);
    March MarchOf(int squad);
    /// <summary>Calls off the squad's rally while it still gathers; returns why not, or null.</summary>
    string CancelRally(int squad);
    /// <summary>Other castles' marches to draw on the map (bots on the player, other players online).</summary>
    System.Collections.Generic.IEnumerable<March> OtherMarches { get; }
    /// <summary>The Hamsa (empty target = at home).</summary>
    ScoutTrip Scout { get; }
    /// <summary>Sends the Hamsa to a castle, beast, boss, resource point or building; returns why not, or null.</summary>
    string StartScout(string targetId);
    /// <summary>The Hamsa's trip only (its report to Mail), for when the map is closed.</summary>
    void TickScout();
    /// <summary>UTC ticks until the hero is back up (0 = not down).</summary>
    long DownUntil(string hero);
    /// <summary>Sends a squad at a beast or coin point; returns why not, or null.</summary>
    string StartMarch(int squad, string siteId);
    /// <summary>Resolves marches that arrived and brings home those that returned.</summary>
    System.Collections.Generic.List<WorldReport> Tick();
    /// <summary>The lineup a beast or coin point fights with.</summary>
    System.Collections.Generic.List<CustomBattle.Unit> Enemies(MapSite site);

    int Honor { get; }
    int DefencePoints { get; }
    /// <summary>The heroes defending the player's castle right now.</summary>
    System.Collections.Generic.List<LineupEntry> Defence();
    bool IsAlly(MapCastle c);
    System.Collections.Generic.List<CustomBattle.Unit> CastleTeam(MapCastle c);

    /// <summary>A Neutral-Building's defence lineups (a garrison fills an untaken one).</summary>
    System.Collections.Generic.List<BuildingDefender> Defenders(MapSite building);
    /// <summary>Places the player's Building Defence lineup here; returns why not, "EMPTY" if it has no heroes, or null.</summary>
    string DefendBuilding(string siteId);
    bool CanRemove(MapSite building, int index);
    string RemoveDefender(string siteId, int index);
    string DefendingAt { get; }
    /// <summary>Syncs the player's castle with their name, power and alliance (they may have changed in Town).</summary>
    void Refresh();

    /// <summary>Honor shop: a shield, shards or coins (HonorShop.Items index); the things bought go into got. Returns why not, or null.</summary>
    string Buy(int index, System.Collections.Generic.List<RewardItem> got);
    string CanTeleport();
    string CanPlace(int x, int y);
    /// <summary>Moves the castle, paying with the teleport item at that index (Honor or gems).</summary>
    string TeleportTo(int x, int y, int index);
    /// <summary>Gems to bring every down hero back now.</summary>
    int HealCost();
    string HealAll();
    /// <summary>Gems to bring one down hero back now (0 if it is up).</summary>
    int HealCost(string hero);
    string HealHero(string hero);
    /// <summary>Takes the Food, Wood and Stone the player's burning castle lost since the last call.</summary>
    void Burn();
    /// <summary>Gems to put the fire out now (0 = not burning).</summary>
    int DouseCost();
    string Douse();

    // ---- the same actions without blocking the game: the screens await these. The offline map answers at once
    // (the defaults call the methods above); the online one waits for the server in the background.
    System.Threading.Tasks.Task<string> StartMarchAsync(int squad, string siteId) => System.Threading.Tasks.Task.FromResult(StartMarch(squad, siteId));
    /// <summary>Joins an alliance member's gathering rally with a squad; returns why not, or null.</summary>
    System.Threading.Tasks.Task<string> JoinRallyAsync(int squad, March rally) => System.Threading.Tasks.Task.FromResult("The World Map server can't be reached");
    System.Threading.Tasks.Task<string> CancelRallyAsync(int squad) => System.Threading.Tasks.Task.FromResult(CancelRally(squad));
    /// <summary>A camping squad's new order (user, 2026-12-24): march on to targetId from its camp (attack, guard, another
    /// tile), or "" = come home now. Null = done, else why not.</summary>
    System.Threading.Tasks.Task<string> OrderAsync(int squad, string targetId) => System.Threading.Tasks.Task.FromResult("Not on this map");
    System.Threading.Tasks.Task<string> DefendBuildingAsync(string siteId) => System.Threading.Tasks.Task.FromResult(DefendBuilding(siteId));
    System.Threading.Tasks.Task<string> RemoveDefenderAsync(string siteId, int index) => System.Threading.Tasks.Task.FromResult(RemoveDefender(siteId, index));
    System.Threading.Tasks.Task<string> BuyAsync(int index, System.Collections.Generic.List<RewardItem> got) => System.Threading.Tasks.Task.FromResult(Buy(index, got));
    System.Threading.Tasks.Task<string> TeleportToAsync(int x, int y, int index) => System.Threading.Tasks.Task.FromResult(TeleportTo(x, y, index));
    System.Threading.Tasks.Task<string> HealAllAsync() => System.Threading.Tasks.Task.FromResult(HealAll());
    System.Threading.Tasks.Task<string> HealHeroAsync(string hero) => System.Threading.Tasks.Task.FromResult(HealHero(hero));
}

public static class World
{
    static IWorldService service;

    /// <summary>When true, <see cref="Service"/> uses <see cref="OnlineWorldService"/> (see Resources/WorldServerSettings).</summary>
    public static bool UseOnlineWorld => WorldOnlinePolicy.UseOnlineWorld;

    /// <summary>Legacy name for <see cref="UseOnlineWorld"/>.</summary>
    public static bool UseOnlineStub
    {
        get => UseOnlineWorld;
        set { if (WorldServerSettings.Instance != null) WorldServerSettings.Instance.useOnlineWorld = value; }
    }

    /// <summary>Server owns marches/fights this session (signed in + reachable + not offline-only).</summary>
    public static bool AuthoritativeWorld => WorldOnlinePolicy.UseAuthoritativeWorld;

    /// <summary>Set by Mail's scout report: the World Map opens on this target's card (and its Squads panel when attacking).</summary>
    public static string FocusTarget;
    public static bool FocusAttack;
    /// <summary>Set by the Town's march tracker: the World Map opens following this squad (-1 = none).</summary>
    public static int FollowSquad = -1;

    /// <summary>Opens the World Map on a target, e.g. from a scout report.</summary>
    public static void GoTo(string targetId, bool attack)
    {
        FocusTarget = targetId;
        FocusAttack = attack;
        SceneTransition.Load(GameScenes.WorldMap);
    }

    public static IWorldService Service
    {
        get
        {
            if (service != null) return service;
            service = UseOnlineWorld ? new OnlineWorldService() : new LocalWorldService();
            return service;
        }
    }

    /// <summary>Clears cached service (e.g. after changing WorldServerSettings in the Editor).</summary>
    public static void ResetService() => service = null;

    /// <summary>Reset all game data: forget the saved map and the service holding it.</summary>
    public static void ResetAll()
    {
        LocalWorldService.ResetAll();
        service = null;
    }

    public static OnlineWorldService Online => Service as OnlineWorldService;
    /// <summary>The World Map squad the Lineup scene is editing (-1 = none).</summary>
    public static int EditingSquad = -1;

    /// <summary>World position of a tile's centre (2:1 isometric diamond; tile 0,0 is the bottom corner).</summary>
    public static Vector3 TileToWorld(float x, float y) => new Vector3((x - y) * HalfW, (x + y) * HalfH, 0f);

    /// <summary>The tile under a world position (may be off the map).</summary>
    public static Vector2Int WorldToTile(Vector3 p) =>
        new Vector2Int(Mathf.RoundToInt(p.x / (2f * HalfW) + p.y / (2f * HalfH)), Mathf.RoundToInt(p.y / (2f * HalfH) - p.x / (2f * HalfW)));

    public const float HalfW = 1f, HalfH = 0.5f;

    /// <summary>A march target that is empty ground: the squad camps there, no fight ("t:114,42"; the server reads it too).</summary>
    public static string TileId(int x, int y) => $"t:{x},{y}";
    /// <summary>Until when a squad stays at its target; then it walks home. A caravan's guard is with it all the way home.</summary>
    public static long StayEnds(March m)
    {
        long leaves = m.HomeFrom;
        return Caravans.IsCaravan(m.target) && leaves > m.arrive + TimeSpan.TicksPerSecond ? m.back : leaves;   // a raider turns back at once
    }
    /// <summary>A camp has no end (WorldRules.CampDays): no clock is shown for it, it stays until it is sent on or called home.</summary>
    public static bool Endless(March m) => TryTile(m.target, out _) && m.HomeFrom - m.arrive > TimeSpan.TicksPerDay;
    /// <summary>What a squad does that stays at its target for a while.</summary>
    public static string Staying(string target) => TryTile(target, out _) ? "Camping" : TreasureHunt.IsSite(target) ? "Digging" : Caravans.IsCaravan(target) ? "Guarding" : "Holding";
    public static bool TryTile(string target, out Vector2Int tile)
    {
        tile = default;
        if (target == null || !target.StartsWith("t:", StringComparison.Ordinal)) return false;
        // read in place: the map asks this for every march every frame (Substring and Split were garbage; profiler 2026-12-27)
        int comma = target.IndexOf(',', 2);
        if (comma < 0 || target.IndexOf(',', comma + 1) >= 0) return false;   // exactly two parts, as Split(',') had
        var s = target.AsSpan();
        if (!int.TryParse(s.Slice(2, comma - 2), out int x) || !int.TryParse(s.Slice(comma + 1), out int y)) return false;
        tile = new Vector2Int(x, y);
        return true;
    }
}

/// <summary>
/// Offline World Map: one generated server of 100 Player-Castles (the player + 99 bots), Neutral-Buildings
/// (10 small, 6 medium, 4 big, the Throne in the middle), beasts and coin points. Saved on the device.
/// </summary>
public partial class LocalWorldService : IWorldService
{
    const string Key = "world.state";
    // 240 x 240 in 3 x 3 zones: every zone holds every beast level 1-30 and every coin point level 1-10 (Find always has
    // one); the extras lean higher toward the Throne. Keep in step with world-server WorldMapService.
    public const int MapSize = 240, Players = 100, Beasts = 360, CoinPoints = 160, Zones = 3;
    public const int SmallBuildings = 20, MediumBuildings = 12, BigBuildings = 8;
    public const int BeastLevels = 30, CoinLevels = 10;

    /// <summary>The zone (0-8, row by row) a tile is in.</summary>
    public static int ZoneOf(int x, int y)
    {
        int z = MapSize / Zones;
        return Mathf.Clamp(x / z, 0, Zones - 1) + Zones * Mathf.Clamp(y / z, 0, Zones - 1);
    }

    WorldState s;
    public WorldState State => s;
    public MapCastle Player => s.castles.First(c => c.isPlayer);
    public MapCastle Castle(string id) => s.castles.FirstOrDefault(c => c.id == id);
    public MapSite Site(string id) => s.sites.FirstOrDefault(x => x.id == id) ?? Invasion.Camp(id) ?? TreasureHunt.Site(id) ?? DragonFeast.Find(id) ?? Caravans.Site(id);

    public LocalWorldService()
    {
        var json = PlayerPrefs.GetString(Key, "");
        if (json.Length > 0)
            try { s = JsonUtility.FromJson<WorldState>(json); } catch { s = null; }
        // none yet, an older (smaller) map, or one from before the Food / Wood / Stone points
        if (s == null || s.castles.Count == 0 || s.size != MapSize || !s.sites.Any(x => WorldRules.IsResource(x.look)))
        {
            var old = s;
            s = Generate(Environment.TickCount);
            if (old != null && old.castles.Count > 0)
            {
                // the player's own things outlive the old map: squads, defence lineups, Honor, points, downed heroes
                s.squads = old.squads;
                s.castleDefence = old.castleDefence;
                s.buildingDefence = old.buildingDefence;
                s.honor = old.honor;
                s.defencePoints = old.defencePoints;
                s.down = old.down;
                s.joined = old.joined;
            }
            Save();
        }
        Refresh();
        EnsureBosses();
        // retype beasts in place, by id: those of a removed type, or all on a map that predates the newest type
        bool predates = !s.sites.Any(x => x.name == BeastTypes.Beasts[BeastTypes.Beasts.Length - 1].name);
        foreach (var m in s.sites.Where(x => x.kind == SiteKind.Beast))
            if (predates || !BeastTypes.IsBeast(m.name))
            {
                var type = BeastTypes.Beasts[int.Parse(m.id.Substring(1)) % BeastTypes.Beasts.Length];
                m.name = type.name;
                m.look = type.look;
            }
        // a type's look can change (new beast art), and older saves' bosses have old type names: rename by id
        foreach (var b in s.sites.Where(x => x.kind == SiteKind.Boss))
        {
            if (!BeastTypes.IsBoss(b.name)) b.name = BeastTypes.BossForId(b.id).name;
            b.look = BeastTypes.BossOf(b.name).look;
        }
    }

    /// <summary>Reset all game data: a new map is generated next time (the player hasn't joined it yet).</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        WorldBonus.ResetAll();
    }

    public void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(s));
        PlayerPrefs.Save();
    }

    /// <summary>The player's castle follows their current name, power and alliance.</summary>
    public void Refresh()
    {
        var me = Player;
        me.name = PlayerProfile.Name;
        int power = PlayerPower.Total();
        if (me.power > 0 && me.power != power)   // bot castles grow with the player (online the server's numbers replace these)
            foreach (var c in s.castles.Where(c => !c.isPlayer && !c.id.StartsWith("u:")))
                c.power = Mathf.Min(WorldRules.MaxBotPower, Mathf.RoundToInt(c.power * (Mathf.Max(1000f, power) / Mathf.Max(1000f, me.power))));
        me.power = power;
        me.avatar = PlayerAvatar.Current()?.name ?? me.avatar;
        var mine = Alliance.Service.Mine;
        me.tag = mine != null ? mine.tag : "";
        if (mine != null)
            // members who joined after the map was made move into loner castles
            foreach (var m in mine.members.Where(m => !m.isPlayer && !s.castles.Any(c => c.tag == mine.tag && c.name == m.name)))
            {
                var loner = s.castles.FirstOrDefault(c => !c.isPlayer && string.IsNullOrEmpty(c.tag));
                if (loner == null) break;
                loner.name = m.name;
                loner.tag = mine.tag;
            }
        UpdateBuffs();
    }

    // ------------------------------------------------------------------ generation

    static readonly string[] Gods = { "Surya", "Chandra", "Vayu", "Agni", "Varuna", "Kubera", "Yama", "Indra", "Ganga", "Lakshmi", "Saraswati", "Kartik" };
    static readonly string[] BotTags = { "ASR", "VED", "DEV", "NAG", "YKS" };
    static readonly string[] NameA = { "Arjun", "Bhima", "Kavi", "Dhruv", "Ravi", "Indu", "Mira", "Tara", "Veer", "Ananya", "Rudra", "Kiran", "Nila", "Aditi", "Surya", "Dev", "Ishan", "Leela", "Om", "Priya" };
    static readonly string[] NameB = { "", "_X", "77", "Raj", "King", "Pro", "99", "_IN", "Star", "Ji", "07", "Bolt" };

    public static WorldState Generate(int seed)
    {
        var rng = new System.Random(seed);
        var w = new WorldState { seed = seed, size = MapSize };
        var taken = new bool[MapSize, MapSize];
        int c = MapSize / 2;

        bool Free(int x, int y, int r)
        {
            if (x - r < 2 || y - r < 2 || x + r >= MapSize - 2 || y + r >= MapSize - 2) return false;
            for (int i = x - r; i <= x + r; i++)
                for (int j = y - r; j <= y + r; j++)
                    if (taken[i, j]) return false;
            return true;
        }
        void Take(int x, int y, int r)
        {
            for (int i = x - r; i <= x + r; i++)
                for (int j = y - r; j <= y + r; j++)
                    taken[i, j] = true;
        }
        // a free spot (footprint radius r, kept clear of others), from tries(): candidate tiles
        Vector2Int Spot(int r, Func<Vector2Int> candidate)
        {
            for (int t = 0; t < 4000; t++)
            {
                var p = candidate();
                if (Free(p.x, p.y, r)) { Take(p.x, p.y, r); return p; }
            }
            throw new InvalidOperationException("World Map: no room left");
        }
        Vector2Int Anywhere() => new Vector2Int(rng.Next(MapSize), rng.Next(MapSize));
        int zs = MapSize / Zones;
        Vector2Int InZone(int zone) => new Vector2Int(zone % Zones * zs + rng.Next(zs), zone / Zones * zs + rng.Next(zs));
        Vector2Int Ring(float radius) =>
            new Vector2Int(Mathf.RoundToInt(c + Mathf.Cos((float)rng.NextDouble() * 6.283f) * radius * (0.9f + 0.2f * (float)rng.NextDouble())),
                           Mathf.RoundToInt(c + Mathf.Sin((float)rng.NextDouble() * 6.283f) * radius * (0.9f + 0.2f * (float)rng.NextDouble())));
        float FromCentre(Vector2Int p) => Vector2.Distance(p, new Vector2(c, c)) / (MapSize * 0.5f);

        // Neutral-Buildings: the Throne in the middle, then rings of big, medium and small ones going out
        var gods = Gods.OrderBy(_ => rng.Next()).ToList();
        int n = 0;
        void Building(BuildingSize size, string name, Vector2Int p) =>
            w.sites.Add(new MapSite { id = "b" + n++, kind = SiteKind.Building, size = size, name = name, x = p.x, y = p.y, level = 10 + 10 * (int)size });
        Take(c, c, 4);
        Building(BuildingSize.Throne, "Throne of Indra", new Vector2Int(c, c));
        for (int i = 0; i < BigBuildings; i++) Building(BuildingSize.Big, $"Fortress of {gods[i % gods.Count]}", Spot(3, () => Ring(32f)));
        for (int i = 0; i < MediumBuildings; i++) Building(BuildingSize.Medium, $"Temple of {gods[(i + 4) % gods.Count]}", Spot(2, () => Ring(60f)));
        for (int i = 0; i < SmallBuildings; i++) Building(BuildingSize.Small, $"Shrine of {gods[(i + 2) % gods.Count]}", Spot(2, () => Ring(88f)));

        // Player-Castles: the player, the members of their alliance, then bot alliances and loners
        var heroes = GameCatalog.Instance != null ? GameCatalog.Instance.heroes.Where(h => h != null).Select(h => h.name).ToList() : new System.Collections.Generic.List<string>();
        string RandomHero() => heroes.Count > 0 ? heroes[rng.Next(heroes.Count)] : "";
        int basePower = Mathf.Max(1000, PlayerPower.Total());
        var player = Spot(2, () => FromCentreOk(Anywhere(), 0.45f, 0.9f));
        w.castles.Add(new MapCastle { id = "me", isPlayer = true, name = PlayerProfile.Name, x = player.x, y = player.y });

        Vector2Int FromCentreOk(Vector2Int p, float min, float max) { float d = FromCentre(p); return d >= min && d <= max ? p : new Vector2Int(-99, -99); }
        var names = new System.Collections.Generic.HashSet<string>();
        string BotName()
        {
            for (int t = 0; t < 50; t++)
            {
                var nm = NameA[rng.Next(NameA.Length)] + NameB[rng.Next(NameB.Length)];
                if (names.Add(nm)) return nm;
            }
            return "Player" + rng.Next(10000, 99999);
        }
        void Bot(string name, string tag)
        {
            var p = Spot(2, Anywhere);
            w.castles.Add(new MapCastle
            {
                id = "c" + w.castles.Count, name = name, tag = tag, x = p.x, y = p.y, avatar = RandomHero(),
                power = Mathf.Min(WorldRules.MaxBotPower, Mathf.RoundToInt(basePower * (0.7f + 0.6f * (float)Math.Pow(rng.NextDouble(), 1.6)))),
            });
        }
        var mine = Alliance.Service.Mine;
        if (mine != null)
            foreach (var m in mine.members.Where(m => !m.isPlayer)) Bot(m.name, mine.tag);
        foreach (var tag in BotTags)
            for (int i = 0, count = 12 + rng.Next(7); i < count && w.castles.Count < Players; i++) Bot(BotName(), tag);
        while (w.castles.Count < Players) Bot(BotName(), "");

        // beasts and coin points: every level in every zone, then extras anywhere, tougher toward the middle
        int Lean(Vector2Int p, int max, int spread) => Mathf.Clamp(Mathf.RoundToInt((1f - FromCentre(p)) * max) + rng.Next(-spread, spread + 1), 1, max);
        int mi = 0, pi = 0;
        void Beast(Vector2Int p, int level)
        {
            var type = BeastTypes.Beasts[rng.Next(BeastTypes.Beasts.Length)];   // each type keeps one look
            w.sites.Add(new MapSite { id = "m" + mi++, kind = SiteKind.Beast, name = type.name, level = level, x = p.x, y = p.y, look = type.look });
        }
        void Coin(Vector2Int p, int level) =>
            w.sites.Add(new MapSite { id = "p" + pi++, kind = SiteKind.CoinPoint, name = "Coin Point", level = level, x = p.x, y = p.y });
        for (int z = 0; z < Zones * Zones; z++)
        {
            int zz = z;
            for (int lv = 1; lv <= BeastLevels; lv++) Beast(Spot(1, () => InZone(zz)), lv);
            for (int lv = 1; lv <= CoinLevels; lv++) Coin(Spot(1, () => InZone(zz)), lv);
        }
        while (mi < Beasts) { var p = Spot(1, Anywhere); Beast(p, Lean(p, BeastLevels, 2)); }
        while (pi < CoinPoints) { var p = Spot(1, Anywhere); Coin(p, Lean(p, CoinLevels, 1)); }
        // Food, Wood and Stone points: every level of each in every zone (world-server WorldMapService does the same)
        for (int z = 0; z < Zones * Zones; z++)
            foreach (var res in WorldRules.Resources)
                for (int lv = 1; lv <= CoinLevels; lv++)
                {
                    int zz = z;
                    var p = Spot(1, () => InZone(zz));
                    w.sites.Add(new MapSite { id = "p" + pi++, kind = SiteKind.CoinPoint, name = WorldRules.ResourceName(res) + " Point", level = lv, x = p.x, y = p.y, look = res });
                }
        return w;
    }
}
