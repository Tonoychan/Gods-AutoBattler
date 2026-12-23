using System.Text.Json.Serialization;

/// <summary>A temple's size. opens: the second of the fight; minute: points a minute when every slot is taken, each slot pays its part.</summary>
sealed record FieldTempleKind(int opens, int minute);
/// <summary>A size of Amrit pot: count of them lie on the map from the second it opens, each worth min to max.</summary>
sealed record FieldPotKind(int opens, int count, int min, int max);
/// <summary>A temple's place. size: small, medium or big. u: -1 (side 0's corner) to 1 (side 1's); w: across.</summary>
sealed record FieldSite(string id, string name, string size, float u, float w)
{
    public int X(int map) => (int)MathF.Round((u + w + 1f) * map / 2f);
    public int Y(int map) => (int)MathF.Round((w - u + 1f) * map / 2f);
}

/// <summary>The numbers of a battle; a blueprint can change each. Times in seconds, the fight starts at 0; points before the doubling.</summary>
sealed class FieldRules
{
    /// <summary>Tiles a side.</summary>
    public int map { get; set; } = 120;
    public int length { get; set; } = 1800;
    /// <summary>Players may enter so long before the start: to look, talk and move inside their zone.</summary>
    public int early { get; set; } = 300;
    public int doubleAt { get; set; } = 1500;
    public int respawn { get; set; } = 90;
    public int teleportWait { get; set; } = 60;
    public float secondsPerTile { get; set; } = WorldMarchRules.SecondsPerTile;
    public int maxTrip { get; set; } = (int)WorldMarchRules.MaxTripSeconds;
    public int slots { get; set; } = WorldBuildingRules.Slots;
    /// <summary>Squads a player may beat in one temple, in the whole fight.</summary>
    public int winsPerTemple { get; set; } = WorldBuildingRules.MaxDefeatsPerLock;
    /// <summary>Lost castle fights until it goes back to its zone.</summary>
    public int hits { get; set; } = WorldCastleRules.HitsToTeleport;
    /// <summary>The part of its owner's points from pots that a beaten castle loses to the winner, in percent.</summary>
    public int share { get; set; } = 25;
    public int squad { get; set; } = 20;
    public int defence { get; set; } = 15;
    public Dictionary<string, FieldTempleKind> temples { get; set; } = new() { ["small"] = new(0, 600), ["medium"] = new(300, 1500), ["big"] = new(600, 5000) };
    public Dictionary<string, FieldPotKind> pots { get; set; } = new() { ["small"] = new(0, 24, 20, 60), ["medium"] = new(300, 24, 100, 300), ["large"] = new(600, 24, 500, 2000) };
    public List<FieldSite> sites { get; set; } =
    [
        new("s1", "Lotus Shrine", "small", -0.5f, 0.3f), new("s2", "Conch Shrine", "small", -0.5f, 0f), new("s3", "Moon Shrine", "small", -0.5f, -0.3f),
        new("m1", "Temple of Kurma", "medium", -0.25f, 0.36f), new("m2", "Temple of Vasuki", "medium", -0.25f, -0.36f), new("big", "Mount Mandara", "big", 0f, 0f),
        new("m3", "Temple of Dhanvantari", "medium", 0.25f, 0.36f), new("m4", "Temple of Kamadhenu", "medium", 0.25f, -0.36f),
        new("s4", "Airavata Shrine", "small", 0.5f, 0.3f), new("s5", "Parijata Shrine", "small", 0.5f, 0f), new("s6", "Kaustubha Shrine", "small", 0.5f, -0.3f),
    ];
}

sealed class FieldPlayer
{
    public string id { get; set; } = "";
    public string name { get; set; } = "";
    public string avatar { get; set; } = "";
    public int side { get; set; }
    public bool bot { get; set; }
    /// <summary>A substitute: gets in only later, when a seat is free (SamudraManthan.SubsAt).</summary>
    public bool sub { get; set; }
    /// <summary>Has a seat and a castle on the map. Who only joined has neither.</summary>
    public bool came { get; set; }
    public int slots { get; set; } = 1;
    public int power { get; set; }
    public int x { get; set; } = -1;
    public int y { get; set; } = -1;
    public int movedAt { get; set; } = -9999;
    public int hits { get; set; }
    public int burns { get; set; } = -9999;
    public int points { get; set; }
    /// <summary>The part of the points that came from pots, also from others' castles: a beaten castle loses some of it.</summary>
    public int fromPots { get; set; }
    public int held { get; set; }
    public int beaten { get; set; }
    public int pots { get; set; }
    public int castles { get; set; }
    /// <summary>Squads beaten in each temple.</summary>
    public Dictionary<string, int> wins { get; set; } = [];
}

