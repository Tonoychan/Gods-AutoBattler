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
        RallyJoin = "rallyJoin", RallyWin = "rallyWin", Help = "help", CoinsSpent = "coinsSpent",
        // counted where the server carries them out (campaign fights, Arena, /town/collect, Gurukul, Tirtha); Scout: the device's
        CampaignWin = "campaignWin", TrainHours = "trainHours", Pilgrimage = "pilgrimage",
        Collect = "collect", Scout = "scout", ArenaFight = "arenaFight",
        QuestDaily = "questDaily", QuestWeekly = "questWeekly";   // a quest claimed (QuestRewards reports it)

    /// <summary>What the game may report, and how much of it counts a day. Only scouting: the Hamsa flies on the device (the
    /// server sees castle scouts only). Everything else is counted by the server where it carries it out, so a changed game
    /// can't fill quests or events with it (older games still send those: refused).</summary>
    // shortcut: the game's word up to a cap; drop it when scouting moves to the server
    static readonly Dictionary<string, int> Reported = new() { [Scout] = 50 };

    /// <summary>target, strength: who was beaten in a map fight, and their power as a share of the player's.
    /// Returns the Battle Honors points it gave.</summary>
    public static int Report(GameDatabase db, string playerId, string kind, int amount = 1, string target = "", float strength = 1f)
    {
        if (amount <= 0) return 0;
        try
        {
            bool world = kind is BeastKill or PointWin or BuildingWin or CastleWin or DefenceWin or RallyJoin or RallyWin or Scout;
            db.Track(playerId, world ? Analytics.World : Analytics.Activity, world ? "world" : "activity", target.Length > 0 ? $"{kind}:{amount}:{target}" : $"{kind}:{amount}");
            QuestRewards.FromActivity(db, playerId, kind, amount);
            bool Open(string type) => EventLevels.Open(db, playerId, type);
            if (Open(PowerSurge.Type)) PowerSurge.Count(db, playerId, kind, amount, EventClock.Now);
            if (Open(LiftGovardhan.Type)) LiftGovardhan.Count(db, playerId, kind, amount, EventClock.Now);
            if (Open(DivinePath.Type)) DivinePath.Count(db, playerId, kind, amount, EventClock.Now);
            NewPlayer.Count(db, playerId, kind, amount, EventClock.Now);
            MainQuest.Count(db, playerId, kind, amount, EventClock.Now);
            if (Open(AllianceDuel.Type)) AllianceDuel.Count(db, playerId, kind, amount, EventClock.Now);
            if (Open(MokshaPatam.Type)) MokshaPatam.Count(db, playerId, kind, amount, EventClock.Now);
            return Open(BattleHonors.Type) ? BattleHonors.Count(db, playerId, kind, target, strength, EventClock.Now) : 0;
        }
        catch (Exception e) { Console.Error.WriteLine($"Activity {kind} not counted for {playerId}: {e}"); return 0; }   // never break the action it is about
    }

    /// <summary>A map fight won: its report says what it gave in Battle Honors.</summary>
    public static void ReportWin(GameDatabase db, string playerId, string kind, List<string> lines, string target, float strength = 1f)
    {
        int points = Report(db, playerId, kind, 1, target, strength);
        if (points > 0) lines.Add($"+{points} Battle Honors points");
    }

    /// <summary>The game says it happened. Null, or why it is refused.</summary>
    public static string? FromGame(GameDatabase db, string playerId, string kind, int amount)
    {
        if (!Reported.TryGetValue(kind, out int cap)) return "unknown_kind";
        Report(db, playerId, kind, db.AddReportedActivity(playerId, kind, amount, cap, EventClock.Now));
        return null;
    }
}

sealed record ActivityBody(string? kind, int amount);
