using System.Security.Cryptography;
using System.Text.Json;

/// <summary>One of the eight slices. chance: percent. oneOf: only one of the rewards, picked by luck (else all of them).</summary>
sealed record WheelPrize(string name, float chance, List<EventReward> rewards, bool oneOf = false);

/// <summary>The schedule entry's config; a part it leaves out is the built-in one. chests: points = spins in the whole run.</summary>
sealed record WheelConfig(List<WheelPrize>? prizes, List<EventTier>? chests, int tokenPrice, int paidPerDay);

/// <summary>What a spin did: the slice it stopped on and what it gave.</summary>
sealed record WheelSpin(int slice, List<EventReward> rewards);

/// <summary>
/// Kubera's Wheel (event 31): one free spin a day, a few more for event tokens, eight prizes whose chances the game shows, chests for the number of spins.
/// Never for gems or money: a paid game of chance is gambling in India and on Google Play (see the laurels of KingdomKnockout).
/// </summary>
sealed class KuberasWheel(GameDatabase db, EventBoards boards, TokenShop tokens)
{
    public const string Type = "kuberasWheel";
    public const int Slices = 8, Many = 5;
    static readonly object Spinning = new();
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);

    static readonly WheelConfig Default = new(
        [
            new("2,000 coins", 30, [R("coins", 2000)]), new("3,000 Food, Wood or Stone", 20, [R("food", 3000), R("wood", 3000), R("stone", 3000)], true), new("15 tokens", 15, [R("tokens", 15)]),
            new("3 hero shards", 12, [R("heroShards", 3)]), new("Common chest", 12, [R("chest", 1, "common")]), new("20 gems", 7, [R("gems", 20)]), new("Rare chest", 3.5f, [R("chest", 1, "rare")]),
            new("Kubera's pot", 0.5f, [R("gems", 300), R("chest", 1, "divine")]),
        ],
        [new(3, [R("coins", 3000)]), new(7, [R("chest", 1, "rare")]), new(15, [R("chest", 1, "epic")]), new(30, [R("heroShards", 10), R("gems", 50)]), new(50, [R("chest", 1, "divine")])], 30, 10);

    static WheelConfig Config(EventRun run)
    {
        WheelConfig? c = null;
        if (run.Config.ValueKind == JsonValueKind.Object)
            try { c = run.Config.Deserialize<WheelConfig>(Json); }
            catch (JsonException e) { Console.Error.WriteLine($"{run.Id}: config not read, the built-in numbers are used: {e.Message}"); }
        var d = Default;
        return new WheelConfig(Good(c?.prizes) ? c!.prizes : d.prizes, c?.chests is { Count: > 0 and <= 5 } ? c.chests.OrderBy(t => t.points).ToList() : d.chests, c?.tokenPrice > 0 ? c.tokenPrice : d.tokenPrice, c?.paidPerDay > 0 ? c.paidPerDay : d.paidPerDay);
    }

    /// <summary>The game draws eight slices, and the chances it shows must be the real ones: together 100.</summary>
    static bool Good(List<WheelPrize>? p) => p is { Count: Slices } && p.All(x => x.chance > 0 && x.rewards is { Count: > 0 }) && Math.Abs(p.Sum(x => x.chance) - 100) < 0.01f;

    static EventPays Pays(EventRun run, WheelConfig c) => new(run.Name, c.chests!, [], "spins");
    static string DayKey(EventRun run, DateTime now) => $"{run.Key}#p{now:yyyyMMdd}";
    static string FreeClaim(DateTime now) => $"free{now:yyyyMMdd}";
    bool FreeNow(EventRun run, string playerId, DateTime now) => !db.EventClaims(run.Key, playerId).Contains(FreeClaim(now));
    int PaidLeft(EventRun run, WheelConfig c, string playerId, DateTime now) => Math.Max(0, c.paidPerDay - (int)db.EventStanding(DayKey(run, now), playerId).score);

    /// <summary>count 1: the day's free spin, or one for tokens; 5: five for tokens.</summary>
    public (List<WheelSpin>? spins, string? error) Spin(string playerId, int count, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return (null, "The wheel has stopped");
        if (count is not (1 or Many)) return (null, "One spin or five");
        var c = Config(run);
        lock (Spinning)   // two at once must not both be the free one, or the day's last
        {
            if (count > 1 || !db.TryEventClaim(run.Key, playerId, FreeClaim(now)))
            {
                int left = PaidLeft(run, c, playerId, now);
                if (left < count) return (null, left == 0 ? "No more spins today" : $"Only {left} more today");
                tokens.Tokens(playerId, now);   // last week's become coins first
                if (!db.SpendEventTokens(playerId, c.tokenPrice * count)) return (null, "Not enough tokens");
                db.AddEventScore(DayKey(run, now), playerId, count, now);
            }
            db.PutEventBoard(run.Key, run.End, EventBoards.ToJson(Pays(run, c)));   // chests nobody opened come by Mail
            db.AddEventScore(run.Key, playerId, count, now);
        }
        var spins = new List<WheelSpin>();
        for (int i = 0; i < count; i++)
        {
            int slice = Pick(c.prizes!);
            var p = c.prizes![slice];
            spins.Add(new WheelSpin(slice, boards.Give(playerId, p.oneOf ? [p.rewards[RandomNumberGenerator.GetInt32(p.rewards.Count)]] : p.rewards)));
        }
        return (spins, null);
    }

    static int Pick(List<WheelPrize> prizes)
    {
        double at = RandomNumberGenerator.GetInt32(1_000_000) / 1_000_000d * prizes.Sum(p => (double)p.chance);
        for (int i = 0; i < prizes.Count; i++)
            if ((at -= prizes[i].chance) < 0) return i;
        return 0;
    }

    public (List<EventReward>? given, string? error) Claim(string playerId, int spins, DateTime now) =>
        EventSchedule.Active(Type, now) is not { } run ? (null, "The wheel has stopped") : boards.Claim(run.Key, playerId, Pays(run, Config(run)), spins);

    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return null;
        var c = Config(run);
        var claims = db.EventClaims(run.Key, playerId);
        return new
        {
            name = run.Name, endsUtc = run.End.ToString("O"), dayEndsUtc = now.Date.AddDays(1).ToString("O"), spins = db.EventStanding(run.Key, playerId).score,
            free = FreeNow(run, playerId, now), paidLeft = PaidLeft(run, c, playerId, now), c.paidPerDay, c.tokenPrice, c.prizes,
            chests = c.chests!.Select(t => new { t.points, t.rewards, claimed = EventBoards.Claimed(claims, t) }),
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var c = Config(run);
        long spins = db.EventStanding(run.Key, playerId).score;
        var claims = db.EventClaims(run.Key, playerId);
        bool free = FreeNow(run, playerId, now);
        return (free ? "Today's free spin is ready" : "The next free spin comes tomorrow", spins, (c.chests!.FirstOrDefault(t => t.points > spins) ?? c.chests![^1]).points,
            c.chests!.Count(t => t.points <= spins && !EventBoards.Claimed(claims, t)) + (free ? 1 : 0));
    }

    /// <summary>Development: "spins" = ten more towards the chests, "again" = today's free and paid spins are back.</summary>
    public string? Debug(string playerId, string action, DateTime now)
    {
        if (EventSchedule.Active(Type, now) is not { } run) return "not_running";
        if (action == "spins")
        {
            db.PutEventBoard(run.Key, run.End, EventBoards.ToJson(Pays(run, Config(run))));
            db.AddEventScore(run.Key, playerId, 10, now);
        }
        else if (action == "again") 
        {
            db.ForgetEventClaims(run.Key, playerId, FreeClaim(now));
            db.ForgetEventScore(DayKey(run, now), playerId);
        }
        else return "unknown_action";
        return null;
    }
}

sealed record WheelSpinBody(int count);
