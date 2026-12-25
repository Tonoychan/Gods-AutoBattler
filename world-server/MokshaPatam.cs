using System.Security.Cryptography;
using System.Text.Json;

/// <summary>A square of the board. move: 0 = a reward square; more = a virtue, that many forward; less = a vice, that many back.</summary>
sealed record MokshaSquare(EventReward? reward, int move = 0, string name = "");
/// <summary>place: the square, 0 = Start. Lap 1 is the first round.</summary>
sealed record MokshaPlace(int Place, int Lap, int Dice);

/// <summary>The schedule entry's config; a part it leaves out is the built-in one. gemPrice -1: no dice for gems. squares: all of them, Start first.
/// lapChests: the first lap's, the second's... the last one stays for every lap after.</summary>
sealed record MokshaConfig(List<MokshaSquare>? squares, List<List<EventReward>>? lapChests, List<EventReward>? viceGift, int questDicePerDay, int dicePerChest, int tokenPrice, int gemPrice, int tokensPerDie);

/// <summary>What a roll did: from `from` with `die` to `land`, and with a virtue or vice on to `to`. rewards: of the square; lap: the lap chest, when Start was passed.</summary>
sealed record MokshaRoll(int die, int from, int land, int to, List<EventReward> rewards, List<EventReward> lap, bool chest);

