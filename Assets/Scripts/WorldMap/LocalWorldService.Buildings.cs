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
    /// <summary>Offline: chance a minute that one more bot squad joins a building's open fight window.</summary>
    public const double BotJoinPerMinute = 1.0 / 8.0;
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
    public const double BotCapturePerMinute = 1.0 / 240.0;        // bot alliances open fights on unowned / other bot buildings
    public const double BotAssaultPerMinute = 1.0 / 180.0;        // bot alliances open fights on the player's alliance's buildings

    public static string Buff(BuildingSize size) =>
        $"+{BuffPercent[(int)size]}% {(BuffStat[(int)size] == ResearchStat.All ? "all hero stats" : "hero " + BuffStat[(int)size])}";
}

/// <summary>
/// The stat buffs from Neutral-Buildings the player's alliance holds, cached in PlayerPrefs so hero stats can read them
/// without loading the World Map (AllianceBonus.StatPercent adds them).
/// </summary>
public static class WorldBonus
{
    const string Key = BuffsKey;
    internal const string BuffsKey = "world.buffs";
    static int[] cache;

    public static int StatPercent(ResearchStat stat)
    {
        if (stat == ResearchStat.All) return 0;
        cache ??= Parse(PlayerPrefs.GetString(Key, ""));
        return cache[(int)stat] + cache[(int)ResearchStat.All];
    }

    /// <summary>Reset all game data: no buffs held.</summary>
    public static void ResetAll()
    {
        cache = null;
        PlayerPrefs.DeleteKey(Key);
    }

    /// <summary>The buildings the player's alliance holds, by size (from the map, or the server's alliance state).</summary>
    public static void SetHeld(int[] bySize)
    {
        var a = new int[(int)ResearchStat.All + 1];
        for (int i = 0; i < bySize.Length && i < BuildingRules.BuffStat.Length; i++)
            a[(int)BuildingRules.BuffStat[i]] += BuildingRules.BuffPercent[i] * bySize[i];
        cache ??= Parse(PlayerPrefs.GetString(Key, ""));
        if (!a.SequenceEqual(cache)) Set(a);
    }

    static void Set(int[] perStat)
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
    public string tag;
    public bool isPlayer;
    public bool stationed;
    public int power;
}

public partial class LocalWorldService
{
    string MyTag => Player.tag ?? "";

