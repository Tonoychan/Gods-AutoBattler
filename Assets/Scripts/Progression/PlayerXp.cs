using System;
using UnityEngine;

/// <summary>
/// The account-wide player level (one XP pool for the whole account, like a city-builder's player level).
/// Grows from building upgrades, research, hero star-ups, skill upgrades and every fight (campaign, alliance, Arena, PvP).
/// Shown as a number on the Town HUD; the progress bar is on the Profile screen. All amounts are placeholders.
/// </summary>
public static class PlayerXp
{
    // ---------------------------------------------------------------- placeholder amounts
    public const int FightWin = 40, FightLoss = 15;
    public static int Building(int newLevel) => 60 * newLevel;
    public static int Research(int newLevel) => 40 * newLevel;
    public const int HeroStarUp = 120;
    public static int SkillUpgrade(int newLevel) => 15 * newLevel;

    const string Key = "PlayerXp.Total";
    static int? total;

    /// <summary>Raised after XP is added (with the amount and whether the level went up).</summary>
    public static event Action<int, bool> Changed;

    public static int Total => total ??= PlayerPrefs.GetInt(Key, 0);

    /// <summary>XP needed to go from this level to the next. Placeholder curve.</summary>
    public static int ToNext(int level) => 100 + 60 * (level - 1) + 6 * (level - 1) * (level - 1);

    public static int Level => Split(Total).level;
    /// <summary>XP into the current level, and the XP that level needs.</summary>
    public static (int into, int need) Progress { get { var s = Split(Total); return (s.into, ToNext(s.level)); } }

    static (int level, int into) Split(int xp)
    {
        int level = 1;
        while (level < 999 && xp >= ToNext(level)) { xp -= ToNext(level); level++; }
        return (level, xp);
    }

    public static void Add(int amount)
    {
        if (amount <= 0) return;
        int before = Level;
        total = Total + amount;
        PlayerPrefs.SetInt(Key, total.Value);
        PlayerPrefs.Save();
        Changed?.Invoke(amount, Level > before);
    }

    /// <summary>Gives a fight's XP and returns the result line for it.</summary>
    public static string Fight(bool won)
    {
        int xp = won ? FightWin : FightLoss;
        Add(xp);
        return $"+{xp} Player XP";
    }

    /// <summary>Debug / save reset.</summary>
    public static void Reset() { total = 0; PlayerPrefs.DeleteKey(Key); Changed?.Invoke(0, false); }
}
