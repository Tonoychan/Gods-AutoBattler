using System.Text.Json.Serialization;

/// <summary>A place on the battlefield. kind: base (owner 0 or 1), building, temple or depot. In map units (1600 x 720).</summary>
sealed record FieldSite(string id, string name, string kind, int x, int y);

/// <summary>The numbers of a battle; a blueprint can change each (0 = the built-in one). Times in seconds, points before the doubling.</summary>
sealed class FieldRules
{
    public int length { get; set; } = 3600;
    /// <summary>No fights between players before this.</summary>
    public int truce { get; set; } = 300;
    /// <summary>The Amrit pot appears; again so long after it was brought home.</summary>
    public int potAt { get; set; } = 1800;
    public int potAgain { get; set; } = 600;
    /// <summary>The temple opens and all points double.</summary>
    public int templeAt { get; set; } = 2700;
    public int respawn { get; set; } = 90;
    public int gather { get; set; } = 120;
    public int refill { get; set; } = 300;
    /// <summary>Who hasn't come by then gives their seat to a substitute.</summary>
    public int subsAt { get; set; } = 600;
    /// <summary>Map units a second.</summary>
    public float speed { get; set; } = 10f;
    public int building { get; set; } = 100;
    public int buildingMinute { get; set; } = 10;
    public int temple { get; set; } = 300;
    public int templeMinute { get; set; } = 30;
    public int depot { get; set; } = 40;
    public int pot { get; set; } = 500;
    public int squad { get; set; } = 20;
    public int defence { get; set; } = 15;
    public int guardian { get; set; } = 30;
    /// <summary>The guardians' power as a share of an average squad's.</summary>
    public float guardians { get; set; } = 0.6f;
    /// <summary>Squads that fit in a building.</summary>
    public int garrison { get; set; } = 5;
    public List<FieldSite> sites { get; set; } = Usual;

    // the design board's map, the same from both sides
    static readonly List<FieldSite> Usual =
    [
        new("base0", "", "base", 150, 400), new("base1", "", "base", 1450, 400), new("temple", "Mount Mandara", "temple", 800, 360),
        new("b1", "Airavata Gate", "building", 430, 215), new("b2", "Kamadhenu Hall", "building", 430, 505), new("b3", "Kalpavriksha", "building", 690, 170),
        new("b4", "Kaustubha Mine", "building", 910, 520), new("b5", "Moon Terrace", "building", 1170, 215), new("b6", "Shankha Tower", "building", 1170, 505),
        new("d1", "Depot", "depot", 300, 290), new("d2", "Depot", "depot", 300, 520), new("d3", "Depot", "depot", 560, 370), new("d4", "Depot", "depot", 640, 545),
        new("d5", "Depot", "depot", 960, 160), new("d6", "Depot", "depot", 1040, 370), new("d7", "Depot", "depot", 1300, 290), new("d8", "Depot", "depot", 1300, 520),
    ];
}

sealed class FieldPlayer
{
    public string id { get; set; } = "";
    public string name { get; set; } = "";
    public string avatar { get; set; } = "";
    public int side { get; set; }
    public bool bot { get; set; }
    /// <summary>False: a substitute who waits, or somebody whose seat went to one.</summary>
    public bool playing { get; set; } = true;
    /// <summary>Has opened the battlefield at least once.</summary>
    public bool came { get; set; }
    public int slots { get; set; } = 1;
    public int power { get; set; }
    public int points { get; set; }
    public int buildings { get; set; }
    public int beaten { get; set; }
    public int depots { get; set; }
    public int pots { get; set; }
}

/// <summary>stage: base, march, in (a building), gather (a depot) or down (out until <see cref="until"/>). Times are seconds of the battle.</summary>
sealed class FieldSquad
{
    public string player { get; set; } = "";
    public int n { get; set; }
    public int side { get; set; }
    public string stage { get; set; } = "base";
    /// <summary>Where it is (in, gather) or goes: a site, "pot", or "squad:player#n".</summary>
    public string at { get; set; } = "";
    public float x { get; set; }
    public float y { get; set; }
    public float toX { get; set; }
    public float toY { get; set; }
    public int depart { get; set; }
    public int arrive { get; set; }
    public int until { get; set; }
    public bool pot { get; set; }
    /// <summary>Everybody's share of health left; 0 = fallen. Whole again at the base.</summary>
    public List<LabyrinthUnit> heroes { get; set; } = [];
    public string loadout { get; set; } = "";
    public int power { get; set; }
    [JsonIgnore] public string Id => $"{player}#{n}";
}

