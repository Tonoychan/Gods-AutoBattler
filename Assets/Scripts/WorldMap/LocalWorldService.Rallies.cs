using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Rally boss numbers. A boss's tier (1-5) grows towards the middle of the map.</summary>
public static class RallyRules
{
    public const int Bosses = 30, Tiers = 5;   // 6 of each tier, each in a different zone (world-server: same)
    /// <summary>Bots join the player's rallies in Development only; everywhere else it takes real members, who get longer to see it
    /// (world-server WorldRallyRules).</summary>
    public static bool Bots => GameEnvironment.Stage == GameStage.Dev;
    public static int GatherSeconds => Bots ? 60 : 300;
    public const int RespawnMinutes = 60;
    public const int CoinsPerTier = 3000, GemsPerTier = 10, ShardsPerTier = 2, XpPerTier = 150;
    public const double BotHitPerMinute = 1.0 / 45.0;   // other alliances chip at bosses (kill steals allowed)
    /// <summary>Squads in a rally at most, its leader's included (user 2026-12-22; world-server: same).</summary>
    public const int MaxSquads = 5;

    /// <summary>T1 2,800 (a new alliance's rally or two), T5 about 104,000. The server's WorldRallyRules.Hp is the same.</summary>
    public static long Hp(int tier) => (long)(2800 * Math.Pow(2.47, tier - 1));
}

[Serializable]
class RallyJoinedSyncJson
{
    public RallyJoinedSyncEntry[] members;
}

[Serializable]
class RallyJoinedSyncEntry
{
    public string name;
    public int power;
    public string joinAtUtc;
    public int x, y;
    public bool bot;   // set by the server
    public string[] heroes;
}

public partial class LocalWorldService
{
    /// <summary>Bot allies for a server-authoritative rally march (step 5.7).</summary>
    public string BuildRallyJoinedJson(string bossId)
    {
        var boss = Site(bossId);
        if (boss == null || !boss.NeedsRally) return "{\"members\":[]}";
        long now = Now;
        long setOff = now + TimeSpan.FromSeconds(RallyRules.GatherSeconds).Ticks;
        var joiners = Joiners(boss, now, setOff);
        var members = joiners.Select(j => new RallyJoinedSyncEntry
        {
            name = j.name ?? "",
            power = j.power,
            joinAtUtc = new DateTime(j.joinAt, DateTimeKind.Utc).ToString("O"),
            x = j.fromX, y = j.fromY,
            heroes = j.team.Select(u => u.hero).ToArray(),
        }).ToArray();
        return JsonUtility.ToJson(new RallyJoinedSyncJson { members = members });
    }

    /// <summary>Apply server rally fight (step 5.7).</summary>
    public WorldReport ApplyServerRallyFight(WorldServer.WorldRallyFightWire fight)
    {
        var rep = new WorldReport
        {
            noFight = fight.noFight,
            won = fight.won,
            title = fight.title,
        };
        if (fight.lines != null) rep.lines.AddRange(fight.lines);
        if (fight.rewards != null)
        {
            foreach (var rw in fight.rewards)
            {
                if (rw.kind == "coins" && rw.amount > 0) rep.rewards.Add(RewardItem.Coins(rw.amount));
                else if (rw.kind == "gems" && rw.amount > 0) rep.rewards.Add(RewardItem.Gems(rw.amount));
                else if (rw.kind == "hero_shards" && rw.amount > 0 && !string.IsNullOrEmpty(rw.heroId))
                {
                    var def = GameCatalog.Instance?.Hero(rw.heroId);
                    if (def != null) rep.rewards.Add(RewardItem.HeroShards(def, rw.amount));
                }
            }
        }

        if (fight.won && fight.xpPerHero > 0) rep.rewards.Add(RewardItem.HeroXp(fight.xpPerHero));

        var boss = Site(fight.targetId);
        long before = boss?.hp ?? 0;
        if (boss != null && boss.NeedsRally && !fight.noFight)   // no fight = the server didn't touch the boss
        {
            boss.hp = fight.bossHp;
            if (fight.bossMaxHp > 0) boss.maxHp = fight.bossMaxHp;
            if (!string.IsNullOrEmpty(fight.respawnUntilUtc))
            {
                boss.respawnAt = DateTime.Parse(fight.respawnUntilUtc, null, System.Globalization.DateTimeStyles.RoundtripKind)
                    .ToUniversalTime().Ticks;
                if (fight.won) boss.spawn++;
            }
        }

        if (!fight.noFight && !fight.won && fight.downHeroes != null && fight.downHeroes.Length > 0)
            PutDown(fight.downHeroes, Now);
        if (fight.noFight || boss == null) MailOutcome(rep);
        else
        {
            var march = s.marches.FirstOrDefault(x => !string.IsNullOrEmpty(fight.marchId) && x.marchId == fight.marchId);
            if (fight.downHeroes != null) rep.fallen.AddRange(fight.downHeroes);
            var squads = (fight.squads ?? new WorldServer.WorldRallySquadWire[0]).Select(q => RallySquadOf(q.name, q.me, q.power, q.damage, q.replayId)).ToList();
            RallyReport(boss, Math.Max(before, fight.bossHp), rep, march?.heroes ?? (IEnumerable<string>)fight.downHeroes, squads);
        }

        Save();
        return rep;
    }

