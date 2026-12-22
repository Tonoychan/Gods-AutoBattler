using System;
using UnityEngine;

/// <summary>
/// The date the game goes by: what starts over each day, week or month (quests, sign-in, deals, Arena, PvP, Market, pilgrimages, alliance).
/// The real one, or as many days ahead as the server's event clock is (debug menu: +1 DAY; only a development server ever moves it).
/// Timers (building, training, marches) stay on the real time, as the server's do.
/// </summary>
public static class GameClock
{
    const string Key = "debug.daysAhead";   // kept, so the first screens after a start don't show the real day
    static int? days;

    public static int DaysAhead
    {
        get => days ??= PlayerPrefs.GetInt(Key, 0);
        set
        {
            int had = DaysAhead;
            if (had == value) return;
            days = value;
            PlayerPrefs.SetInt(Key, value);
            PlayerQuests.ClockMoved(value < had);
        }
    }

    public static DateTime Now => DateTime.Now.AddDays(DaysAhead);
    public static DateTime UtcNow => DateTime.UtcNow.AddDays(DaysAhead);
}