sealed class FieldPlace
{
    public string id { get; set; } = "";
    /// <summary>-1 = nobody.</summary>
    public int owner { get; set; } = -1;
    public bool guarded { get; set; }
    public int since { get; set; }
    /// <summary>A depot: when it is full again.</summary>
    public int ready { get; set; }
}

sealed record FieldNews(int n, int t, int side, string text);

/// <summary>A whole battle as it is stored.</summary>
sealed class FieldState
{
    /// <summary>The seconds that have been played out.</summary>
    public int t { get; set; }
    public List<FieldPlayer> players { get; set; } = [];
    public List<FieldSquad> squads { get; set; } = [];
    public List<FieldPlace> places { get; set; } = [];
    public int[] score { get; set; } = [0, 0];
    public int[] scoredAt { get; set; } = [0, 0];
    /// <summary>none, free (it lies at potX, potY) or carried.</summary>
    public string potStage { get; set; } = "none";
    public float potX { get; set; }
    public float potY { get; set; }
    public int potNext { get; set; }
    public List<FieldNews> news { get; set; } = [];
    public int newsN { get; set; }
    public bool over { get; set; }
}

/// <summary>
/// One battle between two sides on a small map of its own (Samudra Manthan, later the kingdom war): squads march, take buildings, empty depots
/// and carry the Amrit pot home. It is played out second by second up to now whenever somebody asks, so nothing runs while nobody looks. It
/// knows no database: <paramref name="fight"/> fights two squads and keeps their wounds, true = the first one won.
/// </summary>
sealed class Battleground(FieldRules rules, FieldState s, Random rng, Func<FieldSquad, FieldSquad, bool> fight, Func<string, FieldSquad, bool> fightGuardians)
{
    const int NewsKept = 12, BotThinks = 8;
    public FieldRules Rules => rules;
    public FieldState State => s;

    readonly Dictionary<string, FieldSite> sites = rules.sites.ToDictionary(x => x.id);
    FieldSite Base(int side) => sites["base" + side];
    FieldSite Temple => rules.sites.First(x => x.kind == "temple");

