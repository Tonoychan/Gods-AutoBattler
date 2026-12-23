using System;
using System.Collections.Generic;

/// <summary>
/// Everything the alliance screens can ask for or do. The game only talks to this interface, so the offline
/// prototype (<see cref="LocalAllianceService"/>, bot members) can later be swapped for a Unity Gaming Services one
/// without touching the UI. Actions return an error message, or null on success.
/// </summary>
public interface IAllianceService
{
    /// <summary>Raised after anything changes (joins, helps, chat, bot activity).</summary>
    event Action Changed;

    /// <summary>The player's alliance, or null.</summary>
    AllianceInfo Mine { get; }
    string PlayerId { get; }
    /// <summary>Alliances the player can browse when not in one.</summary>
    IReadOnlyList<AllianceInfo> Browse();
    /// <summary>Seconds until the player may join again after leaving (0 = free to join).</summary>
    double JoinCooldown { get; }
    /// <summary>The alliance id the player applied to and is waiting on, or null.</summary>
    string PendingApplication { get; }

    string Join(string allianceId);
    string Create(string name, string tag, int emblem, int color, string notice, bool approval, int minPower);
    string Leave();

    // ---- leader and officer tools
    AllianceRank MyRank { get; }
    /// <summary>Officers may change the notice only; the leader everything.</summary>
    string UpdateSettings(string notice, int emblem, int color, bool approval, int minPower);
    string Accept(string applicantId);
    string Reject(string applicantId);
    string Promote(string memberId);
    string Demote(string memberId);
    string Kick(string memberId);

    // ---- help
    /// <summary>Asks the alliance to help with every running build and research that has no request yet.
    /// Returns how many requests were posted.</summary>
    int AskForHelp();
    /// <summary>True when this build ("build", building id) or research ("research", research id) is running and the
    /// player is in an alliance that hasn't been asked about it yet.</summary>
    bool CanAskForHelp(string kind, string target);
    /// <summary>Asks the alliance to help with one running build or research. False when <see cref="CanAskForHelp"/> isn't.</summary>
    bool AskForHelp(string kind, string target);
    string Help(string requestId);
    int HelpAll();
    int HelpsLeftToday { get; }

    void SendChat(string text);

    /// <summary>The player's alliance coins (spent in the alliance shop).</summary>
    int Coins { get; }
    bool CheckedInToday { get; }
    string CheckIn();

    // ---- shard requests and donations
    /// <summary>Seconds until the player may post another shard request (0 = now).</summary>
    double ShardRequestCooldown { get; }
    string RequestShards(string item, bool skill);
    string Donate(string requestId);
    /// <summary>Seconds until the player may donate another shard (0 = now): one every <see cref="Alliance.DonateHours"/>.</summary>
    double DonateCooldown { get; }

    // ---- alliance shop
    IReadOnlyList<AllianceShopItem> Shop();
    string Buy(string itemId);

    // ---- lend and borrow heroes
    string LentHero { get; }
    int LentUsesToday { get; }
    string Lend(string hero);
    /// <summary>Heroes allies offer to lend: (member, hero, level, rarity).</summary>
    IReadOnlyList<LoanOffer> LoanOffers();
    string Borrow(string memberId);
    int BorrowsLeftToday { get; }
    /// <summary>The hero borrowed for the next campaign battle (null if none); taking it uses it up.</summary>
    LoanOffer TakeBorrowed();
    LoanOffer Borrowed { get; }

    /// <summary>Why the player can't go on with "quests", "boss", "expedition" or "war" here (they began it with another
    /// alliance, and it stays there until it ends), or null.</summary>
    string TiedElsewhere(string activity);

    // ---- alliance boss
    int BossAttacksLeft { get; }
    /// <summary>Sets up the boss battle in <see cref="CustomBattle"/>; the caller loads the battle scene.</summary>
    string StartBossAttack();

    // ---- quests, expedition, research, gifts
    /// <summary>The player won a campaign battle (counts toward the alliance quests).</summary>
    void ReportCampaignWin();
    string ClaimQuest(int index);
    bool QuestClaimed(int index);
    bool ExpeditionFoughtToday { get; }
    string StartExpedition();
    string FundResearch(string id, int coins);
    /// <summary>Coins the player may still give to research today.</summary>
    int ResearchLeftToday { get; }
    IReadOnlyList<AllianceGift> Gifts { get; }
    string OpenGift(string giftId, out RewardItem reward);
    /// <summary>The same without blocking (online it waits for the server in the background).</summary>
    System.Threading.Tasks.Task<(string error, RewardItem reward)> OpenGiftAsync(string giftId);

    // ---- async PvP: defence team, wars, rankings (temples are the World Map's Neutral-Buildings)
    IReadOnlyList<DefenceUnit> Defence { get; }
    /// <summary>Saves the current Lineup as the defence other alliances fight.</summary>
    string SaveDefence();
    int WarAttacksLeft { get; }
    string StartWarAttack(string defenderId);
    IEnumerable<AllianceInfo> AllAlliances();

    /// <summary>Called every frame by the Town: runs time-based work (bots, accepted applications).</summary>
    void Tick();
}

/// <summary>An item in the alliance shop today.</summary>
[Serializable]
public class AllianceShopItem
{
    public string id;
    public string name, note;
    public string kind;             // "heroShards", "skillShards", "coins"
    public string item;             // a hero or skill name for a chosen item, "" for random
    public int amount, price, stock, bought, unlockLevel;
}

