using System.Globalization;
using System.Text.Json;
using BattleSim;

sealed class WorldBuildingFightService
{
    readonly GameDatabase db;
    readonly HeroCombatCatalog catalog;
    readonly ILogger<WorldBuildingFightService> log;

    public WorldBuildingFightService(GameDatabase db, HeroCombatData heroData, ILogger<WorldBuildingFightService> log)
    {
        this.db = db;
        catalog = heroData.Catalog;
        this.log = log;
    }

    public static bool IsBuildingTarget(string targetId) =>
        !string.IsNullOrWhiteSpace(targetId)
        && targetId.StartsWith("b", StringComparison.OrdinalIgnoreCase);

    public WorldBuildingFightDto? TryResolveOnArrive(string playerId, WorldMarchRow march, MarchMeta? meta)
    {
        if (!IsBuildingTarget(march.TargetId)) return null;

        var rep = new WorldBuildingFightDto { marchId = march.Id, targetId = march.TargetId, resolvedOnServer = true };
        string shard = GameDatabase.DefaultShardId;
        var building = db.GetMapBuilding(shard, march.TargetId);
        if (building == null)
        {
            rep.noFight = true;
            rep.title = "Building not on server";
            rep.lines.Add("Sync the world map, then march again.");
            return rep;
        }

        if (building.X != march.ToX || building.Y != march.ToY)
        {
            rep.noFight = true;
            rep.title = $"{building.Name} moved away";
            rep.lines.Add("Your squad is coming back.");
            return rep;
        }

        string allianceTag = meta?.AllianceTag?.Trim() ?? "";
        if (string.IsNullOrEmpty(allianceTag))
        {
            rep.noFight = true;
            rep.title = building.Name;
            rep.lines.Add("Join an alliance to fight for Neutral-Buildings. Your squad is coming back.");
            return rep;
        }

        if (building.OwnerTag == allianceTag)
        {
            rep.noFight = true;
            rep.title = building.Name;
            rep.lines.Add("Your alliance holds it. Your squad is coming back.");
            return rep;
        }

        if (building.Shielded(march.ArriveUtc))
        {
            rep.noFight = true;
            rep.title = building.Name;
            rep.lines.Add("It's shielded. Your squad is coming back.");
            return rep;
        }

        int accountPower = Math.Max(1000, meta?.AccountPower ?? 1000);
        ServerBuildingGarrison.Ensure(building, accountPower);

        if (!string.IsNullOrEmpty(building.LockUntilUtc)
            && DateTime.Parse(building.LockUntilUtc, null, DateTimeStyles.RoundtripKind).ToUniversalTime() <= march.ArriveUtc)
            EndLock(building);

        if (building.Locked(march.ArriveUtc)
            && building.AttackerTag == allianceTag
            && DefeatsByMe(building) >= WorldBuildingRules.MaxDefeatsPerLock)
        {
            rep.noFight = true;
            rep.title = building.Name;
            rep.lines.Add($"You've beaten {WorldBuildingRules.MaxDefeatsPerLock} lineups this lock, the most one player may. Your allies must beat the rest. Your squad is coming back.");
            return rep;
        }

        if (!building.Locked(march.ArriveUtc))
        {
            if (!string.IsNullOrEmpty(building.LockUntilUtc)) EndLock(building);
            building.LockUntilUtc = march.ArriveUtc.AddHours(WorldBuildingRules.LockHours).ToString("O");
            building.AttackerTag = allianceTag;
            building.PlayerBeat = false;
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

        var next = building.Defenders.FirstOrDefault(d => !d.Beaten);
        int size = (int)building.Size;
        if (next == null)
        {
            rep.won = true;
            rep.captured = true;
            rep.title = $"Captured · {building.Name}";
            ApplyCapture(building, allianceTag, march.ArriveUtc, playerId, building.PlayerBeat, rep);
            CopyBuildingState(rep, building);
            db.SaveMapBuilding(building, shard);
            return rep;
        }

        int defIndex = building.Defenders.IndexOf(next);
        int defPower = Math.Max(100, next.Power);
        var defenders = BotTeamGenerator.TeamOfPower(catalog, $"{building.Id}:{defIndex}:{next.Name}", defPower);
        long arriveTicks = march.ArriveUtc.ToUniversalTime().Ticks;
        int seed = unchecked((int)(arriveTicks ^ (arriveTicks >> 32)) ^ building.Id.GetHashCode() ^ defIndex);
        var sim = QuickBattleSim.RunMelee(attackers, defenders, new MeleeSimRequest { Seed = seed, MaxRounds = 30 });

        rep.won = sim.Outcome == SimBattleRunner.Outcome.LeftWon;
        rep.title = (rep.won ? "Beat " : "Lost to ") + $"{next.Name} · {building.Name}";

        rep.xpPerHero = (int)MathF.Round(WorldCastleRules.CastleXp * (rep.won ? 1f : WorldCastleRules.LossXp));
        foreach (var h in heroes)
            db.AddXp(playerId, h, rep.xpPerHero);
        rep.lines.Add($"+{rep.xpPerHero} XP to each hero");

        if (!rep.won)
        {
            rep.downHeroes = heroes;
            rep.lines.Add($"Your {heroes.Count} hero{(heroes.Count == 1 ? "" : "es")} are down for {WorldPveRules.DownMinutes} min.");
            CopyBuildingState(rep, building);
            db.SaveMapBuilding(building, shard);
            return rep;
        }

        next.Beaten = true;
        next.BeatenBy = "me";
        building.PlayerBeat = true;
        rep.coins = WorldBuildingRules.FightCoins[size];
        if (db.Grant(playerId, "coins", rep.coins) == null)
            log.LogWarning("Building fight coin grant failed for {Player}", playerId);
        rep.rewards.Add(new RewardLineDto { kind = "coins", amount = rep.coins });

        int left = building.Defenders.Count(d => !d.Beaten);
        if (left > 0)
        {
            int mine = DefeatsByMe(building);
            rep.lineupsLeft = left;
            rep.lines.Add($"{left} lineup{(left == 1 ? "" : "s")} left. Beaten lineups stay beaten until the lock ends."
                + (mine >= WorldBuildingRules.MaxDefeatsPerLock
                    ? " You've beaten your 2 for this lock: allies will attack it too."
                    : $" You can beat {WorldBuildingRules.MaxDefeatsPerLock - mine} more."));
            CopyBuildingState(rep, building);
            db.SaveMapBuilding(building, shard);
            log.LogInformation("Building {Id} lineup beat by {Player}, {Left} left", building.Id, playerId, left);
            return rep;
        }

        rep.captured = true;
        rep.title = $"Captured · {building.Name}";
        ApplyCapture(building, allianceTag, march.ArriveUtc, playerId, building.PlayerBeat, rep);
        CopyBuildingState(rep, building);
        db.SaveMapBuilding(building, shard);
        log.LogInformation("Building {Id} captured by [{Tag}] ({Player})", building.Id, allianceTag, playerId);
        return rep;
    }

    static int DefeatsByMe(MapBuildingRow b) => b.Defenders.Count(d => d.Beaten && d.BeatenBy == "me");

    static void EndLock(MapBuildingRow b)
    {
        foreach (var d in b.Defenders)
        {
            d.Beaten = false;
            d.BeatenBy = "";
        }
        b.AttackerTag = "";
        b.LockUntilUtc = null;
        b.PlayerBeat = false;
    }

    void ApplyCapture(MapBuildingRow b, string tag, DateTime at, string playerId, bool playerBeatForGems, WorldBuildingFightDto rep)
    {
        int size = (int)b.Size;
        if (playerBeatForGems)
        {
            rep.gems = WorldBuildingRules.ExclusiveGems[size];
            db.Grant(playerId, "gems", rep.gems);
            rep.rewards.Add(new RewardLineDto { kind = "gems", amount = rep.gems });
        }

        rep.memberCoins = WorldBuildingRules.MemberCoins[size];
        if (db.Grant(playerId, "coins", rep.memberCoins) == null)
            log.LogWarning("Building capture coin grant failed for {Player}", playerId);
        rep.rewards.Add(new RewardLineDto { kind = "coins", amount = rep.memberCoins });

        b.OwnerTag = tag;
        b.Defenders.Clear();
        b.LockUntilUtc = null;
        b.AttackerTag = "";
        b.PlayerBeat = false;
        b.ShieldUntilUtc = at.AddHours(WorldBuildingRules.ShieldHours).ToString("O");
        rep.captured = true;
        rep.ownerTag = tag;
        rep.shieldUntilUtc = b.ShieldUntilUtc;
        rep.lockUntilUtc = "";
        rep.attackerTag = "";
        rep.playerBeat = false;
        rep.lines.Add($"Shielded for {WorldBuildingRules.ShieldHours} h. Member capture coins granted.");
    }

    static void CopyBuildingState(WorldBuildingFightDto rep, MapBuildingRow b)
    {
        rep.ownerTag = b.OwnerTag;
        rep.shieldUntilUtc = b.ShieldUntilUtc ?? "";
        rep.lockUntilUtc = b.LockUntilUtc ?? "";
        rep.attackerTag = b.AttackerTag;
        rep.playerBeat = b.PlayerBeat;
        rep.defenders = b.Defenders.Select(d => new BuildingDefenderWireDto
        {
            name = d.Name,
            isPlayer = d.IsPlayer,
            power = d.Power,
            beaten = d.Beaten,
            beatenBy = d.BeatenBy,
        }).ToList();
    }
}

sealed class WorldBuildingFightDto
{
    public string marchId { get; set; } = "";
    public string targetId { get; set; } = "";
    public bool resolvedOnServer { get; set; }
    public bool noFight { get; set; }
    public bool won { get; set; }
    public bool captured { get; set; }
    public string title { get; set; } = "";
    public List<string> lines { get; set; } = [];
    public int coins { get; set; }
    public int gems { get; set; }
    public int memberCoins { get; set; }
    public int xpPerHero { get; set; }
    public int lineupsLeft { get; set; }
    public string ownerTag { get; set; } = "";
    public string shieldUntilUtc { get; set; } = "";
    public string lockUntilUtc { get; set; } = "";
    public string attackerTag { get; set; } = "";
    public bool playerBeat { get; set; }
    public List<string> downHeroes { get; set; } = [];
    public List<RewardLineDto> rewards { get; set; } = [];
    public List<BuildingDefenderWireDto> defenders { get; set; } = [];
}

sealed class BuildingDefenderWireDto
{
    public string name { get; set; } = "";
    public bool isPlayer { get; set; }
    public int power { get; set; }
    public bool beaten { get; set; }
    public string beatenBy { get; set; } = "";
}