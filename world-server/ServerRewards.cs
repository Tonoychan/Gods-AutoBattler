using System.Text.Json;
using Result = GachaService.GachaResultWire;

/// <summary>
/// Pays a reward of the blueprint's catalog (rewardCatalog) on the server, as Unity BlueprintRewards does on the device
/// (Docs/ServerRewards.md): coins, gems, a hero (its shards when owned), a skill, shards (random when the entry names
/// none), the month's hero. Kinds the device only shows (alliance coins, xp scrolls, upgrade stones) pay nothing here.
/// </summary>
static class ServerRewards
{
    /// <summary>The heroes a reward may pick from: the blueprint's live ones, as the game's catalog (sorted like it).</summary>
    public static List<string> LiveHeroes() => Ids("heroes", e => e.TryGetProperty("live", out var l) && l.ValueKind == JsonValueKind.True);
    public static List<string> Skills() => Ids("skills", _ => true);

    static List<string> Ids(string list, Func<JsonElement, bool> keep)
    {
        var ids = new List<string>();
        if (Blueprint.Root is { } root && root.TryGetProperty(list, out var arr) && arr.ValueKind == JsonValueKind.Array)
            foreach (var e in arr.EnumerateArray())
                if (e.ValueKind == JsonValueKind.Object && keep(e) && Str(e, "id") is { Length: > 0 } id) ids.Add(id);
        ids.Sort(StringComparer.Ordinal);
        return ids;
    }

    static string Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : "";
    static int Int(JsonElement e, string name, int fallback) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : fallback;
    public static JsonElement? Section(string name) => Blueprint.Root is { } r && r.TryGetProperty(name, out var s) && s.ValueKind == JsonValueKind.Object ? s : null;

    /// <summary>The month's hero (Unity BlueprintSignIn.MonthHero): the live heroes by name, from a start hero, one a month.</summary>
    public static string? MonthHero(DateTime when)
    {
        var heroes = LiveHeroes();
        if (heroes.Count == 0) return null;
        var s = Section("signIn");
        string startId = s is { } c ? Str(c, "monthHeroStartId") : "Athena";
        int year = s is { } y ? Int(y, "monthHeroAnchorYear", 2026) : 2026, month = s is { } m ? Int(m, "monthHeroAnchorMonth", 12) : 12;
        int start = Math.Max(0, heroes.IndexOf(startId));
        int months = (when.Year - year) * 12 + (when.Month - month);
        return heroes[((start + months) % heroes.Count + heroes.Count) % heroes.Count];
    }

    public static int OwnedHeroShards => Section("signIn") is { } s ? Math.Max(1, Int(s, "ownedHeroShards", HeroProgression.ShardsPerUnit)) : HeroProgression.ShardsPerUnit;

    /// <summary>Pays one catalog reward; null when the id is unknown or the kind pays nothing on the server.</summary>
    public static Result? Pay(GameDatabase db, string playerId, string rewardId, DateTime now)
    {
        if (Blueprint.Root is not { } root || !root.TryGetProperty("rewardCatalog", out var cat) || cat.ValueKind != JsonValueKind.Array) return null;
        var e = cat.EnumerateArray().FirstOrDefault(x => x.ValueKind == JsonValueKind.Object && Str(x, "id") == rewardId);
        if (e.ValueKind != JsonValueKind.Object) return null;
        int amount = Math.Max(1, Int(e, "amount", 1));
        string Pick(List<string> from, string named) => named.Length > 0 ? named : from.Count > 0 ? from[Random.Shared.Next(from.Count)] : "";
        switch (Str(e, "type").ToLowerInvariant())
        {
            case "coins": db.Grant(playerId, "coins", amount); return new("Coins", null, null, amount, false, false);
            case "gems": db.Grant(playerId, "gems", amount); return new("Gems", null, null, amount, false, false);
            case "hero": return Hero(db, playerId, Str(e, "heroId"), HeroProgression.ShardsPerUnit);
            case "monthhero": return MonthHero(now) is { } mh ? Hero(db, playerId, mh, OwnedHeroShards) : null;
            case "monthheroshards": return MonthHero(now) is { } ms ? Shards(db, playerId, ms, amount) : null;
            case "heroshards": return Pick(LiveHeroes(), Str(e, "heroId")) is { Length: > 0 } h ? Shards(db, playerId, h, amount) : null;
            case "skill":
                string skill = Str(e, "skillId");
                if (skill.Length == 0) return null;
                bool isNew = !db.OwnsSkill(playerId, skill);
                if (isNew) db.GrantSkill(playerId, skill); else db.GrantSkillShards(playerId, skill, HeroProgression.ShardsPerUnit);
                return isNew ? new("Skill", null, skill, 1, true, false) : new("SkillShards", null, skill, HeroProgression.ShardsPerUnit, false, true);
            case "skillshards":
                string ss = Pick(Skills(), Str(e, "skillId"));
                if (ss.Length == 0) return null;
                db.GrantSkillShards(playerId, ss, amount);
                return new("SkillShards", null, ss, amount, false, false);
            default: return null;   // alliance coins, xp scrolls, upgrade stones, the arena's featured hero: not paid here
        }
    }

