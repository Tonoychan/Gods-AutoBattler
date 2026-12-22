using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Player-Castle fights: attacking bot castles, bots attacking the player, shields and auto-teleport.</summary>
public partial class LocalWorldService
{
    public int Honor => s.honor;
    public int DefencePoints => s.defencePoints;

    /// <summary>Pull honor / defence from <c>GET /world/shard</c> when the server owns castle rewards (5.9).</summary>
    public void SyncCastleStatsFromServer(int honor, int defencePoints)
    {
        if (s.honor == honor && s.defencePoints == defencePoints) return;
        s.honor = Math.Max(0, honor);
        s.defencePoints = Math.Max(0, defencePoints);
        Save();
    }

    /// <summary>The player's castle defends with its own Castle Defence lineup, minus heroes that are down or out marching.</summary>
    public List<LineupEntry> Defence()
    {
        var away = new HashSet<string>(s.marches.SelectMany(m => m.heroes));
        var copy = new PlayerLineup { entries = s.castleDefence.team.ToList() };
        copy.Sanitize();
        return copy.entries.Where(e => DownUntil(e.hero) == 0 && !away.Contains(e.hero) && !HeroDuties.IsBusy(e.hero)).ToList();
    }

    public bool IsAlly(MapCastle c) => !c.isPlayer && !string.IsNullOrEmpty(c.tag) && c.tag == Player.tag;

    /// <summary>A bot castle's defenders: five heroes levelled until they reach its power, without skills, as the
    /// server's (BotTeamGenerator): their power counts the heroes only.</summary>
    public List<CustomBattle.Unit> CastleTeam(MapCastle c)
    {
        var team = TeamOfPower(c.id, Mathf.RoundToInt(c.power * SquadShare()));
        foreach (var u in team) { u.skills = new string[0]; u.useUnique = false; }
        return team;
    }

    /// <summary>
    /// Castle power is account power (heroes, skills, buildings); a squad is a slice of it. Bots get the player's slice:
    /// their five strongest heroes, whatever squad they send (world-server WorldCastleRules.BestFivePower).
    /// </summary>
    static float SquadShare()
    {
        int total = PlayerPower.Total();
        int squad = BestFivePower();
        return total <= 0 || squad <= 0 ? 0.1f : Mathf.Clamp((float)squad / total, 0.02f, 1f);
    }

    static int BestFivePower() => PlayerInventory.Current.OwnedHeroes(GameCatalog.Instance).Select(h => PlayerPower.HeroPower(h)).OrderByDescending(p => p).Take(5).Sum();

    /// <summary>Notes an attack on a castle. Enough in an hour: it teleports to a random empty spot under a shield. True when it moved.</summary>
    bool Hit(MapCastle c, long at)
    {
        if (c.isPlayer) BurnTo(at);   // older hits are dropped below: take their losses first
        c.hits.RemoveAll(h => h < at - TimeSpan.FromHours(1).Ticks);
        c.hits.Add(at);
        if (c.hits.Count < WorldRules.HitsToTeleport) return false;
        c.hits.Clear();
        Teleport(c, unchecked((int)at));
        c.shieldUntil = at + TimeSpan.FromHours(WorldRules.ShieldHours).Ticks;
        return true;
    }

    /// <summary>Moves a castle to a random spot clear of everything else (also for the manual teleport later).</summary>
    public void Teleport(MapCastle c, int seed)
    {
        var p = FreeSpot(seed, c);
        c.x = p.x; c.y = p.y;
    }