    /// <summary>A fresh battle: the bases belong to their sides, guardians stand in every building.</summary>
    public static FieldState New(FieldRules rules, List<FieldPlayer> players)
    {
        var s = new FieldState { players = players, potNext = rules.potAt };
        s.places = rules.sites.Select(x => new FieldPlace { id = x.id, owner = x.kind == "base" ? x.id[^1] - '0' : -1, guarded = x.kind is "building" or "temple" }).ToList();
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
            if (s.t == rules.subsAt) Substitute();
            if (s.potStage == "none" && s.t >= s.potNext) (s.potStage, s.potX, s.potY) = ("free", Temple.x + 75, Temple.y - 5);
            if (s.t == rules.potAt) News(-1, "The Amrit pot has appeared at Mount Mandara!");
            if (s.t == rules.templeAt) News(-1, "The temple is open. All points count double!");
            foreach (var q in s.squads)
            {
                if (q.stage == "march" && s.t >= q.arrive) Arrive(q);
                else if (q.stage == "gather" && s.t >= q.until) Gathered(q);
                else if (q.stage == "down" && s.t >= q.until) q.stage = "base";
            }
            foreach (var p in s.places)
                if (p.owner >= 0 && sites[p.id].kind is "building" or "temple" && s.t > p.since && (s.t - p.since) % 60 == 0) Hold(p);
            if (s.t % BotThinks == 0) foreach (var q in s.squads.Where(q => Player(q).bot && Player(q).playing).ToList()) Think(q);
            if (s.t >= rules.length) s.over = true;
        }
    }

    /// <summary>The side that has won, or is ahead: points, then buildings held, then who had their points first.</summary>
    public int Winner()
    {
        if (s.score[0] != s.score[1]) return s.score[0] > s.score[1] ? 0 : 1;
        int Held(int side) => s.places.Count(p => p.owner == side && sites[p.id].kind != "base");
        if (Held(0) != Held(1)) return Held(0) > Held(1) ? 0 : 1;
        return s.scoredAt[0] <= s.scoredAt[1] ? 0 : 1;
    }

    void Substitute()
    {
        foreach (int side in new[] { 0, 1 })
        {
            var subs = s.players.Where(p => p.side == side && !p.playing && p.came).ToList();
            foreach (var gone in s.players.Where(p => p.side == side && p.playing && !p.bot && !p.came).ToList())
            {
                if (subs.Count == 0) break;
                gone.playing = false;
                subs[0].playing = true;
                News(side, $"{subs[0].name} takes the place of {gone.name}");
                subs.RemoveAt(0);
            }
        }
    }

    // ---------------------------------------------------------------- points

    public FieldPlayer Player(FieldSquad q) => s.players.First(p => p.id == q.player);
    int Worth(int points) => s.t >= rules.templeAt ? points * 2 : points;

    int Score(int side, FieldPlayer? who, int points)
    {
        points = Worth(points);
        s.score[side] += points;
        s.scoredAt[side] = s.t;
        if (who != null) who.points += points;
        return points;
    }

    /// <summary>A minute of a building: the side's points, shared by those inside.</summary>
    void Hold(FieldPlace p)
    {
        int got = Score(p.owner, null, sites[p.id].kind == "temple" ? rules.templeMinute : rules.buildingMinute);
        var inside = Inside(p.id).Select(Player).Distinct().ToList();
        foreach (var who in inside) who.points += got / inside.Count;
    }

    void News(int side, string text)
    {
        s.news.Add(new FieldNews(++s.newsN, s.t, side, text));
        if (s.news.Count > NewsKept) s.news.RemoveAt(0);
    }

    // ---------------------------------------------------------------- squads

    FieldPlace Place(string id) => s.places.First(p => p.id == id);
    List<FieldSquad> Inside(string site) => s.squads.Where(q => q.stage is "in" or "gather" && q.at == site).ToList();

    /// <summary>Where a squad is at a second.</summary>
    public (float x, float y) Spot(FieldSquad q, int at)
    {
        if (q.stage == "march")
        {
            float part = q.arrive <= q.depart ? 1f : Math.Clamp((at - q.depart) / (float)(q.arrive - q.depart), 0f, 1f);
            return (q.x + (q.toX - q.x) * part, q.y + (q.toY - q.y) * part);
        }
        var site = q.stage is "in" or "gather" ? sites[q.at] : Base(q.side);
        return (site.x, site.y);
    }

    static float Far(float x, float y, float tx, float ty) => MathF.Sqrt((tx - x) * (tx - x) + (ty - y) * (ty - y));
    /// <summary>Seconds of a march; the pot's bearer goes at half speed.</summary>
    int Trip(float x, float y, float tx, float ty, bool pot = false) => Math.Max(1, (int)MathF.Ceiling(Far(x, y, tx, ty) / (pot ? rules.speed / 2f : rules.speed)));

    void March(FieldSquad q, string target, float tx, float ty)
    {
        var (x, y) = Spot(q, s.t);
        (q.x, q.y, q.toX, q.toY, q.at, q.stage, q.depart) = (x, y, tx, ty, target, "march", s.t);
        q.arrive = s.t + Trip(x, y, tx, ty, q.pot);
    }

    void Home(FieldSquad q) => March(q, "base" + q.side, Base(q.side).x, Base(q.side).y);

    void Down(FieldSquad q)
    {
        if (q.pot) (q.pot, s.potStage, s.potX, s.potY) = (false, "free", Spot(q, s.t).x, Spot(q, s.t).y);
        (q.stage, q.at, q.until, q.heroes) = ("down", "", s.t + rules.respawn, []);
    }

    /// <summary>Where a target is now, and the seconds it takes a squad to get there. A squad that carries the pot is met on its way.</summary>
    (float x, float y, int secs)? Aim(FieldSquad q, string target)
    {
        var (x, y) = Spot(q, s.t);
        if (target == "pot") return s.potStage == "free" ? (s.potX, s.potY, Trip(x, y, s.potX, s.potY)) : null;
        if (target.StartsWith("squad:"))
        {
            if (s.squads.FirstOrDefault(z => z.Id == target[6..]) is not { pot: true, stage: "march" } prey) return null;
            for (int at = s.t + 1; at <= prey.arrive; at++)
            {
                var (px, py) = Spot(prey, at);
                if (Trip(x, y, px, py) <= at - s.t) return (px, py, at - s.t);
            }
            return null;   // it is home before anybody could meet it
        }
        return sites.TryGetValue(target, out var site) ? (site.x, site.y, Trip(x, y, site.x, site.y)) : null;
    }

    /// <summary>Sends a squad somewhere. Its heroes are set already when it leaves the base. Why not, or null.</summary>
    public string? Send(FieldSquad q, string target)
    {
        if (s.over || s.t >= rules.length) return "The battle is over";
        if (!Player(q).playing) return "You are a substitute: you play when somebody is missing";
        if (q.stage == "down") return "This squad is resting";
        if (q.pot) return "This squad carries the pot home";
        if (q.heroes.Count == 0) return "Choose heroes for this squad first";
        if (target == q.at && q.stage != "base") return "This squad is already there or on its way";
        if (sites.TryGetValue(target, out var site))
        {
            if (site.kind == "base") return target == "base" + q.side ? "Call the squad back instead" : "Their base can't be attacked";
            if (site.kind == "temple" && s.t < rules.templeAt) return "The temple opens in the last 15 minutes";
            if (site.kind == "depot" && s.t < Place(target).ready) return "This depot is still empty";
            if (site.kind != "depot" && Place(target).owner == 1 - q.side && s.t < rules.truce) return "No fights between players in the first 5 minutes";
            if (site.kind != "depot" && Place(target).owner == q.side && Inside(target).Count >= rules.garrison) return "There is no room for more squads";
        }
        else if (target.StartsWith("squad:") && s.squads.FirstOrDefault(z => z.Id == target[6..])?.side == q.side) return "They are on your side";
        if (Aim(q, target) is not { } aim) return "You can't get there in time";
        March(q, target, aim.x, aim.y);
        q.arrive = s.t + aim.secs;
        return null;
    }

    public string? Recall(FieldSquad q)
    {
        if (q.stage is "base" or "down") return "This squad is at the base";
        if (q.stage == "march" && q.at == "base" + q.side) return "This squad is on its way home";
        Home(q);
        return null;
    }

    void Arrive(FieldSquad q)
    {
        string target = q.at;
        var who = Player(q);
        if (target == "base" + q.side)
        {
            if (q.pot)
            {
                (q.pot, s.potStage, s.potNext) = (false, "none", s.t + rules.potAgain);
                who.pots++;
                News(q.side, $"{who.name} brought the Amrit pot home: +{Score(q.side, who, rules.pot)}");
            }
            (q.stage, q.at, q.heroes) = ("base", "", []);   // whole again
            return;
        }
        if (target == "pot")
        {
            if (s.potStage != "free" || Far(q.toX, q.toY, s.potX, s.potY) > 1f) { Home(q); return; }
            TakePot(q);
            return;
        }
        if (target.StartsWith("squad:"))
        {
            var prey = s.squads.FirstOrDefault(z => z.Id == target[6..]);
            if (prey is not { pot: true, stage: "march" }) { Home(q); return; }
            if (Meet(q, prey, false) && s.potStage == "free") TakePot(q);
            return;
        }
        var site = sites[target];
        var place = Place(target);
        foreach (var foe in Inside(target).Where(z => z.side != q.side).ToList())
        {
            if (s.t < rules.truce) { Home(q); return; }
            if (!Meet(q, foe, true)) return;
        }
        if (site.kind == "depot")
        {
            if (s.t < place.ready || Inside(target).Count > 0) { Home(q); return; }
            (q.stage, q.until) = ("gather", s.t + rules.gather);
            return;
        }
        if (place.guarded)
        {
            if (!fightGuardians(target, q)) { News(1 - q.side, $"The guardians of {site.name} beat {who.name}"); Down(q); return; }
            place.guarded = false;
            Score(q.side, who, rules.guardian);
        }
        if (place.owner != q.side)
        {
            if (place.owner >= 0 && s.t < rules.truce) { Home(q); return; }
            (place.owner, place.since) = (q.side, s.t);
            who.buildings++;
            News(q.side, $"{who.name} took {site.name}: +{Score(q.side, who, site.kind == "temple" ? rules.temple : rules.building)}");
        }
        if (Inside(target).Count >= rules.garrison) { Home(q); return; }
        q.stage = "in";
    }

    void TakePot(FieldSquad q)
    {
        (q.pot, s.potStage) = (true, "carried");
        News(q.side, $"{Player(q).name} carries the Amrit pot!");
        Home(q);
    }

    /// <summary>Two squads fight; the loser goes back to its base. True: the attacker won.</summary>
    bool Meet(FieldSquad attacker, FieldSquad defender, bool inside)
    {
        bool won = fight(attacker, defender);
        var (winner, loser) = won ? (attacker, defender) : (defender, attacker);
        var who = Player(winner);
        int got = Score(winner.side, who, !won && inside ? rules.defence : rules.squad);
        who.beaten++;
        News(winner.side, $"{who.name} beat {Player(loser).name}: +{got}");
        Down(loser);
        return won;
    }

    void Gathered(FieldSquad q)
    {
        var who = Player(q);
        who.depots++;
        Place(q.at).ready = s.t + rules.refill;
        News(q.side, $"{who.name} emptied a depot: +{Score(q.side, who, rules.depot)}");
        Home(q);
    }

    // ---------------------------------------------------------------- bots

    /// <summary>A bot's squad looks for something worth doing nearby. Squads in a building mostly stay.</summary>
    void Think(FieldSquad q)
    {
        if (q.stage is not ("base" or "in") || q.stage == "in" && rng.NextDouble() > 0.05 || q.stage == "base" && rng.NextDouble() > 0.35) return;
        if (q.heroes.Count == 0) q.heroes = [new LabyrinthUnit()];   // a bot's heroes come from its power
        var (x, y) = Spot(q, s.t);
        var goals = new List<(string id, double w)>();
        foreach (var p in s.places)
        {
            var site = sites[p.id];
            if (site.kind == "base" || p.id == q.at) continue;
            var inside = Inside(p.id);
            int foes = inside.Where(z => z.side != q.side).Sum(z => z.power), mine = inside.Count(z => z.side == q.side), coming = s.squads.Count(z => z.stage == "march" && z.side == q.side && z.at == p.id);
            double w = site.kind switch
            {
                "depot" => s.t < p.ready || mine + coming > 0 ? 0 : 3,
                "temple" when s.t < rules.templeAt => 0,
                _ when p.owner == q.side => mine + coming < 2 ? 2 : 0,
                _ when p.owner >= 0 && s.t < rules.truce => 0,
                _ => (foes > q.power * 1.3 ? 1 : 4) * (site.kind == "temple" ? 2 : 1) / (1.0 + coming),
            };
            if (w > 0) goals.Add((p.id, w / (1 + Far(x, y, site.x, site.y) / 400)));
        }
        if (s.potStage == "free") goals.Add(("pot", 3 / (1.0 + s.squads.Count(z => z.side == q.side && z.at == "pot"))));
        if (s.squads.FirstOrDefault(z => z.pot && z.side != q.side) is { } prey) goals.Add(("squad:" + prey.Id, 4 / (1.0 + s.squads.Count(z => z.side == q.side && z.at == "squad:" + prey.Id))));
        double roll = rng.NextDouble() * goals.Sum(g => g.w);
        foreach (var (id, w) in goals)
            if ((roll -= w) < 0) { Send(q, id); return; }
    }
}
