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
/// The monthly Daily Sign-in calendar (Design board "Calendar"): 28 days on real dates. Day N is claimable on the
/// Nth of the month; a missed earlier day can be made up for coins. Day 28 gives the month's hero (rotating through
/// the roster), or that hero's shards if already owned. Numbers here are placeholders to tune.
/// </summary>
public static class SignIn
{
    public const int Days = 28;
    public const int MakeUpCost = 2000;
    /// <summary>Shards given instead of the day-28 hero when it's already owned (one combine's worth).</summary>
    public const int OwnedHeroShards = PlayerInventory.ShardsPerUnit;

    /// <summary>The hero on offer this month: the roster in name order, one a month, December 2026 = Parvati.</summary>
    public static HeroDefinition MonthHero(DateTime when)
    {
        var heroes = GameCatalog.Instance.heroes.Where(h => h != null).OrderBy(h => h.name, StringComparer.Ordinal).ToList();
        if (heroes.Count == 0) return null;
        int start = Mathf.Max(0, heroes.FindIndex(h => h.name == "Parvati"));
        int months = (when.Year - 2026) * 12 + (when.Month - 12);
        int i = ((start + months) % heroes.Count + heroes.Count) % heroes.Count;
        return heroes[i];
    }

    /// <summary>True for the bigger days (7, 14, 21, 28): drawn with a gold border.</summary>
    public static bool IsBig(int day) => day % 7 == 0;

    /// <summary>Day 1..28's reward. A week's coin days grow by half each week.</summary>
    public static SignInReward Reward(int day, DateTime when)
    {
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
            case 1: return new SignInReward { kind = RewardKind.HeroShards, amount = 10, hero = MonthHero(when) };
            case 2: return new SignInReward { kind = RewardKind.SkillShards, amount = 10 };
            default: return new SignInReward { kind = RewardKind.Hero, amount = 1, hero = MonthHero(when) };
        }
    }

    /// <summary>How the day looks before it's claimed (random shards show the plain shard icon).</summary>
    public static RewardItem Preview(int day, DateTime when)
    {
        var r = Reward(day, when);
        return r.kind switch
        {
            RewardKind.Coins => RewardItem.Coins(r.amount),
            RewardKind.HeroShards => RewardItem.HeroShards(r.hero, r.amount),
            RewardKind.SkillShards => RewardItem.SkillShards(null, r.amount),
            // an owned hero is paid in their shards instead
            _ when r.hero != null && PlayerInventory.Current.OwnsHero(r.hero.name) => RewardItem.HeroShards(r.hero, SignIn.OwnedHeroShards),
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

    /// <summary>Today's day of the month (29-31 are past the calendar: only make-ups are left).</summary>
    public static int Today => Now.Day;

    public DayState State(int day) =>
        claimed.Contains(day) ? DayState.Claimed
        : day == Today ? DayState.Today
        : day < Today ? DayState.Missed : DayState.Future;

    public int ClaimedCount => claimed.Count;
    public bool CanClaimToday => Today <= SignIn.Days && State(Today) == DayState.Today;

    /// <summary>When the next day opens (midnight), or the next calendar starts once the 28th is past.</summary>
    public static DateTime NextDayAt => Today >= SignIn.Days ? new DateTime(Now.Year, Now.Month, 1).AddMonths(1) : Now.Date.AddDays(1);

    /// <summary>Claims today's reward, or buys back a missed day for coins. Null if it can't be claimed (or the
    /// coins are short: <paramref name="shortOfCoins"/>).</summary>
    public List<RewardItem> Claim(int day, out bool shortOfCoins)
    {
        shortOfCoins = false;
        var state = State(day);
        if (state != DayState.Today && state != DayState.Missed) return null;
        var inv = PlayerInventory.Current;
        if (state == DayState.Missed && !inv.SpendCoins(SignIn.MakeUpCost)) { shortOfCoins = true; return null; }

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
