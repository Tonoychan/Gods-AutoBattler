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
        return copy.entries.Where(e => DownUntil(e.hero) == 0 && !away.Contains(e.hero)).ToList();
    }

    public bool IsAlly(MapCastle c) => !c.isPlayer && !string.IsNullOrEmpty(c.tag) && c.tag == Player.tag;

    /// <summary>A bot castle's defenders: five heroes levelled until they reach its power.</summary>
    public List<CustomBattle.Unit> CastleTeam(MapCastle c) => TeamOfPower(c.id, Mathf.RoundToInt(c.power * SquadShare()));

    /// <summary>
    /// Castle power is account power (heroes, skills, buildings); a squad is a slice of it. Bots get the player's slice.
    /// shortcut: bots borrow the player's ratio; real players on the server bring their own lineups.
    /// </summary>
    static float SquadShare()
    {
        int total = PlayerPower.Total();
        int squad = Pvp.LineupPower(PlayerLineup.Load().entries);
        return total <= 0 || squad <= 0 ? 0.1f : Mathf.Clamp((float)squad / total, 0.02f, 1f);
    }

    /// <summary>Notes an attack on a castle. Enough in an hour: it teleports to a random empty spot under a shield. True when it moved.</summary>
    bool Hit(MapCastle c, long at)
    {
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
    Vector2Int FreeSpot(int seed, MapCastle except = null)
    {
        var rng = new System.Random(seed);
        for (int t = 0; t < 2000; t++)
        {
            int x = 3 + rng.Next(s.size - 6), y = 3 + rng.Next(s.size - 6);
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
        };
        if (fight.lines != null) rep.lines.AddRange(fight.lines);
        if (fight.rewards != null)
            foreach (var rw in fight.rewards)
                if (rw.kind == "coins" && rw.amount > 0) rep.rewards.Add(RewardItem.Coins(rw.amount));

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
        }
        else if (!fight.noFight && !fight.won && fight.downHeroes != null && fight.downHeroes.Length > 0)
            PutDown(fight.downHeroes, System.DateTime.UtcNow.Ticks);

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
        rep.title = (rep.won ? "Victory · " : "Defeat · ") + target.name;
        if (rep.won)
        {
            int coins = Mathf.Min(WorldRules.CastleCoinCap, Mathf.RoundToInt(target.power * WorldRules.BotCoinsPerPower * WorldRules.CastleCoinSlice));
            int honor = WorldRules.HonorPerWin + target.power / WorldRules.PowerPerExtraHonor;
            PlayerInventory.Current.AddCoins(coins);
            s.honor += honor;
            rep.rewards.Add(RewardItem.Coins(coins));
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
        rep.lines.Add($"+{xp} XP to each hero");
        return rep;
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
    /// Bots attack the player now and then (also for the time the game was closed, up to a cap). One summary report.
    /// shortcut: bot attacks land at once with no visible march; show incoming marches when bots march for real (server).
    /// </summary>
    WorldReport SimulateBots(long now)
    {
        long minute = TimeSpan.FromMinutes(1).Ticks;
        if (s.lastSim == 0 || s.lastSim > now) s.lastSim = now;
        long from = Math.Max(s.lastSim, now - TimeSpan.FromHours(WorldRules.OfflineAttackHours).Ticks);
        if (now - from < minute) return null;
        var me = Player;
        int held = 0, lost = 0, coinsLost = 0;
        bool moved = false;
        for (long t = from + minute; t <= now; t += minute)
        {
            var rng = new System.Random(unchecked((int)(t / minute)) ^ s.seed);
            if (me.Shielded(t) || rng.NextDouble() >= WorldRules.BotAttacksPerMinute) continue;
            var foes = s.castles.Where(c => !c.isPlayer && !IsAlly(c) && !c.Shielded(t)).ToList();
            if (foes.Count == 0) continue;
            var foe = foes[rng.Next(foes.Count)];
            var defence = Defence();
            bool won;
            QuickBattle.Result res = null;
            if (defence.Count == 0) won = false;   // nobody home: the castle falls without a fight
            else
            {
                res = QuickBattle.Run(new CustomBattle.Request { playerTeam = defence, enemies = CastleTeam(foe), enemyName = foe.name, maxRounds = 30 }, rng.Next());
                won = res.LeftWon;
            }
            var report = new MailReport
            {
                mode = "World Map", outcome = won ? MailReport.Outcome.DefenceHeld : MailReport.Outcome.DefenceLost, opponent = foe.name,
                opponentHero = foe.avatar, round = res?.rounds ?? 0, maxRounds = 30, simulated = true,
                mine = new ReportSide { name = me.name, power = Pvp.LineupPower(defence), heroes = defence.Select(e => new ReportHero { hero = e.hero, level = PlayerHeroes.Current.Level(e.hero) }).ToList() },
                theirs = new ReportSide { name = foe.name, power = foe.power, heroes = CastleTeam(foe).Select(u => new ReportHero { hero = u.hero, level = u.level }).ToList() },
            };
            if (won)
            {
                held++;
                s.defencePoints += WorldRules.DefencePointsPerHold;
                report.delta = $"+{WorldRules.DefencePointsPerHold} defence points";
            }
            else
            {
                lost++;
                var inv = PlayerInventory.Current;
                int take = Mathf.Min(WorldRules.CastleCoinCap, Mathf.RoundToInt(inv.coins * WorldRules.CastleCoinSlice));
                inv.AddCoins(-take);
                coinsLost += take;
                PutDown(defence.Select(e => e.hero), t);
                report.delta = $"-{take:N0} coins";
            }
            PlayerMail.SendReport(won ? $"{foe.name} attacked you: defence held" : $"{foe.name} beat your defence", report);
            moved |= Hit(me, t);
        }
        s.lastSim = now;
        if (held + lost == 0) return null;
        var rep = new WorldReport { noFight = true, title = held + lost == 1 ? (held == 1 ? "Your castle held an attack" : "Your castle was beaten") : $"Your castle was attacked {held + lost} times" };
        if (held > 1 || (held > 0 && lost > 0)) rep.lines.Add($"{held} held");
        if (lost > 0) rep.lines.Add($"{lost} lost, -{coinsLost:N0} coins");
        if (moved) rep.lines.Add($"Too many attacks: your castle teleported away with an {WorldRules.ShieldHours} h shield");
        rep.lines.Add("Reports are in your Mail");
        return rep;
    }
}
