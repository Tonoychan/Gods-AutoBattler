using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Neutral-Building numbers, by size (Small, Medium, Big, Throne).</summary>
public static class BuildingRules
{
    public const int Slots = 5;
    public const int LockHours = 2, ShieldHours = 24;
    /// <summary>Anti-whale cap: one player beats at most this many lineups per lock, so a capture needs 3+ players.</summary>
    public const int MaxDefeatsPerLock = 2;
    /// <summary>Allies in the player's alliance hit a building the player has locked.</summary>
    public const double AllyHitPerMinute = 1.0 / 6.0;
    /// <summary>A garrison lineup's power, as a share of the player's campaign lineup power.</summary>
    public static readonly float[] GarrisonPower = { 0.6f, 0.85f, 1.1f, 1.5f };
    public static readonly int[] IncomePerHour = { 500, 1000, 2000, 5000 };
    /// <summary>Coins for beating one defence lineup.</summary>
    public static readonly int[] FightCoins = { 300, 600, 1000, 2000 };
    /// <summary>Exclusive capture reward: only for members who beat a lineup in that lock.</summary>
    public static readonly int[] ExclusiveGems = { 10, 20, 40, 100 };
    /// <summary>Small capture reward for every member of the capturing alliance.</summary>
    public static readonly int[] MemberCoins = { 1000, 2000, 4000, 10000 };
    /// <summary>The hero stat buff a held building gives every member, and how much.</summary>
    public static readonly ResearchStat[] BuffStat = { ResearchStat.HP, ResearchStat.Attack, ResearchStat.Defense, ResearchStat.All };
    public static readonly int[] BuffPercent = { 1, 1, 2, 3 };
    public const double BotCapturePerMinute = 1.0 / 240.0;        // bot alliances take garrison / other bot buildings
    public const double BotAssaultPerMinute = 1.0 / 180.0;        // bot alliances attack the player's alliance's buildings

    public static string Buff(BuildingSize size) =>
        $"+{BuffPercent[(int)size]}% {(BuffStat[(int)size] == ResearchStat.All ? "all hero stats" : "hero " + BuffStat[(int)size])}";
}

/// <summary>
/// The stat buffs from Neutral-Buildings the player's alliance holds, cached in PlayerPrefs so hero stats can read them
/// without loading the World Map (AllianceBonus.StatPercent adds them).
/// </summary>
public static class WorldBonus
{
    const string Key = "world.buffs";
    static int[] cache;

    public static int StatPercent(ResearchStat stat)
    {
        if (stat == ResearchStat.All) return 0;
        cache ??= Parse(PlayerPrefs.GetString(Key, ""));
        return cache[(int)stat] + cache[(int)ResearchStat.All];
    }

    public static void Set(int[] perStat)
    {
        cache = perStat;
        PlayerPrefs.SetString(Key, string.Join(",", perStat));
    }

    static int[] Parse(string s)
    {
        var a = new int[(int)ResearchStat.All + 1];
        var parts = s.Split(',');
        for (int i = 0; i < a.Length && i < parts.Length; i++) int.TryParse(parts[i], out a[i]);
        return a;
    }
}

[Serializable]
class BuildingDefendersSyncJson
{
    public BuildingDefenderSyncEntry[] defenders;
}

[Serializable]
class BuildingDefenderSyncEntry
{
    public string name;
    public bool isPlayer;
    public int power;
    public bool beaten;
    public string beatenBy;
}

public partial class LocalWorldService
{
    string MyTag => Player.tag ?? "";

    public static string SerializeBuildingDefenders(List<BuildingDefender> defenders)
    {
        var entries = (defenders ?? new List<BuildingDefender>()).Select(d => new BuildingDefenderSyncEntry
        {
            name = d.name ?? "",
            isPlayer = d.isPlayer,
            power = d.power,
            beaten = d.beaten,
            beatenBy = d.beatenBy ?? "",
        }).ToArray();
        return JsonUtility.ToJson(new BuildingDefendersSyncJson { defenders = entries });
    }

