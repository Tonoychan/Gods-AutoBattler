using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>What a sign-in day gives. Random shards (hero == null / skill == null) are picked when claimed.</summary>
public struct SignInReward
{
    public RewardKind kind;
    public int amount;
    public HeroDefinition hero;
}

/// <summary>
/// The monthly Daily Sign-in calendar (Design board "Calendar"): up to 31 slots aligned to real dates 1–31.
/// Day N is claimable on the Nth when the month has that many days (e.g. Feb 30–31 stay future). Make-up costs coins.
/// The last day is the month's hero (or shards if owned). Server blueprint sets how many days and each reward.
/// </summary>
public static class SignIn
{
    public const int MaxDays = 31;

    /// <summary>Slots in this calendar. Blueprint length when loaded (1–31), otherwise 31.</summary>
    public static int Days => BlueprintSignIn.ConfiguredDayCount > 0 ? BlueprintSignIn.ConfiguredDayCount : MaxDays;
    internal const int LegacyMakeUpCost = 2000;
    internal const int LegacyOwnedHeroShards = PlayerInventory.LegacyShardsPerUnit;

    public static int MakeUpCost => BlueprintSignIn.HasConfig ? BlueprintSignIn.MakeUpCost : LegacyMakeUpCost;

    /// <summary>Shards instead of the month hero when already owned (one combine's worth).</summary>
    public static int OwnedHeroShards => BlueprintSignIn.HasConfig ? BlueprintSignIn.OwnedHeroShards : LegacyOwnedHeroShards;

    /// <summary>The hero on offer this month (server calendar or legacy rotation).</summary>
    public static HeroDefinition MonthHero(DateTime when) => BlueprintSignIn.MonthHero(when);

    internal static HeroDefinition LegacyMonthHero(DateTime when)
    {
        var heroes = GameCatalog.Instance.heroes.Where(h => h != null).OrderBy(h => h.name, StringComparer.Ordinal).ToList();
        if (heroes.Count == 0) return null;
        int start = Mathf.Max(0, heroes.FindIndex(h => h.name == "Parvati"));
        int months = (when.Year - 2026) * 12 + (when.Month - 12);
        int i = ((start + months) % heroes.Count + heroes.Count) % heroes.Count;
        return heroes[i];
    }

    /// <summary>True for weekly milestones and the final day (7, 14, 21, 28, 31): gold border in UI.</summary>
    public static bool IsBig(int day) => day % 7 == 0 || day == Days;

    /// <summary>Day 1..31 legacy reward pattern when no server calendar is loaded.</summary>
    public static RewardItem Preview(int day, DateTime when) =>
        BlueprintSignIn.HasConfig ? BlueprintSignIn.Preview(day, when) : LegacyPreview(day, when);

    internal static SignInReward Reward(int day, DateTime when)
    {
        if (day == Days)
            return new SignInReward { kind = RewardKind.Hero, amount = 1, hero = LegacyMonthHero(when) };
        if (day == 30)
            return new SignInReward { kind = RewardKind.SkillShards, amount = 5 };
        if (day == 29)
            return new SignInReward { kind = RewardKind.Coins, amount = 5000 };

        int week = (day - 1) / 7, k = (day - 1) % 7;
        int Coins(int n) => Mathf.RoundToInt(n * (1f + 0.5f * week));
        switch (k)
        {
            case 0: return new SignInReward { kind = RewardKind.Coins, amount = Coins(1000) };
            case 1: return new SignInReward { kind = RewardKind.SkillShards, amount = 2 };
            case 2: return new SignInReward { kind = RewardKind.Coins, amount = Coins(2000) };
            case 3: return new SignInReward { kind = RewardKind.HeroShards, amount = 3 };
            case 4: return new SignInReward { kind = RewardKind.Coins, amount = Coins(3000) };
            case 5: return new SignInReward { kind = RewardKind.SkillShards, amount = 3 };
        }
        // the big days
        switch (week)
        {
            case 0: return new SignInReward { kind = RewardKind.HeroShards, amount = 5 };
            case 1: return new SignInReward { kind = RewardKind.HeroShards, amount = 10, hero = LegacyMonthHero(when) };
            case 2: return new SignInReward { kind = RewardKind.SkillShards, amount = 10 };
            default: return new SignInReward { kind = RewardKind.HeroShards, amount = 5 };
        }
    }

    internal static RewardItem LegacyPreview(int day, DateTime when)
    {
        var r = Reward(day, when);
        return r.kind switch
        {
            RewardKind.Coins => RewardItem.Coins(r.amount),
            RewardKind.HeroShards => RewardItem.HeroShards(r.hero, r.amount),
            RewardKind.SkillShards => RewardItem.SkillShards(null, r.amount),
            // an owned hero is paid in their shards instead
            _ when r.hero != null && PlayerInventory.Current.OwnsHero(r.hero.name) => RewardItem.HeroShards(r.hero, OwnedHeroShards),
            _ => RewardItem.NewHero(r.hero),
        };
    }
}

