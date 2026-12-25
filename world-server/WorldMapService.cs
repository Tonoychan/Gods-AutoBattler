using System.Text.Json;

/// <summary>
/// The server owns each shard's map: it generates it once (bot castles, Neutral-Buildings, beasts, coin points,
/// rally bosses), places every real player's castle on a free tile, and serves the whole map to clients.
/// Port of Unity's LocalWorldService.Generate + EnsureBosses (keep the numbers in step with WorldService.cs).
/// </summary>
sealed class WorldMapService
{
    // 240 x 240, cut into 3 x 3 zones: every zone holds every beast level 1-30 and every coin point level 1-10; the
    // extras lean higher toward the Throne. 6 High Beasts per tier, never two of a tier in one zone, tiers 4-5 nearer the
    // middle. Keep in step with Unity WorldService.cs / LocalWorldService.Rallies.cs.
    public const int MapSize = 240, BotCastles = 99, Beasts = 360, CoinPoints = 160, Bosses = 30, Zones = 3;
    /// <summary>Food, Wood and Stone points: every level of each in every zone (3 x 10 x 9). They are coin points
    /// (kind, "p" ids, fights) whose Look names the resource; Unity LocalWorldService makes the same.</summary>
    public const int ResourcePoints = 3 * 10 * Zones * Zones;
    public static readonly string[] Resources = { "food", "wood", "stone" };
    public const int SmallBuildings = 20, MediumBuildings = 12, BigBuildings = 8, Buildings = SmallBuildings + MediumBuildings + BigBuildings + 1;
    const int BeastLevels = 30, CoinLevels = 10, Tiers = 5;

    /// <summary>The zone (0-8, row by row) a tile is in.</summary>
    public static int ZoneOf(int x, int y)
    {
        int z = MapSize / Zones;
        return Math.Clamp(x / z, 0, Zones - 1) + Zones * Math.Clamp(y / z, 0, Zones - 1);
    }

    /// <summary>Zones for one High Beast tier: 6 different ones; tiers 4-5 take the middle and its 4 sides first.</summary>
    static List<int> TierZones(int tier, Random rng)
    {
        var all = Enumerable.Range(0, Zones * Zones).OrderBy(_ => rng.Next()).ToList();
        if (tier >= 4) all = all.OrderBy(z => z == 4 ? 0 : z % 2 == 1 ? 1 : 2).ToList();   // centre, then sides (1,3,5,7), then corners
        return all.Take(Bosses / Tiers).ToList();
    }

    static readonly string[] Gods = { "Surya", "Chandra", "Vayu", "Agni", "Varuna", "Kubera", "Yama", "Indra", "Ganga", "Lakshmi", "Saraswati", "Kartik" };
    static readonly string[] BotTags = { "ASR", "VED", "DEV", "NAG", "YKS" };
    static readonly string[] NameA = { "Arjun", "Bhima", "Kavi", "Dhruv", "Ravi", "Indu", "Mira", "Tara", "Veer", "Ananya", "Rudra", "Kiran", "Nila", "Aditi", "Surya", "Dev", "Ishan", "Leela", "Om", "Priya" };
    static readonly string[] NameB = { "", "_X", "77", "Raj", "King", "Pro", "99", "_IN", "Star", "Ji", "07", "Bolt" };

    readonly GameDatabase db;
    readonly HeroCombatData heroes;
    readonly object gate = new();

    public WorldMapService(GameDatabase db, HeroCombatData heroes)
    {
        this.db = db;
        this.heroes = heroes;
    }

    /// <summary>Generates the shard's map if it has none yet. Safe to call on every request.</summary>
    public void EnsureShard(string shard)
    {
        lock (gate)
        {
            var siteCount = db.ListMapIds("world_map_site", "site_id", shard).Count;
            // the right size: at most some beasts or bosses to retype
            if (siteCount == Beasts + CoinPoints + ResourcePoints)
            {
                RetypeOld(shard);
                if (NoBots && botsCleared.Add(shard)) db.ClearMapCastles(shard);   // a map made with bot castles: they go (players' own stay)
                return;
            }
            // none yet, or an older (smaller) map: make the new one. Player castles keep their tiles (still on the map)
            if (siteCount > 0) db.ClearShardMap(shard);
            var m = Generate(Random.Shared.Next(), heroes.Catalog.ListHeroIds().ToList());
            if (!NoBots) db.UpsertMapCastles(shard, m.Castles);
            db.UpsertMapSites(shard, m.Sites);
            db.UpsertMapBuildings(shard, m.Buildings);
            db.UpsertMapBosses(shard, m.Bosses);
        }
    }

