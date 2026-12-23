using System.Text.Json;

/// <summary>kind: an Activity kind of the World Map.</summary>
sealed record HonorItem(string kind, int points, string text, string sub = "");
/// <summary>The schedule entry's config; a part it leaves out is the built-in one. A castle whose squad has less than weakTargetRatio
/// of the attacker's power gives points x weakTargetFactor.</summary>
sealed record HonorsConfig(List<HonorItem>? items, float weakTargetRatio, float weakTargetFactor, List<EventTier>? tiers, List<EventRankBand>? rankRewards, List<EventRankBand>? allianceRankRewards);

/// <summary>
/// Battle Honors (event 17): points for every fight won on the World Map, chests, a board of players and one of alliances (their
/// members' points together). A player's points only count for the first alliance they scored with (GameDatabase.TieAlliance).
/// </summary>
sealed class BattleHonors(GameDatabase db, EventBoards boards)
{
    public const string Type = "battleHonors";
    const int BoardRows = 50, NotesShown = 2;
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    static EventReward R(string kind, int amount) => new(kind, amount);

    static readonly HonorsConfig Default = new(
        [
            new(Activity.CastleWin, 100, "Castle attack won", "Any castle"), new(Activity.DefenceWin, 80, "Castle defence won", "They came to you"),
            new(Activity.RallyWin, 50, "High Beast rally won", "You were in the rally"), new(Activity.BuildingWin, 40, "Neutral building fight", "Attack or defend"),
            new(Activity.BeastKill, 10, "Beast beaten", "Any level"),
        ],
        0.7f, 0.25f,
        [
            new(100, [R("tokens", 10), R("coins", 2000)]), new(300, [R("tokens", 20), R("coins", 4000), R("food", 3000)]),
            new(600, [R("tokens", 30), R("heroShards", 3), R("gems", 20)]), new(1000, [R("tokens", 40), R("heroShards", 5), R("gems", 40)]),
            new(1800, [R("tokens", 60), R("heroShards", 8), R("skillShards", 5), R("gems", 60)]),
        ],
        [new(1, [R("tokens", 200), R("gems", 200), R("heroShards", 12)]), new(3, [R("tokens", 140), R("gems", 120), R("heroShards", 8)]), new(10, [R("tokens", 80), R("gems", 60), R("heroShards", 4)]),
            new(50, [R("tokens", 40), R("gems", 20)])],
        [new(1, [R("tokens", 120), R("gems", 100), R("coins", 10000)]), new(3, [R("tokens", 80), R("gems", 60), R("coins", 6000)]), new(10, [R("tokens", 40), R("gems", 30), R("coins", 3000)])]);

    static HonorsConfig Config(EventRun run)
    {
        HonorsConfig? c = null;
        if (run.Config.ValueKind == JsonValueKind.Object)
            try { c = run.Config.Deserialize<HonorsConfig>(Json); }
            catch (JsonException e) { Console.Error.WriteLine($"{run.Id}: config not read, the built-in numbers are used: {e.Message}"); }
        static List<T> Or<T>(List<T>? mine, List<T>? built) => mine is { Count: > 0 } ? mine : built!;
        return new HonorsConfig(Or(c?.items, Default.items), c?.weakTargetRatio > 0 ? c.weakTargetRatio : Default.weakTargetRatio, c?.weakTargetFactor > 0 ? c.weakTargetFactor : Default.weakTargetFactor,
            Or(c?.tiers, Default.tiers).OrderBy(t => t.points).ToList(), Or(c?.rankRewards, Default.rankRewards), Or(c?.allianceRankRewards, Default.allianceRankRewards));
    }

    static string PlayersKey(EventRun run) => run.Key + "#players";
    static EventPays Pays(EventRun run, HonorsConfig c) => new(run.Name, c.tiers!, c.rankRewards!);

