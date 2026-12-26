using System.Text.Json;
using BattleSim;

/// <summary>PlayerId "": a bot's. GuardFrom: when the guard reaches it, null = none was sent. BotRaid: when a bot comes for it (development).</summary>
sealed record Caravan(string Id, string PlayerId, string Name, string Tag, string Kind, int Amount, int FromX, int FromY, int ToX, int ToY, DateTime Start, DateTime Home,
    int GuardPower = 0, DateTime? GuardFrom = null, DateTime? BotRaid = null)
{
    public bool Bot => PlayerId == "";
    public bool Guarded(DateTime at) => GuardFrom <= at;

    /// <summary>The tile it is on at a moment.</summary>
    public (int x, int y) At(DateTime t)
    {
        double k = Math.Clamp((t - Start) / (Home - Start), 0, 1);
        return ((int)Math.Round(FromX + (ToX - FromX) * k), (int)Math.Round(FromY + (ToY - FromY) * k));
    }
}

/// <summary>
/// Coin, Food, Wood and Stone Points (numbers: GameRules): a few wins a day, all four together, and after each win a caravan that brings part of the loot once more, slowly
/// enough for others to raid it. Its owner can send a squad along as a guard. Nothing runs by itself: the tick of its owner pays it out, the tick of a raider fights for it.
/// </summary>
sealed class Caravans(GameDatabase db, HeroCombatData heroes, ILogger<Caravans> log)
{
    /// <summary>Bots send caravans and raid the players': development only.</summary>
    public static bool Bots;

    const string DepotWin = "depotWin";
    const double FarTiles = 170;   // that far away, or farther: the longest walk
    static readonly object Gate = new();   // one raid takes all, and a caravan that is home can't be raided any more

    // ---------------------------------------------------------------- the daily limit

    static int RaidsPerDay => GameRules.DepotRaidsPerDay;
    static int Won(GameDatabase db, string playerId, DateTime day) => db.ReportedActivity(playerId, DepotWin, day);
    static bool IsPoint(string targetId) => targetId.StartsWith('p');

    /// <summary>Why no squad can set off to a point now, or null. Squads on their way count: they may all win.</summary>
    public string? CanRaidPoint(string playerId, string targetId) => !IsPoint(targetId) || RaidsPerDay == 0 ? null
        : Won(db, playerId, EventClock.Now) + db.ListMarches(playerId).Count(m => IsPoint(m.TargetId) && !m.Fought) >= RaidsPerDay ? "depot_limit" : null;

    /// <summary>Counted without a limit too: it may be turned on during the day.</summary>
    public static void CountWin(GameDatabase db, string playerId) => db.AddReportedActivity(playerId, DepotWin, 1, int.MaxValue, EventClock.Now);
    public static bool DayDone(GameDatabase db, string playerId) => RaidsPerDay > 0 && Won(db, playerId, EventClock.Now) >= RaidsPerDay;

    // ---------------------------------------------------------------- setting off

    public static bool IsCaravan(string? targetId) => targetId is { Length: > 1 } && targetId[0] == 'v';

    /// <summary>A point was won: part of its loot follows. Returns the line for the fight's report.</summary>
    public static string? SetOff(GameDatabase db, string playerId, MapSiteRow site, string kind, int loot)
    {
        int amount = (int)MathF.Round(loot * GameRules.CaravanShare);
        if (!GameRules.Caravans || amount <= 0 || db.GetWorldCastle(playerId) is not { X: >= 0 } home) return null;
        var now = DateTime.UtcNow;   // not when the squad won: a player who asks hours later would have it home, safe from everybody
        var v = Make(playerId, db.PlayerName(playerId), db.AllianceTagOf(playerId), kind, amount, site.X, site.Y, home.X, home.Y, now);
        if (Bots && GameRules.CaravanBots && Random.Shared.NextDouble() < GameRules.BotRaidOdds) v = v with { BotRaid = now + (v.Home - now) * (0.4 + 0.5 * Random.Shared.NextDouble()) };
        db.AddCaravan(v);
        return $"A caravan brings {amount:N0} {Word(kind)} more, home in {Math.Round((v.Home - now).TotalMinutes)} min. Others can raid it: guard it!";
    }

    static Caravan Make(string playerId, string name, string tag, string kind, int amount, int fromX, int fromY, int toX, int toY, DateTime start)
    {
        double far = Math.Sqrt((toX - fromX) * (toX - fromX) + (toY - fromY) * (toY - fromY));
        return new("v" + Guid.NewGuid().ToString("N")[..12], playerId, name, tag, kind, amount, fromX, fromY, toX, toY, start, start.AddMinutes(GameRules.CaravanMinMinutes + (GameRules.CaravanMaxMinutes - GameRules.CaravanMinMinutes) * Math.Min(1, far / FarTiles)));
    }