    /// <summary>A squad's line in the rally report: whose it was, with their avatar.</summary>
    RallySquad RallySquadOf(string name, bool me, int power, long damage, string replay) => new RallySquad
    {
        replay = replay ?? "",
        name = me ? PlayerProfile.Name : name, me = me, power = power, damage = damage,
        hero = me ? PlayerAvatar.Current()?.name : s.castles.FirstOrDefault(c => !c.isPlayer && c.name == name)?.avatar,
    };

    /// <summary>A rally's result in Mail › Reports: the boss, the rewards and what each squad did.</summary>
    void RallyReport(MapSite boss, long hpBefore, WorldReport rep, IEnumerable<string> heroes, List<RallySquad> squads)
    {
        var foe = RallyTeam(boss, hpBefore);
        var coins = rep.rewards.FirstOrDefault(r => r.kind == RewardKind.Coins);
        AttackReport(Invasion.Label(boss), boss.look, foe, EnemyPower(foe), rep.won, heroes, 0,
            !rep.won ? (rep.fallen.Count == 0 ? "Out of time" : $"{rep.fallen.Count} down") : coins != null ? $"+{coins.amount:N0} coins" : "Won", true, rep, squads);
    }

    public const string RallySetOff = "The rally has already set off";

    /// <summary>Calls off the squad's rally while it still gathers: it stays home. Returns why not, or null.</summary>
    public string CancelRally(int squad)
    {
        var m = MarchOf(squad);
        if (m == null || !m.rally) return "There is no rally to call off";
        if (m.fought || m.start <= Now) return RallySetOff;
        s.marches.Remove(m);
        Save();
        return null;
    }

    /// <summary>Older saves have no bosses: place them once.</summary>
    void EnsureBosses()
    {
        if (s.sites.Any(x => x.kind == SiteKind.Boss))
        {
            foreach (var b in s.sites.Where(x => x.kind == SiteKind.Boss && x.maxHp > 0 && x.maxHp != RallyRules.Hp(x.level)))
            {
                long full = RallyRules.Hp(b.level);   // saved under other HP numbers: keeps its share of HP
                b.hp = b.hp <= 0 ? 0 : Math.Max(1, b.hp * full / b.maxHp);
                b.maxHp = full;
            }
            return;
        }
        var rng = new System.Random(s.seed ^ 0x6a55);
        var heroes = GameCatalog.Instance.heroes.Where(h => h != null).ToList();
        int i = 0;
        for (int tier = 1; tier <= RallyRules.Tiers; tier++)
        foreach (var zone in TierZones(tier, rng))
        {
            var boss = new MapSite { id = "r" + i++, kind = SiteKind.Boss };
            var spot = FreeSpot(rng.Next(), null, zone);
            boss.x = spot.x; boss.y = spot.y;
            boss.level = tier;
            var type = BeastTypes.Bosses[(i - 1) % BeastTypes.Bosses.Length];   // the tier's 6: one of each type
            boss.name = type.name;
            boss.look = type.look;
            Heal(boss, Now);
            s.sites.Add(boss);
        }
        Save();
    }

    /// <summary>Zones for one tier: 6 different ones; tiers 4-5 take the middle and its 4 sides first.</summary>
    static System.Collections.Generic.List<int> TierZones(int tier, System.Random rng)
    {
        int zones = LocalWorldService.Zones * LocalWorldService.Zones;
        var all = Enumerable.Range(0, zones).OrderBy(_ => rng.Next()).ToList();
        if (tier >= 4) all = all.OrderBy(z => z == 4 ? 0 : z % 2 == 1 ? 1 : 2).ToList();   // centre, sides, corners
        return all.Take(RallyRules.Bosses / RallyRules.Tiers).ToList();
    }

    static void Heal(MapSite boss, long now) => boss.hp = boss.maxHp = RallyRules.Hp(boss.level);

    /// <summary>A boss at 0 HP dies: hidden until it respawns at full HP somewhere else (it moves now, while hidden).</summary>
    void Kill(MapSite boss, long at)
    {
        boss.hp = 0;
        boss.spawn++;
        boss.respawnAt = at + TimeSpan.FromMinutes(RallyRules.RespawnMinutes).Ticks;
        var spot = FreeSpot(s.seed ^ boss.id.GetHashCode() ^ boss.spawn, null, LocalWorldService.ZoneOf(boss.x, boss.y));   // same zone
        boss.x = spot.x; boss.y = spot.y;
    }