/// <summary>stage: home, march, in (a temple), camp (an empty field) or down (out until <see cref="until"/>). Times are seconds of the battle.</summary>
sealed class FieldSquad
{
    public string player { get; set; } = "";
    public int n { get; set; }
    public int side { get; set; }
    public string stage { get; set; } = "home";
    /// <summary>Where it is or goes: a temple's id, "pot:7", "castle:player", "t:x,y" or "home".</summary>
    public string at { get; set; } = "";
    public float x { get; set; }
    public float y { get; set; }
    public float toX { get; set; }
    public float toY { get; set; }
    public int depart { get; set; }
    public int arrive { get; set; }
    public int until { get; set; }
    public int since { get; set; }
    /// <summary>Everybody's share of health left; 0 = fallen. Whole again at home.</summary>
    public List<LabyrinthUnit> heroes { get; set; } = [];
    public string loadout { get; set; } = "";
    public int power { get; set; }
    [JsonIgnore] public string Id => $"{player}#{n}";
}

sealed record FieldPot(int id, string size, int x, int y, int value);
sealed record FieldNews(int n, int t, int side, string text);
/// <summary>A line of a side's chat; x, y: a place that was shared, or -1.</summary>
sealed record FieldChat(int n, int t, int side, string player, string name, string avatar, string text, int x, int y);

/// <summary>A whole battle as it is stored.</summary>
sealed class FieldState
{
    /// <summary>The seconds that have been played out; below 0 before the start.</summary>
    public int t { get; set; }
    public List<FieldPlayer> players { get; set; } = [];
    public List<FieldSquad> squads { get; set; } = [];
    public List<FieldPot> pots { get; set; } = [];
    public int potN { get; set; }
    public int[] score { get; set; } = [0, 0];
    public int[] scoredAt { get; set; } = [0, 0];
    public List<FieldNews> news { get; set; } = [];
    public int newsN { get; set; }
    public List<FieldChat> chat { get; set; } = [];
    public int chatN { get; set; }
    public bool over { get; set; }
}

/// <summary>
/// One battle between two sides on a small World Map of its own (Samudra Manthan, later the kingdom war): everybody's castle stands on it,
/// squads take Amrit pots, hold temples and attack castles. It is played out second by second up to now whenever somebody asks, so nothing
/// runs while nobody looks. It knows no database: <paramref name="fight"/> fights two squads and keeps their wounds, true = the first won.
/// </summary>
sealed class Battleground(FieldRules rules, FieldState s, Random rng, Func<FieldSquad, FieldSquad, bool> fight)
{
    const int NewsKept = 12, ChatKept = 50, BotThinks = 8, PayEvery = 30, CastleRoom = 3, SiteRoom = 5, PotRoom = 2, BurnSeconds = 60;
    public const int ChatLength = 120, ShareLength = 80;
    /// <summary>How deep a side's zone reaches from its corner (see FieldSite.u).</summary>
    const float ZoneDepth = 0.3f;
    public FieldRules Rules => rules;
    public FieldState State => s;

    readonly Dictionary<string, FieldSite> sites = rules.sites.ToDictionary(x => x.id);

    public static FieldState New(FieldRules rules, List<FieldPlayer> players)
    {
        var s = new FieldState { t = -rules.early, players = players };
        foreach (var p in players)
            for (int n = 0; n < p.slots; n++) s.squads.Add(new FieldSquad { player = p.id, n = n, side = p.side, power = p.power });
        return s;
    }

    // ---------------------------------------------------------------- time