    static string Word(string kind) => kind == "coins" ? "coins" : WorldPveRules.ResourceName(kind);

    // ---------------------------------------------------------------- marches to it

    /// <summary>Its owner's and their alliance's (user, 2026-12-24: allies may guard it too).</summary>
    bool Friendly(Caravan v, string playerId) => v.PlayerId == playerId || v.Tag != "" && v.Tag == db.AllianceTagOf(playerId);

    /// <summary>Why the player can't send a squad to it, or null: their own or an ally's gets a guard (one at a time), any other is raided.</summary>
    public string? CanMarch(string playerId, string id, bool rally)
    {
        if (rally) return "invalid_target";
        if (db.GetCaravan(id) is not { } v || v.Home <= DateTime.UtcNow) return "caravan_gone";
        return Friendly(v, playerId) ? (v.GuardFrom != null ? "caravan_guarded" : null) : null;
    }

    /// <summary>Where a squad that leaves now meets it, or null when it is home before that.</summary>
    public (int x, int y)? Meet(string id, int fromX, int fromY, double speed, DateTime now)
    {
        if (db.GetCaravan(id) is not { } v) return null;
        for (int t = 1; now.AddSeconds(t) < v.Home; t++)
        {
            var (x, y) = v.At(now.AddSeconds(t));
            if (WorldMarchRules.TripSeconds(fromX, fromY, x, y) / speed <= t) return (x, y);
        }
        return null;
    }

    /// <summary>A squad left for it. A guard stays with it all the way, so it is home when the caravan is.</summary>
    public void Left(WorldMarchRow march, List<SquadHeroLoadout>? loadout)
    {
        if (!IsCaravan(march.TargetId) || db.GetCaravan(march.TargetId) is not { } v || !Friendly(v, march.PlayerId)) return;
        march.BackUtc = v.Home;
        db.SetCaravanGuard(v.Id, Power(Squad(march, loadout, true)), march.ArriveUtc);
    }

    List<FightUnit> Squad(WorldMarchRow march, List<SquadHeroLoadout>? loadout, bool left) =>
        WorldMarchFightTeams.BuildAttackers(db, heroes.Catalog, march.PlayerId, JsonSerializer.Deserialize<List<string>>(march.HeroesJson) ?? [], loadout, left);
    static int Power(IEnumerable<FightUnit> team) => team.Sum(u => WorldCastleRules.UnitPower(u.Stats, u.MaxHp));

    // ---------------------------------------------------------------- raids

    /// <summary>A squad is there: a raider's report, or null for a guard (it just walks along).</summary>
    public WorldPveFightDto? Arrive(string playerId, WorldMarchRow march, MarchMeta? meta)
    {
        lock (Gate)
        {
            // shortcut: fought when the raider's game asks, like a castle attack; one whose game is closed on the way can come too late
            var v = db.GetCaravan(march.TargetId);
            if (v != null && Friendly(v, playerId)) return null;   // a guard: it walks along
            var rep = new WorldPveFightDto { marchId = march.Id, targetId = march.TargetId, resolvedOnServer = true, siteKind = "caravan" };
            var mine = Squad(march, meta?.SquadLoadout, true);
            string? why = v == null || v.Home <= march.ArriveUtc ? "It is home, or someone raided it first." : mine.Count == 0 ? "Your squad is empty." : null;
            if (why != null)
            {
                rep.noFight = true;
                rep.title = "The caravan is gone";
                rep.lines.Add(why + " Your squad is coming back.");
                return rep;
            }
            string name = db.PlayerName(playerId), label = $"{v!.Name}'s caravan";
            var guards = Guards(v, march.ArriveUtc, out var guard);
            rep.won = guards.Count == 0;
            if (guards.Count > 0)
            {
                var sim = Fight(mine, guards, v.Id, march.ArriveUtc);
                rep.won = sim.Outcome == SimBattleRunner.Outcome.LeftWon;
                EventFights.HeroXp(db, playerId, mine.Select(u => u.HeroId), rep.won);
                rep.replayId = db.SaveReplay(playerId, sim.Record!, label, name, v.Name);
                (rep.foes, rep.foeLevel) = ([.. guards.Select(u => u.HeroId!)], guards.Max(u => u.Level));
            }
            rep.noFight = guards.Count == 0;
            rep.title = (rep.won ? "Victory · " : "Defeat · ") + label;
            if (rep.won)
            {
                if (!db.TakeCaravan(v.Id)) throw new InvalidOperationException("unreachable: caravans are taken under the gate");
                db.Grant(playerId, v.Kind, v.Amount);
                rep.rewards.Add(new RewardLineDto { kind = v.Kind, amount = v.Amount });
                int honor = guards.Count == 0 ? GameRules.CaravanHonor : HonorFor(v.GuardPower);   // as its card said
                db.AddPlayerHonor(playerId, honor);
                rep.lines.Add(guards.Count == 0 ? "Nobody guarded it." : "You beat its guard.");
                rep.lines.Add($"+{honor} Honor");
                Lost(v, guard, march.ArriveUtc, name, rep.replayId);
            }
            else
            {
                rep.downHeroes = mine.Select(u => u.HeroId!).ToList();
                rep.lines.Add($"Its guard held. Your {rep.downHeroes.Count} hero{(rep.downHeroes.Count == 1 ? " is" : "es are")} down for {WorldPveRules.DownMinutes} min.");
                if (!v.Bot) db.AddNotice(v.PlayerId, $"{name} tried to raid your caravan", "Your guard held. Nothing was lost.", rep.replayId);
            }
            log.LogInformation("Caravan {Id}: {Outcome} for {Player}", v.Id, rep.won ? "raided" : "held", playerId);
            return rep;
        }
    }