    public static string SerializeBuildingDefenders(List<BuildingDefender> defenders)
    {
        var entries = (defenders ?? new List<BuildingDefender>()).Select(d => new BuildingDefenderSyncEntry
        {
            name = d.name ?? "",
            tag = d.tag ?? "",
            isPlayer = d.isPlayer,
            stationed = d.stationed,
            power = d.power,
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
            replay = fight.replayId ?? "",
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
        MailOutcome(rep);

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
            d.tag = w.tag ?? "";
            d.isPlayer = w.isPlayer;
            d.stationed = w.stationed;
            d.power = w.power;
            if (!d.isPlayer && d.tag == "") d.team = TeamOfPower($"{site.id}:{d.name}", d.power, true);   // the server's guards: same key, same villains
        }
        while (site.defenders.Count > wire.Length)
            site.defenders.RemoveAt(site.defenders.Count - 1);
    }

    /// <summary>The server's lineups for a building (online): replace the local copy; the player's own placement follows them.</summary>
    internal void ApplyServerDefenders(MapSite site, WorldServer.BuildingDefenderWire[] wire)
    {
        site.defenders.Clear();
        ApplyDefenderWire(site, wire);
        if (site.defenders.Any(d => d.isPlayer && !d.stationed)) s.defendingAt = site.id;
        else if (s.defendingAt == site.id) s.defendingAt = "";
    }

    public string DefendingAt => s.defendingAt ?? "";

    public List<BuildingDefender> Defenders(MapSite b)
    {
        EnsureGarrison(b);
        return b.defenders;
    }

    /// <summary>The player's campaign lineup power: what garrisons are measured against.</summary>
    static int PlayerSquadPower() => Mathf.Max(1000, BestFivePower());

    /// <summary>Five heroes (picked from the key) levelled until they reach a power; at most level 60 Mythic, as a player's.
    /// <paramref name="villains"/>: building guards, with their own skill and no equipped ones, as on the server.</summary>
    static List<CustomBattle.Unit> TeamOfPower(string key, int power, bool villains = false)
    {
        var rng = new System.Random(key.GetHashCode());
        var heroes = villains ? BeastTypes.Villains(key, EnemyCells.Length).Select(GameCatalog.Instance.Hero).ToList()
            : GameCatalog.Instance.heroes.Where(h => h != null).OrderBy(_ => rng.Next()).Take(EnemyCells.Length).ToList();
        int level = 1, rarity = 0;
        for (; level < Progression.MaxLevel; level++)
        {
            rarity = Mathf.Min(5, (level - 1) / Progression.LevelsPerRarity);   // the lowest rarity a player's hero could have this level at
            if (heroes.Sum(h => Pvp.UnitPower(h, level, rarity)) >= power) break;
        }
        return heroes.Select((h, i) => new CustomBattle.Unit
        {
            hero = h.name, cell = EnemyCells[i], level = level, rarity = rarity, skillLevel = Mathf.Clamp(1 + level / 6, 1, 11), skills = villains ? new string[0] : PickSkills(rng),
        }).ToList();
    }

    static int TeamPower(List<CustomBattle.Unit> team) => EnemyPower(team);

    /// <summary>A building nobody has taken yet is held by a 5-lineup bot garrison.</summary>
    void EnsureGarrison(MapSite b)
    {
        if (b.kind != SiteKind.Building || !string.IsNullOrEmpty(b.owner) || b.Locked(Now)) return;
        // guards saved before they were villains
        if (b.defenders.All(d => !d.isPlayer && string.IsNullOrEmpty(d.tag) && (d.team ?? new List<CustomBattle.Unit>()).Any(u => !BeastTypes.AllVillains.Contains(u.hero)))) b.defenders.Clear();
        if (b.defenders.Count > 0) return;
        var rng = new System.Random(b.id.GetHashCode());
        int basePower = Mathf.RoundToInt(PlayerSquadPower() * BuildingRules.GarrisonPower[(int)b.size]);
        for (int i = 0; i < BuildingRules.Slots; i++)
        {
            string guard = $"Guard {i + 1}";
            var team = TeamOfPower($"{b.id}:{guard}", Mathf.RoundToInt(basePower * (0.8f + 0.4f * (float)rng.NextDouble())), true);
            b.defenders.Add(new BuildingDefender { name = guard, tag = "", team = team, power = TeamPower(team) });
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
            b.defenders.Add(new BuildingDefender { name = c.name, tag = tag, team = team, power = TeamPower(team) });
        }
    }

    // ------------------------------------------------------------------ the fight window

    static int Beats(MapSite b, string who) => (int)(b.beats.FirstOrDefault(k => k.key == who)?.n ?? 0);

    static void Add(List<KeyCount> list, string key, long n)
    {
        var k = list.FirstOrDefault(x => x.key == key);
        if (k == null) list.Add(k = new KeyCount { key = key });
        k.n += n;
    }

    /// <summary>The first hit starts the fixed 2 h window; lineups already inside start counting hold time now.</summary>
    static void StartWindow(MapSite b, long at)
    {
        b.lockUntil = at + TimeSpan.FromHours(BuildingRules.LockHours).Ticks;
        b.held.Clear();
        b.beats.Clear();
        b.playerBeat = false;
        b.playerIn = false;
        foreach (var d in b.defenders) d.since = at;
    }

    March StationedMarch(MapSite b) => s.marches.FirstOrDefault(m => m.target == b.id && m.fought);

    /// <summary>A lineup leaves its slot: its alliance keeps the time it held; the player's squad walks home.</summary>
    void Leave(MapSite b, BuildingDefender d, long at)
    {
        if (b.lockUntil != 0) Add(b.held, d.tag, Math.Max(0, at - d.since));
        b.defenders.Remove(d);
        if (!d.isPlayer) return;
        if (d.stationed) { var m = StationedMarch(b); if (m != null) m.back = Math.Min(m.back, at + (m.arrive - m.start)); }
        else if (s.defendingAt == b.id) s.defendingAt = "";
    }

    static BuildingDefender Occupant(string name, string tag, bool isPlayer, List<CustomBattle.Unit> team, int power, long at) =>
        new BuildingDefender { name = name, tag = tag, isPlayer = isPlayer, stationed = true, team = team, power = power, since = at };

    static string Side(string tag) => tag == "" ? "Guards" : $"[{tag}]";

    /// <summary>Lineups inside by alliance, most first: "[VJR] 3 · [ZZZ] 2".</summary>
    public static string Count(MapSite b)
    {
        var parts = b.defenders.GroupBy(d => d.tag ?? "").OrderByDescending(g => g.Count()).Select(g => $"{Side(g.Key)} {g.Count()}").ToList();
        return parts.Count == 0 ? "nobody inside" : string.Join(" · ", parts);
    }

    /// <summary>Most lineups wins. A tie keeps the holder; an unowned building goes to the tied alliance that held slots longest.</summary>
    static string Winner(MapSite b)
    {
        var counts = b.defenders.GroupBy(d => d.tag ?? "").Select(g => (tag: g.Key, n: g.Count())).ToList();
        if (counts.Count == 0) return b.owner;
        int top = counts.Max(c => c.n);
        var tied = counts.Where(c => c.n == top).Select(c => c.tag).ToList();
        if (tied.Count == 1) return tied[0];
        if (!string.IsNullOrEmpty(b.owner)) return b.owner;
        return tied.Where(t => t != "").OrderByDescending(t => b.held.FirstOrDefault(k => k.key == t)?.n ?? 0).FirstOrDefault() ?? "";
    }

    /// <summary>The 2 h mark: the winner holds it, every lineup inside goes home and a 1-day shield starts.</summary>
    void EndWindow(MapSite b, long at, WorldReport rep)
    {
        foreach (var d in b.defenders) Add(b.held, d.tag, Math.Max(0, at - d.since));
        string winner = Winner(b), was = b.owner ?? "", count = Count(b);
        bool mineIn = b.playerIn || b.defenders.Any(d => d.isPlayer), gems = b.playerBeat;
        if (s.defendingAt == b.id) s.defendingAt = "";
        b.defenders.Clear();   // stationed squads already walk home at the window end (their march's back time)
        b.lockUntil = 0;
        b.held.Clear();
        b.beats.Clear();
        b.playerBeat = b.playerIn = false;
        b.owner = winner;
        b.shieldUntil = at + TimeSpan.FromHours(BuildingRules.ShieldHours).Ticks;
        bool changed = winner != was;
        // the winner's members put lineups back in (the player places their own)
        if (winner != "") FillWithMembers(b, winner, unchecked((int)at), winner == MyTag ? 2 : 3 + (int)(at % 3));
        UpdateBuffs();
        string result = changed ? (winner == "" ? $"{b.name} stays unowned" : $"[{winner}] captured {b.name}")
                                : (winner == "" ? $"The guards kept {b.name}" : $"[{winner}] kept {b.name}");
        bool mine = !string.IsNullOrEmpty(MyTag) && (winner == MyTag || was == MyTag);
        if (changed && winner == MyTag && !string.IsNullOrEmpty(MyTag)) CaptureMail(b, gems);
        if (!mineIn && !mine) return;
        rep.lines.Add($"{result} ({count})");
        if (mineIn)
            PlayerMail.Send(MailKind.Alliance, $"The fight for {b.name} is over",
                $"{result}.\nFinal count: {count}.\nEvery lineup inside went home. {b.name} is shielded for {BuildingRules.ShieldHours} h.", "World Map", null, "WORLD");
    }

    /// <summary>The player's alliance won the building: member coins, and the exclusive gems when the player beat a lineup.</summary>
    void CaptureMail(MapSite b, bool gems)
    {
        int size = (int)b.size;
        var rewards = new List<RewardItem> { RewardItem.Coins(BuildingRules.MemberCoins[size]) };
        if (gems) rewards.Add(RewardItem.Gems(BuildingRules.ExclusiveGems[size]));
        PlayerMail.Send(MailKind.Alliance, $"Your alliance captured {b.name}",
            $"[{MyTag}] holds {b.name}. Every member gets a share, plus {BuildingRules.Buff(b.size)} and {BuildingRules.IncomePerHour[size]:N0} coins an hour while you hold it."
            + (gems ? " You beat a lineup in the fight: the exclusive gems are yours." : ""),
            "Alliance", rewards, "WORLD");
    }

    void UpdateBuffs()
    {
        var held = new int[BuildingRules.BuffStat.Length];
        foreach (var b in s.sites.Where(x => x.kind == SiteKind.Building && !string.IsNullOrEmpty(x.owner) && x.owner == MyTag)) held[(int)b.size]++;
        WorldBonus.SetHeld(held);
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

    /// <summary>Why the player can't march on this building now, or null. Starting: also no second squad on the way.</summary>
    string CanAttackBuilding(MapSite b, long now, bool starting = false)
    {
        if (string.IsNullOrEmpty(MyTag)) return "Join an alliance to fight for Neutral-Buildings";
        if (b.Shielded(now)) return "It's shielded";
        bool open = b.Locked(now);
        if (!open && b.owner == MyTag) return "Your alliance holds it";
        if (starting && s.marches.Any(m => m.target == b.id)) return "One of your squads is already there or on its way";
        if (b.defenders.Any(d => d.isPlayer)) return "You already have a lineup in it: one slot per player";
        if (!open) return null;
        bool foes = b.defenders.Any(d => d.tag != MyTag), full = b.defenders.Count >= BuildingRules.Slots;
        if (!foes && full) return "All 5 slots are your alliance's";
        if (foes && full && Beats(b, "me") >= BuildingRules.MaxDefeatsPerLock)
            return $"You've beaten {BuildingRules.MaxDefeatsPerLock} lineups in this fight, the most one player may. Your allies must beat the rest";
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
        return new BuildingDefender { name = Player.name, tag = MyTag, isPlayer = true, team = team, power = Pvp.LineupPower(s.buildingDefence.team) };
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

    /// <summary>
    /// The player's squad reached a Neutral-Building: it fights the first lineup of another alliance and takes its slot,
    /// or takes an empty slot. It stays there until the window ends or someone beats it.
    /// </summary>
    WorldReport FightBuilding(March m, MapSite b, List<LineupEntry> squad)
    {
        var rep = new WorldReport();
        if (b.lockUntil != 0 && b.lockUntil <= m.arrive) EndWindow(b, b.lockUntil, rep);
        string why = CanAttackBuilding(b, m.arrive);
        if (why != null) { rep.noFight = true; rep.title = b.name; rep.lines.Add(why + ". Your squad is coming back."); return rep; }
        EnsureGarrison(b);
        if (!b.Locked(m.arrive)) StartWindow(b, m.arrive);
        b.playerIn = true;
        int size = (int)b.size;
        var foe = b.defenders.FirstOrDefault(d => d.tag != MyTag);
        if (foe != null && Beats(b, "me") >= BuildingRules.MaxDefeatsPerLock) foe = null;   // capped: an open slot is still free to take
        int slot = b.defenders.Count;
        if (foe != null)
        {
            int seed = unchecked((int)(m.arrive ^ (m.arrive >> 32)) ^ b.id.GetHashCode());
            var res = QuickBattle.Run(new CustomBattle.Request { enemies = foe.team, playerTeam = squad, enemyName = foe.name, maxRounds = 30 }, seed);
            rep.won = res.LeftWon;
            rep.replay = KeepReplay(res, b.name, foe.name);
            rep.title = (rep.won ? "Beat " : "Lost to ") + $"{Side(foe.tag)} {foe.name} · {b.name}";
            int xp = Mathf.RoundToInt(WorldRules.CastleXp * (rep.won ? 1f : WorldRules.LossXp));
            foreach (var e in squad) PlayerHeroes.Current.AddXp(e.hero, xp, false);
            PlayerHeroes.Current.Save();
            HeroFights.Count(squad.Select(e => e.hero));
            rep.lines.Add($"+{xp} XP to each hero");
            if (!rep.won)
            {
                PutDown(squad.Select(e => e.hero), m.arrive);
                rep.lines.Add($"{(squad.Count == 1 ? "Your hero is" : $"Your {squad.Count} heroes are")} down for {WorldRules.DownMinutes} min.");
                return rep;
            }
            Add(b.beats, "me", 1);
            b.playerBeat = true;
            PlayerInventory.Current.AddCoins(BuildingRules.FightCoins[size]);
            rep.rewards.Add(RewardItem.Coins(BuildingRules.FightCoins[size]));
            slot = b.defenders.IndexOf(foe);
            Leave(b, foe, m.arrive);
        }
        else if (b.defenders.Count >= BuildingRules.Slots)
        {
            rep.noFight = true;
            rep.title = b.name;
            rep.lines.Add("No slot left for you. Your squad is coming back.");
            return rep;
        }
        else
        {
            rep.won = true;
            rep.title = $"Took an empty slot · {b.name}";
        }
        b.defenders.Insert(Mathf.Min(slot, b.defenders.Count), Occupant(Player.name, MyTag, true, ToUnits(squad), Pvp.LineupPower(squad), m.arrive));
        m.back = b.lockUntil + (m.arrive - m.start);   // it holds the slot until the window ends, then walks home
        rep.lines.Add($"Your squad holds a slot until the fight ends in {Clock(b.lockUntil - m.arrive)}. Most lineups then wins: {Count(b)}.");
        return rep;
    }

    /// <summary>
    /// A bot alliance member's squad reaches a building in its window: it fights the first lineup of another alliance
    /// and takes its slot, or takes an empty one. Beating the player's squad sends it home with its heroes down.
    /// </summary>
    void BotJoin(MapSite b, MapCastle c, long t, System.Random rng, WorldReport rep)
    {
        if (b.defenders.Any(d => !d.isPlayer && d.name == c.name)) return;   // one slot per player
        var team = TeamOfPower(c.id + "a", Mathf.RoundToInt(c.power * SquadShare()));
        var foe = b.defenders.FirstOrDefault(d => d.tag != c.tag);
        if (foe != null && Beats(b, c.name) >= BuildingRules.MaxDefeatsPerLock) foe = null;
        int slot = b.defenders.Count;
        if (foe != null)
        {
            var res = QuickBattle.Run(team, foe.team, rng.Next(), c.name, foe.name);
            if (foe.isPlayer)
                PlayerMail.SendReport(res.LeftWon ? $"[{c.tag}] {c.name} beat your {(foe.stationed ? "squad" : "lineup")} at {b.name}" : $"Your {(foe.stationed ? "squad" : "lineup")} at {b.name} held against [{c.tag}] {c.name}",
                    new MailReport
                    {
                        mode = "World Map", outcome = res.LeftWon ? MailReport.Outcome.DefenceLost : MailReport.Outcome.DefenceHeld, opponent = c.name,
                        round = res.rounds, maxRounds = 30, simulated = true, delta = b.name, replay = KeepReplay(res, b.name, foe.name, c.name), mineRight = true,
                        mine = new ReportSide { name = foe.name, power = foe.power, heroes = foe.team.Select(u => new ReportHero { hero = u.hero, level = u.level }).ToList() },
                        theirs = new ReportSide { name = c.name, power = TeamPower(team), heroes = team.Select(u => new ReportHero { hero = u.hero, level = u.level }).ToList() },
                    });
            if (!res.LeftWon) return;
            Add(b.beats, c.name, 1);
            slot = b.defenders.IndexOf(foe);
            if (foe.isPlayer)
            {
                if (foe.stationed) PutDown(foe.team.Select(u => u.hero), t);
                rep.lines.Add($"[{c.tag}] {c.name} beat your {(foe.stationed ? $"squad at {b.name}: it's coming home, heroes down {WorldRules.DownMinutes} min" : $"lineup at {b.name}")}");
            }
            Leave(b, foe, t);
        }
        else if (b.defenders.Count >= BuildingRules.Slots) return;
        b.defenders.Insert(Mathf.Min(slot, b.defenders.Count), Occupant(c.name, c.tag, false, team, TeamPower(team), t));
    }

    /// <summary>A bot alliance opens a fight on a building: a few of its members march in at once.</summary>
    void BotOpen(MapSite b, string tag, long t, System.Random rng, WorldReport rep)
    {
        EnsureGarrison(b);
        StartWindow(b, t);
        foreach (var c in s.castles.Where(c => !c.isPlayer && c.tag == tag).OrderBy(_ => rng.Next()).Take(2 + rng.Next(3)).ToList()) BotJoin(b, c, t, rng, rep);
        if (!string.IsNullOrEmpty(MyTag) && b.owner == MyTag)
            rep.lines.Add($"[{tag}] started a fight for {b.name}: {BuildingRules.LockHours} h, most lineups at the end wins ({Count(b)})");
    }

    // ------------------------------------------------------------------ over time

    /// <summary>Window ends, building income, and bot alliances fighting over buildings (also caught up for closed time).</summary>
    WorldReport SimulateBuildings(long from, long now, bool simulateFights)
    {
        long minute = TimeSpan.FromMinutes(1).Ticks;
        var rep = new WorldReport { noFight = true };

        // income for the buildings the player's alliance holds
        if (s.lastIncome == 0 || s.lastIncome > now) s.lastIncome = now;
        long incomeFrom = Math.Max(s.lastIncome, now - TimeSpan.FromHours(WorldRules.OfflineAttackHours).Ticks);
        long minutes = (now - incomeFrom) / minute / 3 * 3;   // every income an hour is whole coins per 3 minutes: nothing is rounded away
        if (minutes >= 1)
        {
            int perHour = s.sites.Where(x => x.kind == SiteKind.Building && !string.IsNullOrEmpty(MyTag) && x.owner == MyTag).Sum(x => BuildingRules.IncomePerHour[(int)x.size]);
            int pay = (int)(perHour * minutes / 60);
            if (pay > 0) PlayerInventory.Current.AddCoins(pay);
            if (minutes >= 60 && pay > 0) rep.lines.Add($"Your alliance's buildings paid you {pay:N0} coins");
            s.lastIncome = incomeFrom + minutes * minute;
        }
        if (!simulateFights) return rep.lines.Count > 0 ? rep : null;   // online: the server runs the fights

        var buildings = s.sites.Where(x => x.kind == SiteKind.Building).ToList();
        foreach (var b in buildings)
        {
            foreach (var d in b.defenders.Where(d => string.IsNullOrEmpty(d.tag))) d.tag = b.owner ?? "";   // saves from before lineups had a tag
            // outside a fight a building holds only its alliance's lineups; your lineup leaves when you change alliance
            foreach (var d in b.defenders.Where(d => (d.isPlayer && !d.stationed && d.tag != MyTag) || (b.lockUntil == 0 && d.tag != (b.owner ?? ""))).ToList())
                Leave(b, d, now);
        }

        for (long t = from + minute; t <= now; t += minute)
        {
            var rng = new System.Random(unchecked((int)(t / minute)) ^ s.seed ^ 0x5bd1);
            foreach (var b in buildings.Where(x => x.lockUntil != 0 && x.lockUntil <= t)) EndWindow(b, b.lockUntil, rep);
            if (rng.NextDouble() < BuildingRules.BotCapturePerMinute)
            {
                var open = buildings.Where(x => x.owner != MyTag && !x.Shielded(t) && !x.Locked(t)).ToList();
                if (open.Count > 0)
                {
                    var b = open[rng.Next(open.Count)];
                    var tag = BotTags[rng.Next(BotTags.Length)];
                    if (tag != b.owner && tag != MyTag) BotOpen(b, tag, t, rng, rep);
                }
            }
            if (!string.IsNullOrEmpty(MyTag) && rng.NextDouble() < BuildingRules.BotAssaultPerMinute)
            {
                var mine = buildings.Where(x => x.owner == MyTag && !x.Shielded(t) && !x.Locked(t)).ToList();
                if (mine.Count > 0) BotOpen(mine[rng.Next(mine.Count)], BotTags.Where(x => x != MyTag).ElementAt(rng.Next(BotTags.Length - 1)), t, rng, rep);
            }
            // in open windows, members of the alliances involved (the player's allies too) keep marching in
            foreach (var b in buildings.Where(x => x.Locked(t)).ToList())
            {
                if (rng.NextDouble() >= BuildingRules.BotJoinPerMinute) continue;
                var sides = b.defenders.Select(d => d.tag).Append(b.owner ?? "").Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
                if (sides.Count == 0) continue;
                string side = sides[rng.Next(sides.Count)];
                var members = s.castles.Where(c => !c.isPlayer && c.tag == side && !b.defenders.Any(d => !d.isPlayer && d.name == c.name)).ToList();
                if (members.Count > 0) BotJoin(b, members[rng.Next(members.Count)], t, rng, rep);
            }
        }
        return rep.lines.Count > 0 ? rep : null;
    }
}