    readonly HashSet<string> bossesChecked = new();
    /// <summary>The testers' server (NoBots): no bot castles on the map, only real players'.</summary>
    public static bool NoBots;
    readonly HashSet<string> botsCleared = new();

    /// <summary>Beasts of a removed type (all of them on a map that predates the newest type) are retyped by id; bosses saved under older type names (Mahishasura / Ravana / Kumbhakarna) take their id's High Beast,
    /// keeping their place, HP and timers. Once per shard per run (EnsureShard runs on every request).</summary>
    void RetypeOld(string shard)
    {
        if (!bossesChecked.Add(shard)) return;
        var sites = Enumerable.Range(0, Beasts).Select(i => db.GetMapSite(shard, "m" + i)).ToList();
        // a map with no site of the newest type predates it
        bool predates = sites.All(s => s?.Name != BeastTypes.Beasts[^1].Name);
        for (int i = 0; i < sites.Count; i++)
        {
            if (sites[i] is not { } site || (!predates && BeastTypes.IsBeast(site.Name))) continue;
            var beast = BeastTypes.Beasts[i % BeastTypes.Beasts.Length];
            site.Name = beast.Name;
            site.Look = beast.Look;
            db.SaveMapSite(site, shard);
        }
        for (int i = 0; i < Bosses; i++)
        {
            var row = db.GetMapBoss(shard, "r" + i);
            if (row == null) continue;
            long full = WorldRallyRules.Hp(row.Level);
            if (row.MaxHp > 0 && row.MaxHp != full)   // saved under other HP numbers: keeps its share of HP
            {
                row.Hp = row.Hp <= 0 ? 0 : Math.Max(1, row.Hp * full / row.MaxHp);
                row.MaxHp = full;
                db.SaveMapBoss(row, shard);
            }
            if (BeastTypes.IsBoss(row.Name)) continue;
            var type = BeastTypes.BossForId(row.Id);
            row.Name = type.Name;
            row.Look = type.Look;
            db.SaveMapBoss(row, shard);
        }
    }

    /// <summary>Unity WorldRules.NewcomerShieldHours: a new castle is shielded this long.</summary>
    public const int NewcomerShieldHours = 24;

    /// <summary>Gives the player's castle a free tile the first time they enter the shard; returns its position.</summary>
    public (int x, int y) EnsurePlayerCastle(string playerId, string shard)
    {
        EnsureShard(shard);
        db.EnsureWorldCastleRow(playerId);
        lock (gate)
        {
            var row = db.GetWorldCastle(playerId)!.Value;
            if (row.X >= 0 && row.Y >= 0) return (row.X, row.Y);
            var taken = TakenTiles(shard);
            var rng = Random.Shared;
            for (int t = 0; t < 4000; t++)
            {
                int x = rng.Next(4, MapSize - 4), y = rng.Next(4, MapSize - 4);
                if (!Free(taken, x, y, 2)) continue;
                db.UpdateCastlePosition(playerId, x, y);
                // joining the map: a newcomer shield (a castle moved after a defeat already has its own)
                if (!(db.CastleShieldUntil(playerId) > DateTime.UtcNow))
                    db.SetCastleShield(playerId, DateTime.UtcNow.AddHours(NewcomerShieldHours));
                return (x, y);
            }
            throw new InvalidOperationException("World map: no room for a new castle");
        }
    }

