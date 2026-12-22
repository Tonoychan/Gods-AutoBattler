using System.Globalization;
using System.Text.Json;
using BattleSim;

sealed class WorldRallyFightService
{
    readonly GameDatabase db;
    readonly HeroCombatCatalog catalog;
    readonly ILogger<WorldRallyFightService> log;
    readonly WorldMapService map;
    readonly AsuraInvasion invasion;

    public WorldRallyFightService(GameDatabase db, HeroCombatData heroData, ILogger<WorldRallyFightService> log, WorldMapService map, AsuraInvasion invasion)
    {
        this.invasion = invasion;
        this.db = db;
        this.map = map;
        catalog = heroData.Catalog;
        this.log = log;
    }

    public static bool IsRallyBossTarget(string targetId) =>
        !string.IsNullOrWhiteSpace(targetId)
        && targetId.StartsWith("r", StringComparison.OrdinalIgnoreCase);

    /// <summary>Joining, leaving, calling off and fighting a rally happen one at a time.</summary>
    public static readonly object Gate = new();

    /// <summary>One squad of a rally: a player's (Row) or, in Development, a bot's.</summary>
    sealed record Fighter(string Name, int Power, List<string> Heroes, WorldMarchRow? Row, MarchMeta? Meta);

    /// <summary>
    /// What the rally brought this player. The first of its players to ask has it fought; everybody else's part is kept with
    /// their march until they ask, so nobody waits for the leader to be online. Rewards and fallen heroes count at once for all.
    /// </summary>
    public WorldRallyFightDto? TryResolveOnArrive(string playerId, WorldMarchRow march, MarchMeta? meta)
    {
        if (!march.Rally || !(IsRallyBossTarget(march.TargetId) || AsuraInvasion.IsCamp(march.TargetId))) return null;
        lock (Gate)
        {
            string leaderId = march.RallyOf.Length > 0 ? march.RallyOf : march.Id;
            var rows = db.ListRally(leaderId);
            if (rows.Find(r => r.Id == march.Id) is not { } mine) return null;
            if (mine.ResultJson.Length > 0) return JsonSerializer.Deserialize<WorldRallyFightDto>(mine.ResultJson);
            var leader = rows.Find(r => r.Id == leaderId);
            var results = leader == null ? new() { [mine.Id] = NoFight(mine, "Rally", "The rally was called off. Your squad is coming back.") } : Fight(leader, rows);
            foreach (var r in rows)
            {
                if (!results.TryGetValue(r.Id, out var rep)) continue;
                // home on its own way: the same time out and back, or the map takes the difference for a stay
                var home = db.GetWorldCastle(r.PlayerId);
                db.SetRallyResult(r.Id, JsonSerializer.Serialize(rep), home?.X ?? r.FromX, home?.Y ?? r.FromY, r.RallyOf.Length > 0 ? r.ArriveUtc - (r.BackUtc - r.ArriveUtc) : r.StartUtc);
            }
            return results.GetValueOrDefault(mine.Id);
        }
    }

    static WorldRallyFightDto NoFight(WorldMarchRow r, string title, string why) =>
        new() { marchId = r.Id, targetId = r.TargetId, resolvedOnServer = true, noFight = true, title = title, lines = { why } };