    /// <summary>A random tile more than 4 tiles from every castle (but <paramref name="except"/>) and site.</summary>
    Vector2Int FreeSpot(int seed, MapCastle except = null, int zone = -1)
    {
        var rng = new System.Random(seed);
        int zs = s.size / Zones;
        for (int t = 0; t < 2000; t++)
        {
            int x = 3 + rng.Next(s.size - 6), y = 3 + rng.Next(s.size - 6);
            if (zone >= 0) { x = Mathf.Clamp(zone % Zones * zs + rng.Next(zs), 3, s.size - 4); y = Mathf.Clamp(zone / Zones * zs + rng.Next(zs), 3, s.size - 4); }
            bool Near(int ox, int oy) => Mathf.Abs(ox - x) <= 4 && Mathf.Abs(oy - y) <= 4;
            if (s.castles.Any(o => o != except && Near(o.x, o.y)) || s.sites.Any(o => Near(o.x, o.y))) continue;
            return new Vector2Int(x, y);
        }
        return except != null ? new Vector2Int(except.x, except.y) : new Vector2Int(3, 3);
    }

    /// <summary>Apply a server-resolved castle fight (step 5.4). Wallet coins/xp/honor already on server where noted.</summary>
    public WorldReport ApplyServerCastleFight(WorldServer.WorldCastleFightWire fight)
    {
        var rep = new WorldReport
        {
            noFight = fight.noFight,
            won = fight.won,
            title = fight.title,
            replay = fight.replayId ?? "",
        };
        if (fight.lines != null) rep.lines.AddRange(fight.lines);
        if (fight.rewards != null)
            foreach (var rw in fight.rewards)
            {
                if (rw.amount <= 0) continue;
                if (rw.kind == "coins") rep.rewards.Add(RewardItem.Coins(rw.amount));
                else if (rw.kind is "food" or "wood" or "stone")
                {
                    rep.rewards.Add(RewardItem.Of(rw.kind == "food" ? SaveSync.Currency.Food : rw.kind == "wood" ? SaveSync.Currency.Wood : SaveSync.Currency.Stone, rw.amount));
                    _ = SaveSync.SyncWalletAsync();   // the server moved them: pick up the new wallet
                }
            }

        if (!fight.noFight)
        {
            HeroFights.RecordFight(fight.targetId, fight.won);
            // shortcut: the server sends no rounds; the squad comes from our copy of the march (else the downed heroes)
            var march = s.marches.FirstOrDefault(x => !string.IsNullOrEmpty(fight.marchId) && x.marchId == fight.marchId);
            AttackReport(Castle(fight.targetId), fight.won, march?.heroes ?? (IEnumerable<string>)fight.downHeroes, 0,
                fight.won ? Gained(rep) : "Squad down", rep);
        }
        if (!fight.noFight && fight.won)
        {
            s.honor += fight.honor;
            var target = Castle(fight.targetId);
            if (target != null && fight.targetTeleported)
            {
                target.x = fight.targetX;
                target.y = fight.targetY;
                target.shieldUntil = System.DateTime.UtcNow.AddHours(WorldRules.ShieldHours).Ticks;
                target.hits.Clear();
            }
            else target?.hits.Add(DateTime.UtcNow.Ticks);   // burns at once; the next map load brings the server's own time
        }
        else if (!fight.noFight && !fight.won && fight.downHeroes != null && fight.downHeroes.Length > 0)
            PutDown(fight.downHeroes, System.DateTime.UtcNow.Ticks);
        if (fight.noFight) MailOutcome(rep);

        Save();
        return rep;
    }