    /// <summary>Honor-shop teleport, paid on the server (prices in WorldShopRules).</summary>
    public string? Teleport(string playerId, string shard, int x, int y, int index)
    {
        if (WorldShopRules.Item(index) is not { Kind: WorldShopRules.Kind.Teleport } item) return "not_a_teleport";
        (string kind, int price) = item.Honor > 0 ? ("honor", item.Honor) : ("gems", ResearchBonus.Gems(db, playerId, "teleport", item.Gems));
        if (db.ListMarches(playerId).Count > 0) return "squads_out";
        var me = EnsurePlayerCastle(playerId, shard);
        lock (gate)
        {
            var why = CanPlace(shard, x, y, me);
            if (why != null) return why;
            bool paid = kind == "honor" ? db.SpendPlayerHonor(playerId, price) : db.Spend(playerId, "gems", price).ok;
            if (!paid) return "not_enough_" + kind;
            db.UpdateCastlePosition(playerId, x, y);
            return null;
        }
    }

    /// <summary>A random free tile (same footprint rules as a castle), e.g. where a killed rally boss comes back; null if none found.</summary>
    public (int x, int y)? FreeSpot(string shard, Random rng, int zone = -1)
    {
        int z = MapSize / Zones;
        for (int t = 0; t < 200; t++)
        {
            int x = 3 + rng.Next(MapSize - 6), y = 3 + rng.Next(MapSize - 6);
            if (zone >= 0) { x = Math.Clamp(zone % Zones * z + rng.Next(z), 3, MapSize - 4); y = Math.Clamp(zone / Zones * z + rng.Next(z), 3, MapSize - 4); }
            if (CanPlace(shard, x, y, (-1, -1)) == null) return (x, y);
        }
        return null;
    }

    /// <summary>Everything that stands on the map with the tiles to keep free around it (the distances of <see cref="CanPlace"/>).</summary>
    public List<(int x, int y, int r)> Footprints(string shard)
    {
        var list = db.ListMapIds("world_map_castle", "castle_id", shard).Select(id => db.GetMapCastle(shard, id)).Where(c => c != null).Select(c => (c!.X, c.Y, 3)).ToList();
        list.AddRange(db.ListPlayerCastlePositions().Select(p => (p.x, p.y, 3)));
        list.AddRange(db.ListMapIds("world_map_site", "site_id", shard).Select(id => db.GetMapSite(shard, id)).Where(s => s != null).Select(s => (s!.X, s.Y, 2)));
        list.AddRange(db.ListMapIds("world_map_boss", "boss_id", shard).Select(id => db.GetMapBoss(shard, id)).Where(b => b != null).Select(b => (b!.X, b.Y, 2)));
        list.AddRange(db.ListMapIds("world_map_building", "building_id", shard).Select(id => db.GetMapBuilding(shard, id)).Where(b => b != null)
            .Select(b => (b!.X, b.Y, b.Size == MapBuildingSize.Throne ? 6 : b.Size == MapBuildingSize.Big ? 5 : 4)));
        list.AddRange(db.EventSpots().Select(p => (p.x, p.y, 2)));
        return list;
    }

    /// <summary>Same footprint rules as Unity LocalWorldService.CanPlace.</summary>
    string? CanPlace(string shard, int x, int y, (int x, int y) me)
    {
        if (x < 3 || y < 3 || x >= MapSize - 3 || y >= MapSize - 3) return "edge";
        bool Near(int ox, int oy, int r) => Math.Abs(ox - x) <= r && Math.Abs(oy - y) <= r;
        foreach (var id in db.ListMapIds("world_map_castle", "castle_id", shard))
            if (db.GetMapCastle(shard, id) is { } c && Near(c.X, c.Y, 3)) return "near_castle";
        foreach (var p in db.ListPlayerCastlePositions())
            if (p != me && Near(p.x, p.y, 3)) return "near_castle";
        foreach (var id in db.ListMapIds("world_map_site", "site_id", shard))
            if (db.GetMapSite(shard, id) is { } s && Near(s.X, s.Y, 2)) return "near_site";
        foreach (var id in db.ListMapIds("world_map_boss", "boss_id", shard))
            if (db.GetMapBoss(shard, id) is { } b && Near(b.X, b.Y, 2)) return "near_site";
        foreach (var id in db.ListMapIds("world_map_building", "building_id", shard))
            if (db.GetMapBuilding(shard, id) is { } b && Near(b.X, b.Y, b.Size == MapBuildingSize.Throne ? 6 : b.Size == MapBuildingSize.Big ? 5 : 4)) return "near_site";
        foreach (var p in db.EventSpots())
            if (Near(p.x, p.y, 2)) return "near_site";
        return null;
    }

