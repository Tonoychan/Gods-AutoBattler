using System.Globalization;
using System.Text.Json;
using BattleSim;

sealed class WorldRallyFightService
{
    readonly GameDatabase db;
    readonly HeroCombatCatalog catalog;
    readonly ILogger<WorldRallyFightService> log;
    readonly WorldMapService map;

    public WorldRallyFightService(GameDatabase db, HeroCombatData heroData, ILogger<WorldRallyFightService> log, WorldMapService map)
    {
        this.db = db;
        this.map = map;
        catalog = heroData.Catalog;
        this.log = log;
    }

    public static bool IsRallyBossTarget(string targetId) =>
        !string.IsNullOrWhiteSpace(targetId)
        && targetId.StartsWith("r", StringComparison.OrdinalIgnoreCase);

    public WorldRallyFightDto? TryResolveOnArrive(string playerId, WorldMarchRow march, MarchMeta? meta)
    {
        if (!march.Rally || !IsRallyBossTarget(march.TargetId)) return null;

        var rep = new WorldRallyFightDto { marchId = march.Id, targetId = march.TargetId, resolvedOnServer = true };
        string shard = GameDatabase.DefaultShardId;
        var boss = db.GetMapBoss(shard, march.TargetId);
        if (boss == null)
        {
            rep.noFight = true;
            rep.title = "Rally";
            rep.lines.Add("Boss not on server. Sync the world map, then rally again.");
            return rep;
        }

        if (boss.X != march.ToX || boss.Y != march.ToY)
        {
            rep.noFight = true;
            rep.title = $"Rally · T{boss.Level} {boss.Name}";
            rep.lines.Add("It moved away. Your rally is coming back.");
            return rep;
        }

        string allianceTag = meta?.AllianceTag?.Trim() ?? "";
        if (string.IsNullOrEmpty(allianceTag))
        {
            rep.noFight = true;
            rep.title = $"Rally · T{boss.Level} {boss.Name}";
            rep.lines.Add("Join an alliance to start rallies. Your rally is coming back.");
            return rep;
        }

        if (boss.Hp <= 0 && !string.IsNullOrEmpty(boss.RespawnUntilUtc) && !boss.Gone(march.ArriveUtc))
        {
            boss.Hp = boss.MaxHp; // respawn timer over: a fresh boss
            boss.RespawnUntilUtc = null;
        }
        if (boss.Gone(march.ArriveUtc) || boss.Hp <= 0)
        {
            rep.noFight = true;
            rep.title = $"Rally · T{boss.Level} {boss.Name}";
            rep.lines.Add("Someone killed it first. Your rally is coming back.");
            return rep;
        }

        var heroes = JsonSerializer.Deserialize<List<string>>(march.HeroesJson) ?? [];
        if (heroes.Count == 0)
        {
            rep.noFight = true;
            rep.title = $"Rally · T{boss.Level} {boss.Name}";
            rep.lines.Add("Your squad's heroes are gone.");
            return rep;
        }

        var fighters = new List<RallyFighter>
        {
            new("Your squad", meta?.SquadPower ?? 0, true, heroes),
        };
        foreach (var j in JoinedBySetOff(march))
            fighters.Add(new RallyFighter(j.name ?? "Ally", Math.Max(0, j.power), false, j.heroes ?? []));
        fighters = fighters.OrderByDescending(f => f.Power).ToList();

        int seed = unchecked((int)(march.ArriveUtc.Ticks ^ (march.ArriveUtc.Ticks >> 32)) ^ boss.Id.GetHashCode());
        long hp = boss.Hp;
        List<string> fallen = [];   // the player's heroes that died: only they go down
        foreach (var f in fighters)
        {
            var defenders = ServerRallyBossBuilder.BossTeam(catalog, boss, hp);
            if (defenders.Count == 0) break;

            List<FightUnit> attackers = f.IsPlayer
                ? WorldMarchFightTeams.BuildAttackers(db, catalog, playerId, f.HeroIds, meta?.SquadLoadout)
                : BotTeamGenerator.TeamOfPower(catalog, $"{boss.Id}:{f.Name}:{seed}", Math.Max(100, f.Power), heroes: f.HeroIds);

            if (attackers.Count == 0) continue;

            var sim = QuickBattleSim.RunMelee(attackers, defenders, new MeleeSimRequest { Seed = seed++, MaxRounds = 30 });
            if (f.IsPlayer) fallen = sim.LeftFallen;
            long left = Math.Min(hp, sim.Record!.rightHp[0]);   // the beast's own: its villains don't count
            rep.damageLines.Add($"{f.Name}: {hp - left:N0} damage");
            rep.squads.Add(new RallySquadDto
            {
                name = f.Name, me = f.IsPlayer, power = f.Power, damage = hp - left,
                replayId = db.SaveReplay(playerId, sim.Record!, $"T{boss.Level} {boss.Name}", f.IsPlayer ? db.PlayerName(playerId) : f.Name, boss.Name),
            });
            hp = left;
            if (hp <= 0) break;
        }

        Activity.Report(db, playerId, Activity.RallyJoin);
        boss.Hp = hp;
        rep.bossHp = hp;
        rep.bossMaxHp = boss.MaxHp;
        rep.won = hp <= 0;
        string bossName = $"T{boss.Level} {boss.Name}";
        rep.title = (rep.won ? "Rally won · " : "Rally failed · ") + bossName;

        rep.xpPerHero = (int)MathF.Round(boss.Level * WorldRallyRules.XpPerTier * (rep.won ? 1f : WorldCastleRules.LossXp));
        foreach (var h in heroes)
            db.AddXp(playerId, h, rep.xpPerHero);
        rep.lines.Add($"+{rep.xpPerHero} XP to each hero");

        if (rep.won)
        {
            Activity.ReportWin(db, playerId, Activity.RallyWin, rep.lines, bossName);
            boss.Spawn++;
            boss.RespawnUntilUtc = march.ArriveUtc.AddMinutes(WorldRallyRules.RespawnMinutes).ToString("O");
            boss.Hp = 0;
            // it comes back somewhere else (hidden until then, so it can move now)
            // ...in its own zone, so each tier stays spread over the map
            if (map.FreeSpot(shard, new Random(seed ^ boss.Spawn), WorldMapService.ZoneOf(boss.X, boss.Y)) is { } spot) { boss.X = spot.x; boss.Y = spot.y; }
            rep.respawnUntilUtc = boss.RespawnUntilUtc;
            var type = BeastTypes.BossOf(boss.Name);   // double coins, gems or hero shards
            rep.coins = boss.Level * WorldRallyRules.CoinsPerTier * type.CoinFactor;
            rep.gems = boss.Level * WorldRallyRules.GemsPerTier * type.GemFactor;
            rep.shardCount = boss.Level * WorldRallyRules.ShardsPerTier * type.ShardFactor;
            rep.shardHeroId = heroes[new Random(seed).Next(heroes.Count)];
            if (db.Grant(playerId, "coins", rep.coins) == null)
                log.LogWarning("Rally coin grant failed for {Player}", playerId);
            db.Grant(playerId, "gems", rep.gems);
            db.GrantShards(playerId, rep.shardHeroId, rep.shardCount);
            rep.rewards.Add(new RewardLineDto { kind = "coins", amount = rep.coins });
            rep.rewards.Add(new RewardLineDto { kind = "gems", amount = rep.gems });
            rep.rewards.Add(new RewardLineDto { kind = "hero_shards", amount = rep.shardCount, heroId = rep.shardHeroId });
            rep.lines.Add("Every squad in the rally gets the same rewards.");
        }
        else
        {
            rep.downHeroes = fallen;
            rep.lines.Add($"{boss.Hp:N0} HP left: it stays hurt until someone finishes it.");
            rep.lines.Add(fallen.Count == 0 ? "None of your heroes fell: they are ready again."
                : $"{fallen.Count} of your heroes fell and {(fallen.Count == 1 ? "is" : "are")} down for {WorldRallyRules.DownMinutes} min.");
        }

        db.SaveMapBoss(boss, shard);
        log.LogInformation("Rally {Boss}: {Outcome} hp={Hp}", boss.Id, rep.won ? "kill" : "chip", boss.Hp);
        return rep;
    }