/// <summary>A hero an ally offers to lend for one battle.</summary>
[Serializable]
public class LoanOffer
{
    public string memberId, memberName, hero;
    public int level, rarity;
}

/// <summary>A gift chest to open: from an ally's big moment, or an alliance reward.</summary>
[Serializable]
public class AllianceGift
{
    public string id, from, reason;
    public long time;
}

/// <summary>The one alliance service the game uses, and the alliance rules.</summary>
public static class Alliance
{
    /// <summary>The server said no to an alliance action sent in the background (the sentence to show).</summary>
    public static event Action<string> Refused;
    public static void RaiseRefused(string why) => Refused?.Invoke(why);

    static IAllianceService service;
    public static IAllianceService Service => service ??= new OnlineAllianceService();

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => service = null;   // the editor keeps statics between Plays (domain reload is off)

    /// <summary>Debug: forget every alliance and start the service fresh.</summary>
    public static void Reset()
    {
        LocalAllianceService.ResetAll();
        service = null;
    }

    public const int CreateCost = 1000;
    public const int CoinsPerHelp = 10, PointsPerHelp = 10;
    public const int CheckInCoins = 50, CheckInPoints = 50;
    public const double LeaveCooldownHours = 1;

    // ---- levels and perks
    // every feature opens at alliance level 1 (user 2026-12-18; was boss 2, expedition 3, research 4, wars 5, temples 6)
    public const int BossLevel = 1, ExpeditionLevel = 1, ResearchLevel = 1, WarLevel = 1, TempleLevel = 1;
    public static int MaxMembers(int level) => Math.Min(30, 18 + level * 2);
    public static int HelpsPerDay(int level) => 20 + 2 * Math.Max(0, level - 6);
    public static int ShopSlots(int level) => level >= TempleLevel ? 8 : level >= ExpeditionLevel ? 6 : 4;
    /// <summary>What each alliance level brings, for the settings screen.</summary>
    public static readonly (int level, string text)[] Perks =
    {
        (1, "20 members, help requests, shop (4 items)"),
        (BossLevel, "Alliance boss"),
        (ExpeditionLevel, "Expedition, shop (6 items)"),
        (ResearchLevel, "Alliance research"),
        (WarLevel, "Alliance wars"),
        (TempleLevel, "Temples, shop (8 items)"),
        (7, "Every level: +2 members, +2 helps a day"),
    };

    /// <summary>How many helps a request can take: 4 + the Alliance Tower level (5 at I, 15 at XI).</summary>
    public static int MaxHelps(int towerLevel) => 4 + towerLevel;
    /// <summary>Seconds each help cuts: the Alliance Tower's minutes per ally.</summary>
    public static int HelpSeconds(int towerLevel) => 60 * Buildings.HelpMinutes(towerLevel);

    // ---- shards
    public const double ShardRequestHours = 8;
    /// <summary>One shard donation every 8 hours (3 a day).</summary>
    public const double DonateHours = 8;
    public const int ShardRequestSize = 10, CoinsPerDonation = 15, PointsPerDonation = 20;

    // ---- lending
    public const int LendCoins = 10, LendUsesPerDay = 5, BorrowsPerDay = 2;

    // ---- boss
    public const int BossAttacksPerDay = 3, BossRounds = 12;
    public static readonly string[] BossNames = { "Rakshasa", "Naga", "Cyclops", "Minotaur", "Draugr", "Troll", "Ammit", "Scorpion Man", "Oni" };
    /// <summary>Each boss's art (GameCatalog.beasts), in step with BossNames.</summary>
    public static readonly string[] BossLooks = { "Rakshasa", "Naga", "Cyclops", "Minotaur", "Draugr", "Troll", "Ammit", "ScorpionMan", "Oni" };
    public static long BossHp(int tier) => (long)(60000 * Math.Pow(1.6, tier - 1));
    public static int BossLevelFor(int tier) => Math.Min(60, 10 + tier * 6);
    public static int BossCoins(long damage) => (int)Math.Min(300, 20 + damage / 10);
    public const int BossDefeatCoins = 500;

    // ---- quests
    public const int QuestCoins = 200, QuestPoints = 100;

    // ---- expedition
    public const int ExpeditionStages = 10, ExpeditionWinsPerStage = 10;

    // ---- research
    public static readonly (string id, string name, string text, ResearchStat stat, float perLevel, int maxLevel)[] Researches =
    {
        ("might", "United Might", "ATK of every hero", ResearchStat.Attack, 1f, 5),
        ("vitality", "United Vitality", "HP of every hero", ResearchStat.HP, 1f, 5),
        ("guard", "United Guard", "DEF of every hero", ResearchStat.Defense, 1f, 5),
        ("swift", "Swift Hands", "building time (less)", ResearchStat.All, 3f, 5),
        ("veins", "Golden Veins", "Coin Mine output", ResearchStat.All, 4f, 5),
    };
    /// <summary>Paid with coins; some of them give one alliance coin back (numbers: admin, Game rules; the server follows the same).</summary>
    public static int ResearchCost(int toLevel) => BlueprintLiveOps.ResearchCoinsPerLevel * toLevel;
    public static int ResearchCoinsPerAllianceCoin => BlueprintLiveOps.ResearchCoinsPerAllianceCoin;
    /// <summary>int.MaxValue = no limit.</summary>
    public static int ResearchPerDay => BlueprintLiveOps.ResearchPerDay;

    // ---- wars
    public const int WarAttacks = 2;
    public const double WarPrepHours = 20, WarBattleHours = 24;
    public const int WarWinCoins = 600, WarLossCoins = 150;
}
