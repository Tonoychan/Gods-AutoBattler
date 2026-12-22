using System.Text.Json;
using BattleSim;

/// <summary>
/// Step 6.5: alliance wars on the server (async, same rules as Unity LocalAllianceService.Wars). From alliance level 5
/// a war starts: 20 h preparation, 24 h battle. The enemy is the real alliance closest in power (its members' Castle
/// Defence lineups, as the server has them), else a bot alliance from the map. Each member has 2 attacks; the device
/// runs the fight and reports its stars. The enemy's attacks on us are rolled minute by minute. Attackers share the
/// spoils when it ends.
/// </summary>
sealed partial class WorldAllianceService
{
    public const int WarAttacks = 2, WarWinCoins = 600, WarLossCoins = 150;
    public const double WarPrepHours = 20, WarBattleHours = 24;
    static readonly JsonSerializerOptions LineupJson = new() { PropertyNameCaseInsensitive = true };
    static readonly (int x, int y)[] DefenceCells = { (0, 1), (0, 3), (1, 0), (1, 2), (2, 1) };   // Unity LocalAllianceService.DefenceCells

    string WarKey(GameDatabase.AllianceRow a, AllianceSharedState sh) => a.Id + ":" + sh.war.prepEnds;

    bool WarUpkeep(GameDatabase.AllianceRow a, AllianceSharedState sh)
    {
        if (a.Level < WarLevel) return false;
        var w = sh.war;
        long now = DateTime.UtcNow.Ticks;
        if (w.prepEnds == 0) return NewWar(a, sh, DateTime.UtcNow);
        bool changed = SimulateEnemy(a, w, Math.Min(now, w.battleEnds));
        if (!w.settled && now >= w.battleEnds)
        {
            SettleWar(a, sh);
            NewWar(a, sh, DateTime.UtcNow);
            return true;
        }
        return changed;
    }

    bool NewWar(GameDatabase.AllianceRow a, AllianceSharedState sh, DateTime from)
    {
        int ours = db.ListAllianceMembers(a.Id).Count;
        int take = Math.Clamp(ours, 3, 10);
        var castles = db.ListPlayerCastles().ToDictionary(c => c.PlayerId);
        int myPower = db.ListAllianceMembers(a.Id).Sum(m => castles.TryGetValue(m.PlayerId, out var c) ? c.Power : 0);

        // real alliances first (their members' castle defences), then the map's bot alliances
        var foes = new List<(string name, string tag, int emblem, int color, int power, Func<List<AllianceDefenderDto>> defenders)>();
        foreach (var x in db.ListAlliances(Shard).Where(x => x.Id != a.Id))
        {
            var members = db.ListAllianceMembers(x.Id).Select(m => castles.GetValueOrDefault(m.PlayerId)).Where(c => c != null).ToList();
            if (members.Count > 0)
                foes.Add((x.Name, x.Tag, x.Emblem, x.Color, members.Sum(c => c!.Power),
                    () => members.OrderByDescending(c => c!.Power).Take(take).Select(c => RealDefender(c!)).Where(d => d.team.Count > 0).ToList()));
        }
        if (foes.Count == 0)
            foreach (var g in db.ListMapIds("world_map_castle", "castle_id", Shard).Select(id => db.GetMapCastle(Shard, id))
                         .Where(c => c != null && c.Tag.Length > 0 && c.Tag != a.Tag).GroupBy(c => c!.Tag))
            {
                var bots = g.ToList();
                int seed = g.Key.GetHashCode();
                foes.Add(($"Clan {g.Key}", g.Key, Math.Abs(seed) % 8, Math.Abs(seed / 8) % 8, bots.Sum(c => c!.Power),
                    () => bots.OrderByDescending(c => c!.Power).Take(take).Select(c => BotDefender(c!.Id, c.Name, c.Power)).ToList()));
            }
        if (foes.Count == 0) return false;
        var pick = foes.OrderBy(f => Math.Abs(f.power - myPower)).Take(3).OrderBy(_ => Random.Shared.Next()).First();
        var enemies = pick.defenders();
        if (enemies.Count == 0) return false;
        sh.war = new AllianceWarDto
        {
            prepEnds = from.AddHours(WarPrepHours).Ticks, battleEnds = from.AddHours(WarPrepHours + WarBattleHours).Ticks,
            enemyName = pick.name, enemyTag = pick.tag, enemyEmblem = pick.emblem, enemyColor = pick.color, enemies = enemies,
            wins = sh.war.wins, losses = sh.war.losses, lastSim = from.AddHours(WarPrepHours).Ticks,
        };
        foreach (var m in db.ListAllianceMembers(a.Id))
            db.AddNotice(m.PlayerId, $"War declared on [{pick.tag}]",
                $"We are at war with [{pick.tag}] {pick.name}. Battle day starts in {WarPrepHours:0} hours: set your Lineup and use your attacks.");
        return true;
    }