    /// <summary>The squads fight the boss one after another, the strongest first, its HP carrying over. A report for each player's march.</summary>
    Dictionary<string, WorldRallyFightDto> Fight(WorldMarchRow leader, List<WorldMarchRow> rows)
    {
        string shard = GameDatabase.DefaultShardId;
        var camp = AsuraInvasion.IsCamp(leader.TargetId) ? db.Camp(leader.TargetId) : null;
        // a big demon camp or the Demon Lord fights like a High Beast: its leader's HP carries over
        var boss = camp == null ? db.GetMapBoss(shard, leader.TargetId) : new MapBossRow(camp.Id, camp.Name, camp.Level, camp.X, camp.Y, camp.Heroes[0], 0, camp.Hp, camp.MaxHp, null, null);
        Dictionary<string, WorldRallyFightDto> Nobody(string title, string why) => rows.ToDictionary(r => r.Id, r => NoFight(r, title, why));
        if (boss == null && AsuraInvasion.IsCamp(leader.TargetId)) return Nobody("Rally", "The invasion is over. Your rally is coming back.");
        if (boss == null) return Nobody("Rally", "Boss not on server. Sync the world map, then rally again.");
        string bossName = Label(boss, camp);
        if (boss.X != leader.ToX || boss.Y != leader.ToY) return Nobody($"Rally · {bossName}", "It moved away. Your rally is coming back.");
        if (string.IsNullOrWhiteSpace(Meta(leader).AllianceTag)) return Nobody($"Rally · {bossName}", "Join an alliance to start rallies. Your rally is coming back.");
        if (boss.Hp <= 0 && !string.IsNullOrEmpty(boss.RespawnUntilUtc) && !boss.Gone(leader.ArriveUtc))
        {
            boss.Hp = boss.MaxHp; // respawn timer over: a fresh boss
            boss.RespawnUntilUtc = null;
        }
        if (boss.Gone(leader.ArriveUtc) || boss.Hp <= 0) return Nobody($"Rally · {bossName}", "Someone killed it first. Your rally is coming back.");

        var fighters = rows.Select(r => new Fighter(db.PlayerName(r.PlayerId), Meta(r).SquadPower, Heroes(r), r, Meta(r)))
            .Concat(BotsOf(leader, rows.Count).Select(j => new Fighter(j.name ?? "Ally", Math.Max(0, j.power), j.heroes ?? [], null, null)))
            .OrderByDescending(f => f.Power).ToList();
        int seed = unchecked((int)(leader.ArriveUtc.Ticks ^ (leader.ArriveUtc.Ticks >> 32)) ^ boss.Id.GetHashCode()), fightSeed = seed;
        long hp = boss.Hp;
        var fallen = new Dictionary<string, List<string>>();   // by march: only the heroes that died go down
        var fought = new List<(Fighter f, long damage, string replayId)>();
        foreach (var f in fighters)
        {
            var defenders = camp != null ? invasion.Team(camp, hp) : ServerRallyBossBuilder.BossTeam(catalog, boss, hp);
            if (defenders.Count == 0) break;
            var attackers = f.Row != null
                ? WorldMarchFightTeams.BuildAttackers(db, catalog, f.Row.PlayerId, f.Heroes, f.Meta!.SquadLoadout)
                : BotTeamGenerator.TeamOfPower(catalog, $"{boss.Id}:{f.Name}:{fightSeed}", Math.Max(100, f.Power), heroes: f.Heroes);
            if (attackers.Count == 0) continue;
            var sim = QuickBattleSim.RunMelee(attackers, defenders, new MeleeSimRequest { Seed = fightSeed++, MaxRounds = 30 });
            if (f.Row != null) fallen[f.Row.Id] = sim.LeftFallen;
            long left = Math.Min(hp, sim.Record!.rightHp[0]);   // the beast's own: its villains don't count
            fought.Add((f, hp - left, db.SaveReplay(f.Row?.PlayerId ?? leader.PlayerId, sim.Record!, bossName, f.Name, boss.Name)));
            hp = left;
            if (hp <= 0) break;
        }

        boss.Hp = hp;
        bool won = hp <= 0;
        int points = 0;
        if (camp != null)
        {
            db.SetCampHp(camp.Id, hp);
            if (won) points = invasion.Cleared(camp, rows.Select(r => r.PlayerId).ToList());
        }
        else if (won)
        {
            boss.Spawn++;
            boss.RespawnUntilUtc = leader.ArriveUtc.AddMinutes(WorldRallyRules.RespawnMinutes).ToString("O");
            boss.Hp = 0;
            // it comes back somewhere else (hidden until then, so it can move now)
            // ...in its own zone, so each tier stays spread over the map
            if (map.FreeSpot(shard, new Random(seed ^ boss.Spawn), WorldMapService.ZoneOf(boss.X, boss.Y)) is { } spot) { boss.X = spot.x; boss.Y = spot.y; }
        }
        if (camp == null) db.SaveMapBoss(boss, shard);
        log.LogInformation("Rally {Boss}: {Outcome} hp={Hp}, {Players} players of {Squads} squads", boss.Id, won ? "kill" : "chip", boss.Hp, rows.Count, fighters.Count);

        return rows.ToDictionary(r => r.Id, r =>
        {
            var rep = new WorldRallyFightDto
            {
                marchId = r.Id, targetId = r.TargetId, resolvedOnServer = true, won = won, title = (won ? "Rally won · " : "Rally failed · ") + bossName,
                bossHp = hp, bossMaxHp = boss.MaxHp, respawnUntilUtc = won ? boss.RespawnUntilUtc ?? "" : "",
                damageLines = fought.Select(x => $"{(x.f.Row == r ? "Your squad" : x.f.Name)}: {x.damage:N0} damage").ToList(),
                squads = fought.Select(x => new RallySquadDto { name = x.f.Row == r ? "Your squad" : x.f.Name, me = x.f.Row == r, power = x.f.Power, damage = x.damage, replayId = x.replayId }).ToList(),
            };
            Pay(rep, r.PlayerId, Heroes(r), boss, bossName, fallen.GetValueOrDefault(r.Id) ?? [], seed, camp, points);
            return rep;
        });
    }