    /// <summary>Plays the battle out up to a second.</summary>
    public void Advance(int to)
    {
        to = Math.Min(to, rules.length);
        while (!s.over && s.t < to)
        {
            s.t++;
            if (s.t < 0) continue;
            foreach (var (size, kind) in rules.pots)
                if (s.t == kind.opens) for (int i = 0; i < kind.count; i++) Spawn(size, kind);
            if (s.t > 0 && rules.temples.Where(k => k.Value.opens == s.t).Select(k => k.Key).FirstOrDefault() is { } open) News(-1, open == "big" ? "Mount Mandara and the large pots are open!" : $"The {open} temples and pots are open!");
            if (s.t == rules.doubleAt) News(-1, "The last minutes: all points count double!");
            foreach (var q in s.squads)
            {
                if (q.stage == "march" && s.t >= q.arrive) Arrive(q);
                else if (q.stage == "down" && s.t >= q.until) q.stage = "home";
                else if (q.stage == "in" && s.t > q.since && (s.t - q.since) % PayEvery == 0)
                    Player(q).held += Score(q.side, Player(q), rules.temples[sites[q.at].size].minute * PayEvery / 60 / rules.slots);
            }
            if (s.t % BotThinks == 0) foreach (var q in s.squads.Where(q => q.stage is "home" or "in" && Player(q) is { bot: true, came: true }).ToList()) Think(q);
            if (s.t >= rules.length) s.over = true;
        }
    }

    /// <summary>The side that has won, or is ahead: points, then temple slots held, then who had their points first.</summary>
    public int Winner()
    {
        if (s.score[0] != s.score[1]) return s.score[0] > s.score[1] ? 0 : 1;
        int Held(int side) => s.squads.Count(q => q.side == side && q.stage == "in");
        if (Held(0) != Held(1)) return Held(0) > Held(1) ? 0 : 1;
        return s.scoredAt[0] <= s.scoredAt[1] ? 0 : 1;
    }

    // ---------------------------------------------------------------- places

    bool InZone(int side, int x, int y) => (side == 0 ? y - x : x - y) >= (1f - ZoneDepth) * rules.map;
    static bool Near(int x, int y, int ox, int oy, int room) => Math.Abs(ox - x) <= room && Math.Abs(oy - y) <= room;
    bool Free(int x, int y, int castles, FieldPlayer? but = null) => x >= 2 && y >= 2 && x < rules.map - 2 && y < rules.map - 2
        && !s.players.Any(p => p.came && p != but && Near(x, y, p.x, p.y, castles)) && !rules.sites.Any(o => Near(x, y, o.X(rules.map), o.Y(rules.map), SiteRoom)) && !s.pots.Any(o => Near(x, y, o.x, o.y, PotRoom));

    /// <summary>A free tile that fits; when none does after many tries, any tile that does.</summary>
    (int x, int y) Find(Func<int, int, bool> fits, int castles, FieldPlayer? but = null)
    {
        (int x, int y) any = (rules.map / 2, rules.map / 2);
        for (int i = 0; i < 600; i++)
        {
            int x = rng.Next(2, rules.map - 2), y = rng.Next(2, rules.map - 2);
            if (!fits(x, y)) continue;
            any = (x, y);
            if (Free(x, y, castles, but)) break;
        }
        return any;
    }

    (int x, int y) HomeSpot(FieldPlayer p) => Find((x, y) => InZone(p.side, x, y), CastleRoom, p);

    void Spawn(string size, FieldPotKind kind)
    {
        // the zones have no pots; the large ones lie nearer the middle
        var (x, y) = Find((x, y) => Math.Abs(x - y) < (size == "large" ? 0.45f : 1f - ZoneDepth) * rules.map && (size != "large" || Math.Abs(x + y - rules.map) < 0.5f * rules.map), 2);
        // small ones are the most common value of their size: fewer large values than low ones
        int value = kind.min + (int)((kind.max - kind.min) * Math.Pow(rng.NextDouble(), 1.5)) / 5 * 5;
        s.pots.Add(new FieldPot(++s.potN, size, x, y, value));
    }

    // ---------------------------------------------------------------- players

    public FieldPlayer Player(FieldSquad q) => s.players.First(p => p.id == q.player);