    /// <summary>The player's squad reached a bot castle.</summary>
    WorldReport FightCastle(March m, MapCastle target, List<LineupEntry> squad)
    {
        var rep = new WorldReport();
        if (target.x != m.toX || target.y != m.toY) { rep.noFight = true; rep.title = $"{target.name} moved away"; rep.lines.Add("Your squad is coming back."); return rep; }
        if (target.Shielded(m.arrive)) { rep.noFight = true; rep.title = $"{target.name} is shielded"; rep.lines.Add("Your squad is coming back."); return rep; }

        int seed = unchecked((int)(m.arrive ^ (m.arrive >> 32)) ^ target.id.GetHashCode());
        var res = QuickBattle.Run(new CustomBattle.Request { enemies = CastleTeam(target), playerTeam = squad, enemyName = target.name, maxRounds = 30 }, seed);
        rep.won = res.LeftWon;
        rep.replay = KeepReplay(res, target.name, target.name);
        HeroFights.RecordFight(target.id, rep.won);
        rep.title = (rep.won ? "Victory · " : "Defeat · ") + target.name;
        if (rep.won)
        {
            var loot = WorldRules.BotLoot(target.power);
            int honor = WorldRules.HonorPerWin + Mathf.RoundToInt(target.power * SquadShare()) / WorldRules.PowerPerExtraHonor;
            PlayerInventory.Current.AddCoins(loot.coins);
            s.honor += honor;
            rep.rewards.Add(RewardItem.Coins(loot.coins));
            foreach (var (c, n) in new[] { (SaveSync.Currency.Food, loot.food), (SaveSync.Currency.Wood, loot.wood), (SaveSync.Currency.Stone, loot.stone) })
            {
                PlayerInventory.Current.AddResource(c, n, "raid");
                rep.rewards.Add(RewardItem.Of(c, n));
            }
            rep.lines.Add($"+{honor} Honor");
            if (Hit(target, m.arrive)) rep.lines.Add($"{target.name} was hit {WorldRules.HitsToTeleport} times this hour and teleported away.");
        }
        else
        {
            PutDown(squad.Select(e => e.hero), m.arrive);
            rep.lines.Add($"{(squad.Count == 1 ? "Your hero is" : $"Your {squad.Count} heroes are")} down for {WorldRules.DownMinutes} min.");
        }
        int xp = Mathf.RoundToInt(WorldRules.CastleXp * (rep.won ? 1f : WorldRules.LossXp));
        foreach (var e in squad) PlayerHeroes.Current.AddXp(e.hero, xp, false);
        PlayerHeroes.Current.Save();
        HeroFights.Count(squad.Select(e => e.hero));
        rep.lines.Add($"+{xp} XP to each hero");
        AttackReport(target, rep.won, squad.Select(e => e.hero), res.rounds,
            rep.won ? Gained(rep) : "Squad down", rep);
        return rep;
    }

    /// <summary>Your attack on a castle, as a Mail report (Reports tab), like the ones for attacks on you.</summary>
    void AttackReport(MapCastle target, bool won, IEnumerable<string> heroes, int rounds, string delta, WorldReport rep)
    {
        if (target == null) return;
        AttackReport(target.name, target.avatar, CastleTeam(target), target.power, won, heroes, rounds, delta, false, rep);
    }

    /// <summary>"+140 coins, +500 Food": a raid's loot for the mail row (LootView draws it).</summary>
    static string Gained(WorldReport rep) => rep.rewards.Count == 0 ? "Won"
        : string.Join(", ", rep.rewards.Select(r => $"+{r.amount:N0} {(r.kind == RewardKind.Coins ? "coins" : r.kind.ToString())}"));

    /// <summary>Your attack on anything (castle, beast, Coin Point) as a Mail report; <paramref name="pve"/>: not a player (no Player card).</summary>
    void AttackReport(string name, string face, List<CustomBattle.Unit> team, int power, bool won, IEnumerable<string> heroes,
        int rounds, string delta, bool pve, WorldReport rep, List<RallySquad> rally = null)
    {
        // a hero is in one march squad only: its entry there has its equipped skills, so the power matches the squad's
        var entries = s.squads.SelectMany(x => x.team).ToList();
        var squad = (heroes ?? Enumerable.Empty<string>()).Where(h => !string.IsNullOrEmpty(h))
            .Select(h => entries.Find(e => e.hero == h) ?? new LineupEntry { hero = h }).ToList();
        var report = new MailReport
        {
            mode = "World Map", outcome = won ? MailReport.Outcome.Win : MailReport.Outcome.Loss, opponent = name, pve = pve,
            opponentHero = face, round = rounds, maxRounds = 30, simulated = true, delta = delta,
            rewards = rep.rewards.Where(r => r.amount > 0).Select(MailAttachment.From).ToList(), info = string.Join("\n", rep.lines), rally = rally ?? new List<RallySquad>(), replay = rep.replay,
            mine = new ReportSide { name = Player.name, power = Pvp.LineupPower(squad), heroes = squad.Select(e => new ReportHero { hero = e.hero, level = PlayerHeroes.Current.Level(e.hero), fell = rep.fallen.Contains(e.hero) }).ToList() },
            theirs = new ReportSide { name = name, power = power, heroes = team.Select(u => new ReportHero { hero = u.hero, level = u.level }).ToList() },
        };
        PlayerMail.SendReport(won ? $"You beat {name}" : $"{name} beat your attack", report);
    }

