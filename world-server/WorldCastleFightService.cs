using System.Text.Json;
using BattleSim;

sealed class WorldCastleFightService
{
    readonly GameDatabase db;
    readonly HeroCombatCatalog catalog;
    readonly ILogger<WorldCastleFightService> log;

    public WorldCastleFightService(GameDatabase db, HeroCombatData heroData, ILogger<WorldCastleFightService> log)
    {
        this.db = db;
        catalog = heroData.Catalog;
        this.log = log;
    }

    public static bool IsBotCastleTarget(string targetId) =>
        !string.IsNullOrWhiteSpace(targetId)
        && targetId.StartsWith("c", StringComparison.OrdinalIgnoreCase);

    public WorldCastleFightDto? TryResolveOnArrive(string playerId, WorldMarchRow march, MarchMeta? meta)
    {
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
        var attackers = BuildAttackers(playerId, heroes);
        if (attackers.Count == 0)
        {
            rep.noFight = true;
            rep.title = "Empty squad";
            rep.lines.Add("Your squad is coming back.");
            return rep;
        }

        int squadPower = meta?.SquadPower ?? attackers.Sum(u => WorldCastleRules.UnitPower(u.Stats, u.MaxHp));
        int accountPower = Math.Max(squadPower, meta?.AccountPower ?? squadPower);
        float share = WorldCastleRules.SquadShare(squadPower, accountPower);
        int defPower = (int)MathF.Round(castle.Power * share);
        var defenders = BotTeamGenerator.TeamOfPower(catalog, castle.Id, Math.Max(100, defPower));

        long arriveTicks = march.ArriveUtc.ToUniversalTime().Ticks;
        int seed = unchecked((int)(arriveTicks ^ (arriveTicks >> 32)) ^ march.TargetId.GetHashCode());
        var sim = QuickBattleSim.RunMelee(attackers, defenders, new MeleeSimRequest { Seed = seed, MaxRounds = 30 });
        rep.won = sim.Outcome == SimBattleRunner.Outcome.LeftWon;
        rep.title = (rep.won ? "Victory · " : "Defeat · ") + castle.Name;

        if (rep.won)
        {
            rep.coins = Math.Min(WorldCastleRules.CastleCoinCap,
                (int)MathF.Round(castle.Power * WorldCastleRules.BotCoinsPerPower * WorldCastleRules.CastleCoinSlice));
            rep.honor = WorldCastleRules.HonorPerWin + castle.Power / WorldCastleRules.PowerPerExtraHonor;
            if (db.Grant(playerId, "coins", rep.coins) == null)
                log.LogWarning("Castle win coin grant failed for {Player}", playerId);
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
            rep.rewards.Add(new RewardLineDto { kind = "coins", amount = rep.coins });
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

    List<FightUnit> BuildAttackers(string playerId, List<string> heroIds)
    {
        var snap = db.GetHeroes(playerId);
        var units = new List<FightUnit>();
        int col = 0;
        foreach (var id in heroIds)
        {
            if (!catalog.TryGet(id, out var entry)) continue;
            int level = 1, rarity = 0;
            if (snap != null)
            {
                var p = snap.Value.Progress.FirstOrDefault(x => string.Equals(x.Hero, id, StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrEmpty(p.Hero))
                {
                    level = Math.Max(1, p.Level);
                    rarity = Math.Clamp(p.Rarity, 0, (int)Rarity.Mythic);
                }
            }
            if (!HeroCombatFactory.TryBuildFightUnit(catalog, new MeleeUnitDesc
            {
                HeroId = id,
                Level = level,
                Rarity = rarity,
                Column = col++,
            }, isLeft: true, out var unit, out _))
                continue;
            units.Add(unit);
        }
        return units;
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
}

sealed class RewardLineDto
{
    public string kind { get; set; } = "";
    public int amount { get; set; }
}