    /// <summary>Takes a seat: the castle lands in the side's zone. Why not, or null. Who has one already just comes back.</summary>
    public string? Enter(FieldPlayer p, int most)
    {
        if (p.came || s.over) return null;
        if (s.players.Count(o => o.side == p.side && o.came) >= most) return $"The battlefield is full: {most} players of your side are in";
        (p.x, p.y) = HomeSpot(p);
        p.came = true;
        return null;
    }

    /// <summary>Moves a castle to an empty field. Why not, or null.</summary>
    public string? Teleport(FieldPlayer p, int x, int y)
    {
        if (s.over) return "The battle is over";
        if (s.t - p.movedAt < rules.teleportWait) return $"You can move again in {rules.teleportWait - (s.t - p.movedAt)} seconds";
        if (s.t < 0 && !InZone(p.side, x, y)) return "Until the fight starts you can only move inside your own zone";
        if (!Free(x, y, CastleRoom, p)) return "There is no room for a castle here";
        Move(p, x, y);
        p.movedAt = s.t;
        return null;
    }

    void Move(FieldPlayer p, int x, int y)
    {
        var back = s.squads.Where(q => q.player == p.id && q.stage == "march" && q.at == "home").Select(q => (q, spot: Spot(q, s.t))).ToList();
        (p.x, p.y) = (x, y);
        foreach (var (q, spot) in back) March(q, "home", x, y, spot);   // they walk to where it stands now
    }