    /// <summary>A rally needs more than one squad: one that nobody joined by set-off doesn't go (the squad stays home).</summary>
    WorldReport RallyCancelled(March m)
    {
        var boss = Site(m.target);
        var rep = new WorldReport { noFight = true, title = "Rally cancelled · " + (boss != null ? $"T{boss.level} {boss.name}" : "boss") };
        rep.lines.Add("Nobody joined before it set off. Your squad stayed home.");
        return rep;
    }

    static bool Alone(March m) => !m.joined.Any(j => j.joinAt <= m.start);

    /// <summary>The High Beast first, then its two villains behind it at 5 levels a tier (world-server ServerRallyBossBuilder).
    /// Only the beast's HP carries over in a rally: every squad meets fresh villains.</summary>
    static List<CustomBattle.Unit> BossTeam(MapSite boss, long hp)
    {
        int level = Mathf.Min(Progression.MaxLevel, 10 + 10 * boss.level), escort = 5 * boss.level;
        var team = new List<CustomBattle.Unit>
        {
            new CustomBattle.Unit
            {
                hero = boss.look, cell = new Vector2Int(1, 1), level = level, rarity = Mathf.Min(5, boss.level),
                displayName = boss.name, hp = (int)Math.Min(int.MaxValue, Math.Max(1, hp)), power = 1.6f, scale = 1.45f,
                tint = new Color(1f, 0.72f, 0.72f), skillLevel = Mathf.Min(11, boss.level * 2),
                // Bloodthirst heals 15% of max HP for every fallen hero: on a boss's HP that undid whole squads (server: same)
                useUnique = GameCatalog.Instance.Hero(boss.look)?.skills.unique?.name != "Bloodthirst",
            },
        };
        team.AddRange(BeastTypes.Villains($"{boss.id}:{boss.spawn}", 2).Select((v, i) => new CustomBattle.Unit
        {
            hero = v, cell = new Vector2Int(2, 2 * i), level = escort, rarity = (escort - 1) / Progression.LevelsPerRarity, skills = new string[0],
        }));
        return team;
    }

    /// <summary>A High Beast's team, or a demon camp's.</summary>
    static List<CustomBattle.Unit> RallyTeam(MapSite s, long hp) => s.kind == SiteKind.Camp ? Invasion.Team(s, hp, EnemyCells) : BossTeam(s, hp);

    /// <summary>Why the player can't rally on this boss, or null.</summary>
    string CanRally(MapSite boss, long now)
    {
        if (string.IsNullOrEmpty(MyTag)) return "Join an alliance to start rallies";
        if (boss.Gone(now) || boss.hp <= 0) return "It's gone. Wait for it to come back";
        if (s.marches.Any(m => m.rally && !m.fought)) return "You already have a rally going";
        return null;
    }

    /// <summary>Allies who will join the player's rally during the gather, each with a squad sized from their power.</summary>
    List<RallyMember> Joiners(MapSite boss, long now, long setOff)
    {
        if (!RallyRules.Bots) return new List<RallyMember>();
        var rng = new System.Random(unchecked((int)(now / TimeSpan.TicksPerSecond)) ^ boss.id.GetHashCode());
        float share = SquadShare();
        var allies = s.castles.Where(c => !c.isPlayer && c.tag == MyTag).OrderBy(_ => rng.Next()).ToList();
        int count = Mathf.Min(allies.Count, 2 + rng.Next(RallyRules.MaxSquads - 2));
        return allies.Take(count).Select(c =>
        {
            var team = TeamOfPower(c.id + "r" + boss.spawn, Mathf.RoundToInt(c.power * share));
            return new RallyMember { name = c.name, team = team, power = TeamPower(team), joinAt = now + (long)((setOff - now) * rng.NextDouble()), fromX = c.x, fromY = c.y };
        }).ToList();
    }