    /// <summary>One player's part: XP, the kill's rewards (the same for every squad), or their fallen heroes down.</summary>
    void Pay(WorldRallyFightDto rep, string playerId, List<string> heroes, MapBossRow boss, string bossName, List<string> fallen, int seed, InvasionCamp? camp, int points)
    {
        if (camp == null) Activity.Report(db, playerId, Activity.RallyJoin);
        rep.xpPerHero = (int)MathF.Round(boss.Level * (camp != null ? WorldPveRules.BeastXpPerLevel : WorldRallyRules.XpPerTier) * (rep.won ? 1f : WorldCastleRules.LossXp));
        foreach (var h in heroes)
            db.AddXp(playerId, h, rep.xpPerHero);
        rep.lines.Add($"+{rep.xpPerHero} XP to each hero");
        if (!rep.won)
        {
            rep.downHeroes = fallen;
            if (fallen.Count > 0) db.SetHeroesDown(playerId, fallen, DateTime.UtcNow.AddMinutes(WorldRallyRules.DownMinutes));
            rep.lines.Add($"{boss.Hp:N0} HP left: it stays hurt until someone finishes it.");
            rep.lines.Add(fallen.Count == 0 ? "None of your heroes fell: they are ready again."
                : $"{fallen.Count} of your heroes fell and {(fallen.Count == 1 ? "is" : "are")} down for {WorldRallyRules.DownMinutes} min.");
            return;
        }
        if (camp != null)
        {
            if (points > 0) rep.lines.Add($"+{points} invasion points for every player in the rally, and for the alliance");
            return;
        }
        Activity.ReportWin(db, playerId, Activity.RallyWin, rep.lines, bossName);
        var type = BeastTypes.BossOf(boss.Name);   // double coins, gems or hero shards
        rep.coins = boss.Level * WorldRallyRules.CoinsPerTier * type.CoinFactor;
        rep.gems = boss.Level * WorldRallyRules.GemsPerTier * type.GemFactor;
        if (db.Grant(playerId, "coins", rep.coins) == null)
            log.LogWarning("Rally coin grant failed for {Player}", playerId);
        db.Grant(playerId, "gems", rep.gems);
        rep.rewards.Add(new RewardLineDto { kind = "coins", amount = rep.coins });
        rep.rewards.Add(new RewardLineDto { kind = "gems", amount = rep.gems });
        if (heroes.Count > 0)
        {
            rep.shardCount = boss.Level * WorldRallyRules.ShardsPerTier * type.ShardFactor;
            rep.shardHeroId = heroes[new Random(seed).Next(heroes.Count)];
            db.GrantShards(playerId, rep.shardHeroId, rep.shardCount);
            rep.rewards.Add(new RewardLineDto { kind = "hero_shards", amount = rep.shardCount, heroId = rep.shardHeroId });
        }
        rep.lines.Add("Every squad in the rally gets the same rewards.");
    }

    static string Label(MapBossRow boss, InvasionCamp? camp) => camp == null ? $"T{boss.Level} {boss.Name}" : camp.Kind == CampKind.Lord ? camp.Name : $"Lv {camp.Level} {camp.Name}";

    /// <summary>What a rally goes to: a High Beast or a demon camp.</summary>
    public string NameOf(string targetId) => AsuraInvasion.IsCamp(targetId) ? db.Camp(targetId) is { } c ? c.Kind == CampKind.Lord ? c.Name : $"Lv {c.Level} {c.Name}" : "demon camp"
        : db.GetMapBoss(GameDatabase.DefaultShardId, targetId) is { } b ? $"T{b.Level} {b.Name}" : "boss";

    static MarchMeta Meta(WorldMarchRow r) => JsonSerializer.Deserialize<MarchMeta>(r.MetaJson) ?? new MarchMeta();
    static List<string> Heroes(WorldMarchRow r) => JsonSerializer.Deserialize<List<string>>(r.HeroesJson) ?? [];