    /// <summary>A real player's Castle Defence lineup at their server levels, stars and skills.</summary>
    AllianceDefenderDto RealDefender(GameDatabase.PlayerCastle c)
    {
        var lineup = JsonSerializer.Deserialize<List<SquadHeroLoadout>>(c.DefenceJson, LineupJson) ?? [];
        var progress = db.GetHeroes(c.PlayerId)?.Progress ?? [];
        var levels = db.GetSkills(c.PlayerId)?.Levels ?? [];
        var team = new List<DefenceUnitDto>();
        foreach (var (h, i) in lineup.Take(DefenceCells.Length).Select((h, i) => (h, i)))
        {
            var p = progress.FirstOrDefault(x => string.Equals(x.Hero, h.Hero, StringComparison.OrdinalIgnoreCase));
            var skills = (h.Equipped ?? []).Where(s => !string.IsNullOrEmpty(s)).Select(s => s!).ToArray();
            team.Add(new DefenceUnitDto
            {
                hero = h.Hero, cell = new CellDto { x = DefenceCells[i].x, y = DefenceCells[i].y }, level = Math.Max(1, p.Level), rarity = p.Rarity, skills = skills,
                skillLevel = skills.Length == 0 ? 1 : (int)Math.Round(skills.Average(s => Math.Max(1, levels.FirstOrDefault(l => l.Id == s)?.Level ?? 1))),
            });
        }
        return new AllianceDefenderDto { memberId = "u:" + c.PlayerId, name = c.Name, hero = c.Avatar, power = c.Power, team = team };
    }

    /// <summary>A generated defence for a bot castle, matched to its power (Unity LocalAllianceService.BotDefence).</summary>
    AllianceDefenderDto BotDefender(string id, string name, int power)
    {
        var rng = new Random(id.GetHashCode() ^ power);
        var heroes = pool.Heroes.OrderBy(_ => rng.Next()).Take(5).ToList();
        var skills = pool.Skills.OrderBy(_ => rng.Next()).ToList();
        float factor = Math.Max(1f, (power / 5f - 260f) / 340f);
        int rarity = 0, level = 1;
        for (int r = 0; r <= 5; r++)
        {
            rarity = r;
            level = Math.Max(1, (int)Math.Round((factor / (1f + 0.15f * r) - 1f) / 0.04f) + 1);
            if (level <= Progression.LevelCap((Rarity)r)) break;
        }
        level = Math.Min(level, Progression.LevelCap((Rarity)rarity));
        int skillLevel = Math.Clamp(1 + power / 4000, 1, Progression.MaxSkillLevel);
        var team = heroes.Select((h, i) => new DefenceUnitDto
        {
            hero = h, cell = new CellDto { x = DefenceCells[i].x, y = DefenceCells[i].y }, level = level, rarity = rarity, skillLevel = skillLevel,
            skills = skills.Count == 0 ? [] : [skills[(i * 2) % skills.Count], skills[(i * 2 + 1) % skills.Count]],
        }).ToList();
        return new AllianceDefenderDto { memberId = "b:" + id, name = name, hero = heroes.FirstOrDefault() ?? "", power = power, team = team };
    }

    static int BotStars(int attacker, int defender)
    {
        double roll = Random.Shared.NextDouble() * 0.6 + attacker / (double)Math.Max(1, defender) * 0.5;
        return roll > 1.05 ? 3 : roll > 0.8 ? 2 : roll > 0.55 ? 1 : 0;
    }

    /// <summary>The enemy attacks our members, about 1.6 times each over the battle day (Unity SimulateWar).</summary>
    bool SimulateEnemy(GameDatabase.AllianceRow a, AllianceWarDto w, long until)
    {
        if (w.settled || until <= w.lastSim) return false;
        int minutes = (int)((until - w.lastSim) / TimeSpan.TicksPerMinute);
        if (minutes <= 0) return false;
        w.lastSim += minutes * TimeSpan.TicksPerMinute;
        var castles = db.ListPlayerCastles().ToDictionary(c => c.PlayerId);
        var ours = db.ListAllianceMembers(a.Id).Select(m => castles.TryGetValue(m.PlayerId, out var c) ? c.Power : 0).ToList();
        if (ours.Count == 0) return true;
        int max = 3 * ours.Count;
        for (int t = 0; t < minutes; t++)
            foreach (var d in w.enemies)
            {
                if (w.theirStars >= max) return true;
                if (Random.Shared.NextDouble() >= 0.0011) continue;
                w.theirStars = Math.Min(max, w.theirStars + Math.Max(0, BotStars(d.power, Math.Max(1, ours[Random.Shared.Next(ours.Count)])) - 1));
            }
        return true;
    }

