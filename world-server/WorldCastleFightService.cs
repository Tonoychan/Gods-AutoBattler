using System.Text.Json;
using BattleSim;

sealed class WorldCastleFightService
{
    static int Power(IEnumerable<FightUnit> team) => team.Sum(u => WorldCastleRules.UnitPower(u.Stats, u.MaxHp));

    readonly GameDatabase db;
    readonly HeroCombatCatalog catalog;
    readonly ILogger<WorldCastleFightService> log;

    readonly Func<WorldMapService> map;

    public WorldCastleFightService(GameDatabase db, HeroCombatData heroData, ILogger<WorldCastleFightService> log, IServiceProvider services)
    {
        this.db = db;
        map = () => services.GetRequiredService<WorldMapService>();
        catalog = heroData.Catalog;
        this.log = log;
    }

    public static bool IsBotCastleTarget(string targetId) =>
        !string.IsNullOrWhiteSpace(targetId)
        && targetId.StartsWith("c", StringComparison.OrdinalIgnoreCase);

    public const string PlayerCastlePrefix = "u:";

    public WorldCastleFightDto? TryResolveOnArrive(string playerId, WorldMarchRow march, MarchMeta? meta)
    {
        if (march.TargetId.StartsWith(PlayerCastlePrefix, StringComparison.Ordinal))
            return ResolvePlayerCastle(playerId, march, meta);
        if (!IsBotCastleTarget(march.TargetId)) return null;

        var rep = new WorldCastleFightDto { marchId = march.Id, targetId = march.TargetId, resolvedOnServer = true };
        var castle = db.GetMapCastle(GameDatabase.DefaultShardId, march.TargetId);
        if (castle == null)
        {
            rep.noFight = true;
            rep.title = "Castle not on server";
            rep.lines.Add("Sync the world map, then march again.");
            return rep;
        }

        if (castle.X != march.ToX || castle.Y != march.ToY)
        {
            rep.noFight = true;
            rep.title = $"{castle.Name} moved away";
            rep.lines.Add("Your squad is coming back.");
            return rep;
        }

        if (castle.Shielded(march.ArriveUtc))
        {
            rep.noFight = true;
            rep.title = $"{castle.Name} is shielded";
            rep.lines.Add("Your squad is coming back.");
            return rep;
        }

        var heroes = JsonSerializer.Deserialize<List<string>>(march.HeroesJson) ?? [];
        var attackers = WorldMarchFightTeams.BuildAttackers(db, catalog, playerId, heroes, meta?.SquadLoadout);
        if (attackers.Count == 0)
        {
            rep.noFight = true;
            rep.title = "Empty squad";
            rep.lines.Add("Your squad is coming back.");
            return rep;
        }

        int power = WorldCastleRules.BotPower(db, playerId, castle.Power);
        int defPower = Math.Min(BotTeamGenerator.MaxTeamPower(catalog), (int)MathF.Round(WorldCastleRules.BestFivePower(db, catalog, playerId) * WorldCastleRules.BotStrength(castle.Power)));
        var defenders = BotTeamGenerator.TeamOfPower(catalog, castle.Id, Math.Max(100, defPower));

        long arriveTicks = march.ArriveUtc.ToUniversalTime().Ticks;
        int seed = unchecked((int)(arriveTicks ^ (arriveTicks >> 32)) ^ march.TargetId.GetHashCode());
        var sim = QuickBattleSim.RunMelee(attackers, defenders, new MeleeSimRequest { Seed = seed, MaxRounds = 30 });
        rep.won = sim.Outcome == SimBattleRunner.Outcome.LeftWon;
        rep.title = (rep.won ? "Victory · " : "Defeat · ") + castle.Name;
        rep.replayId = db.SaveReplay(playerId, sim.Record!, castle.Name, db.PlayerName(playerId), castle.Name);

        if (rep.won)
        {
            rep.honor = WorldCastleRules.HonorPerWin + defPower / WorldCastleRules.PowerPerExtraHonor;
            Activity.ReportWin(db, playerId, Activity.CastleWin, rep.lines, castle.Name, defPower / (float)Math.Max(1, Power(attackers)));
            foreach (var (kind, amount) in WorldCastleRules.BotLoot(power))
            {
                if (amount <= 0) continue;
                if (db.Grant(playerId, kind, amount) == null)
                    log.LogWarning("Castle win {Kind} grant failed for {Player}", kind, playerId);
                if (kind == "coins") rep.coins = amount;
                rep.rewards.Add(new RewardLineDto { kind = kind, amount = amount });
            }
            db.AddPlayerHonor(playerId, rep.honor);
            rep.lines.Add($"+{rep.honor} Honor");
            if (RecordHit(castle, march.ArriveUtc))
            {
                rep.targetTeleported = true;
                rep.targetX = castle.X;
                rep.targetY = castle.Y;
                rep.lines.Add($"{castle.Name} was hit {WorldCastleRules.HitsToTeleport} times this hour and teleported away.");
            }
            db.SaveMapCastle(castle, GameDatabase.DefaultShardId);
        }
        else
        {
            rep.downHeroes = heroes;
            rep.lines.Add($"Your {heroes.Count} hero{(heroes.Count == 1 ? "" : "es")} are down for {WorldCastleRules.DownMinutes} min.");
        }

        rep.xpPerHero = (int)MathF.Round(WorldCastleRules.CastleXp * (rep.won ? 1f : WorldCastleRules.LossXp));
        foreach (var h in heroes)
            db.AddXp(playerId, h, rep.xpPerHero);
        rep.lines.Add($"+{rep.xpPerHero} XP to each hero");
        log.LogInformation("Castle fight {Target}: {Outcome} for {Player}", march.TargetId, rep.won ? "win" : "loss", playerId);
        return rep;
    }