/// <summary>The player's sign-ins this month (PlayerPrefs "player.signin"); starts over each calendar month.</summary>
[Serializable]
public class PlayerSignIn
{
    const string Key = "player.signin";

    public string month = "";
    public List<int> claimed = new List<int>();

    static PlayerSignIn current;
    public static PlayerSignIn Current { get { current ??= Load(); current.Roll(); return current; } }
    public static event Action Changed;

    public enum DayState { Future, Today, Missed, Claimed }

    public static DateTime Now => DateTime.Now;
    static string MonthKey(DateTime d) => d.ToString("yyyy-MM");

    /// <summary>Today's calendar date (day of month). Slots 29–31 only become Today in months that long.</summary>
    public static int Today => Now.Day;

    public DayState State(int day) =>
        claimed.Contains(day) ? DayState.Claimed
        : day == Today ? DayState.Today
        : day < Today ? DayState.Missed : DayState.Future;

    public int ClaimedCount
    {
        get
        {
            int n = 0;
            int days = SignIn.Days;
            for (int i = 0; i < claimed.Count; i++)
                if (claimed[i] >= 1 && claimed[i] <= days) n++;
            return n;
        }
    }
    public bool CanClaimToday => Today <= SignIn.Days && State(Today) == DayState.Today;

    /// <summary>When the next day opens (midnight), or next month after the last calendar day is past.</summary>
    public static DateTime NextDayAt => Today >= SignIn.Days ? new DateTime(Now.Year, Now.Month, 1).AddMonths(1) : Now.Date.AddDays(1);

    /// <summary>Claims today's reward, or buys back a missed day for coins. Null if it can't be claimed (or the
    /// coins are short: <paramref name="shortOfCoins"/>).</summary>
    public List<RewardItem> Claim(int day, out bool shortOfCoins)
    {
        shortOfCoins = false;
        if (day < 1 || day > SignIn.Days) return null;
        var state = State(day);
        if (state != DayState.Today && state != DayState.Missed) return null;
        var inv = PlayerInventory.Current;
        if (state == DayState.Missed && !inv.SpendCoins(SignIn.MakeUpCost)) { shortOfCoins = true; return null; }

        if (BlueprintSignIn.HasConfig)
        {
            var fromServer = BlueprintSignIn.Grant(day, Now);
            if (fromServer == null || fromServer.Count == 0) return null;
            claimed.Add(day);
            Save();
            return fromServer;
        }

        var r = SignIn.Reward(day, Now);
        var cat = GameCatalog.Instance;
        var got = new List<RewardItem>();
        switch (r.kind)
        {
            case RewardKind.Coins:
                inv.AddCoins(r.amount);
                got.Add(RewardItem.Coins(r.amount));
                break;
            case RewardKind.HeroShards:
            {
                var h = r.hero != null ? r.hero : cat.heroes.Where(x => x != null).OrderBy(_ => UnityEngine.Random.value).First();
                inv.AddHeroShards(h.name, r.amount);
                got.Add(RewardItem.HeroShards(h, r.amount));
                break;
            }
            case RewardKind.SkillShards:
            {
                var s = cat.equipSkills.Where(x => x != null).OrderBy(_ => UnityEngine.Random.value).First();
                inv.AddSkillShards(s.name, r.amount);
                got.Add(RewardItem.SkillShards(s, r.amount));
                break;
            }
            case RewardKind.Hero when r.hero != null:
                if (inv.GrantHero(r.hero.name)) got.Add(RewardItem.NewHero(r.hero));
                else
                {
                    inv.AddHeroShards(r.hero.name, SignIn.OwnedHeroShards);
                    got.Add(RewardItem.HeroShards(r.hero, SignIn.OwnedHeroShards));
                }
                break;
        }
        claimed.Add(day);
        Save();
        return got;
    }

    void Roll()
    {
        var key = MonthKey(Now);
        if (month == key) return;
        month = key;
        claimed.Clear();
        Save();
    }

    static PlayerSignIn Load()
    {
        var json = PlayerPrefs.GetString(Key, "");
        PlayerSignIn s = null;
        if (!string.IsNullOrEmpty(json))
        {
            try { s = JsonUtility.FromJson<PlayerSignIn>(json); }
            catch (Exception e) { Debug.LogWarning($"Sign-in save unreadable, starting fresh: {e.Message}"); }
        }
        s ??= new PlayerSignIn();
        s.claimed ??= new List<int>();
        return s;
    }

    public void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        current = null;
        Changed?.Invoke();
    }
}