    /// <summary>Apply server neutral-building fight (step 5.6).</summary>
    public WorldReport ApplyServerBuildingFight(WorldServer.WorldBuildingFightWire fight)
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
            }
        }

        var site = Site(fight.targetId);
        if (site != null)
        {
            ApplyDefenderWire(site, fight.defenders);
            site.owner = fight.ownerTag ?? site.owner;
            site.attacker = fight.attackerTag ?? "";
            site.playerBeat = fight.playerBeat;
            if (!string.IsNullOrEmpty(fight.shieldUntilUtc))
                site.shieldUntil = DateTime.Parse(fight.shieldUntilUtc, null, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime().Ticks;
            if (fight.captured)
            {
                site.defenders.Clear();   // the server keeps no bot members: allies place their own lineups
                site.lockUntil = 0;
                if (s.defendingAt == site.id) s.defendingAt = "";
                UpdateBuffs();
            }
            else if (string.IsNullOrEmpty(fight.lockUntilUtc))
                site.lockUntil = 0;
            else
                site.lockUntil = DateTime.Parse(fight.lockUntilUtc, null, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime().Ticks;
        }

        if (!fight.noFight && !fight.won && fight.downHeroes != null && fight.downHeroes.Length > 0)
            PutDown(fight.downHeroes, Now);

        Save();
        return rep;
    }

    static void ApplyDefenderWire(MapSite site, WorldServer.BuildingDefenderWire[] wire)
    {
        if (wire == null || wire.Length == 0) return;
        for (int i = 0; i < wire.Length; i++)
        {
            var w = wire[i];
            BuildingDefender d;
            if (i < site.defenders.Count) d = site.defenders[i];
            else
            {
                d = new BuildingDefender();
                site.defenders.Add(d);
            }
            d.name = w.name;
            d.isPlayer = w.isPlayer;
            d.power = w.power;
            d.beaten = w.beaten;
            d.beatenBy = w.beatenBy;
        }
        while (site.defenders.Count > wire.Length)
            site.defenders.RemoveAt(site.defenders.Count - 1);
    }

    /// <summary>The server's lineups for a building (online): replace the local copy; the player's own placement follows them.</summary>
    internal void ApplyServerDefenders(MapSite site, WorldServer.BuildingDefenderWire[] wire)
    {
        site.defenders.Clear();
        ApplyDefenderWire(site, wire);
        if (site.defenders.Any(d => d.isPlayer)) s.defendingAt = site.id;
        else if (s.defendingAt == site.id) s.defendingAt = "";
    }

    public string DefendingAt => s.defendingAt ?? "";

    public List<BuildingDefender> Defenders(MapSite b)
    {
        EnsureGarrison(b);
        return b.defenders;
    }

    /// <summary>The player's campaign lineup power: what garrisons are measured against.</summary>
    static int PlayerSquadPower() => Mathf.Max(1000, Pvp.LineupPower(PlayerLineup.Load().entries));

    /// <summary>Five heroes (picked from the key) levelled until they reach a power.</summary>
    static List<CustomBattle.Unit> TeamOfPower(string key, int power)
    {
        var rng = new System.Random(key.GetHashCode());
        var heroes = GameCatalog.Instance.heroes.Where(h => h != null).OrderBy(_ => rng.Next()).Take(EnemyCells.Length).ToList();
        int level = 1, rarity = 0;
        for (; level < Progression.MaxLevel; level++)
        {
            rarity = Mathf.Min(5, level / 12);
            if (heroes.Sum(h => Pvp.UnitPower(h, level, rarity)) >= power) break;
        }
        // past level 60 the team still has to reach its power: its attack grows instead
        int reached = heroes.Sum(h => Pvp.UnitPower(h, level, rarity));
        float boost = reached > 0 && reached < power ? (float)power / reached : 1f;
        return heroes.Select((h, i) => new CustomBattle.Unit
        {
            hero = h.name, cell = EnemyCells[i], level = level, rarity = rarity, skillLevel = Mathf.Clamp(1 + level / 6, 1, 11), skills = PickSkills(rng), power = boost,
        }).ToList();
    }

    static int TeamPower(List<CustomBattle.Unit> team) => EnemyPower(team);

    /// <summary>A building nobody has taken yet is held by a 5-lineup bot garrison.</summary>
    void EnsureGarrison(MapSite b)
    {
        if (b.kind != SiteKind.Building || !string.IsNullOrEmpty(b.owner) || b.defenders.Count > 0) return;
        var rng = new System.Random(b.id.GetHashCode());
        int basePower = Mathf.RoundToInt(PlayerSquadPower() * BuildingRules.GarrisonPower[(int)b.size]);
        for (int i = 0; i < BuildingRules.Slots; i++)
        {
            var team = TeamOfPower(b.id + "g" + i, Mathf.RoundToInt(basePower * (0.8f + 0.4f * (float)rng.NextDouble())));
            b.defenders.Add(new BuildingDefender { name = $"Garrison {i + 1}", team = team, power = TeamPower(team) });
        }
    }

    /// <summary>Lineups set by an alliance's bot members (some slots stay empty).</summary>
    void FillWithMembers(MapSite b, string tag, int seed, int max)
    {
        var rng = new System.Random(seed);
        var used = new HashSet<string>(s.sites.SelectMany(x => x.defenders).Select(d => d.name));   // one building lineup per member
        var members = s.castles.Where(c => !c.isPlayer && c.tag == tag && !used.Contains(c.name)).OrderBy(_ => rng.Next()).Take(max).ToList();
        float share = SquadShare();
        foreach (var c in members)
        {
            if (b.defenders.Count >= BuildingRules.Slots) break;
            var team = TeamOfPower(c.id + "b", Mathf.RoundToInt(c.power * share));
            b.defenders.Add(new BuildingDefender { name = c.name, team = team, power = TeamPower(team) });
        }
    }

    /// <summary>The lock ran out before all 5 fell: health and lineups reset.</summary>
    static int Defeats(MapSite b, string who) => b.defenders.Count(d => d.beaten && d.beatenBy == who);

    static void EndLock(MapSite b)
    {
        foreach (var d in b.defenders) { d.beaten = false; d.beatenBy = ""; }
        b.attacker = "";
        b.lockUntil = 0;
        b.playerBeat = false;
    }

    void Capture(MapSite b, string tag, long at)
    {
        b.owner = tag;
        b.defenders.Clear();
        b.lockUntil = 0;
        b.playerBeat = false;
        b.shieldUntil = at + TimeSpan.FromHours(BuildingRules.ShieldHours).Ticks;
        if (s.defendingAt == b.id) s.defendingAt = "";
        if (tag == MyTag) FillWithMembers(b, tag, unchecked((int)at), 2);   // a couple of allies move in at once; you can add yours
        UpdateBuffs();
    }

    void UpdateBuffs()
    {
        var a = new int[(int)ResearchStat.All + 1];
        foreach (var b in s.sites.Where(x => x.kind == SiteKind.Building && !string.IsNullOrEmpty(x.owner) && x.owner == MyTag))
            a[(int)BuildingRules.BuffStat[(int)b.size]] += BuildingRules.BuffPercent[(int)b.size];
        WorldBonus.Set(a);
    }

    static List<CustomBattle.Unit> ToUnits(List<LineupEntry> entries)
    {
        var ph = PlayerHeroes.Current;
        return entries.Select(e =>
        {
            var skills = (e.equipped ?? new string[0]).Where(x => !string.IsNullOrEmpty(x)).ToArray();
            return new CustomBattle.Unit
            {
                hero = e.hero, cell = e.cell, level = ph.Level(e.hero), rarity = (int)ph.RarityOf(e.hero), skills = skills,
                skillLevel = skills.Length == 0 ? 1 : skills.Max(x => ph.SkillLevel(x)),
            };
        }).ToList();
    }

    // ------------------------------------------------------------------ the player's side

    /// <summary>Why the player can't march on this building now, or null.</summary>
    string CanAttackBuilding(MapSite b, long now)
    {
        if (string.IsNullOrEmpty(MyTag)) return "Join an alliance to fight for Neutral-Buildings";
        if (b.owner == MyTag) return "Your alliance holds it";
        if (b.Shielded(now)) return "It's shielded";
        if (b.Locked(now) && b.attacker == MyTag && Defeats(b, "me") >= BuildingRules.MaxDefeatsPerLock)
            return $"You've beaten {BuildingRules.MaxDefeatsPerLock} lineups this lock, the most one player may. Your allies must beat the rest";
        return null;
    }

    public string DefendBuilding(string siteId)
    {
        var b = Site(siteId);
        long now = Now;
        if (b == null || b.kind != SiteKind.Building) return "Not a Neutral-Building";
        if (string.IsNullOrEmpty(MyTag) || b.owner != MyTag) return "Only your alliance's buildings can be defended";
        if (b.Locked(now)) return "It's under attack. Wait for the lock to end";
        if (s.buildingDefence.team.Count == 0) return "EMPTY";
        var old = Site(s.defendingAt);
        if (old != null && old != b && old.Locked(now)) return $"Your lineup is in a locked fight at {old.name}";
        if (old != null) old.defenders.RemoveAll(d => d.isPlayer);
        if (b.defenders.Count >= BuildingRules.Slots) { if (old != null && old != b) old.defenders.Add(MyDefender()); return "All 5 slots are taken"; }
        b.defenders.Add(MyDefender());
        s.defendingAt = b.id;
        Save();
        return null;
    }

    BuildingDefender MyDefender()
    {
        var team = ToUnits(s.buildingDefence.team);
        return new BuildingDefender { name = Player.name, isPlayer = true, team = team, power = Pvp.LineupPower(s.buildingDefence.team) };
    }

    public bool CanRemove(MapSite b, int index)
    {
        if (b == null || index < 0 || index >= b.defenders.Count || b.owner != MyTag || b.Locked(Now)) return false;
        if (b.defenders[index].isPlayer) return true;
        var me = Alliance.Service.Mine?.members.FirstOrDefault(m => m.isPlayer);
        return me != null && me.rank >= AllianceRank.Officer;   // only Leader and Officers remove other members' lineups
    }

    public string RemoveDefender(string siteId, int index)
    {
        var b = Site(siteId);
        if (!CanRemove(b, index)) return "You can't remove that lineup";
        if (b.defenders[index].isPlayer) s.defendingAt = "";
        b.defenders.RemoveAt(index);
        Save();
        return null;
    }

    /// <summary>The player's squad reached a Neutral-Building: it fights the next lineup still standing.</summary>
    WorldReport FightBuilding(March m, MapSite b, List<LineupEntry> squad)
    {
        var rep = new WorldReport();
        string why = CanAttackBuilding(b, m.arrive);
        if (why != null) { rep.noFight = true; rep.title = b.name; rep.lines.Add(why + ". Your squad is coming back."); return rep; }
        EnsureGarrison(b);
        if (!b.Locked(m.arrive))
        {
            if (b.lockUntil != 0) EndLock(b);
            b.lockUntil = m.arrive + TimeSpan.FromHours(BuildingRules.LockHours).Ticks;   // the first hit locks all 5 lineups for 2 h
            b.attacker = MyTag;
        }
        var next = b.defenders.FirstOrDefault(d => !d.beaten);
        int size = (int)b.size;
        if (next != null)
        {
            int seed = unchecked((int)(m.arrive ^ (m.arrive >> 32)) ^ b.id.GetHashCode());
            var res = QuickBattle.Run(new CustomBattle.Request { enemies = next.team, playerTeam = squad, enemyName = next.name, maxRounds = 30 }, seed);
            rep.won = res.LeftWon;
            rep.title = (rep.won ? "Beat " : "Lost to ") + $"{next.name} · {b.name}";
            int xp = Mathf.RoundToInt(WorldRules.CastleXp * (rep.won ? 1f : WorldRules.LossXp));
            foreach (var e in squad) PlayerHeroes.Current.AddXp(e.hero, xp, false);
            PlayerHeroes.Current.Save();
            if (!rep.won)
            {
                PutDown(squad.Select(e => e.hero), m.arrive);
                rep.lines.Add($"{(squad.Count == 1 ? "Your hero is" : $"Your {squad.Count} heroes are")} down for {WorldRules.DownMinutes} min.");
                rep.lines.Add($"+{xp} XP to each hero");
                return rep;
            }
            next.beaten = true;
            next.beatenBy = "me";
            b.playerBeat = true;
            PlayerInventory.Current.AddCoins(BuildingRules.FightCoins[size]);
            rep.rewards.Add(RewardItem.Coins(BuildingRules.FightCoins[size]));
            rep.lines.Add($"+{xp} XP to each hero");
            int left = b.defenders.Count(d => !d.beaten);
            if (left > 0)
            {
                int mine = Defeats(b, "me");
                rep.lines.Add($"{left} lineup{(left == 1 ? "" : "s")} left. Beaten lineups stay beaten until the lock ends. "
                    + (mine >= BuildingRules.MaxDefeatsPerLock ? "You've beaten your 2 for this lock: allies will attack it too." : $"You can beat {BuildingRules.MaxDefeatsPerLock - mine} more."));
                return rep;
            }
        }
        else
        {
            rep.won = true;
            rep.title = $"{b.name} had no defenders";
        }

        // all 5 beaten: the building is the alliance's
        if (b.playerBeat)
        {
            PlayerInventory.Current.AddGems(BuildingRules.ExclusiveGems[size]);
            rep.rewards.Add(RewardItem.Gems(BuildingRules.ExclusiveGems[size]));
        }
        rep.title = $"Captured · {b.name}";
        rep.lines.Add(CaptureForMe(b, m.arrive, false));
        return rep;
    }

    /// <summary>The player's alliance takes the building: member coins by Mail (and the exclusive gems too, when the player wasn't the one who finished it).</summary>
    string CaptureForMe(MapSite b, long at, bool gemsInMail)
    {
        int size = (int)b.size;
        var rewards = new List<RewardItem> { RewardItem.Coins(BuildingRules.MemberCoins[size]) };
        if (gemsInMail && b.playerBeat) rewards.Add(RewardItem.Gems(BuildingRules.ExclusiveGems[size]));
        Capture(b, MyTag, at);
        PlayerMail.Send(MailKind.Alliance, $"Your alliance captured {b.name}",
            $"[{MyTag}] took {b.name}. Every member gets a share, plus {BuildingRules.Buff(b.size)} and {BuildingRules.IncomePerHour[size]:N0} coins an hour while you hold it."
            + (rewards.Count > 1 ? " You beat a lineup in the fight: the exclusive gems are yours." : ""),
            "Alliance", rewards, "WORLD");
        return $"Shielded for {BuildingRules.ShieldHours} h. {BuildingRules.Buff(b.size)} for your alliance. Member rewards are in Mail.";
    }

    /// <summary>A bot ally hits a building the player's alliance has locked (each ally beats at most 2 lineups too).</summary>
    void AllyHit(MapSite b, long t, System.Random rng, WorldReport rep)
    {
        var next = b.defenders.FirstOrDefault(d => !d.beaten);
        if (next == null) return;
        var allies = s.castles.Where(c => !c.isPlayer && c.tag == MyTag && Defeats(b, c.name) < BuildingRules.MaxDefeatsPerLock).ToList();
        if (allies.Count == 0) return;
        var ally = allies[rng.Next(allies.Count)];
        var res = QuickBattle.Run(TeamOfPower(ally.id + "h", Mathf.RoundToInt(ally.power * SquadShare())), next.team, rng.Next(), ally.name, next.name);
        if (!res.LeftWon) return;
        next.beaten = true;
        next.beatenBy = ally.name;
        if (b.defenders.All(d => d.beaten)) rep.lines.Add($"[{MyTag}] {ally.name} beat the last lineup: your alliance captured {b.name}. " + CaptureForMe(b, t, true));
        else rep.lines.Add($"Ally {ally.name} beat {next.name} at {b.name} ({b.defenders.Count(d => !d.beaten)} left)");
    }

    // ------------------------------------------------------------------ over time

    /// <summary>Lock ends, building income, and bot alliances fighting over buildings (also caught up for closed time).</summary>
    WorldReport SimulateBuildings(long from, long now)
    {
        long minute = TimeSpan.FromMinutes(1).Ticks;
        var rep = new WorldReport { noFight = true };
        foreach (var b in s.sites.Where(x => x.kind == SiteKind.Building && x.lockUntil != 0 && x.lockUntil <= now)) EndLock(b);

        // income for the buildings the player's alliance holds
        if (s.lastIncome == 0 || s.lastIncome > now) s.lastIncome = now;
        long incomeFrom = Math.Max(s.lastIncome, now - TimeSpan.FromHours(WorldRules.OfflineAttackHours).Ticks);
        long minutes = (now - incomeFrom) / minute;
        if (minutes >= 1)
        {
            int perHour = s.sites.Where(x => x.kind == SiteKind.Building && !string.IsNullOrEmpty(MyTag) && x.owner == MyTag).Sum(x => BuildingRules.IncomePerHour[(int)x.size]);
            int pay = (int)(perHour * minutes / 60);
            if (pay > 0) PlayerInventory.Current.AddCoins(pay);
            if (minutes >= 60 && pay > 0) rep.lines.Add($"Your alliance's buildings paid you {pay:N0} coins");
            s.lastIncome = incomeFrom + minutes * minute;
        }

        for (long t = from + minute; t <= now; t += minute)
        {
            var rng = new System.Random(unchecked((int)(t / minute)) ^ s.seed ^ 0x5bd1);
            if (rng.NextDouble() < BuildingRules.BotCapturePerMinute)
            {
                // bot alliances fight among themselves off-screen: the building just changes hands
                var open = s.sites.Where(x => x.kind == SiteKind.Building && x.owner != MyTag && !x.Shielded(t) && !x.Locked(t)).ToList();
                if (open.Count > 0)
                {
                    var b = open[rng.Next(open.Count)];
                    var tag = BotTags[rng.Next(BotTags.Length)];
                    if (tag != b.owner && tag != MyTag)
                    {
                        Capture(b, tag, t);
                        FillWithMembers(b, tag, rng.Next(), 3 + rng.Next(3));
                    }
                }
            }
            if (!string.IsNullOrEmpty(MyTag))
                foreach (var b in s.sites.Where(x => x.kind == SiteKind.Building && x.Locked(t) && x.attacker == MyTag && x.owner != MyTag).ToList())
                    if (rng.NextDouble() < BuildingRules.AllyHitPerMinute) AllyHit(b, t, rng, rep);
            if (!string.IsNullOrEmpty(MyTag) && rng.NextDouble() < BuildingRules.BotAssaultPerMinute)
            {
                var mine = s.sites.Where(x => x.kind == SiteKind.Building && x.owner == MyTag && !x.Shielded(t) && !x.Locked(t)).ToList();
                if (mine.Count > 0) Assault(mine[rng.Next(mine.Count)], BotTags.Where(x => x != MyTag).ElementAt(rng.Next(BotTags.Length - 1)), t, rng, rep);
            }
        }
        return rep.lines.Count > 0 ? rep : null;
    }

    /// <summary>A bot alliance attacks one of the player's alliance's buildings with up to 5 lineups, in one go.</summary>
    void Assault(MapSite b, string tag, long t, System.Random rng, WorldReport rep)
    {
        float share = SquadShare();
        var attackers = s.castles.Where(c => !c.isPlayer && c.tag == tag).OrderBy(_ => rng.Next()).Take(BuildingRules.Slots)
            .Select(c => (c.name, team: TeamOfPower(c.id + "a", Mathf.RoundToInt(c.power * share)))).ToList();
        b.lockUntil = t + TimeSpan.FromHours(BuildingRules.LockHours).Ticks;
        b.attacker = tag;
        int ai = 0, wins = 0;
        foreach (var d in b.defenders.Where(d => !d.beaten))
        {
            while (ai < attackers.Count)
            {
                var res = QuickBattle.Run(attackers[ai].team, d.team, rng.Next(), attackers[ai].name, d.name);
                if (d.isPlayer)
                    PlayerMail.SendReport(res.LeftWon ? $"[{tag}] {attackers[ai].name} beat your lineup at {b.name}" : $"Your lineup at {b.name} held against [{tag}] {attackers[ai].name}",
                        new MailReport
                        {
                            mode = "World Map", outcome = res.LeftWon ? MailReport.Outcome.DefenceLost : MailReport.Outcome.DefenceHeld, opponent = attackers[ai].name,
                            round = res.rounds, maxRounds = 30, simulated = true, delta = b.name,
                            mine = new ReportSide { name = d.name, power = d.power, heroes = d.team.Select(u => new ReportHero { hero = u.hero, level = u.level }).ToList() },
                            theirs = new ReportSide { name = attackers[ai].name, power = TeamPower(attackers[ai].team), heroes = attackers[ai].team.Select(u => new ReportHero { hero = u.hero, level = u.level }).ToList() },
                        });
                if (res.LeftWon)
                {
                    d.beaten = true;
                    d.beatenBy = attackers[ai].name;
                    if (++wins >= BuildingRules.MaxDefeatsPerLock) { ai++; wins = 0; }   // the same cap holds for bots
                    break;
                }
                ai++;   // that attacker lost; the next one tries
                wins = 0;
            }
            if (ai >= attackers.Count) break;
        }
        if (b.defenders.All(d => d.beaten))
        {
            Capture(b, tag, t);
            FillWithMembers(b, tag, rng.Next(), 3 + rng.Next(3));
            rep.lines.Add($"[{tag}] captured {b.name} from your alliance");
        }
        else rep.lines.Add($"[{tag}] attacked {b.name}: it held ({b.defenders.Count(d => d.beaten)} of {b.defenders.Count} lineups beaten, locked {BuildingRules.LockHours} h)");
    }
}
