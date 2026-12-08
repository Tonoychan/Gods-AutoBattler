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

    /// <summary>Asks the alliance to help with every running build and research that has no request yet.
    /// Returns how many requests were posted.</summary>
    int AskForHelp();
    string Help(string requestId);
    int HelpAll();
    int HelpsLeftToday { get; }

    void SendChat(string text);

    /// <summary>The player's alliance coins (spent in the alliance shop, later).</summary>
    int Coins { get; }
    bool CheckedInToday { get; }
    string CheckIn();

    /// <summary>Called every frame by the Town: runs time-based work (bots, accepted applications).</summary>
    void Tick();
}

/// <summary>The one alliance service the game uses.</summary>
public static class Alliance
{
    static IAllianceService service;
    public static IAllianceService Service => service ??= new LocalAllianceService();

    /// <summary>Debug: forget every alliance and start the service fresh.</summary>
    public static void Reset()
    {
        LocalAllianceService.ResetAll();
        service = null;
    }

    public const int CreateCost = 1000;
    public const int MaxHelpsPerDay = 20;
    public const int CoinsPerHelp = 10, PointsPerHelp = 10;
    public const int CheckInCoins = 50, CheckInPoints = 50;
    public const double LeaveCooldownHours = 1;

    /// <summary>How many helps a request can take: 4 + the Alliance Tower level (5 at I, 15 at XI).</summary>
    public static int MaxHelps(int towerLevel) => 4 + towerLevel;
    /// <summary>Seconds each help cuts: the Alliance Tower's minutes per ally.</summary>
    public static int HelpSeconds(int towerLevel) => 60 * Buildings.HelpMinutes(towerLevel);
}
