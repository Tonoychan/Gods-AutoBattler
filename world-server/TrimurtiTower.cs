using System.Text.Json;
using BattleSim;

sealed record TowerSection(string name, string hero, string text, List<BattleModifier>? modifiers, int extraEnemies = 0);
/// <summary>events.tower in the blueprint; a part it leaves out is the built-in one. levelPerFloor in tenths.</summary>
/// <summary>milestones: once per player, by the highest floor reached (points = the floor), e.g. each section's end.</summary>
sealed record TowerConfig(int townHall, int firstLevel, float levelPerFloor, int floorsPerSection, List<TowerSection>? sections, List<EventReward>? firstWin, List<EventReward>? bossWin, List<EventTier>? weeklyChests, List<EventTier>? milestones = null);

/// <summary>
/// Trial of the Trimurti (event 1), always open: 90 floors of villains, each floor the same team for everybody. A lost fight costs
/// nothing and the floor is kept for good; chests for the floors climbed in a week.
/// </summary>
sealed class TrimurtiTower(GameDatabase db, EventBoards boards, HeroCombatData heroes)
{
    public const string Type = "tower", Name = "Trial of the Trimurti";
    const string TopKey = "tower";
    const int BossEvery = 5;
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    static readonly string[] Leads = { "Mahishasura", "Kumbhakarna", "Surtr", "Sekhmet", "Narakasura", "Hiranyakashipu", "Ravana" };

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);
    static readonly TowerConfig Default = new(3, 12, 0.7f, 30,
        [new("Brahma", "Brahma", "One more enemy on every floor", null, 1), new("Vishnu", "Vishnu", "Enemies heal 50% more", [new("all", "healing", 50)]),
            new("Shiva", "Shiva", "Enemies deal 20% more damage", [new("all", "damage", 20)])],
        [R("coins", 2000), R("tokens", 15), R("heroShards", 2)], [R("gems", 50), R("chest", 1, "epic")],
        [new(3, [R("tokens", 30), R("coins", 5000)]), new(10, [R("tokens", 60), R("chest", 1, "rare"), R("gems", 40)]), new(20, [R("tokens", 120), R("chest", 1, "divine"), R("gems", 100)])],
        // the end of each section, once (user: rewards along the 90 floors)
        [new(30, [R("chest", 1, "epic"), R("gems", 150), R("tokens", 100)]), new(60, [R("chest", 1, "divine"), R("gems", 250), R("tokens", 150)]),
            new(90, [R("chest", 2, "divine"), R("gems", 400), R("tokens", 250), R("frame", 1, "trimurti")])]);

    static TowerConfig Config()
    {
        TowerConfig? c = null;
        if (Blueprint.Root is { } root && root.TryGetProperty("events", out var ev) && ev.ValueKind == JsonValueKind.Object && ev.TryGetProperty("tower", out var t) && t.ValueKind == JsonValueKind.Object)
            try { c = t.Deserialize<TowerConfig>(Json); }
            catch (JsonException e) { Console.Error.WriteLine($"events.tower not read, the built-in numbers are used: {e.Message}"); }
        return new TowerConfig(c?.townHall > 0 ? c.townHall : Default.townHall, c?.firstLevel > 0 ? c.firstLevel : Default.firstLevel, c?.levelPerFloor > 0 ? c.levelPerFloor : Default.levelPerFloor,
            c?.floorsPerSection > 0 ? c.floorsPerSection : Default.floorsPerSection, EventFights.Or(c?.sections, Default.sections!), EventFights.Or(c?.firstWin, Default.firstWin!),
            EventFights.Or(c?.bossWin, Default.bossWin!), EventFights.Or(c?.weeklyChests, Default.weeklyChests!).OrderBy(x => x.points).ToList(),
            EventFights.Or(c?.milestones, Default.milestones!).OrderBy(x => x.points).ToList());
    }

    static int Floors(TowerConfig c) => c.floorsPerSection * c.sections!.Count;
    static TowerSection Section(TowerConfig c, int floor) => c.sections![Math.Clamp((floor - 1) / c.floorsPerSection, 0, c.sections.Count - 1)];
    static bool Boss(int floor) => floor % BossEvery == 0;
    static int Level(TowerConfig c, int floor) => (int)MathF.Round(c.firstLevel + floor * c.levelPerFloor);

    /// <summary>Who stands on a floor: the number alone decides. The first of a boss floor is its lead.</summary>
    static List<string> Names(TowerConfig c, int floor)
    {
        int count = Math.Min(WorldCastleRules.MaxSimHeroes, 3 + (floor - 1) / 30 + (floor > 45 ? 1 : 0) + Section(c, floor).extraEnemies);
        var names = BeastTypes.Villains("tower" + floor, BeastTypes.AllVillains.Length).ToList();
        if (Boss(floor))
        {
            string lead = Leads[(floor / BossEvery - 1) % Leads.Length];
            names.Remove(lead);
            names.Insert(0, lead);
        }
        return names.Take(count).ToList();
    }

    List<FightUnit> Team(TowerConfig c, int floor)
    {
        int asked = Level(c, floor), level = Math.Min(Progression.MaxLevel, asked);
        var team = EventFights.Foes(heroes.Catalog, Names(c, floor).Select(n => new EventFoe(n)), level, Math.Min(5, (level - 1) / Progression.LevelsPerRarity));
        // past the highest level the villains keep growing by their numbers
        int over = asked - level;
        if (over > 0) BattleModifier.Apply(team, new[] { "hp", "attack", "intelligence", "defense", "armour" }.Select(s => new BattleModifier("all", s, over * 4)));
        if (Boss(floor) && team.Count > 0)
        {
            BattleModifier.Apply(team.Take(1), [new("all", "hp", 60), new("all", "damage", 15)]);
            team[0].Scale = 1.3f;
        }
        BattleModifier.Apply(team, Section(c, floor).modifiers);
        return team;
    }

    int Top(string playerId) => (int)db.EventStanding(TopKey, playerId).score;
    bool Open(string playerId, TowerConfig c) => Town.BuildingLevel(db, playerId, Town.TownHall) >= c.townHall;
    static DateTime Monday(DateTime now) => now.Date.AddDays(-(((int)now.DayOfWeek + 6) % 7));
    static string WeekKey(DateTime now) => $"tower@{Monday(now):yyyyMMdd}{Kingdom.KeyPart}";
    static EventPays WeekPays(TowerConfig c) => new(Name, c.weeklyChests!, [], "floors this week");
    static EventPays MilestonePays(TowerConfig c) => new(Name, c.milestones!, [], "highest floor");

    object Floor(TowerConfig c, int n) => new { floor = n, boss = Boss(n), level = Level(c, n), enemies = Names(c, n) };

    public object? State(string playerId, DateTime now)
    {
        var c = Config();
        if (!Open(playerId, c)) return null;
        int top = Top(playerId), all = Floors(c), next = Math.Min(all, top + 1);
        int boss = Enumerable.Range(next, all - next + 1).FirstOrDefault(Boss);
        string week = WeekKey(now);
        return new
        {
            top, all, next, done = top >= all, twist = Section(c, next).name + ": " + Section(c, next).text,
            floors = Enumerable.Range(1, all).Select(n => Floor(c, n)),   // every floor: the game's list scrolls (user)
            firstWin = c.firstWin, bossFloor = boss, bossWin = c.bossWin,
            sections = c.sections!.Select((s, i) => new { s.name, s.hero, s.text, from = i * c.floorsPerSection + 1, to = (i + 1) * c.floorsPerSection, done = Math.Clamp(top - i * c.floorsPerSection, 0, c.floorsPerSection) }),
            climbed = db.EventStanding(week, playerId).score, resetUtc = Monday(now).AddDays(7).ToString("O"),
            chests = EventFights.Tiers(db, week, playerId, c.weeklyChests!, p => $"{p} floors"),
            milestones = EventFights.Tiers(db, TopKey, playerId, c.milestones!, p => $"Floor {p}"),
        };
    }

    /// <summary>For the Live tab, or null while it is locked.</summary>
    public (DateTime start, DateTime end, string note, long score, long goal, int claimable)? Card(string playerId, DateTime now)
    {
        var c = Config();
        if (!Open(playerId, c)) return null;
        int top = Top(playerId);
        return (Monday(now), Monday(now).AddDays(7), top >= Floors(c) ? "You reached the top!" : $"Next: floor {top + 1}", top, Floors(c),
            EventFights.Claimable(db, WeekKey(now), playerId, c.weeklyChests!) + EventFights.Claimable(db, TopKey, playerId, c.milestones!));
    }

    public (object? fight, string? error) Fight(string playerId, string? loadout, DateTime now)
    {
        var c = Config();
        if (!Open(playerId, c)) return (null, $"Opens at Town Hall {c.townHall}");
        int floor = Top(playerId) + 1;
        if (floor > Floors(c)) return (null, "You reached the top");
        var (mine, error) = EventFights.Mine(db, heroes.Catalog, playerId, loadout);
        if (mine == null) return (null, error);
        var res = EventFights.Fight(db, playerId, mine, Team(c, floor), $"Floor {floor}", $"Floor {floor}", 30);
        if (res.Outcome != SimBattleRunner.Outcome.LeftWon) return (new { record = res.Record, head = "DEFEAT", text = "Not this time. Try again as often as you like.", won = false }, null);
        // two fights at once can't climb the same floor twice
        if (!db.TryEventClaim(TopKey, playerId, "floor" + floor)) return (null, "This floor is already won");
        db.RaiseEventScore(TopKey, playerId, floor, now);
        db.PutEventBoard(WeekKey(now), Monday(now).AddDays(7), EventBoards.ToJson(WeekPays(c)));
        db.AddEventScore(WeekKey(now), playerId, 1, now);
        var given = EventBoards.Merge(boards.Give(playerId, Boss(floor) ? c.firstWin!.Concat(c.bossWin!) : c.firstWin!));
        return (new { record = res.Record, head = "VICTORY", text = $"Floor {floor} is yours!", won = true, rewards = given }, null);
    }

    /// <summary>A weekly chest (floors this week), or a milestone (the highest floor): their numbers never meet.</summary>
    public (List<EventReward>? given, string? error) Claim(string playerId, int points, DateTime now)
    {
        var c = Config();
        return c.milestones!.Any(m => m.points == points) ? boards.Claim(TopKey, playerId, MilestonePays(c), points) : boards.Claim(WeekKey(now), playerId, WeekPays(c), points);
    }

    /// <summary>Development: climbs floors without a fight or first-win rewards; they count for the week.</summary>
    public string? Debug(string playerId, int floors, DateTime now)
    {
        var c = Config();
        int top = Math.Clamp(Top(playerId) + floors, 0, Floors(c));
        int climbed = 0;
        for (int f = Top(playerId) + 1; f <= top; f++) if (db.TryEventClaim(TopKey, playerId, "floor" + f)) climbed++;
        db.PutEventBoard(WeekKey(now), Monday(now).AddDays(7), EventBoards.ToJson(WeekPays(c)));
        if (climbed > 0) db.AddEventScore(WeekKey(now), playerId, climbed, now);
        db.RaiseEventScore(TopKey, playerId, top, now);
        return null;
    }
}