    /// <summary>Points for a fight won, when the event runs. strength: the beaten squad's power as a share of the player's.</summary>
    public static int Count(GameDatabase db, string playerId, string kind, string target, float strength, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return 0;
        var c = Config(run);
        if (c.items!.FirstOrDefault(i => i.kind == kind) is not { } item) return 0;
        bool weak = kind == Activity.CastleWin && strength < c.weakTargetRatio;
        int points = weak ? (int)MathF.Round(item.points * c.weakTargetFactor) : item.points;
        if (points <= 0) return 0;
        Add(db, run, c, playerId, points, now);
        db.AddEventNote(run.Key, playerId, (target.Length > 0 ? target : item.text) + (weak ? ", much weaker" : ""), points, now);
        return points;
    }

    static void Add(GameDatabase db, EventRun run, HonorsConfig c, string playerId, int points, DateTime now)
    {
        db.PutEventBoard(PlayersKey(run), run.End, EventBoards.ToJson(Pays(run, c)));
        db.AddEventScore(PlayersKey(run), playerId, points, now);
        KingdomWar.Count(db, playerId, Type, points, now);
        if (db.AllianceOf(playerId) is not { } a || !db.TieAlliance(playerId, run.Key, a, run.End, now)) return;
        string key = run.Key + EventBoards.AllianceBoard;
        db.PutEventBoard(key, run.End, EventBoards.ToJson(new EventPays(run.Name, [], c.allianceRankRewards!)));
        db.AddEventScore(key, a.Id, points, now);
    }

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run);
        var claims = db.EventClaims(PlayersKey(run), playerId);
        var mine = db.AllianceOf(playerId);
        var tie = db.AllianceTie(playerId, run.Key, now);
        return new
        {
            name = run.Name, endsUtc = run.End.ToString("O"), c.items,
            weak = $"Attacks on much weaker castles (under {c.weakTargetRatio:P0} of your power) give {c.weakTargetFactor:P0} of the points.".Replace(" %", "%"),
            tiers = c.tiers!.Select(t => new { t.points, t.rewards, claimed = EventBoards.Claimed(claims, t) }),
            players = boards.Board(PlayersKey(run), playerId, BoardRows),
            alliances = boards.Board(run.Key + EventBoards.AllianceBoard, mine?.Id ?? "", BoardRows),
            // why the alliance board doesn't grow with this player's fights
            note = mine == null ? "Join an alliance: your points count for it too." : tie is { } t && t.id != mine.Id ? $"You took part with {t.name}. Your points only count while you are with them." : "",
            fights = db.EventNotes(run.Key, playerId, NotesShown).Select(n => new { n.text, n.points }),
            ranks = c.rankRewards, allianceRanks = c.allianceRankRewards,
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var c = Config(run);
        var claims = db.EventClaims(PlayersKey(run), playerId);
        long score = db.EventStanding(PlayersKey(run), playerId).score;
        var next = c.tiers!.FirstOrDefault(t => t.points > score) ?? c.tiers!.Last();
        return ("Win fights on the World Map", score, next.points, c.tiers!.Count(t => t.points <= score && !EventBoards.Claimed(claims, t)));
    }

    public (List<EventReward>? given, string? error) Claim(string playerId, int points, DateTime now) =>
        EventSchedule.Active(Type, now) is not { } run ? (null, "Battle Honors is over") : boards.Claim(PlayersKey(run), playerId, Pays(run, Config(run)), points);

    /// <summary>For the made-up players: the boards, the score there, and one near it.</summary>
    public IEnumerable<(string key, long mine, Func<long, long> near)> Boards(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) yield break;
        yield return (PlayersKey(run), db.EventStanding(PlayersKey(run), playerId).score, m => (long)(Math.Max(m, 400) * (0.3 + 1.2 * Random.Shared.NextDouble())));
        if (db.AllianceOf(playerId) is { } a)
            yield return (run.Key + EventBoards.AllianceBoard, db.EventStanding(run.Key + EventBoards.AllianceBoard, a.Id).score, m => (long)(Math.Max(m, 2000) * (0.3 + 1.2 * Random.Shared.NextDouble())));
    }

    /// <summary>Development: points without a fight.</summary>
    public string? Debug(string playerId, int points, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "not_running";
        if (points <= 0) return "nothing_to_add";
        Add(db, run, Config(run), playerId, points, now);
        return null;
    }
}