    /// <summary>
    /// The rally reached the boss: squads fight it 1v1, strongest first, its HP carrying over.
    /// A kill rewards everyone the same and nobody goes down; after a failed rally only the heroes that died are down
    /// (a squad still standing after 30 rounds just ran out of time: the next one's turn).
    /// </summary>
    WorldReport FightRally(March m, MapSite boss, List<LineupEntry> squad)
    {
        var rep = new WorldReport();
        string bossName = $"T{boss.level} {boss.name}";
        if (boss.Gone(m.arrive) || boss.hp <= 0 || squad.Count == 0)
        {
            rep.noFight = true;
            rep.title = $"Rally · {bossName}";
            rep.lines.Add(squad.Count == 0 ? "Your squad's heroes are gone." : "Someone killed it first. Your rally is coming back.");
            return rep;
        }
        var fighters = new List<(string name, int power, List<LineupEntry> mine, List<CustomBattle.Unit> bot)> { ("Your squad", Pvp.LineupPower(squad), squad, null) };
        fighters.AddRange(m.joined.Where(j => j.joinAt <= m.start).Select(j => (j.name, j.power, (List<LineupEntry>)null, j.team)));
        int seed = unchecked((int)(m.arrive ^ (m.arrive >> 32)) ^ boss.id.GetHashCode());
        long hp = boss.hp, before = boss.hp;
        var squads = new List<RallySquad>();
        foreach (var f in fighters.OrderByDescending(f => f.power))
        {
            var foe = BossTeam(boss, hp);
            var res = f.mine != null
                ? QuickBattle.Run(new CustomBattle.Request { enemies = foe, playerTeam = f.mine, enemyName = boss.name, maxRounds = 30 }, seed++)
                : QuickBattle.Run(f.bot, foe, seed++, f.name, boss.name);
            long left = Math.Min(hp, res.record.rightHp[0]);   // the beast's own: its villains don't count
            if (f.mine != null) rep.fallen = res.leftFallen;
            squads.Add(RallySquadOf(f.name, f.mine != null, f.power, hp - left, KeepReplay(res, bossName, boss.name, f.mine != null ? null : f.name)));
            hp = left;
            if (hp <= 0) break;
        }
        boss.hp = hp;
        rep.won = hp <= 0;
        rep.title = (rep.won ? "Rally won · " : "Rally failed · ") + bossName;
        int xp = Mathf.RoundToInt(boss.level * RallyRules.XpPerTier * (rep.won ? 1f : WorldRules.LossXp));
        foreach (var e in squad) PlayerHeroes.Current.AddXp(e.hero, xp, false);
        PlayerHeroes.Current.Save();
        HeroFights.Count(squad.Select(e => e.hero));
        if (rep.won)
        {
            Kill(boss, m.arrive);
            var inv = PlayerInventory.Current;
            var type = BeastTypes.BossOf(boss.name);   // double coins, gems or hero shards
            int coins = boss.level * RallyRules.CoinsPerTier * type.coinFactor, gems = boss.level * RallyRules.GemsPerTier * type.gemFactor,
                shards = boss.level * RallyRules.ShardsPerTier * type.shardFactor;
            var lucky = GameCatalog.Instance.Hero(squad[new System.Random(seed).Next(squad.Count)].hero);
            inv.AddCoins(coins);
            inv.AddGems(gems);
            inv.AddHeroShards(lucky.name, shards);
            rep.rewards.Add(RewardItem.Coins(coins));
            rep.rewards.Add(RewardItem.Gems(gems));
            rep.rewards.Add(RewardItem.HeroShards(lucky, shards));
            rep.rewards.Add(RewardItem.HeroXp(xp));
            rep.lines.Add($"Every squad in the rally gets the same rewards. +{xp} XP to each hero");
        }
        else
        {
            PutDown(rep.fallen, m.arrive);
            int n = rep.fallen.Count;
            rep.lines.Add($"{boss.hp:N0} HP left: it stays hurt until someone finishes it.");
            rep.lines.Add((n == 0 ? "None of your heroes fell: they are ready again." : $"{n} of your heroes fell and {(n == 1 ? "is" : "are")} down for {WorldRules.DownMinutes} min.") + $" +{xp} XP to each hero");
        }
        RallyReport(boss, before, rep, squad.Select(e => e.hero), squads);
        return rep;
    }

    /// <summary>Bosses never heal; a killed one comes back at full HP somewhere else. Other alliances chip at them now and then.</summary>
    void SimulateBosses(long from, long now)
    {
        foreach (var b in s.sites.Where(x => x.kind == SiteKind.Boss))
        {
            if (b.respawnAt != 0 && b.respawnAt <= now) { b.respawnAt = 0; Heal(b, now); }
        }
        long minute = TimeSpan.FromMinutes(1).Ticks;
        for (long t = from + minute; t <= now; t += minute)
        {
            var rng = new System.Random(unchecked((int)(t / minute)) ^ s.seed ^ 0x2b05);
            if (rng.NextDouble() >= RallyRules.BotHitPerMinute) continue;
            var alive = s.sites.Where(x => x.kind == SiteKind.Boss && !x.Gone(t) && x.hp > 0).ToList();
            if (alive.Count == 0) continue;
            var b = alive[rng.Next(alive.Count)];
            b.hp -= (long)(b.maxHp * (0.15 + 0.3 * rng.NextDouble()));
            if (b.hp <= 0) Kill(b, t);
        }
    }
}
