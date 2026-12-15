using System.Text.Json;

/// <summary>
/// The server owns each shard's map: it generates it once (bot castles, Neutral-Buildings, beasts, coin points,
/// rally bosses), places every real player's castle on a free tile, and serves the whole map to clients.
/// Port of Unity's LocalWorldService.Generate + EnsureBosses (keep the numbers in step with WorldService.cs).
/// </summary>
sealed class WorldMapService
{
    public const int MapSize = 120, BotCastles = 99, Beasts = 90, CoinPoints = 40, Bosses = 6;

    static readonly string[] Gods = { "Surya", "Chandra", "Vayu", "Agni", "Varuna", "Kubera", "Yama", "Indra", "Ganga", "Lakshmi", "Saraswati", "Kartik" };
    static readonly string[] BeastNames = { "Rakshasa", "Asura", "Naga", "Vetala", "Pishacha", "Danava" };
    static readonly string[] BossNames = { "Mahishasura", "Ravana", "Hiranyakashipu", "Kumbhakarna", "Tarakasura" };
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
            if (db.ListMapIds("world_map_castle", "castle_id", shard).Count > 0) return;
            var m = Generate(Random.Shared.Next(), heroes.Catalog.ListHeroIds().ToList());
            db.UpsertMapCastles(shard, m.Castles);
            db.UpsertMapSites(shard, m.Sites);
            db.UpsertMapBuildings(shard, m.Buildings);
            db.UpsertMapBosses(shard, m.Bosses);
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
        (string kind, int price) = item.Honor > 0 ? ("honor", item.Honor) : ("gems", item.Gems);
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
    public (int x, int y)? FreeSpot(string shard, Random rng)
    {
        for (int t = 0; t < 200; t++)
        {
            int x = 3 + rng.Next(MapSize - 6), y = 3 + rng.Next(MapSize - 6);
            if (CanPlace(shard, x, y, (-1, -1)) == null) return (x, y);
        }
        return null;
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
        return null;
    }