    /// <summary>Everything on the shard, shaped like the client's map wire types.</summary>
    /// <summary>Saves how the player's castle looks to others and its defence lineup (owned heroes and skills only).</summary>
    public string? SaveProfile(string playerId, CastleProfileBody body)
    {
        var name = (body.name ?? "").Trim();
        if (name.Length == 0 || name.Length > 24) return "bad_name";
        var bad = CleanLineup(db, playerId, body.defence, out var defence, dropUnowned: true);
        if (bad != null) return bad;
        // shortcut: power is the client's number, shown only (fights and Honor use server-built teams); compute it on the server when power matters for rules
        // shortcut: the card is the client's own numbers, shown only; check them on the server once it owns the save (step 4)
        var card = body.card is { ValueKind: JsonValueKind.Object } cj ? cj.GetRawText() : "";
        if (card.Length > 4096) return "card_too_big";
        db.SaveCastleProfile(playerId, name, (body.avatar ?? "").Trim(), db.AllianceTagOf(playerId),   // the tag follows the server alliance, never the client
            Math.Max(0, body.power),
            JsonSerializer.Serialize(defence), card);
        return null;
    }

    /// <summary>A defence lineup the player may set: each hero once, at most a squad, owned heroes only (unowned skills are dropped).</summary>
    /// <param name="dropUnowned">The castle profile: heroes the server says aren't owned are left out instead of refusing it
    /// (a refused profile kept the player out of alliances). Marches keep refusing them.</param>
    public static string? CleanLineup(GameDatabase db, string playerId, List<SquadHeroLoadout>? input, out List<SquadHeroLoadout> clean, bool dropUnowned = false)
    {
        clean = (input ?? []).Where(d => !string.IsNullOrWhiteSpace(d.Hero))
            .GroupBy(d => d.Hero.Trim(), StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        if (clean.Count > WorldMarchRules.SquadSize) return "squad_too_big";
        if (db.PlayerHeroesSeededPublic(playerId))
        {
            if (dropUnowned) clean.RemoveAll(d => !db.OwnsHero(playerId, d.Hero.Trim()));
            else if (clean.Any(d => !db.OwnsHero(playerId, d.Hero.Trim()))) return "hero_not_owned";
        }
        // a skill the server says isn't owned leaves its slot empty: refusing the whole lineup would hide the castle
        if (db.GetSkills(playerId) != null)
            foreach (var d in clean)
                d.Equipped = (d.Equipped ?? []).Select(sk => string.IsNullOrWhiteSpace(sk) || db.OwnsSkill(playerId, sk!) ? sk : null).ToArray();
        return null;
    }

    public object Map(string shard, string? viewerId = null)
    {
        int mine = viewerId == null ? 0 : db.GetPlayerCastle(viewerId)?.Power ?? 0;
        int BotPower(int stored) => WorldCastleRules.BotPower(mine, stored);
        // shortcut: one query per row (~250 rows), fine for SQLite on localhost; batch it when the shard is hosted.
        var castles = db.ListMapIds("world_map_castle", "castle_id", shard).Select(id => db.GetMapCastle(shard, id)).Where(c => c != null);
        var sites = db.ListMapIds("world_map_site", "site_id", shard).Select(id => db.GetMapSite(shard, id)).Where(s => s != null);
        var buildings = db.ListMapIds("world_map_building", "building_id", shard).Select(id => db.GetMapBuilding(shard, id)).Where(b => b != null);
        var bosses = db.ListMapIds("world_map_boss", "boss_id", shard).Select(id => db.GetMapBoss(shard, id)).Where(b => b != null);
        return new
        {
            shardId = shard,
            castles = castles.Select(c => new
            {
                id = c!.Id, name = c.Name, power = BotPower(c.Power), x = c.X, y = c.Y, tag = c.Tag,
                shieldUntilUtc = c.ShieldUntilUtc ?? "", hitsJson = c.HitsJson, dousedUtc = "", isPlayer = false, avatar = "", realPlayer = false,
                honor = WorldCastleRules.BotHonor(BotPower(c.Power)), cardJson = "",
            }).Concat(db.ListPlayerCastles().Where(p => p.PlayerId != viewerId && p.X >= 0 && p.Y >= 0).Select(p => new   // not on the map until they open it
            {
                id = WorldCastleFightService.PlayerCastlePrefix + p.PlayerId, name = p.Name, power = p.Power, x = p.X, y = p.Y,
                tag = p.Tag, shieldUntilUtc = p.ShieldUntil?.ToString("O") ?? "", hitsJson = p.HitsJson, dousedUtc = p.DousedUtc, isPlayer = false,
                avatar = p.Avatar, realPlayer = true, honor = p.Honor, cardJson = p.CardJson,
            })),
            sites = sites.Select(s => new
            {
                id = s!.Id, kind = (int)s.Kind, name = s.Name, level = s.Level, x = s.X, y = s.Y, look = s.Look,
                spawn = s.Spawn, respawnUntilUtc = s.RespawnUntilUtc ?? "",
            }),
            buildings = buildings.Select(b => new
            {
                id = b!.Id, name = b.Name, size = (int)b.Size, x = b.X, y = b.Y, ownerTag = b.OwnerTag,
                shieldUntilUtc = b.ShieldUntilUtc ?? "", lockUntilUtc = b.LockUntilUtc ?? "", attackerTag = b.AttackerTag,
                playerBeat = b.PlayerBeat,
                defendersJson = JsonSerializer.Serialize(new { defenders = WorldBuildingFightService.DefendersWire(b, viewerId ?? "") }),
            }),
            bosses = bosses.Select(b => new
            {
                id = b!.Id, name = b.Name, level = b.Level, x = b.X, y = b.Y, look = b.Look, spawn = b.Spawn,
                hp = b.Hp, maxHp = b.MaxHp, leaveUntilUtc = b.LeaveUntilUtc ?? "", respawnUntilUtc = b.RespawnUntilUtc ?? "",
            }),
        };
    }

    bool[,] TakenTiles(string shard)
    {
        var taken = new bool[MapSize, MapSize];
        void Mark(int x, int y, int r)
        {
            for (int i = Math.Max(0, x - r); i <= Math.Min(MapSize - 1, x + r); i++)
                for (int j = Math.Max(0, y - r); j <= Math.Min(MapSize - 1, y + r); j++)
                    taken[i, j] = true;
        }
        foreach (var id in db.ListMapIds("world_map_castle", "castle_id", shard)) { var c = db.GetMapCastle(shard, id); if (c != null) Mark(c.X, c.Y, 2); }
        foreach (var id in db.ListMapIds("world_map_site", "site_id", shard)) { var s = db.GetMapSite(shard, id); if (s != null) Mark(s.X, s.Y, 1); }
        foreach (var id in db.ListMapIds("world_map_building", "building_id", shard)) { var b = db.GetMapBuilding(shard, id); if (b != null) Mark(b.X, b.Y, b.Size == MapBuildingSize.Throne ? 4 : 3); }
        foreach (var id in db.ListMapIds("world_map_boss", "boss_id", shard)) { var b = db.GetMapBoss(shard, id); if (b != null) Mark(b.X, b.Y, 1); }
        foreach (var (x, y) in db.ListPlayerCastlePositions()) Mark(x, y, 2);
        foreach (var (x, y) in db.EventSpots()) Mark(x, y, 1);
        return taken;
    }

    static bool Free(bool[,] taken, int x, int y, int r)
    {
        if (x - r < 2 || y - r < 2 || x + r >= MapSize - 2 || y + r >= MapSize - 2) return false;
        for (int i = x - r; i <= x + r; i++)
            for (int j = y - r; j <= y + r; j++)
                if (taken[i, j]) return false;
        return true;
    }

    public sealed record GeneratedMap(List<MapCastleSnap> Castles, List<MapSiteSnap> Sites, List<MapBuildingSnap> Buildings, List<MapBossSnap> Bosses);

    public static GeneratedMap Generate(int seed, List<string> heroIds)
    {
        var rng = new Random(seed);
        var taken = new bool[MapSize, MapSize];
        int c = MapSize / 2;
        var castles = new List<MapCastleSnap>();
        var sites = new List<MapSiteSnap>();
        var buildings = new List<MapBuildingSnap>();
        var bosses = new List<MapBossSnap>();

        void Take(int x, int y, int r)
        {
            for (int i = x - r; i <= x + r; i++)
                for (int j = y - r; j <= y + r; j++)
                    taken[i, j] = true;
        }
        (int x, int y) Spot(int r, Func<(int x, int y)> candidate)
        {
            for (int t = 0; t < 4000; t++)
            {
                var p = candidate();
                if (Free(taken, p.x, p.y, r)) { Take(p.x, p.y, r); return p; }
            }
            throw new InvalidOperationException("World map: no room left");
        }
        (int, int) Anywhere() => (rng.Next(MapSize), rng.Next(MapSize));
        int zs = MapSize / Zones;
        (int, int) InZone(int zone) => (zone % Zones * zs + rng.Next(zs), zone / Zones * zs + rng.Next(zs));
        (int, int) Ring(double radius) =>
            ((int)Math.Round(c + Math.Cos(rng.NextDouble() * 6.283) * radius * (0.9 + 0.2 * rng.NextDouble())),
             (int)Math.Round(c + Math.Sin(rng.NextDouble() * 6.283) * radius * (0.9 + 0.2 * rng.NextDouble())));
        double FromCentre(int x, int y) => Math.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (MapSize * 0.5);

        // Neutral-Buildings: the Throne in the middle, then rings of big, medium and small ones going out
        var gods = Gods.OrderBy(_ => rng.Next()).ToList();
        int n = 0;
        void Building(MapBuildingSize size, string name, (int x, int y) p) =>
            buildings.Add(new MapBuildingSnap { Id = "b" + n++, Size = size, Name = name, X = p.x, Y = p.y });
        Take(c, c, 4);
        Building(MapBuildingSize.Throne, "Throne of Indra", (c, c));
        for (int i = 0; i < BigBuildings; i++) Building(MapBuildingSize.Big, $"Fortress of {gods[i % gods.Count]}", Spot(3, () => Ring(32)));
        for (int i = 0; i < MediumBuildings; i++) Building(MapBuildingSize.Medium, $"Temple of {gods[(i + 4) % gods.Count]}", Spot(2, () => Ring(60)));
        for (int i = 0; i < SmallBuildings; i++) Building(MapBuildingSize.Small, $"Shrine of {gods[(i + 2) % gods.Count]}", Spot(2, () => Ring(88)));

        // bot castles: bot alliances, then loners (real players get theirs from EnsurePlayerCastle)
        const int basePower = 1000; // a rank, 300..2500: each player sees WorldCastleRules.BotPower of it
        var names = new HashSet<string>();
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
            castles.Add(new MapCastleSnap
            {
                Id = "c" + (castles.Count + 1), Name = name, Tag = tag, X = p.x, Y = p.y,
                Power = (int)Math.Round(basePower * (0.3 + 2.2 * Math.Pow(rng.NextDouble(), 1.6))),
            });
        }
        foreach (var tag in BotTags)
            for (int i = 0, count = 12 + rng.Next(7); i < count && castles.Count < BotCastles; i++) Bot(BotName(), tag);
        while (castles.Count < BotCastles) Bot(BotName(), "");

        // beasts and coin points: every level in every zone, then extras anywhere, tougher toward the middle
        int LeanLevel(int x, int y, int max, int spread) => Math.Clamp((int)Math.Round((1 - FromCentre(x, y)) * max) + rng.Next(-spread, spread + 1), 1, max);
        int mi = 0, pi = 0;
        void Beast((int x, int y) p, int level)
        {
            var type = BeastTypes.Beasts[rng.Next(BeastTypes.Beasts.Length)];   // each type keeps one look
            sites.Add(new MapSiteSnap { Id = "m" + mi++, Kind = MapSiteKind.Beast, Name = type.Name, Level = level, X = p.x, Y = p.y, Look = type.Look });
        }
        void Coin((int x, int y) p, int level) =>
            sites.Add(new MapSiteSnap { Id = "p" + pi++, Kind = MapSiteKind.CoinPoint, Name = "Coin Point", Level = level, X = p.x, Y = p.y });
        for (int z = 0; z < Zones * Zones; z++)
        {
            for (int lv = 1; lv <= BeastLevels; lv++) { int zz = z; Beast(Spot(1, () => InZone(zz)), lv); }
            for (int lv = 1; lv <= CoinLevels; lv++) { int zz = z; Coin(Spot(1, () => InZone(zz)), lv); }
        }
        while (mi < Beasts) { var p = Spot(1, Anywhere); Beast(p, LeanLevel(p.x, p.y, BeastLevels, 2)); }
        while (pi < CoinPoints) { var p = Spot(1, Anywhere); Coin(p, LeanLevel(p.x, p.y, CoinLevels, 1)); }
        // Food, Wood and Stone points (after the rest, so the older pieces keep their places for a seed)
        for (int z = 0; z < Zones * Zones; z++)
            foreach (var res in Resources)
                for (int lv = 1; lv <= CoinLevels; lv++)
                {
                    int zz = z;
                    var p = Spot(1, () => InZone(zz));
                    sites.Add(new MapSiteSnap { Id = "p" + pi++, Kind = MapSiteKind.CoinPoint, Name = WorldPveRules.ResourceName(res) + " Point", Level = lv, X = p.x, Y = p.y, Look = res });
                }

        // High Beasts (rally bosses): 6 of each tier, each in a different zone
        int bi = 0;
        for (int tier = 1; tier <= Tiers; tier++)
        foreach (var zone in TierZones(tier, rng))
        {
            int i = bi++;
            var p = Spot(1, () => InZone(zone));
            long hp = WorldRallyRules.Hp(tier);
            bosses.Add(new MapBossSnap
            {
                // the tier's 6 High Beasts: one of each type
                Id = "r" + i, Name = BeastTypes.Bosses[i % BeastTypes.Bosses.Length].Name, Level = tier, X = p.x, Y = p.y,
                Look = BeastTypes.Bosses[i % BeastTypes.Bosses.Length].Look, Hp = hp, MaxHp = hp,
            });
        }
        return new GeneratedMap(castles, sites, buildings, bosses);
    }