    /// <summary>A march on a real player's castle: their saved defence lineup, minus heroes that are down or out marching.</summary>
    WorldCastleFightDto ResolvePlayerCastle(string playerId, WorldMarchRow march, MarchMeta? meta)
    {
        var rep = new WorldCastleFightDto { marchId = march.Id, targetId = march.TargetId, resolvedOnServer = true };
        string defenderId = march.TargetId[PlayerCastlePrefix.Length..];
        var castle = db.GetPlayerCastle(defenderId);
        if (castle == null || defenderId == playerId)
        {
            rep.noFight = true;
            rep.title = "Nobody there";
            rep.lines.Add("Your squad is coming back.");
            return rep;
        }
        if (castle.X != march.ToX || castle.Y != march.ToY)
        {
            rep.noFight = true;
            rep.title = $"{castle.Name} moved away";
            rep.lines.Add("Your squad is coming back.");
            return rep;
        }
        if (castle.ShieldUntil > march.ArriveUtc)
        {
            rep.noFight = true;
            rep.title = $"{castle.Name} is shielded";
            rep.lines.Add("Your squad is coming back.");
            return rep;
        }

        var heroes = JsonSerializer.Deserialize<List<string>>(march.HeroesJson) ?? [];
        var attackers = WorldMarchFightTeams.BuildAttackers(db, catalog, playerId, heroes, meta?.SquadLoadout);
        if (attackers.Count == 0)
        {
            rep.noFight = true;
            rep.title = "Empty squad";
            rep.lines.Add("Your squad is coming back.");
            return rep;
        }

        // the defence lineup sits out its down and marching heroes (it may end up empty)
        var defence = JsonSerializer.Deserialize<List<SquadHeroLoadout>>(castle.DefenceJson, JsonOpts) ?? [];
        var down = db.HeroesDown(defenderId, march.ArriveUtc);
        var away = db.ListMarches(defenderId).SelectMany(m => JsonSerializer.Deserialize<List<string>>(m.HeroesJson) ?? [])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var defHeroes = defence.Select(d => d.Hero).Where(h => !down.ContainsKey(h) && !away.Contains(h)).ToList();
        var defenders = WorldMarchFightTeams.BuildAttackers(db, catalog, defenderId, defHeroes, defence, isLeft: false);

        if (defenders.Count == 0) rep.won = true;
        else
        {
            long arriveTicks = march.ArriveUtc.ToUniversalTime().Ticks;
            int seed = unchecked((int)(arriveTicks ^ (arriveTicks >> 32)) ^ march.TargetId.GetHashCode());
            var sim = QuickBattleSim.RunMelee(attackers, defenders, new MeleeSimRequest { Seed = seed, MaxRounds = 30 });
            rep.won = sim.Outcome == SimBattleRunner.Outcome.LeftWon;
            rep.replayId = db.SaveReplay(playerId, sim.Record!, castle.Name, db.PlayerName(playerId), castle.Name);
        }
        rep.title = (rep.won ? "Victory · " : "Defeat · ") + castle.Name;
        int defPower = Power(defenders);

        if (rep.won)
        {
            Activity.ReportWin(db, playerId, Activity.CastleWin, rep.lines, castle.Name, defPower / (float)Math.Max(1, Power(attackers)));
            // the loot moves from the defender to the winner
            foreach (var (kind, amount) in WorldCastleRules.PlayerLoot(db, defenderId))
            {
                if (amount <= 0 || !db.Spend(defenderId, kind, amount).ok) continue;
                db.Grant(playerId, kind, amount);
                if (kind == "coins") rep.coins = amount;
                rep.rewards.Add(new RewardLineDto { kind = kind, amount = amount });
            }
            rep.honor = WorldCastleRules.HonorPerWin + defPower / WorldCastleRules.PowerPerExtraHonor;
            db.AddPlayerHonor(playerId, rep.honor);
            rep.lines.Add($"+{rep.honor} Honor");
            if (defHeroes.Count > 0)
                db.SetHeroesDown(defenderId, defHeroes, march.ArriveUtc.AddMinutes(WorldCastleRules.DownMinutes));
            if (RecordPlayerHit(defenderId, castle, march.ArriveUtc, out var nx, out var ny))
            {
                rep.targetTeleported = true;
                rep.targetX = nx;
                rep.targetY = ny;
                rep.lines.Add($"{castle.Name} was hit {WorldCastleRules.HitsToTeleport} times this hour and teleported away.");
            }
        }
        else
        {
            db.AddDefencePoints(defenderId, WorldCastleRules.DefencePointsPerWin);
            Activity.Report(db, defenderId, Activity.DefenceWin, target: "Your castle held");
            rep.downHeroes = heroes;
            rep.lines.Add($"Your {heroes.Count} hero{(heroes.Count == 1 ? "" : "es")} are down for {WorldCastleRules.DownMinutes} min.");
        }

        rep.xpPerHero = (int)MathF.Round(WorldCastleRules.CastleXp * (rep.won ? 1f : WorldCastleRules.LossXp));
        foreach (var h in heroes)
            db.AddXp(playerId, h, rep.xpPerHero);
        rep.lines.Add($"+{rep.xpPerHero} XP to each hero");
        string attacker = db.PlayerName(playerId);
        string lost = rep.rewards.Count > 0 ? "Lost: " + string.Join(", ", rep.rewards.Select(r => $"{r.amount:N0} {r.kind}")) + "." : "Nothing was lost.";
        db.AddNotice(defenderId, rep.won ? $"{attacker} beat your defence" : $"{attacker} attacked you: defence held",
            (defenders.Count == 0 ? "Nobody was home to defend your castle. " : "") + lost, rep.replayId);
        log.LogInformation("Player castle fight {Target}: {Outcome} for {Player}", march.TargetId, rep.won ? "win" : "loss", playerId);
        return rep;
    }

    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    /// <summary>3 hits within an hour: the castle moves to a free tile with an 8 h shield.</summary>
    bool RecordPlayerHit(string defenderId, GameDatabase.PlayerCastle castle, DateTime at, out int x, out int y)
    {
        x = castle.X; y = castle.Y;
        var hits = JsonSerializer.Deserialize<List<DateTime>>(castle.HitsJson) ?? [];
        hits.RemoveAll(h => h < at.AddHours(-1));
        hits.Add(at);
        if (hits.Count < WorldCastleRules.HitsToTeleport)
        {
            db.SetCastleHits(defenderId, JsonSerializer.Serialize(hits));
            return false;
        }
        db.SetCastleHits(defenderId, "[]");
        db.UpdateCastlePosition(defenderId, -1, -1);   // EnsurePlayerCastle picks a new free tile
        (x, y) = map().EnsurePlayerCastle(defenderId, GameDatabase.DefaultShardId);
        db.SetCastleShield(defenderId, at.AddHours(WorldCastleRules.ShieldHours));
        return true;
    }