    void SettleWar(GameDatabase.AllianceRow a, AllianceSharedState sh)
    {
        var w = sh.war;
        w.settled = true;
        bool won = w.ourStars > w.theirStars;
        if (won) w.wins++; else w.losses++;
        string key = WarKey(a, sh);
        var attackers = new List<string>();
        foreach (var m in db.ListAllianceMembers(a.Id))
        {
            var p = Player(m.PlayerId);
            bool fought = p.warKey == key && p.warAttacks > 0;
            if (fought) { attackers.Add(m.PlayerId); Pay(m.PlayerId, won ? WarWinCoins : WarLossCoins, 0); }
            db.AddNotice(m.PlayerId, won ? $"Alliance war won vs [{w.enemyTag}]" : $"Alliance war lost vs [{w.enemyTag}]",
                $"Final score {w.ourStars} stars to {w.theirStars} against [{w.enemyTag}] {w.enemyName}. " +
                (fought ? $"You attacked: {(won ? WarWinCoins : WarLossCoins)} alliance coins and a gift chest are yours."
                        : "You didn't attack this time, so there's no share of the spoils."));
        }
        GiftTo(attackers, "Alliance war", won ? "war won" : "war fought");
        AddXp(a, won ? 400 : 100);
    }

    static bool InBattle(AllianceWarDto w) { long now = DateTime.UtcNow.Ticks; return w.prepEnds > 0 && now >= w.prepEnds && now < w.battleEnds; }

    public string? StartWarAttack(string playerId, string defenderId)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            if (a.Level < WarLevel) return $"Wars open at alliance level {WarLevel}";
            var sh = Shared(a);
            var w = sh.war;
            if (!InBattle(w)) return w.prepEnds > DateTime.UtcNow.Ticks ? "The battle day hasn't started yet" : "No war right now";
            if (w.enemies.All(d => d.memberId != defenderId)) return "That defender is gone";
            var p = Player(playerId);
            string key = WarKey(a, sh);
            if (p.warKey != key && TiedElsewhere(playerId, a, WarTie) is { } elsewhere) return elsewhere;   // keeps their attacks in the first war
            if (p.warKey != key) { p.warKey = key; p.warAttacks = 0; }
            if (p.warAttacks >= WarAttacks) return "You have used your attacks in this war";
            if (!Tie(playerId, a, WarTie, new DateTime(w.battleEnds, DateTimeKind.Utc))) return TiedElsewhere(playerId, a, WarTie);
            p.warAttacks++;
            StartFight(p, "war:" + defenderId);
            db.SetAlliancePlayer(playerId, p);
            return null;
        }
    }

    public string? ReportWar(string playerId, int stars)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            var p = Player(playerId);
            if (TiedElsewhere(playerId, a, WarTie) is { } tied) return tied;
            string defenderId = p.fight.StartsWith("war:", StringComparison.Ordinal) ? p.fight[4..] : "";
            if (!TakeFight(p, "war:")) return "No war fight to report";
            var sh = Shared(a);
            var d = sh.war.enemies.Find(x => x.memberId == defenderId);
            // shortcut: the device reports the stars; run the war fight on the server (battle-sim) to trust it
            int gained = d == null || sh.war.settled ? 0 : Math.Max(0, Math.Clamp(stars, 0, 3) - d.starsLost);
            if (d != null) d.starsLost = Math.Max(d.starsLost, Math.Clamp(stars, 0, 3));
            sh.war.ourStars += gained;
            p.weeklyPoints += 50 * gained;
            db.SetAlliancePlayer(playerId, p);
            db.SetAllianceShared(a.Id, sh);
            return null;
        }
    }
}

/// <summary>Unity AllianceWar (attacksUsed is filled in per player).</summary>
sealed class AllianceWarDto
{
    public long prepEnds { get; set; }
    public long battleEnds { get; set; }
    public string enemyName { get; set; } = "";
    public string enemyTag { get; set; } = "";
    public int enemyEmblem { get; set; }
    public int enemyColor { get; set; }
    public List<AllianceDefenderDto> enemies { get; set; } = [];
    public int ourStars { get; set; }
    public int theirStars { get; set; }
    public int attacksUsed { get; set; }
    public bool settled { get; set; }
    public int wins { get; set; }
    public int losses { get; set; }
    public long lastSim { get; set; }
}

sealed class AllianceDefenderDto
{
    public string memberId { get; set; } = "";
    public string name { get; set; } = "";
    public string hero { get; set; } = "";
    public int power { get; set; }
    public List<DefenceUnitDto> team { get; set; } = [];
    public int starsLost { get; set; }
}

sealed class DefenceUnitDto
{
    public string hero { get; set; } = "";
    public CellDto cell { get; set; } = new();
    public int level { get; set; } = 1;
    public int rarity { get; set; }
    public int skillLevel { get; set; } = 1;
    public string[] skills { get; set; } = [];
}

sealed class CellDto
{
    public int x { get; set; }
    public int y { get; set; }
}