    void PutDown(IEnumerable<string> heroes, long from)
    {
        long until = from + TimeSpan.FromMinutes(WorldRules.DownMinutes).Ticks;
        foreach (var h in heroes)
        {
            s.down.RemoveAll(d => d.hero == h);
            s.down.Add(new DownHero { hero = h, until = until });
        }
    }

    /// <summary>
    /// Bots attack the player now and then (also for the time the game was closed, up to a cap). An attack that would still
    /// be on its way marches on the map and fights when it arrives; older ones (game closed) are fought at once. One summary report.
    /// Bots never attack each other.
    /// </summary>
    WorldReport SimulateBots(long now)
    {
        long minute = TimeSpan.FromMinutes(1).Ticks;
        if (s.lastSim == 0 || s.lastSim > now) s.lastSim = now;
        long from = Math.Max(s.lastSim, now - TimeSpan.FromHours(WorldRules.OfflineAttackHours).Ticks);
        var me = Player;
        var tally = new BotTally();
        if (now - from >= minute)
        {
            for (long t = from + minute; t <= now; t += minute)
            {
                var rng = new System.Random(unchecked((int)(t / minute)) ^ s.seed);
                if (me.Shielded(t) || rng.NextDouble() >= WorldRules.BotAttacksPerMinute) continue;
                var foes = s.castles.Where(c => !c.isPlayer && !IsAlly(c) && !c.Shielded(t)).ToList();
                if (foes.Count == 0) continue;
                var foe = foes[rng.Next(foes.Count)];
                int seed = rng.Next();
                long trip = Trip(foe.x, foe.y, me.x, me.y);
                if (t + trip > now)
                {
                    s.botMarches.Add(new March
                    {
                        marchId = $"{foe.id}@{t}", target = me.id, fromX = foe.x, fromY = foe.y, toX = me.x, toY = me.y,
                        start = t, arrive = t + trip, back = t + 2 * trip, heroes = CastleTeam(foe).Select(u => u.hero).ToList(),
                        owner = foe.name, ownerTag = foe.tag ?? "", hostile = true, squad = seed,   // squad holds the fight's seed
                    });
                    continue;
                }
                BotAttack(foe, t, seed, tally);
            }
            s.lastSim = now;
        }
        foreach (var m in s.botMarches.Where(m => !m.fought && m.arrive <= now).OrderBy(m => m.arrive).ToList())
        {
            m.fought = true;
            var foe = Castle(m.marchId.Split('@')[0]);
            if (foe == null || me.Shielded(m.arrive) || me.x != m.toX || me.y != m.toY) { tally.missed.Add(m.owner); continue; }
            BotAttack(foe, m.arrive, m.squad, tally);
        }
        s.botMarches.RemoveAll(m => m.fought && m.back <= now);
        if (tally.held + tally.lost == 0 && tally.missed.Count == 0)
            return null;
        var rep = new WorldReport { noFight = true };
        if (tally.held + tally.lost == 0)
        {
            rep.title = $"{string.Join(", ", tally.missed)} found your castle out of reach";
            rep.lines.Add("Your shield or teleport stopped the attack");
            // also in Mail: the map only shows this while it is open
            PlayerMail.Send(MailKind.System, "Attack stopped", $"{string.Join(", ", tally.missed)} marched on your castle, but your shield or teleport stopped the attack. Nothing was lost.", "World Map");
            return rep;
        }
        int held = tally.held, lost = tally.lost;
        rep.title = held + lost == 1 ? (held == 1 ? "Your castle held an attack" : "Your castle was beaten") : $"Your castle was attacked {held + lost} times";
        if (held > 1 || (held > 0 && lost > 0)) rep.lines.Add($"{held} held");
        if (lost > 0) rep.lines.Add($"{lost} lost, -{tally.coinsLost:N0} coins");
        if (tally.moved) rep.lines.Add($"Too many attacks: your castle teleported away with an {WorldRules.ShieldHours} h shield");
        rep.lines.Add("Reports are in your Mail");
        return rep;
    }

