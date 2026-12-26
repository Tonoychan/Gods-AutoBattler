using System.Text.Json;
using BattleSim;

/// <summary>A hero of the run, or an enemy of the room. hp: the share of its health it has left, 0 = fallen.</summary>
sealed class LabyrinthUnit
{
    public string hero { get; set; } = "";
    public float hp { get; set; } = 1f;
}

sealed class LabyrinthWare
{
    public string id { get; set; } = "";
    public int price { get; set; }
    public bool sold { get; set; }
}

/// <summary>A run as it is stored. Everything offered is here before the player sees it, and every pick is checked against it.</summary>
sealed class LabyrinthState
{
    /// <summary>map (choose a room), fight, relic, shop or over.</summary>
    public string stage { get; set; } = "map";
    public List<LabyrinthUnit> heroes { get; set; } = [];
    /// <summary>What the enemies are measured by, from the start of the run on.</summary>
    public int power { get; set; }
    /// <summary>The map this run goes by: rooms of every step, as it was when the run began (a changed config is for the next run).</summary>
    public List<List<string>> steps { get; set; } = [];
    /// <summary>Every room the team went to, in order, as step * 2 + room (Id); the last one is where it is. The first is the start. A room
    /// in it is cleared: going there again only walks.</summary>
    public List<int> path { get; set; } = [];
    public List<string> relics { get; set; } = [];
    public int gold { get; set; }
    public int earned { get; set; }
    public int fights { get; set; }
    public int floors { get; set; }
    public List<LabyrinthUnit> foes { get; set; } = [];
    public List<string> offer { get; set; } = [];
    public List<LabyrinthWare> shop { get; set; } = [];
}

/// <summary>A relic: modifiers on the player's team in every fight of the run. icon: which picture the game shows.</summary>
sealed record Relic(string id, string name, string rarity, string icon, string text, List<BattleModifier> modifiers);

/// <summary>One floor. rooms: its steps before the boss, up to ten, each with one to three kinds of room beside each other (the week shuffles which is where). fight, elite, bossPower: the enemies' power as a
/// share of the player's.</summary>
sealed record LabyrinthFloor(string boss, List<List<string>> rooms, float fight, float elite, float bossPower, List<EventReward> rewards);
sealed record LabyrinthConfig(int heroes, int shrineHeal, int shopHeal, int healOnePrice, int healAllPrice, int fightGold, int eliteGold, int bossGold, List<LabyrinthFloor>? floors, List<Relic>? relics);