    /// <summary>Everything on the shard, shaped like the client's map wire types.</summary>
    /// <summary>Saves how the player's castle looks to others and its defence lineup (owned heroes and skills only).</summary>
    public string? SaveProfile(string playerId, CastleProfileBody body)
    {
        var name = (body.name ?? "").Trim();
        if (name.Length == 0 || name.Length > 24) return "bad_name";
        var bad = CleanLineup(db, playerId, body.defence, out var defence);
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
    public static string? CleanLineup(GameDatabase db, string playerId, List<SquadHeroLoadout>? input, out List<SquadHeroLoadout> clean)
    {
        clean = (input ?? []).Where(d => !string.IsNullOrWhiteSpace(d.Hero))
            .GroupBy(d => d.Hero.Trim(), StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        if (clean.Count > WorldMarchRules.SquadSize) return "squad_too_big";
        if (db.PlayerHeroesSeededPublic(playerId) && clean.Any(d => !db.OwnsHero(playerId, d.Hero.Trim()))) return "hero_not_owned";
        // a skill the server says isn't owned leaves its slot empty: refusing the whole lineup would hide the castle
        if (db.GetSkills(playerId) != null)
            foreach (var d in clean)
                d.Equipped = (d.Equipped ?? []).Select(sk => string.IsNullOrWhiteSpace(sk) || db.OwnsSkill(playerId, sk!) ? sk : null).ToArray();
        return null;
    }

    public object Map(string shard, string? viewerId = null)
    {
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
                id = c!.Id, name = c.Name, power = c.Power, x = c.X, y = c.Y, tag = c.Tag,
                shieldUntilUtc = c.ShieldUntilUtc ?? "", hitsJson = c.HitsJson, isPlayer = false, avatar = "", realPlayer = false,
                honor = WorldCastleRules.BotHonor(c.Power), cardJson = "",
            }).Concat(db.ListPlayerCastles().Where(p => p.PlayerId != viewerId && p.X >= 0 && p.Y >= 0).Select(p => new   // not on the map until they open it
            {
                id = WorldCastleFightService.PlayerCastlePrefix + p.PlayerId, name = p.Name, power = p.Power, x = p.X, y = p.Y,
                tag = p.Tag, shieldUntilUtc = p.ShieldUntil?.ToString("O") ?? "", hitsJson = p.HitsJson, isPlayer = false,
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
        (int, int) Ring(double radius) =>
            ((int)Math.Round(c + Math.Cos(rng.NextDouble() * 6.283) * radius * (0.9 + 0.2 * rng.NextDouble())),
             (int)Math.Round(c + Math.Sin(rng.NextDouble() * 6.283) * radius * (0.9 + 0.2 * rng.NextDouble())));
        double FromCentre(int x, int y) => Math.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (MapSize * 0.5);
        string RandomHero() => heroIds.Count > 0 ? heroIds[rng.Next(heroIds.Count)] : "";

        // Neutral-Buildings: the Throne in the middle, then rings of big, medium and small ones going out
        var gods = Gods.OrderBy(_ => rng.Next()).ToList();
        int n = 0;
        void Building(MapBuildingSize size, string name, (int x, int y) p) =>
            buildings.Add(new MapBuildingSnap { Id = "b" + n++, Size = size, Name = name, X = p.x, Y = p.y });
        Take(c, c, 4);
        Building(MapBuildingSize.Throne, "Throne of Indra", (c, c));
        for (int i = 0; i < 4; i++) Building(MapBuildingSize.Big, $"Fortress of {gods[i % gods.Count]}", Spot(3, () => Ring(16)));
        for (int i = 0; i < 6; i++) Building(MapBuildingSize.Medium, $"Temple of {gods[(i + 4) % gods.Count]}", Spot(2, () => Ring(30)));
        for (int i = 0; i < 10; i++) Building(MapBuildingSize.Small, $"Shrine of {gods[(i + 2) % gods.Count]}", Spot(2, () => Ring(44)));

        // bot castles: bot alliances, then loners (real players get theirs from EnsurePlayerCastle)
        const int basePower = 1000; // shortcut: bots scale from a fixed base, not each player's power; tune with the blueprint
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

        // beasts: tougher towards the middle; coin points anywhere
        for (int i = 0; i < Beasts; i++)
        {
            var p = Spot(1, Anywhere);
            int level = Math.Clamp((int)Math.Round((1 - FromCentre(p.x, p.y)) * 30) + rng.Next(-2, 3), 1, 30);
            sites.Add(new MapSiteSnap { Id = "m" + i, Kind = MapSiteKind.Beast, Name = BeastNames[rng.Next(BeastNames.Length)], Level = level, X = p.x, Y = p.y, Look = RandomHero() });
        }
        for (int i = 0; i < CoinPoints; i++)
        {
            var p = Spot(1, Anywhere);
            sites.Add(new MapSiteSnap { Id = "p" + i, Kind = MapSiteKind.CoinPoint, Name = "Coin Point", Level = 1 + rng.Next(10), X = p.x, Y = p.y });
        }

        // rally bosses: tier 1-5, tougher towards the middle
        for (int i = 0; i < Bosses; i++)
        {
            var p = Spot(1, Anywhere);
            int tier = Math.Clamp(1 + (int)((1 - FromCentre(p.x, p.y)) * 5), 1, 5);
            long hp = WorldRallyRules.Hp(tier);
            bosses.Add(new MapBossSnap
            {
                Id = "r" + i, Name = BossNames[(tier - 1) % BossNames.Length], Level = tier, X = p.x, Y = p.y,
                Look = RandomHero(), Hp = hp, MaxHp = hp,
            });
        }
        return new GeneratedMap(castles, sites, buildings, bosses);
    }

    /// <summary>Self-check: a generated map has every piece, inside the map, with no two on the same tile.</summary>
    public static bool SelfCheck()
    {
        var m = Generate(1234, ["Agni", "Rama"]);
        var tiles = m.Castles.Select(c => (c.X, c.Y)).Concat(m.Sites.Select(s => (s.X, s.Y)))
            .Concat(m.Buildings.Select(b => (b.X, b.Y))).Concat(m.Bosses.Select(b => (b.X, b.Y))).ToList();
        return m.Castles.Count == BotCastles && m.Sites.Count == Beasts + CoinPoints && m.Buildings.Count == 21
            && m.Bosses.Count == Bosses && tiles.Distinct().Count() == tiles.Count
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