    static Result Hero(GameDatabase db, string playerId, string heroId, int ownedShards)
    {
        if (!db.OwnsHero(playerId, heroId)) { db.GrantHero(playerId, heroId); return new("Hero", heroId, null, 1, true, false); }
        db.GrantShards(playerId, heroId, ownedShards);
        return new("HeroShards", heroId, null, ownedShards, false, true);
    }

    static Result Shards(GameDatabase db, string playerId, string heroId, int n) { db.GrantShards(playerId, heroId, n); return new("HeroShards", heroId, null, n, false, false); }
}

/// <summary>
/// The monthly sign-in calendar on the server (Unity PlayerSignIn): day N on the Nth of the player's month, a missed day
/// for coins, each day once. The device sends its offset from UTC, so the day turns at the player's midnight; more
/// than 14 hours either way isn't a real time zone.
/// </summary>
static class SignInRewards
{
    public const string Source = "signin";
    const int LegacyMakeUpCost = 2000;

    public static DateTime LocalNow(int tzMinutes) => EventClock.Now.AddMinutes(Math.Clamp(tzMinutes, -14 * 60, 14 * 60));
    static string Month(DateTime local) => local.ToString("yyyy-MM");

    public static List<int> ClaimedDays(GameDatabase db, string playerId, DateTime local) =>
        db.Claimed(playerId, Source, Month(local) + ":").Select(k => int.TryParse(k[8..], out int d) ? d : 0).Where(d => d > 0).ToList();

    public static (List<Result>? rewards, string? error) Claim(GameDatabase db, string playerId, int day, int tzMinutes)
    {
        var local = LocalNow(tzMinutes);
        var cfg = ServerRewards.Section("signIn");
        var days = cfg is { } c && c.TryGetProperty("dayRewardIds", out var ids) && ids.ValueKind == JsonValueKind.Array
            ? ids.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() ?? "" : "").ToList() : [];
        if (days.Count == 0) return (null, "signin_off");
        if (day < 1 || day > days.Count) return (null, "invalid_day");
        if (day > local.Day) return (null, "not_yet");
        string key = $"{Month(local)}:{day:00}";
        bool makeUp = day < local.Day;
        int cost = cfg is { } m && m.TryGetProperty("makeUpCost", out var mc) && mc.TryGetInt32(out int n) ? Math.Max(0, n) : LegacyMakeUpCost;
        if (makeUp && (db.GetWallet(playerId)?.Coins ?? 0) < cost) return (null, "insufficient_coins");
        if (!db.TryClaim(playerId, Source, key)) return (null, "already_claimed");
        if (makeUp && !db.Spend(playerId, "coins", cost).ok) { db.Unclaim(playerId, Source, key); return (null, "insufficient_coins"); }
        var paid = ServerRewards.Pay(db, playerId, days[day - 1], local);
        return (paid == null ? [] : [paid], null);
    }
}