    static bool RecordHit(MapCastleRow castle, DateTime at)
    {
        var hits = JsonSerializer.Deserialize<List<DateTime>>(castle.HitsJson) ?? [];
        hits.RemoveAll(h => h < at.AddHours(-1));
        hits.Add(at);
        castle.HitsJson = JsonSerializer.Serialize(hits);
        if (hits.Count < WorldCastleRules.HitsToTeleport) return false;
        castle.HitsJson = "[]";
        var rng = new Random(unchecked((int)at.Ticks));
        castle.X = 3 + rng.Next(100);
        castle.Y = 3 + rng.Next(100);
        castle.ShieldUntilUtc = at.AddHours(WorldCastleRules.ShieldHours).ToString("O");
        return true;
    }
}

sealed class MarchMeta
{
    public int SquadPower { get; set; }
    public int AccountPower { get; set; }
    public string AllianceTag { get; set; } = "";
    public List<SquadHeroLoadout>? SquadLoadout { get; set; }
    /// <summary>When a squad that joined a rally reaches the leader's castle.</summary>
    public DateTime JoinedAt { get; set; }
    /// <summary>A march sent on from a camp: its walk home (target to castle) takes this long, not its way out. Null = the way out.</summary>
    public double? ReturnSeconds { get; set; }
}

public sealed class SquadHeroLoadout
{
    public string Hero { get; set; } = "";
    public string?[] Equipped { get; set; } = [];
    /// <summary>Its place on the 4x4 grid (x = column, 0 = front); -1 = not given (Formation.Cell picks one).</summary>
    public int X { get; set; } = -1;
    public int Y { get; set; } = -1;
}

sealed class WorldCastleFightDto
{
    public string marchId { get; set; } = "";
    public string targetId { get; set; } = "";
    public bool resolvedOnServer { get; set; }
    public bool noFight { get; set; }
    public bool won { get; set; }
    public string title { get; set; } = "";
    public List<string> lines { get; set; } = [];
    public int coins { get; set; }
    public int honor { get; set; }
    public int xpPerHero { get; set; }
    public List<string> downHeroes { get; set; } = [];
    public bool targetTeleported { get; set; }
    public int targetX { get; set; }
    public int targetY { get; set; }
    public List<RewardLineDto> rewards { get; set; } = [];
    /// <summary>The fight to watch again (GET /world/replay/{id}); "" = there was none.</summary>
    public string replayId { get; set; } = "";
}

sealed class RewardLineDto
{
    public string kind { get; set; } = "";
    public int amount { get; set; }
    public string? heroId { get; set; }
}