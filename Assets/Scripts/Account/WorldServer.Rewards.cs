using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Rewards the server decides (Docs/ServerRewards.md): the device asks, the server pays and answers with the
/// new wallet / heroes / skills (the summon's reply shape) and what it paid.</summary>
public static partial class WorldServer
{
    [Serializable] public class SignInStateReply { public string month; public int today; public int[] claimed; }
    [Serializable] public class SignInClaimReply { public GachaSummonReply claim; public int[] claimed; public string error; }
    [Serializable] class SignInClaimBody { public int day, tzMinutes; }
    [Serializable] class TutorialClaimBody { public string gift; public int step, pulls; public string[] heroes; }

    public static async Task<(SignInClaimReply reply, string error)> ClaimTutorialAsync(string gift, int step, int pulls, IEnumerable<string> team)
    {
        var body = new TutorialClaimBody { gift = gift, step = step, pulls = pulls, heroes = team != null ? new List<string>(team).ToArray() : new string[0] };
        var (sent, text) = await SendAsync("/rewards/tutorial", JsonUtility.ToJson(body));
        if (sent == Sent.Offline) return (null, "offline");
        var reply = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<SignInClaimReply>(text);
        return (reply, sent == Sent.Ok ? null : reply?.error ?? "failed");
    }

    [Serializable] class TownHallClaimBody { public string id; }
    public static async Task<(SignInClaimReply reply, string error)> ClaimTownHallAsync(string feature)
    {
        var (sent, text) = await SendAsync("/rewards/townhall", JsonUtility.ToJson(new TownHallClaimBody { id = feature }));
        if (sent == Sent.Offline) return (null, "offline");
        var reply = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<SignInClaimReply>(text);
        return (reply, sent == Sent.Ok ? null : reply?.error ?? "failed");
    }

    // ---- campaign fights on the server (Docs/ServerRewards.md step 2)
    [Serializable] public class CampaignHeroGain { public string hero; public int xp, level, levelsGained; public bool atCap; }
    [Serializable]
    public class CampaignFightWire
    {
        public MatchRecord record;
        public bool won, draw, replay;
        public int rounds, coins, gems, xp, starBits, highestCleared;
        public CampaignHeroGain[] heroes;
        public string stars, borrowed;
    }
    [Serializable] public class CampaignFightReply { public CampaignFightWire fight; public WalletReply wallet; public HeroesReply heroes; public string error; }
    [Serializable] class CampaignFightBody { public int level; public string heroesLoadout; }
    [Serializable] public class CampaignChestReply { public int coins; public WalletReply wallet; public string error; }

    /// <summary>Fights a campaign level on the server: the reply carries the record to play, the pay and the new state.</summary>
    public static async Task<(CampaignFightReply reply, string error)> CampaignFightAsync(int level, string heroesLoadout)
    {
        var (sent, text) = await SendAsync("/campaign/fight", JsonUtility.ToJson(new CampaignFightBody { level = level, heroesLoadout = heroesLoadout }));
        if (sent == Sent.Offline) return (null, "offline");
        var reply = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<CampaignFightReply>(text);
        return sent == Sent.Ok && reply?.fight?.record != null ? (reply, null) : (null, reply?.error ?? "failed");
    }

    public static async Task<(CampaignChestReply reply, string error)> CampaignChestAsync(int area)
    {
        var (sent, text) = await SendAsync("/campaign/chest", JsonUtility.ToJson(new CampaignFightBody { level = area }));
        if (sent == Sent.Offline) return (null, "offline");
        var reply = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<CampaignChestReply>(text);
        return sent == Sent.Ok && reply?.wallet != null ? (reply, null) : (null, reply?.error ?? "failed");
    }

    /// <summary>The device's offset from UTC: the server turns the calendar day at the player's midnight.</summary>
    public static int TzMinutes => (int)Math.Round(TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalMinutes);

    /// <summary>The days claimed this month on the server, or null when it can't be reached.</summary>
    public static async Task<SignInStateReply> SignInStateAsync()
    {
        if (!Account.SignedIn) return null;
        using var req = AuthGet("/rewards/signin?tzMinutes=" + TzMinutes);
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        return req.responseCode == 200 ? JsonUtility.FromJson<SignInStateReply>(req.downloadHandler.text) : null;
    }

    /// <summary>Claims a sign-in day (today, or a missed one for coins). The reply also carries the claimed days when refused.</summary>
    public static async Task<(SignInClaimReply reply, string error)> ClaimSignInAsync(int day)
    {
        var (sent, text) = await SendAsync("/rewards/signin", JsonUtility.ToJson(new SignInClaimBody { day = day, tzMinutes = TzMinutes }));
        if (sent == Sent.Offline) return (null, "offline");
        var reply = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<SignInClaimReply>(text);
        return (reply, sent == Sent.Ok ? null : reply?.error ?? "failed");
    }

    /// <summary>What a server reward paid, for the rewards popup.</summary>
    public static List<RewardItem> ToRewardItems(GachaResultWire[] results)
    {
        var cat = GameCatalog.Instance;
        var items = new List<RewardItem>();
        if (results == null) return items;
        foreach (var r in results)
        {
            var hero = string.IsNullOrEmpty(r.heroId) ? null : cat?.Hero(r.heroId);
            var skill = string.IsNullOrEmpty(r.skillId) ? null : cat?.Skill(r.skillId);
            var item = r.kind switch
            {
                "Coins" => RewardItem.Coins(r.amount),
                "Gems" => RewardItem.Gems(r.amount),
                "Food" => RewardItem.Of(SaveSync.Currency.Food, r.amount),
                "Wood" => RewardItem.Of(SaveSync.Currency.Wood, r.amount),
                "Hero" when hero != null => RewardItem.NewHero(hero),
                "Skill" when skill != null => RewardItem.NewSkill(skill),
                "HeroShards" when hero != null => RewardItem.HeroShards(hero, r.amount),
                "SkillShards" when skill != null => RewardItem.SkillShards(skill, r.amount),
                _ => null,
            };
            if (item != null) items.Add(item);
        }
        return items;
    }
}

/// <summary>
/// The tutorial's gifts come from the server, each once an account (Docs/ServerRewards.md step 1): start coins, summon
/// coins, a summon's top-up, Level 0's prize, the end's Food and Wood. Without an account (offline play) the gift is
/// given here as before. An "already claimed" answer gives nothing (a restarted tutorial).
/// </summary>
public static class TutorialGifts
{
    public static async Task<List<RewardItem>> Claim(string gift, Action local, int step = 0, int pulls = 0, IEnumerable<string> team = null)
    {
        if (!Account.SignedIn) { local?.Invoke(); return null; }
        await SaveSync.DrainAsync();   // the reply replaces the inventory: it must already include earlier changes
        var (reply, error) = await WorldServer.ClaimTutorialAsync(gift, step, pulls, team);
        if (error == null && reply?.claim?.wallet != null)   // JsonUtility makes an empty claim even for a refusal
        {
            SaveSync.ApplyGachaSummon(reply.claim);
            return WorldServer.ToRewardItems(reply.claim.results);
        }
        if (error == "offline") local?.Invoke();   // shortcut: queued as a grant until the grant routes go (step 6)
        return null;
    }
}
