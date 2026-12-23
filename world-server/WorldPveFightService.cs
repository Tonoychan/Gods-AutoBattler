using System.Text.Json;
using BattleSim;

sealed class WorldPveFightService
{
    readonly GameDatabase db;
    readonly HeroCombatCatalog catalog;
    readonly ILogger<WorldPveFightService> log;

    public WorldPveFightService(GameDatabase db, HeroCombatData heroData, ILogger<WorldPveFightService> log)
    {
        this.db = db;
        catalog = heroData.Catalog;
        this.log = log;
    }

    public static bool IsPveSiteTarget(string targetId) =>
        !string.IsNullOrWhiteSpace(targetId)
        && (targetId.StartsWith("m", StringComparison.OrdinalIgnoreCase)
            || targetId.StartsWith("p", StringComparison.OrdinalIgnoreCase));

    public WorldPveFightDto? TryResolveOnArrive(string playerId, WorldMarchRow march, MarchMeta? meta)
    {
        if (!IsPveSiteTarget(march.TargetId)) return null;

        var rep = new WorldPveFightDto { marchId = march.Id, targetId = march.TargetId, resolvedOnServer = true };
        var site = db.GetMapSite(GameDatabase.DefaultShardId, march.TargetId);
        if (site == null)
        {
            rep.noFight = true;
            rep.title = "Site not on server";
            rep.lines.Add("Sync the world map, then march again.");
            return rep;
        }

        if (site.X != march.ToX || site.Y != march.ToY)
        {
            rep.noFight = true;
            rep.title = "Target moved";
            rep.lines.Add("Your squad is coming back.");
            return rep;
        }

        if (site.Gone(march.ArriveUtc))
        {
            rep.noFight = true;
            rep.title = "Nothing to fight";
            rep.lines.Add("Someone got there first. Your squad is coming back.");
            return rep;
        }

        if (site.Kind == MapSiteKind.CoinPoint && Caravans.DayDone(db, playerId))
        {
            rep.noFight = true;
            rep.title = "No raids left today";
            rep.lines.Add($"You have won {GameRules.DepotRaidsPerDay} raids on Coin, Food, Wood and Stone Points today. Your squad is coming back.");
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

        var defenders = ServerPveTeamBuilder.BuildDefenders(catalog, site);
        long arriveTicks = march.ArriveUtc.ToUniversalTime().Ticks;
        int seed = unchecked((int)(arriveTicks ^ (arriveTicks >> 32)) ^ march.TargetId.GetHashCode());
        var sim = QuickBattleSim.RunMelee(attackers, defenders, new MeleeSimRequest { Seed = seed, MaxRounds = 30 });

        bool beast = site.Kind == MapSiteKind.Beast;
        bool resource = !beast && WorldPveRules.IsResource(site.Look);
        string label = beast || resource ? $"Lv {site.Level} {site.Name}" : $"Lv {site.Level} Coin Point";
        rep.siteKind = beast ? "beast" : "coin";
        rep.won = sim.Outcome == SimBattleRunner.Outcome.LeftWon;
        rep.title = (rep.won ? "Victory · " : "Defeat · ") + label;
        rep.replayId = db.SaveReplay(playerId, sim.Record!, label, db.PlayerName(playerId), label);
        var rng = new Random(seed);

        if (rep.won)
        {
            Activity.ReportWin(db, playerId, beast ? Activity.BeastKill : Activity.PointWin, rep.lines, label);
            site.Spawn++;
            int respawnMin = beast ? WorldPveRules.BeastRespawnMinutes : WorldPveRules.CoinPointRespawnMinutes;
            site.RespawnUntilUtc = march.ArriveUtc.AddMinutes(respawnMin).ToString("O");
            rep.siteSpawn = site.Spawn;
            rep.respawnUntilUtc = site.RespawnUntilUtc;

            if (resource)
            {
                // a Food / Wood / Stone point pays its resource instead of coins
                int amount = (int)MathF.Round(site.Level * WorldPveRules.ResourcePerLevel(site.Look) * (1f + ResearchBonus.Percent(db, playerId, "forager") / 100f));
                if (db.Grant(playerId, site.Look, amount) == null)
                    log.LogWarning("PVE {Kind} grant failed for {Player}", site.Look, playerId);
                rep.rewards.Add(new RewardLineDto { kind = site.Look, amount = amount });
            }
            else
            {
                int coins = site.Level * (beast ? WorldPveRules.BeastCoinsPerLevel : WorldPveRules.CoinPointCoinsPerLevel);
                if (beast) coins = (int)MathF.Round(coins * BeastTypes.BeastOf(site.Name).CoinFactor);   // some types pay double
                rep.coins = coins;
                if (db.Grant(playerId, "coins", coins) == null)
                    log.LogWarning("PVE coin grant failed for {Player}", playerId);
                rep.rewards.Add(new RewardLineDto { kind = "coins", amount = coins });
            }
            if (!beast)
            {
                Caravans.CountWin(db, playerId);
                if (Caravans.SetOff(db, playerId, site, rep.rewards[0].kind, rep.rewards[0].amount) is { } follows) rep.lines.Add(follows);
            }

            if (beast)
            {
                var type = BeastTypes.BeastOf(site.Name);
                if (type.FoodPerLevel > 0)
                {
                    int food = site.Level * type.FoodPerLevel;   // Rakshasa: Food
                    db.Grant(playerId, "food", food);
                    rep.rewards.Add(new RewardLineDto { kind = "food", amount = food });
                }
                if (rng.NextDouble() < type.GemChance)
                {
                    rep.gems = 5 + rng.Next(6);
                    db.Grant(playerId, "gems", rep.gems);
                    rep.rewards.Add(new RewardLineDto { kind = "gems", amount = rep.gems });
                }
                string lucky = heroes[rng.Next(heroes.Count)];
                rep.shardHeroId = lucky;
                rep.shardCount = 1 + site.Level / 10 + rng.Next(2) + type.ShardBonus;   // some types: +2
                db.GrantShards(playerId, lucky, rep.shardCount);
                rep.rewards.Add(new RewardLineDto { kind = "hero_shards", amount = rep.shardCount, heroId = lucky });

                rep.xpPerHero = (int)MathF.Round(site.Level * WorldPveRules.BeastXpPerLevel);
                foreach (var h in heroes)
                    db.AddXp(playerId, h, rep.xpPerHero);
                rep.lines.Add($"+{rep.xpPerHero} XP to each hero");
            }

            db.SaveMapSite(site, GameDatabase.DefaultShardId);
        }
        else
        {
            rep.downHeroes = heroes;
            rep.lines.Add($"Your {heroes.Count} hero{(heroes.Count == 1 ? "" : "es")} are down for {WorldPveRules.DownMinutes} min.");
            if (beast)   // a lost beast fight still teaches a quarter of the XP, as offline
            {
                rep.xpPerHero = (int)MathF.Round(site.Level * WorldPveRules.BeastXpPerLevel * WorldPveRules.LossXp);
                foreach (var h in heroes)
                    db.AddXp(playerId, h, rep.xpPerHero);
                rep.lines.Add($"+{rep.xpPerHero} XP to each hero");
            }
        }

        log.LogInformation("PVE {Site} {Kind}: {Outcome} for {Player}", march.TargetId, rep.siteKind, rep.won ? "win" : "loss", playerId);
        return rep;
    }
}

sealed class WorldPveFightDto
{
    public string marchId { get; set; } = "";
    public string targetId { get; set; } = "";
    public string siteKind { get; set; } = "";
    public bool resolvedOnServer { get; set; }
    public bool noFight { get; set; }
    public bool won { get; set; }
    public string title { get; set; } = "";
    public List<string> lines { get; set; } = [];
    public int coins { get; set; }
    public int gems { get; set; }
    public int xpPerHero { get; set; }
    public string shardHeroId { get; set; } = "";
    public int shardCount { get; set; }
    public int siteSpawn { get; set; }
    public string respawnUntilUtc { get; set; } = "";
    public List<string> downHeroes { get; set; } = [];
    public List<RewardLineDto> rewards { get; set; } = [];
    public string replayId { get; set; } = "";
    /// <summary>A dig site's guards: the player may not have scouted them.</summary>
    public List<string> foes { get; set; } = [];
    public int foeLevel { get; set; }
    /// <summary>What an attack on the dragon did (DragonFeast.Arrive).</summary>
    public object? dragon { get; set; }
}