/// <summary>
/// Moksha Patam (event 33): a round board of thirty squares. The server rolls; the square pays; a virtue takes the player forward to another
/// square, which pays; a vice sends them back with a small gift only. Passing Start pays the lap chest. Dice come from daily quests, event
/// chests, tokens and gems; what is left at the end becomes tokens.
/// </summary>
sealed class MokshaPatam(GameDatabase db, EventBoards boards, TokenShop tokens)
{
    public const string Type = "mokshaPatam";
    static readonly object Counting = new();
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);
    static MokshaSquare Pay(string kind, int amount, string id = "") => new(R(kind, amount, id));
    static MokshaSquare Go(string name, int move) => new(null, move, name);

    static readonly MokshaConfig Default = new(
        [
            new(null, 0, "Start"), Pay("coins", 3000), Pay("food", 4000), Go("Generosity", 3), Pay("tokens", 5), Go("Anger", -3), Pay("gems", 10), Pay("wood", 4000), Pay("coins", 3000), Go("Truth", 4),
            Pay("chest", 1, "common"), Pay("tokens", 5), Pay("heroShards", 2), Pay("stone", 3000), Go("Greed", -4),
            Pay("chest", 1, "rare"), Pay("coins", 5000), Pay("food", 6000), Go("Devotion", 3), Pay("gems", 15), Go("Envy", -3), Pay("tokens", 10), Pay("wood", 6000), Go("Courage", 5), Pay("skillShards", 1),
            Pay("chest", 1, "common"), Pay("coins", 8000), Go("Pride", -5), Pay("heroShards", 3), Pay("gems", 20),
        ],
        [
            [R("heroShards", 6), R("gems", 40), R("tokens", 60)], [R("heroShards", 8), R("gems", 60), R("tokens", 80)],
            [R("heroShards", 10), R("gems", 80), R("tokens", 100)], [R("heroShards", 12), R("gems", 100), R("tokens", 120)],
        ],
        [R("coins", 1000)], 3, 1, 40, 30, 20);

    /// <summary>The token shop sells dice while a run is on, at the board's own price (0 = no run).</summary>
    public static int DicePrice(DateTime now) => EventSchedule.Active(Type, now) is { } run ? Config(run).tokenPrice : 0;

    /// <summary>Dice bought in the token shop (EventBoards.Give "dice"): false when no run is on.</summary>
    public static bool GiveDice(GameDatabase db, string playerId, int dice, DateTime now)
    {
        if (dice <= 0 || EventSchedule.Active(Type, now) is not { } run) return false;
        db.AddDice(run, playerId, dice, Config(run).tokensPerDie);
        return true;
    }

    static MokshaConfig Config(EventRun run)
    {
        MokshaConfig? c = null;
        if (run.Config.ValueKind == JsonValueKind.Object)
            try { c = run.Config.Deserialize<MokshaConfig>(Json); }
            catch (JsonException e) { Console.Error.WriteLine($"{run.Id}: config not read, the built-in numbers are used: {e.Message}"); }
        static int Num(int? mine, int built) => mine > 0 ? mine.Value : built;
        var d = Default;
        return new MokshaConfig(Good(c?.squares) ? c!.squares : d.squares, c?.lapChests is { Count: > 0 } ? c.lapChests : d.lapChests, c?.viceGift is { Count: > 0 } ? c.viceGift : d.viceGift,
            Num(c?.questDicePerDay, d.questDicePerDay), Num(c?.dicePerChest, d.dicePerChest), Num(c?.tokenPrice, d.tokenPrice), c?.gemPrice < 0 ? 0 : Num(c?.gemPrice, d.gemPrice), Num(c?.tokensPerDie, d.tokensPerDie));
    }

    /// <summary>The game draws thirty squares; a virtue or vice must end on a reward square of the same lap.</summary>
    static bool Good(List<MokshaSquare>? s) => s is { Count: 30 } && s.Skip(1).All(x => x.move != 0 || x.reward != null)
        && s.Select((x, i) => (x, to: i + x.move)).All(x => x.x.move == 0 || x.to is > 0 and < 30 && s[x.to].move == 0);

    // ---------------------------------------------------------------- dice

    static string QuestKey(EventRun run, DateTime now) => $"{run.Key}#q{now:yyyyMMdd}";

    /// <summary>A daily quest claimed gives one of the dice, a few times a day.</summary>
    public static void Count(GameDatabase db, string playerId, string kind, int amount, DateTime now)
    {
        if (kind != Activity.QuestDaily || EventSchedule.Active(Type, now) is not { } run) return;
        var c = Config(run);
        lock (Counting)   // two quests at once must not both be the last one
        {
            int more = (int)Math.Min(amount, c.questDicePerDay - db.EventStanding(QuestKey(run, now), playerId).score);
            if (more <= 0) return;
            db.AddEventScore(QuestKey(run, now), playerId, more, now);
            db.AddDice(run, playerId, more, c.tokensPerDie);
        }
    }

    /// <summary>The player opened a chest of any event.</summary>
    public static void CountChest(GameDatabase db, string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is { } run && Config(run) is var c) db.AddDice(run, playerId, c.dicePerChest, c.tokensPerDie);
    }

    /// <summary>One of the dice for tokens or gems. Null, or why not.</summary>
    public string? Buy(string playerId, string with, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "Moksha Patam is over";
        var c = Config(run);
        if (with == "gems")
        {
            if (c.gemPrice <= 0) return "Dice aren't sold for gems";
            if (!db.Spend(playerId, "gems", c.gemPrice).ok) return "Not enough gems";
        }
        else
        {
            tokens.Tokens(playerId, now);   // last week's become coins first
            if (!db.SpendEventTokens(playerId, c.tokenPrice)) return "Not enough tokens";
        }
        db.AddDice(run, playerId, 1, c.tokensPerDie);
        return null;
    }

    /// <summary>Dice left from a run that is over become tokens, with a letter.</summary>
    public void PayDue(string playerId, DateTime now)
    {
        foreach (var (name, dice, worth) in db.TakeOldDice(playerId, now))
            boards.MailHeld(playerId, $"{name}: your dice became tokens", $"{name} is over. The {dice} dice you had left became {dice * worth:N0} event tokens.",
                [R("tokens", dice * worth)]);
    }

    // ---------------------------------------------------------------- the board

    public (MokshaRoll? roll, string? error) Roll(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return (null, "Moksha Patam is over");
        var c = Config(run);
        var at = db.MokshaOf(run.Key, playerId);
        if (at.Dice <= 0) return (null, "No dice left");
        int die = RandomNumberGenerator.GetInt32(1, 7), size = c.squares!.Count, land = (at.Place + die) % size;
        bool lap = at.Place + die >= size;
        var square = c.squares[land];
        int to = land + square.move;
        if (!db.MoveMoksha(run.Key, playerId, at, to, at.Lap + (lap ? 1 : 0))) return (null, "One roll at a time");
        var pays = square.move < 0 ? c.viceGift! : c.squares[to].reward is { } r ? [r] : new List<EventReward>();   // Start itself pays nothing but the lap
        return (new MokshaRoll(die, at.Place, land, to, boards.Give(playerId, pays), lap ? boards.Give(playerId, LapChest(c, at.Lap)) : [], lap || pays.Any(p => p.kind == "chest")), null);
    }

    static List<EventReward> LapChest(MokshaConfig c, int lap) => c.lapChests![Math.Min(lap, c.lapChests.Count) - 1];

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run);
        var at = db.MokshaOf(run.Key, playerId);
        int first = Math.Min(at.Lap, Math.Max(1, c.lapChests!.Count - 2));   // this lap's chest and the two after, as long as they get better
        return new
        {
            name = run.Name, endsUtc = run.End.ToString("O"), place = at.Place, lap = at.Lap, dice = at.Dice, squares = c.squares, viceGift = c.viceGift,
            questDice = db.EventStanding(QuestKey(run, now), playerId).score, questDicePerDay = c.questDicePerDay, c.dicePerChest, c.tokenPrice, c.gemPrice, c.tokensPerDie,
            lapChests = Enumerable.Range(first, Math.Min(3, c.lapChests.Count)).Select(l => new { lap = l, last = l >= c.lapChests.Count, now = l == Math.Min(at.Lap, c.lapChests.Count), rewards = LapChest(c, l) }),
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run)
    {
        var at = db.MokshaOf(run.Key, playerId);
        return (at.Dice > 0 ? $"You have {at.Dice} {(at.Dice == 1 ? "die" : "dice")} to roll" : "Quests and event chests give dice", at.Place, Config(run).squares!.Count, 0);
    }

    /// <summary>Development: dice.</summary>
    public string? Debug(string playerId, int dice, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "not_running";
        if (dice <= 0) return "nothing_to_add";
        db.AddDice(run, playerId, dice, Config(run).tokensPerDie);
        return null;
    }
}

sealed record MokshaBuyBody(string? with);
