using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Async PvP for alliances: saved defence teams, alliance wars (stars against another alliance's defences),
/// and alliance rankings (temples are the World Map's Neutral-Buildings). Every fight is a real battle against a saved team.
/// </summary>
public partial class LocalAllianceService
{
    partial class State
    {
        public List<DefenceUnit> defence = new List<DefenceUnit>();
    }

    static readonly Vector2Int[] DefenceCells = { new Vector2Int(0, 1), new Vector2Int(0, 3), new Vector2Int(1, 0), new Vector2Int(1, 2), new Vector2Int(2, 1) };

    // ================================================================ defence teams

    public virtual IReadOnlyList<DefenceUnit> Defence => s.defence;

    /// <summary>Saves the player's current Lineup (heroes, places, levels, rarities, skills) as their defence.</summary>
    public virtual string SaveDefence()
    {
        var lineup = PlayerLineup.Load();
        if (lineup.entries.Count == 0) return "Set up your Lineup first";
        var ph = PlayerHeroes.Current;
        s.defence = lineup.entries.Select(e =>
        {
            var skills = (e.equipped ?? new string[0]).Where(x => !string.IsNullOrEmpty(x)).ToArray();
            return new DefenceUnit
            {
                hero = e.hero, cell = e.cell, level = ph.Level(e.hero), rarity = (int)ph.RarityOf(e.hero), skills = skills,
                skillLevel = skills.Length > 0 ? Mathf.RoundToInt((float)skills.Average(x => ph.SkillLevel(x))) : 1,
            };
        }).ToList();
        Save();
        return null;
    }

    /// <summary>A generated defence for a bot, matched to its power.</summary>
    static List<DefenceUnit> BotDefence(AllianceMember m)
    {
        var rng = new System.Random(m.id.GetHashCode() ^ m.power);
        var heroes = GameCatalog.Instance.heroes.Where(h => h != null).OrderBy(_ => rng.Next()).Take(5).ToList();
        var skills = GameCatalog.Instance.equipSkills.Where(x => x != null).Select(x => x.name).OrderBy(_ => rng.Next()).ToList();
        // a hero's power is about 340 x its level/rarity factor plus its skills (see PlayerPower)
        float factor = Mathf.Max(1f, (m.power / 5f - 260f) / 340f);
        int rarity = 0, level = 1;
        for (int r = 0; r <= 5; r++)
        {
            rarity = r;
            level = Mathf.Max(1, Mathf.RoundToInt((factor / (1f + 0.15f * r) - 1f) / 0.04f) + 1);
            if (level <= Progression.LevelCap((Rarity)r)) break;
        }
        level = Mathf.Min(level, Progression.LevelCap((Rarity)rarity));
        int skillLevel = Mathf.Clamp(1 + m.power / 4000, 1, Progression.MaxSkillLevel);
        var team = new List<DefenceUnit>();
        for (int i = 0; i < heroes.Count; i++)
            team.Add(new DefenceUnit
            {
                hero = heroes[i].name, cell = DefenceCells[i], level = level, rarity = rarity, skillLevel = skillLevel,
                skills = new[] { skills[(i * 2) % skills.Count], skills[(i * 2 + 1) % skills.Count] },
            });
        return team;
    }

    static Defender ToDefender(AllianceMember m) =>
        new Defender { memberId = m.id, name = m.name, hero = m.hero, power = m.power, team = BotDefence(m) };

    // ================================================================ wars

    /// <summary>Starts a new war (preparation day) against another alliance, if wars are open.</summary>
    void NewWar(AllianceInfo a, DateTime from)
    {
        var w = a.war;
        var foes = s.browse.Where(x => x.id != a.id && x.members.Count > 0).OrderBy(x => Math.Abs(x.TotalPower - a.TotalPower)).Take(3).ToList();
        if (foes.Count == 0) return;
        var foe = foes[Random.Range(0, foes.Count)];
        w.prepEnds = from.AddHours(Alliance.WarPrepHours).Ticks;
        w.battleEnds = from.AddHours(Alliance.WarPrepHours + Alliance.WarBattleHours).Ticks;
        w.enemyName = foe.name; w.enemyTag = foe.tag; w.enemyEmblem = foe.emblem; w.enemyColor = foe.color;
        w.enemies = foe.members.OrderByDescending(m => m.power).Take(Mathf.Clamp(a.members.Count, 3, 10)).Select(ToDefender).ToList();
        w.ourStars = w.theirStars = 0;
        w.attacksUsed = 0;
        w.settled = false;
        Post("", $"War declared on [{foe.tag}] {foe.name}! Battle day starts in {Alliance.WarPrepHours:0} hours.", "wars");
        Mail("WAR", $"War declared on [{foe.tag}]", $"We are at war with [{foe.tag}] {foe.name}. Battle day starts in {Alliance.WarPrepHours:0} hours: set your Lineup and use your attacks.");
    }

    public static bool WarInBattle(AllianceWar w) => w.prepEnds > 0 && Now.Ticks >= w.prepEnds && Now.Ticks < w.battleEnds;
    public static bool WarInPrep(AllianceWar w) => w.prepEnds > 0 && Now.Ticks < w.prepEnds;

    partial void Upkeep5(ref bool changed)
    {
        var a = s.mine;
        if (a.level >= Alliance.WarLevel)
        {
            var w = a.war;
            if (w.prepEnds == 0) { NewWar(a, Now); changed = true; }
            else if (!w.settled && Now.Ticks >= w.battleEnds)
            {
                SettleWar(a);
                NewWar(a, Now);
                changed = true;
            }
        }
    }

    void SettleWar(AllianceInfo a)
    {
        var w = a.war;
        w.settled = true;
        bool won = w.ourStars > w.theirStars;
        if (won) w.wins++; else w.losses++;
        int coins = won ? Alliance.WarWinCoins : Alliance.WarLossCoins;
        if (w.attacksUsed > 0) s.coins += coins;
        AddXp(won ? 400 : 100);
        Post("", won ? $"Victory over [{w.enemyTag}] {w.enemyName}, {w.ourStars} stars to {w.theirStars}!"
                     : $"The war against [{w.enemyTag}] {w.enemyName} is lost, {w.ourStars} stars to {w.theirStars}.", "wars");
        var foe = s.browse.Find(x => x.tag == w.enemyTag);
        if (foe != null) { if (won) foe.war.losses++; else foe.war.wins++; }
        if (w.attacksUsed > 0) AddGift("Alliance war", won ? "war won" : "war fought");
        Mail("WAR", won ? $"Alliance war won vs [{w.enemyTag}]" : $"Alliance war lost vs [{w.enemyTag}]",
             $"Final score {w.ourStars} stars to {w.theirStars} against [{w.enemyTag}] {w.enemyName}. " +
             (w.attacksUsed > 0 ? $"You attacked {w.attacksUsed} time{(w.attacksUsed == 1 ? "" : "s")}: {coins} alliance coins and a gift chest are yours."
                                : "You didn't attack this time, so there's no share of the spoils."));
    }

    public int WarAttacksLeft => s.inAlliance ? Alliance.WarAttacks - s.mine.war.attacksUsed : 0;

    public virtual string StartWarAttack(string defenderId)
    {
        if (!s.inAlliance) return "You are not in an alliance";
        var a = s.mine;
        var w = a.war;
        if (a.level < Alliance.WarLevel) return $"Wars open at alliance level {Alliance.WarLevel}";
        if (!WarInBattle(w)) return WarInPrep(w) ? "The battle day hasn't started yet" : "No war right now";
        if (WarAttacksLeft <= 0) return "You have used your attacks in this war";
        if (PlayerLineup.Load().entries.Count == 0) return "Set up your Lineup first";
        var d = w.enemies.Find(x => x.memberId == defenderId);
        if (d == null) return "That defender is gone";
        w.attacksUsed++;
        Save();
        CustomBattle.Pending = WarRequest(d, w.enemyTag, res =>
            {
                if (!s.inAlliance) return;
                int gained = Math.Max(0, res.stars - d.starsLost);
                d.starsLost = Math.Max(d.starsLost, res.stars);
                a.war.ourStars += gained;
                var me = a.Member(PlayerMemberId);
                if (me != null) me.weeklyPoints += 50 * gained;
                res.lines.Add(!res.won ? $"No stars this time  ·  {a.war.ourStars} to {a.war.theirStars}" : gained > 0 ? $"+{gained} star{(gained == 1 ? "" : "s")} for the alliance  ·  {a.war.ourStars} to {a.war.theirStars}"
                                          : $"No new stars (best on {d.name} was already {d.starsLost})  ·  {a.war.ourStars} to {a.war.theirStars}");
                res.lines.Add($"Attacks left in this war: {WarAttacksLeft}");
                Save();
            });
        return null;
    }

    protected static CustomBattle.Request WarRequest(Defender d, string enemyTag, Action<CustomBattle.Result> onDone) => new CustomBattle.Request
    {
        kind = "war", title = $"War · {d.name} [{enemyTag}]", enemyName = d.name, enemies = CustomBattle.FromDefence(d.team),
        maxRounds = 30, backdropLevel = 49, onDone = onDone,
    };

    /// <summary>Stars a bot attack wins: likelier the stronger the attacker is than the defence.</summary>
    static int BotStars(int attacker, int defender)
    {
        float ratio = attacker / (float)Mathf.Max(1, defender);
        float roll = Random.value * 0.6f + ratio * 0.5f;
        return roll > 1.05f ? 3 : roll > 0.8f ? 2 : roll > 0.55f ? 1 : 0;
    }

    void SimulateWar(DateTime t, AllianceInfo a, List<AllianceMember> bots)
    {
        var w = a.war;
        if (!(t.Ticks >= w.prepEnds && t.Ticks < w.battleEnds) || w.settled) return;
        // our bots: about two attacks each over the battle day
        foreach (var b in bots)
        {
            if (Random.value >= 0.0014f * b.activity) continue;
            var target = w.enemies.Where(d => d.starsLost < 3).OrderBy(d => Math.Abs(d.power - b.power) + Random.Range(0, 2000)).FirstOrDefault();
            if (target == null) break;
            int stars = BotStars(b.power, target.power);
            if (stars > target.starsLost) { w.ourStars += stars - target.starsLost; target.starsLost = stars; }
            b.lastSeen = t.Ticks;
        }
        // their side attacks our defences
        int ourMax = 3 * a.members.Count;
        var foe = s.browse.Find(x => x.tag == w.enemyTag);
        int theirAttackers = foe != null ? Mathf.Min(foe.members.Count, w.enemies.Count) : w.enemies.Count;
        for (int i = 0; i < theirAttackers; i++)
        {
            if (Random.value >= 0.0011f || w.theirStars >= ourMax) continue;
            var d = w.enemies[i];
            var victim = a.members[Random.Range(0, a.members.Count)];
            int defPower = victim.isPlayer ? Mathf.Max(PlayerPower.Total(), 1) : victim.power;
            w.theirStars = Mathf.Min(ourMax, w.theirStars + Mathf.Max(0, BotStars(d.power, defPower) - 1));
        }
    }

    // ================================================================ rankings

    public IEnumerable<AllianceInfo> AllAlliances() => s.inAlliance ? s.browse.Where(x => x.id != s.mine.id).Append(s.mine) : s.browse;

    partial void SimulatePhase5(DateTime t, AllianceInfo a, List<AllianceMember> bots)
    {
        if (a.level >= Alliance.WarLevel) SimulateWar(t, a, bots);
        // the other alliances keep fighting their own bosses and wars, for the rankings
        foreach (var x in s.browse)
        {
            if (x.id == a.id) continue;
            if (Random.value < 0.004f * x.level) x.bossDamageTotal += Random.Range(200, 900) * x.members.Count;
            if (Random.value < 0.0004f) { if (Random.value < 0.5f + x.level * 0.04f) x.war.wins++; else x.war.losses++; }
        }
    }
}
