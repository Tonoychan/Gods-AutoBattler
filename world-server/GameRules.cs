/// <summary>The admin page's Live ops > Game rules (blueprint "gameRules"): switches and numbers of single features. What is missing is as built in; the page shows the same numbers.</summary>
static class GameRules
{
    static float N(float builtIn, string feature, string name) => Blueprint.Number(builtIn, "gameRules", feature, name);
    static bool On(string feature, string name) => Blueprint.On(true, "gameRules", feature, name);

    /// <summary>Won raids a day on Coin, Food, Wood and Stone Points together; 0 = no limit.</summary>
    public static int DepotRaidsPerDay => On("depots", "limitOn") ? (int)N(9, "depots", "raidsPerDay") : 0;

    /// <summary>Off: no new ones set off; those on their way still get home.</summary>
    public static bool Caravans => On("caravans", "live");
    public static float CaravanShare => N(30, "caravans", "loadPercent") / 100f;
    public static float CaravanMinMinutes => N(5, "caravans", "minMinutes");
    public static float CaravanMaxMinutes => Math.Max(CaravanMinMinutes, N(15, "caravans", "maxMinutes"));
    public static int CaravanHonor => (int)N(5, "caravans", "honorUnguarded");
    public static int CaravanGuardHonor => (int)N(10, "caravans", "honorGuarded");
    /// <summary>Bots only ever do this in Development.</summary>
    public static bool CaravanBots => On("caravans", "bots");
    public static int BotCaravans => (int)N(4, "caravans", "botCaravans");
    public static float BotRaidOdds => N(35, "caravans", "botRaidPercent") / 100f;

    /// <summary>Coins a player may give to alliance research in a day; int.MaxValue = no limit.</summary>
    public static int ResearchPerDay => On("allianceResearch", "limitOn") ? (int)N(20000, "allianceResearch", "coinsPerDay") : int.MaxValue;
    public static int ResearchCostPerLevel => (int)N(20000, "allianceResearch", "coinsPerLevel");
    public static int ResearchCoinsPerAllianceCoin => (int)N(100, "allianceResearch", "coinsPerAllianceCoin");

    /// <summary>The mock store and deals (a purchase is a grant with reason "mock_purchase:..."): on for testers, off before the public launch (Docs/ServerRewards.md).</summary>
    public static bool MockPurchases => On("purchases", "mock");

    /// <summary>XP each hero gets for a campaign win, any stage (a loss gives half); 0 = built in.</summary>
    public static int CampaignWinXp => (int)N(60, "campaign", "winXp");

    /// <summary>Gems to finish a whole Next goal at once (less when part of it is done); 0 = built in.</summary>
    public static int MainGoalSkipGems => (int)N(50, "mainQuest", "skipGems");

    /// <summary>Store > Free: watch a rewarded ad for coins, gems or hero shards, a few times a day each.</summary>
    public static bool RewardedAds => On("ads", "rewarded");
    /// <summary>A rewarded-ad offer's (amount, views a day): coins, gems or shards.</summary>
    public static (int amount, int perDay) AdOffer(string id) => id switch
    {
        "coins" => ((int)N(1000, "ads", "coins"), (int)N(5, "ads", "coinsPerDay")),
        "gems" => ((int)N(10, "ads", "gems"), (int)N(3, "ads", "gemsPerDay")),
        "shards" => ((int)N(3, "ads", "shards"), (int)N(3, "ads", "shardsPerDay")),
        _ => (0, 0),
    };

    /// <summary>The server event log by category (Analytics.cs): all on unless switched off in the admin tool.</summary>
    public static bool Track(string category) => On("analytics", "on") && On("analytics", category);
}
