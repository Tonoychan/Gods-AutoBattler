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

    // building rows are read, changed and written whole: one writer at a time (fights, placing and removing lineups)
    internal static readonly object BuildingLock = new();

    public static bool IsBuildingTarget(string targetId) =>
        !string.IsNullOrWhiteSpace(targetId)
        && targetId.StartsWith("b", StringComparison.OrdinalIgnoreCase);

    public WorldBuildingFightDto? TryResolveOnArrive(string playerId, WorldMarchRow march, MarchMeta? meta)
    {
        if (!IsBuildingTarget(march.TargetId)) return null;
        lock (BuildingLock) return Resolve(playerId, march, meta);
    }

    WorldBuildingFightDto Resolve(string playerId, WorldMarchRow march, MarchMeta? meta)
    {
        var rep = new WorldBuildingFightDto { marchId = march.Id, targetId = march.TargetId, resolvedOnServer = true };
        string shard = GameDatabase.DefaultShardId;
        var building = db.GetMapBuilding(shard, march.TargetId);
        if (building == null) return NoFight(rep, "Building not on server", "Sync the world map, then march again.");
        if (building.X != march.ToX || building.Y != march.ToY) return NoFight(rep, $"{building.Name} moved away", "Your squad is coming back.");

        var at = march.ArriveUtc;
        if (Ended(building, at)) { EndWindow(building, WindowEnd(building)); db.SaveMapBuilding(building, shard); }
        string tag = meta?.AllianceTag?.Trim() ?? "";
        string? why = tag.Length == 0 ? "Join an alliance to fight for Neutral-Buildings"
            : building.Shielded(at) ? "It's shielded"
            : !building.Locked(at) && building.OwnerTag == tag ? "Your alliance holds it"
            : building.Defenders.Any(d => d.PlayerId == playerId) ? "You already have a lineup in it: one slot per player"
            : null;
        if (why != null) return NoFight(rep, building.Name, why + ". Your squad is coming back.");

        var heroes = JsonSerializer.Deserialize<List<string>>(march.HeroesJson) ?? [];
        var attackers = WorldMarchFightTeams.BuildAttackers(db, catalog, playerId, heroes, meta?.SquadLoadout);
        if (attackers.Count == 0) return NoFight(rep, "Empty squad", "Your squad is coming back.");

        ServerBuildingGarrison.Ensure(building, WorldCastleRules.BestFivePower(db, catalog, playerId), BotTeamGenerator.MaxTeamPower(catalog));
        if (!building.Locked(at)) StartWindow(building, at);
        var w = building.Window;
        if (!w.Players.Contains(playerId)) w.Players.Add(playerId);
        int size = (int)building.Size;
        var foe = building.Defenders.FirstOrDefault(d => d.Tag != tag);
        if (foe != null && w.Beats.GetValueOrDefault(playerId) >= WorldBuildingRules.MaxDefeatsPerLock) foe = null;   // capped: an open slot is still free
        int slot = building.Defenders.Count;
        if (foe != null)
        {
            int defIndex = building.Defenders.IndexOf(foe);
            List<FightUnit> defenders;
            if (!string.IsNullOrEmpty(foe.PlayerId))
            {
                // a real player's lineup: their server heroes; a defence lineup loses the ones down or out marching
                var down = foe.MarchId.Length > 0 ? new Dictionary<string, DateTime>() : db.HeroesDown(foe.PlayerId, at);
                var away = foe.MarchId.Length > 0 ? new HashSet<string>() : db.ListMarches(foe.PlayerId).SelectMany(m => JsonSerializer.Deserialize<List<string>>(m.HeroesJson) ?? [])
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var defHeroes = foe.Lineup.Select(d => d.Hero).Where(h => !down.ContainsKey(h) && !away.Contains(h)).ToList();
                defenders = WorldMarchFightTeams.BuildAttackers(db, catalog, foe.PlayerId, defHeroes, foe.Lineup, isLeft: false);
            }
            else
                defenders = BotTeamGenerator.TeamOfPower(catalog, $"{building.Id}:{foe.Name}", Math.Max(100, foe.Power), villains: string.IsNullOrEmpty(foe.Tag));   // no alliance = its first guards
            long arriveTicks = at.ToUniversalTime().Ticks;
            int seed = unchecked((int)(arriveTicks ^ (arriveTicks >> 32)) ^ building.Id.GetHashCode() ^ defIndex);
            rep.won = defenders.Count == 0;
            if (defenders.Count > 0)
            {
                var sim = QuickBattleSim.RunMelee(attackers, defenders, new MeleeSimRequest { Seed = seed, MaxRounds = 30 });
                rep.won = sim.Outcome == SimBattleRunner.Outcome.LeftWon;
                rep.replayId = db.SaveReplay(playerId, sim.Record!, building.Name, db.PlayerName(playerId), foe.Name);
            }
            rep.title = (rep.won ? "Beat " : "Lost to ") + $"{Side(foe.Tag)} {foe.Name} · {building.Name}";
            rep.xpPerHero = (int)MathF.Round(WorldCastleRules.CastleXp * (rep.won ? 1f : WorldCastleRules.LossXp));
            foreach (var h in heroes) db.AddXp(playerId, h, rep.xpPerHero);
            rep.lines.Add($"+{rep.xpPerHero} XP to each hero");
            if (foe.PlayerId.Length > 0)
                db.AddNotice(foe.PlayerId, rep.won ? $"[{tag}] beat your {(foe.MarchId.Length > 0 ? "squad" : "lineup")} at {building.Name}" : $"Your {(foe.MarchId.Length > 0 ? "squad" : "lineup")} at {building.Name} held",
                    rep.won ? (foe.MarchId.Length > 0 ? $"Your squad is coming home; its heroes are down for {WorldPveRules.DownMinutes} min." : "Your alliance can win the slot back before the fight ends.") : $"[{tag}] attacked and lost.", rep.replayId);
            if (!rep.won)
            {
                if (foe.PlayerId.Length > 0) Activity.Report(db, foe.PlayerId, Activity.BuildingWin, target: building.Name + " held");
                rep.downHeroes = heroes;
                rep.lines.Add($"Your {heroes.Count} hero{(heroes.Count == 1 ? "" : "es")} are down for {WorldPveRules.DownMinutes} min.");
                CopyBuildingState(rep, building, playerId);
                db.SaveMapBuilding(building, shard);
                return rep;
            }
            w.Beats[playerId] = w.Beats.GetValueOrDefault(playerId) + 1;
            building.PlayerBeat = true;
            Activity.ReportWin(db, playerId, Activity.BuildingWin, rep.lines, building.Name);
            rep.coins = WorldBuildingRules.FightCoins[size];
            if (db.Grant(playerId, "coins", rep.coins) == null) log.LogWarning("Building fight coin grant failed for {Player}", playerId);
            rep.rewards.Add(new RewardLineDto { kind = "coins", amount = rep.coins });
            slot = defIndex;
            Leave(building, foe, at);
        }
        else if (building.Defenders.Count >= WorldBuildingRules.Slots)
            return NoFight(rep, building.Name, "No slot left for you. Your squad is coming back.");
        else
        {
            rep.won = true;
            rep.title = $"Took an empty slot · {building.Name}";
        }

        string name = db.GetPlayerCastle(playerId)?.Name ?? "Player";
        building.Defenders.Insert(Math.Min(slot, building.Defenders.Count), new BuildingDefenderSnap
        {
            Name = name, Tag = tag, IsPlayer = true, Power = Math.Max(0, meta?.SquadPower ?? 0), PlayerId = playerId, MarchId = march.Id, SinceUtc = at,
            Lineup = meta?.SquadLoadout ?? heroes.Select(h => new SquadHeroLoadout { Hero = h }).ToList(),
        });
        // it holds the slot until the window ends, then walks home
        db.SetMarchBack(march.Id, WindowEnd(building).AddSeconds(WorldMarchService.ReturnSeconds(march)));
        rep.lines.Add($"Your squad holds a slot until the fight ends. Most lineups then wins: {Count(building)}.");
        CopyBuildingState(rep, building, playerId);
        db.SaveMapBuilding(building, shard);
        log.LogInformation("Building {Id}: {Player} [{Tag}] took a slot ({Count})", building.Id, playerId, tag, Count(building));
        return rep;
    }

    static WorldBuildingFightDto NoFight(WorldBuildingFightDto rep, string title, string line)
    {
        rep.noFight = true;
        rep.title = title;
        rep.lines.Add(line);
        return rep;
    }

    static DateTime WindowEnd(MapBuildingRow b) => DateTime.Parse(b.LockUntilUtc!, null, DateTimeStyles.RoundtripKind).ToUniversalTime();
    static bool Ended(MapBuildingRow b, DateTime at) => !string.IsNullOrEmpty(b.LockUntilUtc) && WindowEnd(b) <= at;
    static string Side(string tag) => tag.Length == 0 ? "Guards" : $"[{tag}]";

    /// <summary>Lineups inside by alliance, most first: "[VJR] 3 · [ZZZ] 2".</summary>
    static string Count(MapBuildingRow b)
    {
        var parts = b.Defenders.GroupBy(d => d.Tag).OrderByDescending(g => g.Count()).Select(g => $"{Side(g.Key)} {g.Count()}").ToList();
        return parts.Count == 0 ? "nobody inside" : string.Join(" · ", parts);
    }

    /// <summary>The first hit starts the fixed 2 h window; lineups already inside start counting hold time now.</summary>
    static void StartWindow(MapBuildingRow b, DateTime at)
    {
        b.LockUntilUtc = at.AddHours(WorldBuildingRules.LockHours).ToString("O");
        b.Window = new BuildingWindowSnap();
        b.PlayerBeat = false;
        foreach (var d in b.Defenders)
        {
            d.SinceUtc = at;
            if (d.PlayerId.Length > 0 && !b.Window.Players.Contains(d.PlayerId)) b.Window.Players.Add(d.PlayerId);
        }
    }

    /// <summary>A lineup leaves its slot: its alliance keeps the time it held; a beaten squad walks home with its heroes down.</summary>
    void Leave(MapBuildingRow b, BuildingDefenderSnap d, DateTime at)
    {
        b.Window.Held[d.Tag] = b.Window.Held.GetValueOrDefault(d.Tag) + Math.Max(0, (at - d.SinceUtc).TotalSeconds);
        b.Defenders.Remove(d);
        if (d.MarchId.Length == 0) return;
        var m = db.ListMarches(d.PlayerId).FirstOrDefault(x => x.Id == d.MarchId);
        if (m != null) db.SetMarchBack(m.Id, at.AddSeconds(WorldMarchService.ReturnSeconds(m)));
        db.SetHeroesDown(d.PlayerId, d.Lineup.Select(l => l.Hero).ToList(), at.AddMinutes(WorldCastleRules.DownMinutes));
    }

    /// <summary>Most lineups wins. A tie keeps the holder; an unowned building goes to the tied alliance that held slots longest.</summary>
    static string Winner(MapBuildingRow b)
    {
        var counts = b.Defenders.GroupBy(d => d.Tag).Select(g => (tag: g.Key, n: g.Count())).ToList();
        if (counts.Count == 0) return b.OwnerTag;
        int top = counts.Max(c => c.n);
        var tied = counts.Where(c => c.n == top).Select(c => c.tag).ToList();
        if (tied.Count == 1) return tied[0];
        if (b.OwnerTag.Length > 0) return b.OwnerTag;
        return tied.Where(t => t.Length > 0).OrderByDescending(t => b.Window.Held.GetValueOrDefault(t)).FirstOrDefault() ?? "";
    }

    /// <summary>
    /// Every request's tick: fight windows past their 2 h mark end, and lineups that don't belong leave
    /// (outside a fight only the holder's; a player's lineup when they changed alliance).
    /// </summary>
    public void Tick(DateTime now)
    {
        string shard = GameDatabase.DefaultShardId;
        lock (BuildingLock)
        {
            Dictionary<string, string>? tags = null;
            foreach (var id in db.ListMapIds("world_map_building", "building_id", shard))
            {
                var b = db.GetMapBuilding(shard, id);
                if (b == null) continue;
                bool changed = false;
                if (Ended(b, now)) { EndWindow(b, WindowEnd(b)); changed = true; }
                tags ??= db.ListPlayerCastles().ToDictionary(p => p.PlayerId, p => p.Tag?.Trim() ?? "");
                foreach (var d in b.Defenders.Where(d => d.Tag.Length == 0 && d.PlayerId.Length > 0)) { d.Tag = b.OwnerTag; changed = true; }   // lineups saved before they had a tag
                bool fight = !string.IsNullOrEmpty(b.LockUntilUtc);
                changed |= b.Defenders.RemoveAll(d =>
                    (d.MarchId.Length == 0 && d.PlayerId.Length > 0 && tags.GetValueOrDefault(d.PlayerId, "") != d.Tag)
                    || (!fight && d.Tag != b.OwnerTag)) > 0;
                if (changed) db.SaveMapBuilding(b, shard);
            }
        }
    }

    /// <summary>The 2 h mark: the winner holds it, every lineup inside goes home and a 1-day shield starts.</summary>
    void EndWindow(MapBuildingRow b, DateTime at)
    {
        foreach (var d in b.Defenders) b.Window.Held[d.Tag] = b.Window.Held.GetValueOrDefault(d.Tag) + Math.Max(0, (at - d.SinceUtc).TotalSeconds);
        string winner = Winner(b), was = b.OwnerTag, count = Count(b);
        bool changed = winner != was;
        string result = changed ? (winner.Length == 0 ? $"{b.Name} stays unowned" : $"[{winner}] captured {b.Name}")
                                : (winner.Length == 0 ? $"The guards kept {b.Name}" : $"[{winner}] kept {b.Name}");
        int size = (int)b.Size;
        var players = db.ListPlayerCastles();
        if (changed && winner.Length > 0)
            foreach (var p in players.Where(p => (p.Tag?.Trim() ?? "") == winner))
            {
                // every member gets a share; members who beat a lineup in the fight get the exclusive gems
                db.Grant(p.PlayerId, "coins", WorldBuildingRules.MemberCoins[size]);
                bool beat = b.Window.Beats.GetValueOrDefault(p.PlayerId) > 0;
                if (beat) db.Grant(p.PlayerId, "gems", WorldBuildingRules.ExclusiveGems[size]);
                db.AddNotice(p.PlayerId, $"Your alliance captured {b.Name}",
                    $"[{winner}] holds {b.Name}. +{WorldBuildingRules.MemberCoins[size]:N0} coins" + (beat ? $" and {WorldBuildingRules.ExclusiveGems[size]} gems for beating a lineup." : "."));
            }
        foreach (var pid in b.Window.Players)
            db.AddNotice(pid, $"The fight for {b.Name} is over",
                $"{result}. Final count: {count}. Every lineup inside went home. {b.Name} is shielded for {WorldBuildingRules.ShieldHours} h.");
        b.OwnerTag = winner;
        b.Defenders.Clear();   // squads holding slots already walk home at the window end (their march's back time)
        b.LockUntilUtc = null;
        b.AttackerTag = "";
        b.PlayerBeat = false;
        b.Window = new BuildingWindowSnap();
        b.ShieldUntilUtc = at.AddHours(WorldBuildingRules.ShieldHours).ToString("O");
        log.LogInformation("Building {Id}: {Result} ({Count})", b.Id, result, count);
    }

    /// <summary>Defenders as one viewer sees them: isPlayer = their own lineup, beatenBy "me" = beaten by them.</summary>
    public static List<BuildingDefenderWireDto> DefendersWire(MapBuildingRow b, string viewerId) =>
        b.Defenders.Select(d => new BuildingDefenderWireDto
        {
            name = d.Name,
            tag = d.Tag,
            isPlayer = d.PlayerId.Length > 0 && d.PlayerId == viewerId,
            stationed = d.MarchId.Length > 0,
            power = d.Power,
        }).ToList();

    /// <summary>Places the player's Building Defence lineup on a building their alliance holds (moving it from another one).</summary>
    public (string? error, List<BuildingDefenderWireDto>? defenders) Defend(string playerId, string buildingId, List<SquadHeroLoadout>? lineup, int power)
    {
        var bad = WorldMapService.CleanLineup(db, playerId, lineup, out var clean);
        if (bad != null) return (bad, null);
        if (clean.Count == 0) return ("empty", null);
        string tag = db.GetPlayerCastle(playerId)?.Tag?.Trim() ?? "";
        string shard = GameDatabase.DefaultShardId;
        var now = DateTime.UtcNow;
        lock (BuildingLock)
        {
            var b = db.GetMapBuilding(shard, buildingId);
            if (b == null) return ("not_found", null);
            if (tag.Length == 0 || b.OwnerTag != tag) return ("not_your_alliance", null);
            if (b.Locked(now)) return ("locked", null);
            var old = FindPlacement(shard, playerId);
            if (old != null && old.Id != b.Id && old.Locked(now)) return ("old_locked", null);
            var mine = b.Defenders.FirstOrDefault(d => d.PlayerId == playerId && d.MarchId.Length == 0);
            if (mine == null && b.Defenders.Count >= WorldBuildingRules.Slots) return ("full", null);
            if (old != null && old.Id != b.Id)
            {
                old.Defenders.RemoveAll(d => d.PlayerId == playerId);
                db.SaveMapBuilding(old, shard);
            }
            string name = db.GetPlayerCastle(playerId)?.Name ?? "Player";
            // shortcut: power is the client's number, shown only (the fight builds the real heroes); compute it here when power drives rules
            if (mine == null) b.Defenders.Add(mine = new BuildingDefenderSnap { PlayerId = playerId });
            mine.Name = name;
            mine.Tag = tag;
            mine.IsPlayer = true;
            mine.Power = Math.Max(0, power);
            mine.Lineup = clean;
            db.SaveMapBuilding(b, shard);
            return (null, DefendersWire(b, playerId));
        }
    }

    /// <summary>Takes a lineup off a building the player's alliance holds: their own, or (shortcut below) a member's.</summary>
    public (string? error, List<BuildingDefenderWireDto>? defenders) RemoveDefender(string playerId, string buildingId, int index)
    {
        string tag = db.GetPlayerCastle(playerId)?.Tag?.Trim() ?? "";
        string shard = GameDatabase.DefaultShardId;
        lock (BuildingLock)
        {
            var b = db.GetMapBuilding(shard, buildingId);
            if (b == null) return ("not_found", null);
            if (tag.Length == 0 || b.OwnerTag != tag) return ("not_your_alliance", null);
            if (b.Locked(DateTime.UtcNow)) return ("locked", null);
            if (index < 0 || index >= b.Defenders.Count || b.Defenders[index].MarchId.Length > 0) return ("bad_index", null);
            // shortcut: any member may remove another member's lineup (ranks live on the device until alliances are online, step 6)
            b.Defenders.RemoveAt(index);
            db.SaveMapBuilding(b, shard);
            return (null, DefendersWire(b, playerId));
        }
    }

    /// <summary>The building holding this player's lineup, if any (one at a time).</summary>
    MapBuildingRow? FindPlacement(string shard, string playerId) =>
        db.ListMapIds("world_map_building", "building_id", shard).Select(id => db.GetMapBuilding(shard, id))
            .FirstOrDefault(x => x != null && x.Defenders.Any(d => d.PlayerId == playerId && d.MarchId.Length == 0));

    static void CopyBuildingState(WorldBuildingFightDto rep, MapBuildingRow b, string viewerId)
    {
        rep.ownerTag = b.OwnerTag;
        rep.shieldUntilUtc = b.ShieldUntilUtc ?? "";
        rep.lockUntilUtc = b.LockUntilUtc ?? "";
        rep.attackerTag = b.AttackerTag;
        rep.playerBeat = b.PlayerBeat;
        rep.defenders = DefendersWire(b, viewerId);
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
    public string replayId { get; set; } = "";
}

sealed class BuildingDefenderWireDto
{
    public string name { get; set; } = "";
    public string tag { get; set; } = "";
    public bool isPlayer { get; set; }
    public bool stationed { get; set; }
    public int power { get; set; }
}