    class BotTally { public int held, lost, coinsLost; public bool moved; public List<string> missed = new List<string>(); }

    /// <summary>One bot attack on the player's castle at time t: the fight, its Mail report, and coins or defence points.</summary>
    void BotAttack(MapCastle foe, long t, int seed, BotTally tally)
    {
        var me = Player;
        var defence = Defence();
        bool won;
        QuickBattle.Result res = null;
        if (defence.Count == 0) won = false;   // nobody home: the castle falls without a fight
        else
        {
            res = QuickBattle.Run(new CustomBattle.Request { playerTeam = defence, enemies = CastleTeam(foe), enemyName = foe.name, maxRounds = 30 }, seed);
            won = res.LeftWon;
            HeroFights.Count(defence.Select(e => e.hero));
        }
        HeroFights.RecordFight(foe.id, won);
        var report = new MailReport
        {
            mode = "World Map", outcome = won ? MailReport.Outcome.DefenceHeld : MailReport.Outcome.DefenceLost, opponent = foe.name,
            opponentHero = foe.avatar, round = res?.rounds ?? 0, maxRounds = 30, simulated = true, replay = KeepReplay(res, foe.name, foe.name),
            mine = new ReportSide { name = me.name, power = Pvp.LineupPower(defence), heroes = defence.Select(e => new ReportHero { hero = e.hero, level = PlayerHeroes.Current.Level(e.hero) }).ToList() },
            theirs = new ReportSide { name = foe.name, power = foe.power, heroes = CastleTeam(foe).Select(u => new ReportHero { hero = u.hero, level = u.level }).ToList() },
        };
        if (won)
        {
            tally.held++;
            s.defencePoints += WorldRules.DefencePointsPerHold;
            report.delta = $"+{WorldRules.DefencePointsPerHold} defence points";
        }
        else
        {
            tally.lost++;
            tally.moved |= Hit(me, t);   // only a beaten castle burns, as on the server; before the losses: an older fire takes its share first
            var inv = PlayerInventory.Current;
            int take = Mathf.Min(WorldRules.CastleCoinCap, Mathf.RoundToInt(inv.coins * WorldRules.CastleCoinSlice));
            if (take > 0) SaveSync.ChangeWallet(SaveSync.Currency.Coins, -take, "raided");   // AddCoins ignores a negative amount
            tally.coinsLost += take;
            PutDown(defence.Select(e => e.hero), t);
            report.delta = $"-{take:N0} coins";
            // Food, Wood and Stone above the Storehouse's raid-safe amount
            foreach (var c in KuberaMarket.Resources)
            {
                int lose = Buildings.RaidTake(c, inv.Amount(c));
                if (lose <= 0) continue;
                SaveSync.ChangeWallet(c, -lose, "raided");
                report.delta += $", -{lose:N0} {c}";
            }
        }
        PlayerMail.SendReport(won ? $"{foe.name} attacked you: defence held" : $"{foe.name} beat your defence", report);
    }
}