/// <summary>
/// Relic Labyrinth (event 8): a run a day through three floors of rooms, the same map for everybody in a week. Up to ten heroes go in; their
/// wounds stay and a fallen hero is out. The enemies follow the player's own strength; after a lost fight they keep their wounds too and the
/// player tries again with who is left. Relics (BattleModifier) make the team stronger until the run ends.
/// </summary>
sealed class RelicLabyrinth(GameDatabase db, EventBoards boards, HeroCombatData heroes)
{
    public const string Type = "relicLabyrinth";
    const string Runs = GameDatabase.LabyrinthRuns;
    const int Offers = 3, MaxSteps = 10, MaxLanes = 2, Rounds = 30, HealOne = 3, HealAll = 4;
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);
    static Relic L(string id, string rarity, string icon, string text, params BattleModifier[] mods) => new(id, id, rarity, icon, text, [.. mods]);
    static BattleModifier M(string target, string stat, float value) => new(target, stat, value);
    static readonly List<Relic> Relics =
    [
        L("Kavacha", "common", "Guard", "The front row takes 12% less damage", M("front", "damageTaken", -12)),
        L("Amrita", "common", "Lotus", "Healing is 25% stronger", M("all", "healing", 25)),
        L("Vajra", "common", "Might", "+8% physical damage", M("all", "physicalDamage", 8)),
        L("Agneya", "common", "Fire", "+8% magical damage", M("all", "magicalDamage", 8)),
        L("Padma", "common", "Vitality", "+8% health", M("all", "hp", 8)),
        L("Pushpaka", "common", "Swiftness", "+10% speed", M("all", "speed", 10)),
        L("Khadga", "common", "Might", "+12% attack for the front row", M("front", "attack", 12)),
        L("Akshaya", "common", "War", "+10% physical damage for the back rows", M("back", "physicalDamage", 10)),
        L("Rudraksha", "common", "Armour", "Everyone takes 8% less magical damage", M("all", "magicalTaken", -8)),
        L("Kundala", "common", "Armour", "Everyone takes 8% less physical damage", M("all", "physicalTaken", -8)),
        L("Kalasha", "common", "Guard", "+12% defence", M("all", "defense", 12)),
        L("Shankha", "common", "Fortune", "+15% luck", M("all", "luck", 15)),
        L("Trishula", "rare", "Might", "+15% damage for the front row", M("front", "damage", 15)),
        L("Kamandalu", "rare", "Lotus", "Everyone heals 5% each round", M("all", "roundHeal", 5)),
        L("Gandiva", "rare", "War", "+18% physical damage for the back rows", M("back", "physicalDamage", 18)),
        L("Pinaka", "rare", "Might", "+20% physical damage for the front row", M("front", "physicalDamage", 20)),
        L("Veena", "rare", "Wisdom", "+18% magical damage for the back rows", M("back", "magicalDamage", 18)),
        L("Kaumodaki", "rare", "Might", "+12% attack", M("all", "attack", 12)),
        L("Nandaka", "rare", "War", "+10% damage", M("all", "damage", 10)),
        L("Kaustubha", "rare", "Vitality", "+15% health", M("all", "hp", 15)),
        L("Airavata", "rare", "Vitality", "+25% health for the front row", M("front", "hp", 25)),
        L("Garuda", "rare", "Swiftness", "+20% speed", M("all", "speed", 20)),
        L("Syamantaka", "rare", "Wisdom", "+12% intelligence", M("all", "intelligence", 12)),
        L("Shesha", "rare", "Guard", "The back rows take 18% less damage", M("back", "damageTaken", -18)),
        L("Sudarshan", "epic", "Sun", "The first attack of each fight hits every enemy", M("all", "firstSweep", 100)),
        L("Brahmastra", "epic", "Fire", "+20% damage", M("all", "damage", 20)),
        L("Parijata", "epic", "Lotus", "Everyone heals 10% each round", M("all", "roundHeal", 10)),
        L("Kurma", "epic", "Armour", "Everyone takes 18% less damage", M("all", "damageTaken", -18)),
        L("Chintamani", "epic", "Fortune", "+15% health and +10% damage", M("all", "hp", 15), M("all", "damage", 10)),
        L("Narayana", "epic", "War", "+30% damage for the front row", M("front", "damage", 30)),
    ];
    static int Price(string rarity) => rarity switch { "epic" => 160, "rare" => 90, _ => 50 };
    // two rooms beside each other (user, 2026-12-23), every one of them cleared (user, 2026-12-26: so fights and elites are weaker than before). Steps 1, 3, 5 and 7 are fights only, so nobody gets around them; before the boss there is a rest
    static readonly List<List<string>> FloorRooms =
    [
        ["fight", "fight"], ["fight", "heal"], ["fight", "elite"], ["relic", "shop"], ["fight", "fight"],
        ["fight", "heal"], ["fight", "elite"], ["fight", "heal"], ["fight", "shop"], ["heal", "relic"],
    ];
    static readonly LabyrinthConfig Default = new(10, 30, 20, 40, 70, 40, 60, 80,
    [
        new("Mahishasura", FloorRooms, 0.5f, 0.65f, 0.9f, [R("tokens", 80), R("chest", 1, "rare")]),
        new("Kumbhakarna", FloorRooms, 0.8f, 0.95f, 1.3f, [R("tokens", 160), R("chest", 1, "epic")]),
        new("Ravana", FloorRooms, 1.15f, 1.4f, 1.9f, [R("tokens", 320), R("chest", 1, "divine")]),
    ], Relics);

    static LabyrinthConfig Config(EventRun? run)
    {
        var c = run == null ? null : EventFights.Config<LabyrinthConfig>(run);
        static int Num(int? mine, int built) => mine > 0 ? mine.Value : built;
        var d = Default;
        var floors = c?.floors?.Where(f => f.rooms is { Count: >= 1 and <= MaxSteps } && f.rooms.All(r => r is { Count: >= 1 and <= MaxLanes }) && !string.IsNullOrEmpty(f.boss) && f.rewards != null).ToList();
        return new LabyrinthConfig(Num(c?.heroes, d.heroes), Num(c?.shrineHeal, d.shrineHeal), Num(c?.shopHeal, d.shopHeal), Num(c?.healOnePrice, d.healOnePrice), Num(c?.healAllPrice, d.healAllPrice),
            Num(c?.fightGold, d.fightGold), Num(c?.eliteGold, d.eliteGold), Num(c?.bossGold, d.bossGold), EventFights.Or(floors, d.floors!), EventFights.Or(c?.relics, d.relics!));
    }

    // ---------------------------------------------------------------- the map

    static int Stable(string s) { int h = 17; foreach (char ch in s) h = unchecked(h * 31 + ch); return h & 0x7fffffff; }

    /// <summary>The rooms of every step, the same for everybody in a week: those of each floor, then its boss.</summary>
    static List<List<string>> Rooms(EventRun run, LabyrinthConfig c)
    {
        var rng = new Random(Stable(run.Key));   // a seeded Random gives the same numbers in every process
        var steps = new List<List<string>> { new() { "start" } };
        foreach (var f in c.floors!)
        {
            steps.AddRange(f.rooms.Select(step => step.OrderBy(_ => rng.Next()).ToList()));
            steps.Add(["boss"]);
        }
        return steps;
    }

    static int Id(int step, int room) => step * MaxLanes + room;
    static string Kind(LabyrinthState s, int id) => s.steps[id / MaxLanes][id % MaxLanes];
    static string Room(LabyrinthState s) => Kind(s, s.path[^1]);
    /// <summary>The floor of the room the player is in, from 0: as many as there are bosses behind them.</summary>
    static int Floor(LabyrinthConfig c, LabyrinthState s) => Math.Min(c.floors!.Count - 1, s.steps.Take(s.path[^1] / MaxLanes).Count(x => x[0] == "boss"));

    /// <summary>Which rooms of the next step a room is joined to: the one ahead and its neighbours (Unity RelicLabyrinthScreen.Leads).</summary>
    static bool Leads(int from, int fromCount, int to, int toCount) => fromCount != toCount || Math.Abs(from - to) <= 1;

    /// <summary>Where the team can go now: along a path, ahead or back (user, 2026-12-26). Every room of a floor is cleared before its boss;
    /// past a boss there is no way back.</summary>
    static List<int> Open(LabyrinthState s)
    {
        if (s.stage != "map" || s.path.Count == 0) return [];
        int step = s.path[^1] / MaxLanes, room = s.path[^1] % MaxLanes;
        var open = new List<int>();
        void Side(int to)
        {
            if (to < 0 || to >= s.steps.Count || to < step && s.steps[to][0] == "boss") return;
            if (to > step && s.steps[to][0] == "boss")
            {
                int first = step;
                while (first > 0 && s.steps[first - 1][0] is not ("boss" or "start")) first--;
                for (int st = first; st <= step; st++) for (int r = 0; r < s.steps[st].Count; r++) if (!s.path.Contains(Id(st, r))) return;
            }
            for (int r = 0; r < s.steps[to].Count; r++)
                if (to > step ? Leads(room, s.steps[step].Count, r, s.steps[to].Count) : Leads(r, s.steps[to].Count, room, s.steps[step].Count)) open.Add(Id(to, r));
        }
        if (s.steps[step][0] != "boss") Side(step - 1);
        Side(step + 1);
        return open;
    }

    /// <summary>A stored run. One from before runs kept their map can't go on: it is over, at the floors it has cleared.</summary>
    static LabyrinthState Read(DraftRow row)
    {
        var s = JsonSerializer.Deserialize<LabyrinthState>(row.StateJson, Json)!;
        if (s.steps.Count == 0 || s.steps[0][0] != "start") s.stage = "over";   // and one from before every room was cleared
        return s;
    }

    // ---------------------------------------------------------------- the fights

    static List<string> Cast(EventRun run, LabyrinthConfig c, LabyrinthState s, string kind)
    {
        string key = $"{run.Key}:{s.path[^1] / MaxLanes}:{s.path[^1] % MaxLanes}";
        if (kind != "boss") return [.. BeastTypes.Villains(key, kind == "elite" ? 5 : 4)];
        string lead = c.floors![Floor(c, s)].boss;
        return [lead, .. BeastTypes.Villains(key, 5).Where(v => v != lead).Take(4)];
    }

    /// <summary>The enemies of the room the player is in, with the wounds they have. The fallen ones are left out.</summary>
    List<FightUnit> Foes(EventRun run, LabyrinthConfig c, LabyrinthState s)
    {
        string kind = Room(s);
        var f = c.floors![Floor(c, s)];
        int power = Math.Max(300, (int)(s.power * (kind == "boss" ? f.bossPower : kind == "elite" ? f.elite : f.fight)));
        var team = BotTeamGenerator.TeamOfPower(heroes.Catalog, run.Key, power, villains: true, cast: Cast(run, c, s, kind));
        // past the highest level they keep growing by their numbers
        float more = power / (float)Math.Max(1, team.Sum(u => Power(u))) - 1f;
        if (more > 0.03f) BattleModifier.Apply(team, new[] { "hp", "attack", "intelligence", "defense", "armour" }.Select(x => M("all", x, more * 100f)));
        if (kind == "boss" && team.Count > 0)
        {
            BattleModifier.Apply(team.Take(1), [M("all", "hp", 40), M("all", "damage", 10)]);
            team[0].Scale = 1.3f;
        }
        foreach (var u in team) Wound(u, s.foes.FirstOrDefault(x => x.hero == u.HeroId)?.hp ?? 1f);
        return team.Where(u => s.foes.All(x => x.hero != u.HeroId || x.hp > 0f)).ToList();
    }

    public static void Wound(FightUnit u, float hp) { if (hp < 1f) BattleModifier.Apply([u], [M("all", "wounds", (1f - hp) * 100f)]); }
    static int Power(FightUnit u, float hp = 1f) => (int)(WorldCastleRules.UnitPower(u.Stats, u.MaxHp) * hp);

    /// <summary>The player's own strength: their best five, less when nobody good stands behind them, as ten heroes fight here.
    /// Not the ones sent in, or ten weak heroes would have it easy.</summary>
    int Strength(string playerId)
    {
        var all = (db.GetHeroes(playerId)?.Progress ?? []).Select(p => p.Hero).Where(h => db.OwnsHero(playerId, h)).ToList();
        var powers = Powers(playerId, all).Values.OrderByDescending(p => p).ToList();
        float best = powers.Take(5).Sum(), next = powers.Skip(5).Take(5).Sum();
        return best <= 0f ? 1000 : (int)(best * (0.6f + 0.4f * Math.Min(1f, next / best)));
    }

    Dictionary<string, int> Powers(string playerId, List<string> names) =>
        names.Chunk(WorldCastleRules.MaxSimHeroes).SelectMany(five => WorldMarchFightTeams.BuildAttackers(db, heroes.Catalog, playerId, [.. five]))   // a squad at a time: the grid has 16 cells
            .GroupBy(u => u.HeroId!).ToDictionary(g => g.Key, g => Power(g.First()), StringComparer.OrdinalIgnoreCase);

    // ---------------------------------------------------------------- the run

    /// <summary>Changes the player's run and saves it. change: why not, or null when it did.</summary>
    string? Act(string playerId, string stage, DateTime now, Func<EventRun, LabyrinthConfig, LabyrinthState, string?> change)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "Relic Labyrinth is over";
        if (db.Draft(playerId, Runs) is not { } row || row.RunKey != run.Key) return "Start a run first";
        var s = Read(row);
        if (stage == "" ? s.stage == "over" : s.stage != stage) return "The run has moved on. Look again.";
        if (change(run, Config(run), s) is { } why) return why;
        return db.SaveDraft(playerId, row.Version, JsonSerializer.Serialize(s), Runs) ? null : "One thing at a time";
    }

    public string? Start(string playerId, List<string>? names, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "Relic Labyrinth is over";
        if (db.Draft(playerId, Runs) != null) return "You already have a run";
        var c = Config(run);
        names = (names ?? []).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (names.Count == 0) return "Choose your heroes first";
        if (names.Count > c.heroes) return $"At most {c.heroes} heroes";
        if (names.Any(n => !db.OwnsHero(playerId, n) || !heroes.Catalog.TryGet(n, out var e) || !e.Playable)) return "You don't own one of these heroes";
        if (db.ReportedActivity(playerId, Type, now) > 0) return "One run a day. The next one is ready tomorrow.";
        var s = new LabyrinthState { heroes = names.Select(n => new LabyrinthUnit { hero = n }).ToList(), power = Strength(playerId), steps = Rooms(run, c), path = [0] };
        if (!db.StartDraft(playerId, run, JsonSerializer.Serialize(s), Runs)) return "You already have a run";
        db.AddReportedActivity(playerId, Type, 1, 1, now);
        return null;
    }

    /// <summary>Goes to a room joined to this one (index: its Id). A cleared one is only walked through.</summary>
    public string? Enter(string playerId, int index, DateTime now) => Act(playerId, "map", now, (run, c, s) =>
    {
        if (!Open(s).Contains(index)) return "Choose one of the bright rooms";
        bool cleared = s.path.Contains(index);
        s.path.Add(index);
        if (cleared) return null;
        switch (Kind(s, index))
        {
            case "heal": Heal(s, c.shrineHeal); break;
            case "relic": OfferRelics(c, s); break;
            case "shop":
                s.stage = "shop";
                s.shop = Draw(c, s).Select(r => new LabyrinthWare { id = r.id, price = Price(r.rarity) }).ToList();
                break;
            default:
                s.stage = "fight";
                s.foes = Cast(run, c, s, Kind(s, index)).Select(h => new LabyrinthUnit { hero = h }).ToList();
                break;
        }
        return null;
    });

    static void Heal(LabyrinthState s, int percent) { foreach (var h in s.heroes.Where(h => h.hp > 0f)) h.hp = Math.Min(1f, h.hp + percent / 100f); }

    /// <summary>Three relics the player doesn't have; better ones on the higher floors.</summary>
    static List<Relic> Draw(LabyrinthConfig c, LabyrinthState s)
    {
        int floor = Math.Min(2, Floor(c, s));
        int Weight(string rarity) => rarity switch { "epic" => new[] { 10, 18, 30 }[floor], "rare" => new[] { 30, 42, 45 }[floor], _ => new[] { 60, 40, 25 }[floor] };
        var left = c.relics!.Where(r => !s.relics.Contains(r.id)).ToList();
        var got = new List<Relic>();
        while (got.Count < Offers && left.Count > 0)
        {
            var rarities = left.Select(r => r.rarity).Distinct().ToList();
            int roll = Random.Shared.Next(rarities.Sum(Weight));
            string pick = rarities.First(r => (roll -= Weight(r)) < 0);
            var of = left.Where(r => r.rarity == pick).ToList();
            got.Add(of[Random.Shared.Next(of.Count)]);
            left.Remove(got[^1]);
        }
        return got;
    }

    static void OfferRelics(LabyrinthConfig c, LabyrinthState s)
    {
        s.offer = Draw(c, s).Select(r => r.id).ToList();
        s.stage = s.offer.Count > 0 ? "relic" : "map";
    }

    public string? TakeRelic(string playerId, int index, DateTime now) => Act(playerId, "relic", now, (_, _, s) =>
    {
        if (index < 0 || index >= s.offer.Count) return "Choose one of the three";
        s.relics.Add(s.offer[index]);
        (s.offer, s.stage) = ([], "map");
        return null;
    });

    /// <summary>index: a relic for sale, or 3 = heal one hero, 4 = heal everyone.</summary>
    public string? Buy(string playerId, int index, string? hero, DateTime now) => Act(playerId, "shop", now, (_, c, s) =>
    {
        int price;
        Action give;
        if (index == HealOne)
        {
            if (s.heroes.FirstOrDefault(h => h.hero == hero) is not { hp: > 0f } h) return "Choose a hero who still stands";
            if (h.hp >= 1f) return "They are at full health";
            (price, give) = (c.healOnePrice, () => h.hp = 1f);
        }
        else if (index == HealAll)
        {
            if (s.heroes.All(h => h.hp is <= 0f or >= 1f)) return "Nobody needs healing";
            (price, give) = (c.healAllPrice, () => Heal(s, c.shopHeal));
        }
        else
        {
            if (index < 0 || index >= s.shop.Count || s.shop[index].sold) return "That is sold";
            var ware = s.shop[index];
            (price, give) = (ware.price, () => { ware.sold = true; s.relics.Add(ware.id); });
        }
        if (s.gold < price) return "Not enough run gold";
        s.gold -= price;
        give();
        return null;
    });

    public string? Leave(string playerId, DateTime now) => Act(playerId, "shop", now, (_, _, s) => { (s.shop, s.stage) = ([], "map"); return null; });

    /// <summary>Ends the run early, at the floors it has cleared.</summary>
    public string? Stop(string playerId, DateTime now) => Act(playerId, "", now, (_, _, s) => { s.stage = "over"; return null; });

    public (object? fight, string? error) Fight(string playerId, string? loadoutJson, DateTime now)
    {
        object? fight = null;
        string? error = Act(playerId, "fight", now, (run, c, s) =>
        {
            var (team, why) = EventFights.Mine(db, heroes.Catalog, playerId, loadoutJson);
            if (team == null) return why;
            if (team.Any(u => s.heroes.All(h => h.hp <= 0f || !h.hero.Equals(u.HeroId, StringComparison.OrdinalIgnoreCase)))) return "Only heroes of this run who still stand can fight";
            foreach (var u in team) Wound(u, s.heroes.First(h => h.hero.Equals(u.HeroId, StringComparison.OrdinalIgnoreCase)).hp);
            BattleModifier.Apply(team, c.relics!.Where(r => s.relics.Contains(r.id)).SelectMany(r => r.modifiers));
            var foes = Foes(run, c, s);
            string kind = Room(s), title = kind == "boss" ? "Floor boss" : kind == "elite" ? "Elite fight" : "Fight";
            var res = EventFights.Fight(db, playerId, team, foes, run.Name, title, Rounds);
            Keep(team, res.Record!.leftHp, s.heroes);
            Keep(foes, res.Record.rightHp, s.foes);
            bool won = res.Outcome == SimBattleRunner.Outcome.LeftWon;
            int gold = s.gold;
            string text;
            if (won)
            {
                Win(run, c, playerId, s, kind, now);
                text = $"{title} won. +{s.gold - gold} run gold";
            }
            else
            {
                int left = s.heroes.Count(h => h.hp > 0f);
                if (left == 0) s.stage = "over";
                text = left == 0 ? "All your heroes have fallen. The run is over." : $"{title} lost. {left} hero{(left == 1 ? "" : "es")} left: the enemies keep their wounds.";
            }
            fight = new { record = res.Record, head = won ? "VICTORY" : "DEFEAT", text, best = false, won };
            return null;
        });
        return error != null ? (null, error) : (fight, null);
    }

    /// <summary>What the fight left of everybody's health.</summary>
    public static void Keep(List<FightUnit> team, List<int> hp, List<LabyrinthUnit> into)
    {
        for (int i = 0; i < team.Count; i++)
            into.First(x => x.hero.Equals(team[i].HeroId, StringComparison.OrdinalIgnoreCase)).hp = Math.Clamp(hp[i] / (float)Math.Max(1, team[i].MaxHp), 0f, 1f);
    }

    void Win(EventRun run, LabyrinthConfig c, string playerId, LabyrinthState s, string kind, DateTime now)
    {
        int gold = kind == "boss" ? c.bossGold : kind == "elite" ? c.eliteGold : c.fightGold;
        (s.gold, s.earned, s.fights, s.foes, s.stage) = (s.gold + gold, s.earned + gold, s.fights + 1, [], "map");
        if (kind == "boss") db.RaiseEventScore(run.Key, playerId, ++s.floors, now);   // the best run of the week
        if (s.floors >= c.floors!.Count) s.stage = "over";
        else if (kind != "fight") OfferRelics(c, s);
    }

    static List<EventReward> Prize(LabyrinthConfig c, LabyrinthState s) => EventBoards.Merge(c.floors!.Take(s.floors).SelectMany(f => f.rewards).ToList()).ToList();

    /// <summary>Pays a finished run and clears the way for the next.</summary>
    public (List<EventReward>? given, string? error) Reward(string playerId, DateTime now)
    {
        if (db.Draft(playerId, Runs) is not { } row) return (null, "No run to pay");
        var s = Read(row);
        if (s.stage != "over") return (null, "The run isn't over");
        return db.EndDraft(playerId, row.Version, Runs) ? (Pay(playerId, Config(EventSchedule.Active(Type, now)), s), null) : (null, "Already paid");
    }

    List<EventReward> Pay(string playerId, LabyrinthConfig c, LabyrinthState s) => EventBoards.Merge(boards.Give(playerId, Prize(c, s))).ToList();

    /// <summary>A run the week ended before the player did: its floors are paid with a letter.</summary>
    public void PayDue(string playerId, DateTime now)
    {
        if (db.Draft(playerId, Runs) is not { } row || row.Ends > now || !db.EndDraft(playerId, row.Version, Runs)) return;
        var s = Read(row);
        if (s.floors == 0) return;
        boards.MailHeld(playerId, $"{row.RunName}: your last run", $"The map has changed. Your run had cleared {s.floors} floor{(s.floors == 1 ? "" : "s")}: here is its reward.",
            Prize(Config(EventSchedule.Active(Type, now)), s));
    }

    // ---------------------------------------------------------------- what the game shows

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run);
        var s = db.Draft(playerId, Runs) is { } row && row.RunKey == run.Key ? Read(row) : null;
        var day = now.Date.AddDays(1);
        var powers = s == null ? [] : Powers(playerId, s.heroes.Select(h => h.hero).ToList());
        var foes = s?.stage == "fight" ? Foes(run, c, s) : [];
        object Show(string id, int price = 0, bool sold = false) { var r = c.relics!.First(x => x.id == id); return new { r.id, r.name, r.text, r.rarity, r.icon, price, sold }; }
        float Left(FightUnit u) => s!.foes.First(x => x.hero == u.HeroId).hp;
        return new
        {
            name = run.Name, endsUtc = run.End.ToString("O"), resetUtc = (day < run.End ? day : run.End).ToString("O"), stage = s?.stage ?? "none", canStart = s == null && db.ReportedActivity(playerId, Type, now) == 0,
            maxHeroes = c.heroes, best = db.EventStanding(run.Key, playerId).score, steps = (s?.steps ?? []).Select(r => new { rooms = r }), path = s?.path ?? [], open = s == null ? [] : Open(s),
            floors = c.floors!.Select(f => new { f.boss, f.rewards }), cleared = s?.floors ?? 0,
            heroes = (s?.heroes ?? []).Select(h => new { h.hero, h.hp, power = powers.GetValueOrDefault(h.hero) }), relics = (s?.relics ?? []).Select(id => Show(id)),
            gold = s?.gold ?? 0, earned = s?.earned ?? 0, fights = s?.fights ?? 0,
            foes = foes.Select(u => new { hero = u.HeroId, u.Level, hp = Left(u), power = Power(u) }), winGold = s?.stage != "fight" ? 0 : Room(s) switch { "boss" => c.bossGold, "elite" => c.eliteGold, _ => c.fightGold },
            offer = (s?.offer ?? []).Select(id => Show(id)), shop = (s?.shop ?? []).Select(w => Show(w.id, w.price, w.sold)), c.healOnePrice, c.healAllPrice, c.shopHeal, c.shrineHeal,
            prize = s == null ? [] : Prize(c, s),
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var s = db.Draft(playerId, Runs) is { } row && row.RunKey == run.Key ? Read(row) : null;
        int floors = Config(run).floors!.Count;
        if (s == null) return (db.ReportedActivity(playerId, Type, now) == 0 ? "Today's run is ready" : "The next run is ready tomorrow", 0, 0, 0);
        return s.stage == "over" ? ("Your run is over: take the reward", s.floors, floors, 1) : ($"On floor {Math.Min(floors, s.floors + 1)}, {s.heroes.Count(h => h.hp > 0f)} heroes standing", s.floors, floors, 0);
    }

    // ---------------------------------------------------------------- development

    /// <summary>win: the fight the player is in, without it. heal: everybody at full health, the fallen too. again: today's run is free again.
    /// finish: a run with every floor cleared, waiting for its reward (a new one with any heroes when there is none).</summary>
    public string? Debug(string playerId, string action, DateTime now)
    {
        switch (action)
        {
            case "again": db.ForgetActivity(playerId, Type, now); return null;
            case "win": return Act(playerId, "fight", now, (run, c, s) => { Win(run, c, playerId, s, Room(s), now); return null; });
            case "heal": return Act(playerId, "", now, (_, _, s) => { s.heroes.ForEach(h => h.hp = 1f); return null; });
            case "finish":
                if (db.Draft(playerId, Runs) == null)
                {
                    db.ForgetActivity(playerId, Type, now);
                    if (Start(playerId, (db.GetHeroes(playerId)?.Owned ?? []).Where(h => heroes.Catalog.TryGet(h, out var e) && e.Playable).Take(10).ToList(), now) is { } why) return why;
                }
                return Act(playerId, "", now, (run, c, s) =>
                {
                    while (s.floors < c.floors!.Count) Win(run, c, playerId, s, "boss", now);
                    (s.offer, s.shop) = ([], []);
                    return null;
                });
            default: return "unknown_action";
        }
    }
}

sealed record LabyrinthBody(int index, string? hero, List<string>? heroes, string? heroesLoadout);