    public string? Say(FieldPlayer p, string text, int x, int y)
    {
        text = new string((text ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        bool place = x >= 0 && y >= 0 && x < rules.map && y < rules.map;
        if (text.Length == 0 && !place) return "Write something first";
        if (text.Length > (place ? ShareLength : ChatLength)) return "This message is too long";
        s.chat.Add(new FieldChat(++s.chatN, s.t, p.side, p.id, p.name, p.avatar, text, place ? x : -1, place ? y : -1));
        if (s.chat.Count(c => c.side == p.side) > ChatKept) s.chat.Remove(s.chat.First(c => c.side == p.side));
        return null;
    }

    // ---------------------------------------------------------------- points

    int Score(int side, FieldPlayer who, int points)
    {
        if (s.t >= rules.doubleAt) points *= 2;
        s.score[side] += points;
        s.scoredAt[side] = s.t;
        who.points += points;
        return points;
    }

    void News(int side, string text)
    {
        s.news.Add(new FieldNews(++s.newsN, s.t, side, text));
        if (s.news.Count > NewsKept) s.news.RemoveAt(0);
    }

    // ---------------------------------------------------------------- squads

    public List<FieldSquad> Inside(string temple) => s.squads.Where(q => q.stage == "in" && q.at == temple).ToList();
    bool Holds(FieldSquad but) => s.squads.Any(q => q != but && q.player == but.player && q.stage == "in");
    List<FieldSquad> AtHome(FieldPlayer p) => s.squads.Where(q => q.player == p.id && q.stage == "home" && (p.bot || q.loadout.Length > 0)).ToList();

    /// <summary>Where a squad is at a second.</summary>
    (float x, float y) Spot(FieldSquad q, int at)
    {
        if (q.stage == "march")
        {
            float part = q.arrive <= q.depart ? 1f : Math.Clamp((at - q.depart) / (float)(q.arrive - q.depart), 0f, 1f);
            return (q.x + (q.toX - q.x) * part, q.y + (q.toY - q.y) * part);
        }
        if (q.stage == "camp") return (q.toX, q.toY);
        if (q.stage == "in") return (sites[q.at].X(rules.map), sites[q.at].Y(rules.map));
        var p = Player(q);
        return (p.x, p.y);
    }

    int Trip(float x, float y, float tx, float ty) => (int)Math.Ceiling(Math.Clamp(MathF.Sqrt((tx - x) * (tx - x) + (ty - y) * (ty - y)) * rules.secondsPerTile, WorldMarchRules.MinTripSeconds, rules.maxTrip));

    void March(FieldSquad q, string target, float tx, float ty, (float x, float y)? from = null)
    {
        var (x, y) = from ?? Spot(q, s.t);
        (q.x, q.y, q.toX, q.toY, q.at, q.stage, q.depart) = (x, y, tx, ty, target, "march", s.t);
        q.arrive = s.t + Trip(x, y, tx, ty);
    }

    void Home(FieldSquad q) => March(q, "home", Player(q).x, Player(q).y);
    void Down(FieldSquad q) => (q.stage, q.at, q.until, q.heroes) = ("down", "", s.t + rules.respawn, []);

    /// <summary>Where a target stands, or null when there is no such thing (any more).</summary>
    (float x, float y)? Place(string target)
    {
        if (sites.TryGetValue(target, out var site)) return (site.X(rules.map), site.Y(rules.map));
        if (target.StartsWith("pot:")) return s.pots.FirstOrDefault(p => target == $"pot:{p.id}") is { } pot ? (pot.x, pot.y) : null;
        if (target.StartsWith("castle:")) return s.players.FirstOrDefault(p => p.came && p.id == target[7..]) is { } foe ? (foe.x, foe.y) : null;
        if (target.StartsWith("t:") && target[2..].Split(',') is [var a, var b] && int.TryParse(a, out int x) && int.TryParse(b, out int y) && x >= 0 && y >= 0 && x < rules.map && y < rules.map) return (x, y);
        return null;
    }

    /// <summary>Sends a squad somewhere. Its heroes are set already when it leaves home. Why not, or null.</summary>
    public string? Send(FieldSquad q, string target)
    {
        if (s.over) return "The battle is over";
        if (s.t < 0) return "Squads can march when the fight starts";
        if (q.stage == "down") return "This squad is resting";
        if (q.heroes.Count == 0) return "Choose heroes for this squad first";
        if (target == q.at && q.stage != "home") return "This squad is already there or on its way";
        if (Place(target) is not { } to) return "It is gone";
        if (sites.TryGetValue(target, out var site))
        {
            int opens = rules.temples[site.size].opens;
            if (s.t < opens) return $"{site.name} opens in {(opens - s.t) / 60}:{(opens - s.t) % 60:00}";
        }
        else if (target.StartsWith("castle:") && s.players.First(p => p.id == target[7..]).side == q.side) return "They are on your side";
        March(q, target, to.x, to.y);
        return null;
    }

    public string? Recall(FieldSquad q)
    {
        if (q.stage is "home" or "down") return "This squad is at home";
        if (q.stage == "march" && q.at == "home") return "This squad is on its way home";
        Home(q);
        return null;
    }

    void Arrive(FieldSquad q)
    {
        var who = Player(q);
        string target = q.at;
        if (target == "home") { (q.stage, q.at, q.heroes) = ("home", "", []); return; }   // whole again
        if (target.StartsWith("t:")) { q.stage = "camp"; return; }
        if (target.StartsWith("pot:"))
        {
            if (s.pots.FirstOrDefault(p => target == $"pot:{p.id}") is { } pot)
            {
                s.pots.Remove(pot);
                int got = Score(q.side, who, pot.value);
                (who.pots, who.fromPots) = (who.pots + 1, who.fromPots + got);
                if (pot.size != "small") News(q.side, $"{who.name} took a {pot.size} pot: +{got:N0}");
                Spawn(pot.size, rules.pots[pot.size]);
            }
            Home(q);
            return;
        }
        if (target.StartsWith("castle:")) { AttackCastle(q, who, s.players.First(p => p.id == target[7..])); return; }

        // a temple: as the World Map's Neutral-Buildings, a march fights one squad and takes its slot
        var inside = Inside(target);
        var foe = who.wins.GetValueOrDefault(target) < rules.winsPerTemple ? inside.FirstOrDefault(z => z.side != q.side) : null;
        if (foe != null)
        {
            if (!Meet(q, foe, true)) return;
            who.wins[target] = who.wins.GetValueOrDefault(target) + 1;
        }
        if (Holds(q) || Inside(target).Count >= rules.slots) { Home(q); return; }   // a player holds one temple only
        (q.stage, q.since) = ("in", s.t);
        if (foe == null && inside.Count == 0) News(q.side, $"{who.name} is the first in {sites[target].name}");
    }

    void AttackCastle(FieldSquad q, FieldPlayer who, FieldPlayer foe)
    {
        if (foe.x != (int)q.toX || foe.y != (int)q.toY) { Home(q); return; }   // it has moved away
        foreach (var guard in AtHome(foe))
        {
            var away = s.squads.Where(z => z != guard && z.player == foe.id).SelectMany(z => z.heroes).Select(h => h.hero).ToHashSet(StringComparer.OrdinalIgnoreCase);
            guard.heroes = Whole(guard).Where(h => h.hero == "" || !away.Contains(h.hero)).ToList();
            if (guard.heroes.Count == 0) continue;
            bool won = Meet(q, guard, true);
            guard.heroes = [];   // whole again at once: it is at home
            if (!won) return;
        }
        int take = foe.fromPots * rules.share / 100;
        (foe.fromPots, foe.points, who.fromPots, who.points) = (foe.fromPots - take, foe.points - take, who.fromPots + take, who.points + take);
        (s.score[foe.side], s.score[q.side], s.scoredAt[q.side]) = (s.score[foe.side] - take, s.score[q.side] + take, s.t);
        (who.castles, foe.burns, foe.hits) = (who.castles + 1, s.t + BurnSeconds, foe.hits + 1);
        News(q.side, $"{who.name} beat {foe.name}'s castle: +{take:N0}");
        if (foe.hits >= rules.hits)
        {
            foe.hits = 0;
            var (x, y) = HomeSpot(foe);
            Move(foe, x, y);
            News(foe.side, $"{foe.name}'s castle went back to its zone");
        }
        Home(q);
    }

    /// <summary>A squad's heroes at full health; a bot's come from its power when it first fights.</summary>
    static List<LabyrinthUnit> Whole(FieldSquad q) =>
        MarchLoadoutJson.Parse(q.loadout)?.Where(l => !string.IsNullOrWhiteSpace(l.Hero)).Select(l => new LabyrinthUnit { hero = l.Hero.Trim() }).ToList() is { Count: > 0 } mine ? mine : [new LabyrinthUnit()];

    /// <summary>Two squads fight; the loser rests at home. True: the attacker won.</summary>
    bool Meet(FieldSquad attacker, FieldSquad defender, bool inside)
    {
        bool won = fight(attacker, defender);
        var (winner, loser) = won ? (attacker, defender) : (defender, attacker);
        var who = Player(winner);
        int got = Score(winner.side, who, !won && inside ? rules.defence : rules.squad);
        who.beaten++;
        News(winner.side, $"{who.name} beat {Player(loser).name}: +{got:N0}");
        Down(loser);
        return won;
    }

    // ---------------------------------------------------------------- bots (a Development server only)

    void Think(FieldSquad q)
    {
        if (rng.NextDouble() > (q.stage == "in" ? 0.03 : 0.4)) return;
        if (q.heroes.Count == 0) q.heroes = Whole(q);
        var (x, y) = Spot(q, s.t);
        var goals = new List<(string id, double w)>();
        int Coming(string id) => s.squads.Count(z => z.stage == "march" && z.side == q.side && z.at == id);
        double Way(float tx, float ty) => 10.0 + Trip(x, y, tx, ty);
        foreach (var p in s.pots) goals.Add(($"pot:{p.id}", Math.Sqrt(p.value) / Way(p.x, p.y) / (1 + 3 * Coming($"pot:{p.id}"))));
        foreach (var site in rules.sites.Where(o => s.t >= rules.temples[o.size].opens && o.id != q.at))
        {
            var inside = Inside(site.id);
            bool foes = inside.Any(z => z.side != q.side);
            if (foes ? Player(q).wins.GetValueOrDefault(site.id) < rules.winsPerTemple : !Holds(q) && inside.Count + Coming(site.id) < rules.slots)
                goals.Add((site.id, rules.temples[site.size].minute / 2.0 / Way(site.X(rules.map), site.Y(rules.map))));
        }
        foreach (var p in s.players.Where(p => p.came && p.side != q.side && p.fromPots > 0))
            goals.Add(($"castle:{p.id}", Math.Sqrt(p.fromPots * rules.share / 100.0) / Way(p.x, p.y) / (1 + 2 * Coming($"castle:{p.id}"))));
        double roll = rng.NextDouble() * goals.Sum(g => g.w);
        foreach (var (id, w) in goals)
            if ((roll -= w) < 0) { Send(q, id); break; }
        if (q.stage == "home") q.heroes = [];
    }
}