    readonly record struct RallyFighter(string Name, int Power, bool IsPlayer, List<string> HeroIds);

    /// <summary>Joiners who were in before the rally set off, the first ones up to the limit.</summary>
    static IEnumerable<RallyMemberSnap> JoinedBySetOff(WorldMarchRow march) =>
        ParseJoined(march.JoinedJson).Where(j => !string.IsNullOrEmpty(j.joinAtUtc)
            && DateTime.Parse(j.joinAtUtc, null, DateTimeStyles.RoundtripKind).ToUniversalTime() <= march.StartUtc)
            .OrderBy(j => DateTime.Parse(j.joinAtUtc, null, DateTimeStyles.RoundtripKind)).Take(WorldRallyRules.MaxSquads - 1);

    /// <summary>A rally needs more than one squad: one nobody joined by set-off doesn't go. Returns its report, or null if it goes.</summary>
    public WorldRallyFightDto? CancelIfAlone(WorldMarchRow march, DateTime now)
    {
        if (!march.Rally || march.Fought || march.StartUtc > now || JoinedBySetOff(march).Any()) return null;
        var boss = db.GetMapBoss(GameDatabase.DefaultShardId, march.TargetId);
        var rep = new WorldRallyFightDto
        {
            marchId = march.Id, targetId = march.TargetId, resolvedOnServer = true, noFight = true,
            title = "Rally cancelled · " + (boss != null ? $"T{boss.Level} {boss.Name}" : "boss"),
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