    static int HonorFor(int guardPower) => GameRules.CaravanGuardHonor + guardPower / WorldCastleRules.PowerPerExtraHonor;

    /// <summary>Who defends it at a moment; guard: the squad that does, its owner's or an ally's.</summary>
    List<FightUnit> Guards(Caravan v, DateTime at, out WorldMarchRow? guard)
    {
        guard = null;
        if (!v.Guarded(at)) return [];
        if (v.Bot) return BotTeamGenerator.TeamOfPower(heroes.Catalog, v.Id, v.GuardPower);
        guard = db.MarchesTo(v.Id).FirstOrDefault(m => Friendly(v, m.PlayerId));
        return guard == null ? [] : Squad(guard, JsonSerializer.Deserialize<MarchMeta>(guard.MetaJson)?.SquadLoadout, false);
    }

    static SimBattleResult Fight(List<FightUnit> left, List<FightUnit> right, string id, DateTime at) =>
        QuickBattleSim.RunMelee(left, right, new MeleeSimRequest { Seed = unchecked((int)(at.Ticks ^ (at.Ticks >> 32)) ^ id.GetHashCode()), MaxRounds = 30 });

    /// <summary>Its owner hears of it; the guard rests and walks home.</summary>
    void Lost(Caravan v, WorldMarchRow? guard, DateTime at, string raider, string replayId)
    {
        if (v.Bot) return;
        if (db.MarchesTo(v.Id).FirstOrDefault(m => Friendly(v, m.PlayerId)) is { } sent)   // also one that was still on its way to it
        {
            var (x, y) = v.At(at);
            db.SendGuardHome(sent.Id, x, y, at, WorldMarchRules.TripSeconds(sent.FromX, sent.FromY, x, y));
        }
        if (guard != null)
        {
            db.SetHeroesDown(guard.PlayerId, JsonSerializer.Deserialize<List<string>>(guard.HeroesJson) ?? [], at.AddMinutes(WorldPveRules.DownMinutes));
            if (guard.PlayerId != v.PlayerId) db.AddNotice(guard.PlayerId, $"{raider} raided {v.Name}'s caravan", "Your squad guarded it and lost. It rests, then walks home.", replayId);
        }
        db.AddNotice(v.PlayerId, $"{raider} raided your caravan", $"{(guard == null ? "Nobody guarded it. " : "")}Lost: {v.Amount:N0} {v.Kind}.", replayId);
    }

    // ---------------------------------------------------------------- home

    /// <summary>The player's caravans that got home since they last asked, already paid; before that, the bots' raids that are due.</summary>
    public List<WorldPveFightDto> Finished(string playerId, DateTime now)
    {
        var done = new List<WorldPveFightDto>();
        if (!db.Caravans().Any(v => v.PlayerId == playerId && (v.Home <= now || v.BotRaid <= now))) return done;
        lock (Gate)
            foreach (var v in db.Caravans().Where(v => v.PlayerId == playerId))
            {
                if (v.BotRaid is { } at && at <= now && BotRaid(v, at)) continue;
                if (v.Home > now || !db.TakeCaravan(v.Id)) continue;
                db.Grant(playerId, v.Kind, v.Amount);
                done.Add(new WorldPveFightDto
                {
                    targetId = v.Id, siteKind = "caravan", resolvedOnServer = true, noFight = true, won = true, title = "Your caravan is home",
                    lines = ["Nobody took its load."], rewards = [new RewardLineDto { kind = v.Kind, amount = v.Amount }],
                });
            }
        return done;
    }

