using System.Text.Json;
using Result = GachaService.GachaResultWire;

/// <summary>
/// Daily, weekly and story quests on the server (Docs/ServerRewards.md step 4; Unity Quests / PlayerQuests). The server
/// counts what it saw the player do (<see cref="Count"/>, from Activity and the fights), per period: the day and the week
/// (from Monday) at the player's midnight, by the offset their device last told. A finished quest is claimed once for
/// its activity points (story: its coins, once the level is cleared); a chest opens once its tab's points reach it and
/// pays its blueprint rewards. The lists, points and chests come from the blueprint (questCatalog, dailyQuestIds,
/// weeklyQuestIds, dailyChests, weeklyChests). The reply's state has Unity PlayerQuests' shape.
/// </summary>
sealed class QuestRewards(GameDatabase db, CampaignFights campaign, GachaService gacha)
{
    public const string Source = "quest";
    // the kinds Unity Quests reports
    public const string Win = "win", Battle = "battle", Summon = "summon", HeroLevel = "heroLevel", Mine = "mine", Upgrade = "upgrade",
                        Research = "research", Help = "help", Spend = "spend", Train = "train", Bless = "bless", Pilgrim = "pilgrim",
                        // the daily routine (RetentionPlan step 7): the idle chest, Arena fights, World Map wins
                        Idle = "idle", Arena = "arena", Map = "map";

    sealed record Quest(string id, string kind, int goal, int points);
    sealed record Chest(int points, List<string> rewards);