    /// <summary>Self-check: a generated map has every piece, inside the map, with no two on the same tile.</summary>
    public static bool SelfCheck()
    {
        var m = Generate(1234, ["Athena", "Rama"]);
        var tiles = m.Castles.Select(c => (c.X, c.Y)).Concat(m.Sites.Select(s => (s.X, s.Y)))
            .Concat(m.Buildings.Select(b => (b.X, b.Y))).Concat(m.Bosses.Select(b => (b.X, b.Y))).ToList();
        var beasts = m.Sites.Where(s => s.Kind == MapSiteKind.Beast).ToList();
        var coins = m.Sites.Where(s => s.Kind == MapSiteKind.CoinPoint).ToList();
        bool everyZone = Enumerable.Range(0, Zones * Zones).All(z =>
            Enumerable.Range(1, BeastLevels).All(lv => beasts.Any(b => b.Level == lv && ZoneOf(b.X, b.Y) == z))
            && Enumerable.Range(1, CoinLevels).All(lv => coins.Any(c => c.Level == lv && ZoneOf(c.X, c.Y) == z)));
        bool tiersSpread = Enumerable.Range(1, Tiers).All(t =>
        {
            var zones = m.Bosses.Where(b => b.Level == t).Select(b => ZoneOf(b.X, b.Y)).ToList();
            return zones.Count == Bosses / Tiers && zones.Distinct().Count() == zones.Count;
        });
        return m.Castles.Count == BotCastles && beasts.Count == Beasts && coins.Count == CoinPoints + ResourcePoints && m.Buildings.Count == Buildings
            && m.Bosses.Count == Bosses && everyZone && tiersSpread && tiles.Distinct().Count() == tiles.Count
            && tiles.All(t => t.X >= 0 && t.Y >= 0 && t.X < MapSize && t.Y < MapSize);
    }
}

sealed class CastleProfileBody
{
    public string? name { get; set; }
    public string? avatar { get; set; }
    public string? tag { get; set; }
    public int power { get; set; }
    public List<SquadHeroLoadout>? defence { get; set; }
    public JsonElement? card { get; set; }
}
