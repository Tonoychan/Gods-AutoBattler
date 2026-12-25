using System.Text.Json;

/// <summary>Something the token shop sells. stock = how many one player can buy a week. icon: empty = its first reward's picture, "chest" = a chest.</summary>
sealed record TokenItem(string id, string name, int price, int stock, List<EventReward> rewards, string icon = "");
/// <summary>events.tokenShop in the blueprint. lists: one list of items a week, in turn; a part left out is the built-in one.</summary>
sealed record TokenShopConfig(int coinsPerToken, List<List<TokenItem>>? lists);

/// <summary>
/// Event tokens and their shop (Docs/Events.md F2, event 24). Tokens come only from the server (events' rewards) and last
/// until Monday 00:00 UTC: what is left then becomes coins, with a letter.
/// </summary>
sealed class TokenShop(GameDatabase db, EventBoards boards)
{
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    static readonly object Buying = new();

    static List<EventReward> R(string kind, int amount) => [new(kind, amount)];
    const string DiceId = "moksha_dice";
    const int DiceStock = 20;   // a week
    static readonly TokenShopConfig Default = new(10,
    [[
        new("hero_shards", "Hero shards", 120, 3, R("heroShards", 10)), new("skill_shards", "Skill shards", 100, 3, R("skillShards", 10)),
        new("gems", "Gems", 150, 1, R("gems", 50)), new("coins", "Coins", 40, 5, R("coins", 5000)),
        new("food", "Food pack", 30, 5, R("food", 10000)), new("wood", "Wood pack", 30, 5, R("wood", 10000)), new("stone", "Stone pack", 30, 5, R("stone", 8000)),
        new("chest", "Epic chest", 300, 1, [new("heroShards", 15), new("skillShards", 10), new("gems", 40)], "chest"),
    ]]);

    static TokenShopConfig Config()
    {
        TokenShopConfig? c = null;
        if (Blueprint.Root is { } root && root.TryGetProperty("events", out var ev) && ev.ValueKind == JsonValueKind.Object && ev.TryGetProperty("tokenShop", out var shop))
            try { c = shop.Deserialize<TokenShopConfig>(Json); }
            catch (JsonException e) { Console.Error.WriteLine($"events.tokenShop not read, the built-in shop is used: {e.Message}"); }
        return new TokenShopConfig(c is { coinsPerToken: > 0 } ? c.coinsPerToken : Default.coinsPerToken, c?.lists is { Count: > 0 } ? c.lists : Default.lists);
    }

    /// <summary>Monday 00:00 UTC of this week.</summary>
    public static DateTime Week(DateTime now) => now.Date.AddDays(-(((int)now.DayOfWeek + 6) % 7));
    static string WeekKey(DateTime now) => Week(now).ToString("yyyyMMdd");
    static string BoardKey(DateTime now) => "tokenshop@" + WeekKey(now);

    static List<TokenItem> Items(TokenShopConfig c, DateTime now)
    {
        int week = (int)((Week(now) - new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays / 7);   // that day was a Monday
        var list = c.lists![week % c.lists.Count];
        // Moksha Patam's dice, while it runs, at the board's own price (user: buy them in the shop too)
        return MokshaPatam.DicePrice(now) is > 0 and var price ? [.. list, new TokenItem(DiceId, "Moksha Patam die", price, DiceStock, [new("dice", 1)], "dice")] : list;
    }

    /// <summary>The player's tokens of this week; last week's become coins first.</summary>
    public int Tokens(string playerId, DateTime now)
    {
        int old = db.TakeOldTokens(playerId, WeekKey(now));
        if (old > 0)
        {
            int coins = old * Config().coinsPerToken;
            // held in the letter until claimed (EventBoards.MailHeld; written here: the boards depend on this shop)
            db.AddHeldMail(playerId, "Your tokens became coins", $"The week is over: the {old:N0} event tokens you had left became {coins:N0} coins. New ones wait in this week's events.",
                JsonSerializer.Serialize(new List<EventReward> { new("coins", coins) }));
        }
        return db.EventTokens(playerId);
    }

    /// <summary>Adds tokens to this week's (last week's are changed into coins first).</summary>
    public bool Add(string playerId, int amount, DateTime now)
    {
        Tokens(playerId, now);
        return db.AddEventTokens(playerId, amount, WeekKey(now));
    }

    public object State(string playerId, DateTime now)
    {
        var c = Config();
        var bought = db.EventClaims(BoardKey(now), playerId);
        return new
        {
            tokens = Tokens(playerId, now), weekEndsUtc = Week(now).AddDays(7).ToString("O"), c.coinsPerToken,
            items = Items(c, now).Select(i => new { i.id, i.name, i.price, i.stock, i.icon, i.rewards, left = Left(bought, i) }),
        };
    }

    static int Left(HashSet<string> bought, TokenItem i) => Enumerable.Range(1, Math.Max(0, i.stock)).Count(n => !bought.Contains($"{i.id}#{n}"));

    public (List<EventReward>? given, string? error) Buy(string playerId, string id, DateTime now)
    {
        lock (Buying)   // look at the stock, pay, take one: one buyer at a time
        {
            if (Items(Config(), now).FirstOrDefault(i => i.id == id) is not { } item || item.price <= 0) return (null, "The shop has changed. Look again.");
            var bought = db.EventClaims(BoardKey(now), playerId);
            int n = Enumerable.Range(1, Math.Max(0, item.stock)).FirstOrDefault(k => !bought.Contains($"{item.id}#{k}"));
            if (n == 0) return (null, "Sold out until Monday");
            Tokens(playerId, now);
            if (!db.SpendEventTokens(playerId, item.price)) return (null, "Not enough tokens");
            db.TryEventClaim(BoardKey(now), playerId, $"{item.id}#{n}");
            return (boards.Give(playerId, item.rewards), null);
        }
    }
}

sealed record TokenBuyBody(string? id);