    static List<Quest> List(bool daily)
    {
        if (Blueprint.Root is not { } root || !root.TryGetProperty("questCatalog", out var cat) || cat.ValueKind != JsonValueKind.Array
            || !root.TryGetProperty(daily ? "dailyQuestIds" : "weeklyQuestIds", out var ids) || ids.ValueKind != JsonValueKind.Array) return [];
        var byId = cat.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object && Str(e, "id").Length > 0).GroupBy(e => Str(e, "id")).ToDictionary(g => g.Key, g => g.First());
        return ids.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() ?? "" : "").Where(byId.ContainsKey)
            .Select(id => new Quest(id, Str(byId[id], "kind"), Math.Max(1, Int(byId[id], "goal")), Math.Max(1, Int(byId[id], "points")))).ToList();
    }

    static List<Chest> Chests(bool daily) =>
        Blueprint.Root is { } root && root.TryGetProperty(daily ? "dailyChests" : "weeklyChests", out var arr) && arr.ValueKind == JsonValueKind.Array
            ? arr.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).Select(e => new Chest(Math.Max(1, Int(e, "pointsRequired")),
                e.TryGetProperty("rewardIds", out var r) && r.ValueKind == JsonValueKind.Array ? r.EnumerateArray().Select(x => x.GetString() ?? "").Where(s => s.Length > 0).ToList() : [])).ToList()
            : [];

    static string Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : "";
    static int Int(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : 0;

    /// <summary>Unity Quests.StoryCoins.</summary>
    public static int StoryCoins(int level) => 200 + 50 * level;

    static DateTime WeekStart(DateTime local) => local.Date.AddDays(-(((int)local.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7));
    static string Period(bool daily, DateTime local) => daily ? "d" + local.ToString("yyyyMMdd") : "w" + WeekStart(local).ToString("yyyyMMdd");
    static DateTime NextReset(bool daily, DateTime local) => daily ? local.Date.AddDays(1) : WeekStart(local).AddDays(7);

    /// <summary>The player did something a quest may count (n = how many / how much). Never breaks the action.</summary>
    public static void Count(GameDatabase db, string playerId, string kind, int n = 1)
    {
        if (n <= 0 || string.IsNullOrEmpty(playerId)) return;
        try
        {
            var local = SignInRewards.LocalNow(db.QuestTz(playerId));
            db.AddQuestCount(playerId, Period(true, local), kind, n);
            db.AddQuestCount(playerId, Period(false, local), kind, n);
        }
        catch (Exception e) { Console.Error.WriteLine($"Quest {kind} not counted for {playerId}: {e.Message}"); }
    }

    /// <summary>The quest kind an Activity counts as, and how much.</summary>
    public static void FromActivity(GameDatabase db, string playerId, string kind, int amount)
    {
        switch (kind)
        {
            case Activity.Summon: Count(db, playerId, Summon, amount); break;
            case Activity.HeroLevel: Count(db, playerId, HeroLevel, amount); break;
            case Activity.Build: Count(db, playerId, Upgrade); break;          // its amount is the new level
            case Activity.Research: Count(db, playerId, Research); break;      // its amount is the tier
            case Activity.Help: Count(db, playerId, Help, amount); break;
            case Activity.CoinsSpent: Count(db, playerId, Spend, amount); break;
            case Activity.ArenaFight: Count(db, playerId, Arena, amount); break;
            case Activity.BeastKill or Activity.PointWin or Activity.BuildingWin or Activity.CastleWin: Count(db, playerId, Map, amount); break;
        }
    }

    /// <summary>A fight the player fought on the server (campaign, Arena, PvP, Tower, event fights).</summary>
    public static void Fought(GameDatabase db, string playerId, bool won)
    {
        Count(db, playerId, Battle);
        if (won) Count(db, playerId, Win);
    }

    // ---- state and claims

    sealed record TabState(long resetsAt, List<object> progress, List<string> claimed, List<int> chests);

    public object State(string playerId, int tzMinutes)
    {
        tzMinutes = Math.Clamp(tzMinutes, -14 * 60, 14 * 60);
        db.SetQuestTz(playerId, tzMinutes);
        var local = SignInRewards.LocalNow(tzMinutes);
        db.DropOldQuestCounts(playerId, Period(true, local.AddDays(-2)), Period(false, local.AddDays(-7)));   // a day either way: a changed time zone keeps its counts
        return new { daily = Tab(playerId, true, local), weekly = Tab(playerId, false, local), story = new TabState(0, [], StoryClaimed(playerId), []) };
    }

    TabState Tab(string playerId, bool daily, DateTime local)
    {
        string period = Period(daily, local);
        var keys = db.Claimed(playerId, Source, period + ":").Select(k => k[(period.Length + 1)..]).ToList();
        return new TabState(NextReset(daily, local).Ticks,
            db.QuestCounts(playerId, period).Select(c => (object)new { id = c.kind, count = c.count }).ToList(),
            keys.Where(k => !k.StartsWith("chest#")).ToList(),
            keys.Where(k => k.StartsWith("chest#")).Select(k => int.TryParse(k[6..], out int i) ? i : -1).Where(i => i >= 0).ToList());
    }

    List<string> StoryClaimed(string playerId) => db.Claimed(playerId, Source, "story:").Select(k => k[6..]).ToList();

    static string? TabName(string tab, out bool daily)
    {
        daily = tab == "daily";
        return tab is "daily" or "weekly" or "story" ? null : "invalid_tab";
    }

    /// <summary>Claims a finished quest: daily / weekly its points (Divine Path counts the claim), story its coins.</summary>
    public (List<Result>? rewards, string? error) Claim(string playerId, string tab, string questId, int tzMinutes)
    {
        if (TabName(tab, out bool daily) is { } bad) return (null, bad);
        if (tab == "story")
        {
            int highest = db.GetProgress(playerId)?.HighestCleared ?? -1;
            int level = -1;
            for (int i = 0; i <= highest && campaign.LevelId(i) is { } id; i++)
                if ("s_" + id == questId) { level = i; break; }
            if (level < 0) return (null, campaign.LevelId(0) == null ? "quests_off" : "not_done");
            if (!db.TryClaim(playerId, Source, "story:" + questId)) return (null, "already_claimed");
            db.Track(playerId, Analytics.Achievements, "achievement", $"story:{questId}");
            int coins = StoryCoins(level);
            db.Grant(playerId, "coins", coins);
            return ([new("Coins", null, null, coins, false, false)], null);
        }
        var quest = List(daily).FirstOrDefault(q => q.id == questId);
        if (quest == null) return (null, "invalid_quest");
        var local = SignInRewards.LocalNow(Math.Clamp(tzMinutes, -14 * 60, 14 * 60));
        string period = Period(daily, local);
        if (db.QuestCounts(playerId, period).FirstOrDefault(c => c.kind == quest.kind).count < quest.goal) return (null, "not_done");
        if (!db.TryClaim(playerId, Source, $"{period}:{questId}")) return (null, "already_claimed");
        db.Track(playerId, Analytics.Achievements, "achievement", $"{(daily ? "daily" : "weekly")}:{questId}");
        Activity.Report(db, playerId, daily ? Activity.QuestDaily : Activity.QuestWeekly);
        return ([], null);
    }

    /// <summary>Opens a chest the tab's claimed points have reached and pays its rewards.</summary>
    public (List<Result>? rewards, string? error) OpenChest(string playerId, string tab, int index, int tzMinutes)
    {
        if (TabName(tab, out bool daily) != null || tab == "story") return (null, "invalid_tab");
        var chests = Chests(daily);
        if (index < 0 || index >= chests.Count) return (null, "invalid_chest");
        var local = SignInRewards.LocalNow(Math.Clamp(tzMinutes, -14 * 60, 14 * 60));
        string period = Period(daily, local);
        var claimed = db.Claimed(playerId, Source, period + ":").Select(k => k[(period.Length + 1)..]).ToHashSet();
        int points = List(daily).Where(q => claimed.Contains(q.id)).Sum(q => q.points);
        if (points < chests[index].points) return (null, "not_enough_points");
        if (!db.TryClaim(playerId, Source, $"{period}:chest#{index}")) return (null, "already_claimed");
        var paid = new List<Result>();
        foreach (var id in chests[index].rewards)
            if (ServerRewards.SummonPulls(id) is > 0 and var pulls) paid.AddRange(gacha.FreePulls(playerId, pulls));   // a free 10-summon: each pull
            else if (ServerRewards.Pay(db, playerId, id, local) is { } r) paid.Add(r);
        return (paid, null);
    }
}

sealed record QuestClaimBody(string? tab, string? id, int index, int tzMinutes);