    /// <summary>A bot castle's squad comes for a player's caravan. True when it took the load.</summary>
    bool BotRaid(Caravan v, DateTime at)
    {
        db.ForgetBotRaid(v.Id);
        if (BotCastle(v.Tag) is not { } bot) return false;
        var guards = Guards(v, at, out var guard);
        string replay = "";
        if (guards.Count > 0)
        {
            var sim = Fight(BotTeamGenerator.TeamOfPower(heroes.Catalog, bot.Id, BotPower(v.PlayerId, bot)), guards, v.Id, at);
            replay = db.SaveReplay(v.PlayerId, sim.Record!, "Your caravan", bot.Name, db.PlayerName(v.PlayerId));
            if (sim.Outcome != SimBattleRunner.Outcome.LeftWon)
            {
                db.AddNotice(v.PlayerId, $"{bot.Name} tried to raid your caravan", "Your guard held. Nothing was lost.", replay);
                return false;
            }
        }
        if (!db.TakeCaravan(v.Id)) return false;
        Lost(v, guard, at, bot.Name, replay);
        return true;
    }

    /// <summary>A bot castle of another alliance, or null.</summary>
    MapCastleRow? BotCastle(string notTag) => db.ListMapIds("world_map_castle", "castle_id", Kingdom.Id).OrderBy(_ => Random.Shared.Next())
        .Select(id => db.GetMapCastle(Kingdom.Id, id)).FirstOrDefault(c => c != null && (notTag == "" || c.Tag != notTag));
    int BotPower(string playerId, MapCastleRow bot) => Math.Clamp((int)(WorldCastleRules.BestFivePower(db, heroes.Catalog, playerId) * WorldCastleRules.BotStrength(bot.Power)), 100, BotTeamGenerator.MaxTeamPower(heroes.Catalog));

    /// <summary>Keeps a few bots' caravans on the road, their guards measured by the player who looks.</summary>
    void BotUpkeep(string playerId, DateTime now)
    {
        int want = GameRules.BotCaravans;
        if (!Bots || !GameRules.Caravans || !GameRules.CaravanBots || db.Caravans().Count(v => v.Bot && v.Home > now) >= want) return;
        lock (Gate)
        {
            var bots = db.Caravans().Where(v => v.Bot).ToList();
            foreach (var old in bots.Where(v => v.Home <= now)) db.TakeCaravan(old.Id);
            var points = db.ListMapIds("world_map_site", "site_id", Kingdom.Id).Where(IsPoint).ToList();
            for (int n = bots.Count(v => v.Home > now); n < want && points.Count > 0; n++)
            {
                if (BotCastle("") is not { } bot || db.GetMapSite(Kingdom.Id, points[Random.Shared.Next(points.Count)]) is not { } p) return;
                bool resource = WorldPveRules.IsResource(p.Look);
                int loot = p.Level * (resource ? WorldPveRules.ResourcePerLevel(p.Look) : WorldPveRules.CoinPointCoinsPerLevel);
                var v = Make("", bot.Name, bot.Tag, resource ? p.Look : "coins", (int)MathF.Round(loot * GameRules.CaravanShare), p.X, p.Y, bot.X, bot.Y, now);
                if (Random.Shared.Next(2) == 0) v = v with { GuardPower = BotPower(playerId, bot), GuardFrom = now };
                db.AddCaravan(v);
            }
        }
    }

    // ---------------------------------------------------------------- what the game shows

    /// <summary>The day's raids and every caravan on the player's map.</summary>
    public object OnMap(string playerId, DateTime now)
    {
        BotUpkeep(playerId, now);
        string tag = db.AllianceTagOf(playerId);
        return new
        {
            used = Won(db, playerId, EventClock.Now), perDay = RaidsPerDay, load = GameRules.Caravans ? GameRules.CaravanShare : 0f,
            list = db.Caravans().Where(v => v.Home > now).Select(v => new
            {
                id = v.Id, name = v.Name, tag = v.Tag, kind = v.Kind, amount = v.Amount, fromX = v.FromX, fromY = v.FromY, toX = v.ToX, toY = v.ToY,
                startUtc = v.Start.ToString("O"), homeUtc = v.Home.ToString("O"), mine = v.PlayerId == playerId, ally = v.PlayerId != playerId && tag != "" && v.Tag == tag,
                // a guard on its way is only its owner's to know
                guardPower = v.Guarded(now) || v.PlayerId == playerId ? v.GuardPower : 0, honor = v.Guarded(now) ? HonorFor(v.GuardPower) : GameRules.CaravanHonor,
            }).ToList(),
        };
    }

    /// <summary>Development. again: today's raids are free again. mine: one sets off for them.</summary>
    public string? Debug(string playerId, string action)
    {
        switch (action)
        {
            case "again": db.ForgetActivity(playerId, DepotWin, EventClock.Now); return null;
            case "mine":
                var point = db.ListMapIds("world_map_site", "site_id", Kingdom.Id).Where(IsPoint).Select(id => db.GetMapSite(Kingdom.Id, id)!).FirstOrDefault();
                return point != null && SetOff(db, playerId, point, "food", 9000) != null ? null : "no_castle";
            default: return "unknown_action";
        }
    }
}