    /// <summary>The bots in a rally of that many players: only in Development, and only in the places left.</summary>
    static IEnumerable<RallyMemberSnap> BotsOf(WorldMarchRow leader, int players, bool all = false) =>
        !WorldRallyRules.Bots ? [] : ParseJoined(leader.JoinedJson).Where(j => !string.IsNullOrEmpty(j.joinAtUtc)
            && (all || DateTime.Parse(j.joinAtUtc, null, DateTimeStyles.RoundtripKind).ToUniversalTime() <= leader.StartUtc))
            .OrderBy(j => DateTime.Parse(j.joinAtUtc, null, DateTimeStyles.RoundtripKind)).Take(Math.Max(0, WorldRallyRules.MaxSquads - players));

    /// <summary>The rally's other squads as the game draws them: { members: [...] }.</summary>
    public string OthersJson(WorldMarchRow mine)
    {
        var rows = db.ListRally(mine.RallyOf.Length > 0 ? mine.RallyOf : mine.Id);
        if (rows.Find(r => r.RallyOf.Length == 0) is not { } leader) return "";
        var players = rows.Where(r => r.Id != mine.Id).Select(r =>
        {
            var home = db.GetWorldCastle(r.PlayerId);
            var at = r == leader ? leader.StartUtc.AddSeconds(-WorldRallyRules.GatherSeconds) : Meta(r).JoinedAt;
            return new RallyMemberSnap { name = db.PlayerName(r.PlayerId), power = Meta(r).SquadPower, joinAtUtc = at.ToString("O"), x = home?.X ?? 0, y = home?.Y ?? 0, heroes = Heroes(r) };
        });
        return JsonSerializer.Serialize(new RallyJoinedRoot { members = players.Concat(BotsOf(leader, rows.Count, true).Select(j => { j.bot = true; return j; })).ToList() });
    }

    /// <summary>A rally needs more than one squad: one nobody joined by set-off doesn't go. Returns its report, or null if it goes.</summary>
    public WorldRallyFightDto? CancelIfAlone(WorldMarchRow march, DateTime now)
    {
        if (!march.Rally || march.RallyOf.Length > 0 || march.Fought || march.StartUtc > now || march.ResultJson.Length > 0) return null;
        if (db.ListRally(march.Id).Count > 1 || BotsOf(march, 1).Any()) return null;
        var rep = new WorldRallyFightDto
        {
            marchId = march.Id, targetId = march.TargetId, resolvedOnServer = true, noFight = true,
            title = "Rally cancelled · " + NameOf(march.TargetId),
        };
        rep.lines.Add("Nobody joined before it set off. Your squad stayed home.");
        return rep;
    }

    static List<RallyMemberSnap> ParseJoined(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "[]") return [];
        try
        {
            var root = JsonSerializer.Deserialize<RallyJoinedRoot>(json);
            if (root?.members != null && root.members.Count > 0) return root.members;
            return JsonSerializer.Deserialize<List<RallyMemberSnap>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    sealed class RallyJoinedRoot
    {
        public List<RallyMemberSnap> members { get; set; } = [];
    }
}

sealed class RallyMemberSnap
{
    public string name { get; set; } = "";
    public int power { get; set; }
    public string joinAtUtc { get; set; } = "";
    public bool bot { get; set; }
    /// <summary>Their castle.</summary>
    public int x { get; set; }
    public int y { get; set; }
    public List<string>? heroes { get; set; }
}

sealed class RallySquadDto
{
    public string name { get; set; } = "";
    public bool me { get; set; }
    public int power { get; set; }
    public long damage { get; set; }
    /// <summary>This squad's fight, to watch again.</summary>
    public string replayId { get; set; } = "";
}

sealed class WorldRallyFightDto
{
    public string marchId { get; set; } = "";
    public string targetId { get; set; } = "";
    public bool resolvedOnServer { get; set; }
    public bool noFight { get; set; }
    public bool won { get; set; }
    public string title { get; set; } = "";
    public List<string> lines { get; set; } = [];
    public List<string> damageLines { get; set; } = [];
    /// <summary>The squads in fighting order; the ones after a kill didn't have to fight.</summary>
    public List<RallySquadDto> squads { get; set; } = [];
    public long bossHp { get; set; }
    public long bossMaxHp { get; set; }
    public string respawnUntilUtc { get; set; } = "";
    public int coins { get; set; }
    public int gems { get; set; }
    public int shardCount { get; set; }
    public string shardHeroId { get; set; } = "";
    public int xpPerHero { get; set; }
    public List<string> downHeroes { get; set; } = [];
    public List<RewardLineDto> rewards { get; set; } = [];
}