/// <summary>
/// What players do, counted in one place (Docs/Events.md F3): every action the server carries out calls <see cref="Report"/>,
/// and events that run take their points from it. No event counts actions on its own.
/// </summary>
static class Activity
{
    public const string
        Build = "build",                // amount = the building's new level (a rebuilt ruin: 1)
        Research = "research",          // amount = the research's tier, 1-5
        Summon = "summon", HeroLevel = "heroLevel", HeroStar = "heroStar", SkillUpgrade = "skillUpgrade",
        BeastKill = "beastKill", PointWin = "pointWin", BuildingWin = "buildingWin", CastleWin = "castleWin", DefenceWin = "defenceWin",
        RallyJoin = "rallyJoin", Help = "help", CoinsSpent = "coinsSpent",
        // the game reports these: they still happen on the device (Docs/ServerAuthority.md)
        CampaignWin = "campaignWin", TrainHours = "trainHours", Pilgrimage = "pilgrimage",
        Collect = "collect", Scout = "scout", ArenaFight = "arenaFight",
        QuestDaily = "questDaily", QuestWeekly = "questWeekly";   // a quest claimed

    /// <summary>What the game may report, and how much of it counts a day.</summary>
    // shortcut: the game's word up to a cap; drop a line here when that action moves to the server
    static readonly Dictionary<string, int> Reported = new() { [CampaignWin] = 60, [TrainHours] = 72, [Pilgrimage] = 12, [Collect] = 50, [Scout] = 50, [ArenaFight] = 20, [QuestDaily] = 8, [QuestWeekly] = 8 };

    public static void Report(GameDatabase db, string playerId, string kind, int amount = 1)
    {
        if (amount <= 0) return;
        try
        {
            PowerSurge.Count(db, playerId, kind, amount, DateTime.UtcNow);
            LiftGovardhan.Count(db, playerId, kind, amount, DateTime.UtcNow);
            DivinePath.Count(db, playerId, kind, amount, DateTime.UtcNow);
            NewPlayer.Count(db, playerId, kind, amount, DateTime.UtcNow);
        }
        catch (Exception e) { Console.Error.WriteLine($"Activity {kind} not counted for {playerId}: {e}"); }   // never break the action it is about
    }

    /// <summary>The game says it happened. Null, or why it is refused.</summary>
    public static string? FromGame(GameDatabase db, string playerId, string kind, int amount)
    {
        if (!Reported.TryGetValue(kind, out int cap)) return "unknown_kind";
        Report(db, playerId, kind, db.AddReportedActivity(playerId, kind, amount, cap, DateTime.UtcNow));
        return null;
    }
}

sealed record ActivityBody(string? kind, int amount);
