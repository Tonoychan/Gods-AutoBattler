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
    /// <summary>A chapter's reward (its first clear): the hero whole (shards 0), or shards when it was owned.</summary>
    [Serializable] public class CampaignChapterHero { public int chapter; public string hero; public int shards; }
    [Serializable]
    public class CampaignFightWire
    {
        public MatchRecord record;
        public bool won, draw, replay;
        public int rounds, coins, gems, xp, starBits, highestCleared;
        public CampaignHeroGain[] heroes;
        public string stars, borrowed;
        public CampaignChapterHero[] chapterHeroes;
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

    // ---- the Arena on the server (Docs/ServerRewards.md step 3a)
    [Serializable] public class ArenaRow { public string id, name, hero; public int points, wins, power; public bool player, real; }
    [Serializable] public class ArenaChestRow { public string season; public int rank; }
    [Serializable]
    public class ArenaReply
    {
        public bool open;
        public string season, endsUtc, featured, lineup;
        public int points, rank, attacksLeft, extraBought;
        public bool extraAllowed;
        public ArenaRow[] board;
        public string[] rivals, fought, log;
        public ArenaChestRow[] chests;
        public string error;
    }
    [Serializable] public class ArenaFightReply { public MatchRecord record; public bool won, draw, emptyDefence; public int delta; public ArenaReply state; public string error; }
    [Serializable] class ArenaFoeBody { public string foe; }
    [Serializable] class ArenaLineupBody { public string heroesLoadout; }

    static async Task<(T reply, string error)> ArenaCall<T>(string path, string json) where T : class
    {
        var (sent, text) = await SendAsync(path, json);
        if (sent == Sent.Offline) return (null, "offline");
        T reply = null;
        try { reply = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<T>(text); } catch { }
        return sent == Sent.Ok && reply != null ? (reply, null) : (null, TryError(text) ?? "failed");
    }

    public static async Task<(ArenaReply reply, string error)> ArenaStateAsync()
    {
        if (!Account.SignedIn) return (null, "offline");
        using var req = AuthGet("/arena");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        string text = req.downloadHandler?.text;
        if (req.responseCode == 200) return (JsonUtility.FromJson<ArenaReply>(text), null);
        return (null, req.responseCode == 400 ? TryError(text) ?? "failed" : "offline");
    }
    public static Task<(ArenaReply reply, string error)> ArenaLineupAsync(string loadout) => ArenaCall<ArenaReply>("/arena/lineup", JsonUtility.ToJson(new ArenaLineupBody { heroesLoadout = loadout }));
    public static Task<(ArenaReply reply, string error)> ArenaRerollAsync() => ArenaCall<ArenaReply>("/arena/reroll", "{}");
    public static Task<(ArenaReply reply, string error)> ArenaExtraAttackAsync() => ArenaCall<ArenaReply>("/arena/extra-attack", "{}");
    public static Task<(ArenaFightReply reply, string error)> ArenaFightAsync(string foe) => ArenaCall<ArenaFightReply>("/arena/fight", JsonUtility.ToJson(new ArenaFoeBody { foe = foe }));
    public static Task<(SignInClaimReply reply, string error)> ArenaChestAsync() => ArenaCall<SignInClaimReply>("/arena/chest", "{}");

    // ---- Unranked and Ranked PvP on the server (Docs/ServerRewards.md step 3b)
    [Serializable] public class PvpRow { public string id, name, hero; public int elo, wins, power; public bool player, real; }
    [Serializable] public class PvpTourney { public bool open, ranked; public int round; public string deadlineUtc; public string[] ids, winners; }
    [Serializable] public class PvpChestRow { public string month; public int rank; }
    [Serializable]
    public class PvpReply
    {
        public string month, unranked, ranked;
        public string[] heroes, skills, unrankedLog, rankedLog;
        public int elo, wins, rank;
        public PvpRow[] board;
        public PvpTourney tourney;
        public PvpChestRow[] chests;
        public bool unrankedOpen, rankedOpen;
    }
    [Serializable] public class PvpDuel { public MatchRecord record; public bool won, draw; public int delta, coins; }
    [Serializable] public class PvpFightReply { public PvpDuel fight; public int gems; public PvpReply state; }
    [Serializable] class PvpBody { public bool ranked; public string heroesLoadout; }

    public static async Task<(PvpReply reply, string error)> PvpStateAsync()
    {
        if (!Account.SignedIn) return (null, "offline");
        using var req = AuthGet("/pvp");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        string text = req.downloadHandler?.text;
        if (req.responseCode == 200) return (JsonUtility.FromJson<PvpReply>(text), null);
        return (null, req.responseCode == 400 ? TryError(text) ?? "failed" : "offline");
    }
    public static Task<(PvpReply reply, string error)> PvpLineupAsync(bool ranked, string loadout) => ArenaCall<PvpReply>("/pvp/lineup", JsonUtility.ToJson(new PvpBody { ranked = ranked, heroesLoadout = loadout }));
    public static Task<(PvpFightReply reply, string error)> PvpFightAsync(bool ranked) => ArenaCall<PvpFightReply>("/pvp/fight", JsonUtility.ToJson(new PvpBody { ranked = ranked }));
    public static Task<(PvpReply reply, string error)> PvpTourneyOpenAsync(bool ranked) => ArenaCall<PvpReply>("/pvp/tournament/open", JsonUtility.ToJson(new PvpBody { ranked = ranked }));
    public static Task<(PvpFightReply reply, string error)> PvpTourneyFightAsync() => ArenaCall<PvpFightReply>("/pvp/tournament/fight", "{}");
    public static Task<(PvpReply reply, string error)> PvpForfeitAsync() => ArenaCall<PvpReply>("/pvp/tournament/forfeit", "{}");
    public static Task<(SignInClaimReply reply, string error)> PvpChestAsync() => ArenaCall<SignInClaimReply>("/pvp/chest", "{}");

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

    // ---- quests on the server (Docs/ServerRewards.md step 4): it counts, the device claims
    [Serializable] public class QuestReply { public PlayerQuests state; public GachaSummonReply claim; public string error; }
    [Serializable] class QuestClaimBody { public string tab, id; public int index, tzMinutes; }
    static string TabName(QuestTab tab) => tab == QuestTab.Daily ? "daily" : tab == QuestTab.Weekly ? "weekly" : "story";

    public static async Task<QuestReply> QuestStateAsync()
    {
        if (!Account.SignedIn) return null;
        using var req = AuthGet("/quests?tzMinutes=" + TzMinutes);
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        return req.responseCode == 200 ? JsonUtility.FromJson<QuestReply>(req.downloadHandler.text) : null;
    }
    /// <summary>The reply's state comes back with a refusal too (the server's truth).</summary>
    public static async Task<(QuestReply reply, string error)> QuestCallAsync(string path, QuestTab tab, string id, int index)
    {
        var (sent, text) = await SendAsync(path, JsonUtility.ToJson(new QuestClaimBody { tab = TabName(tab), id = id, index = index, tzMinutes = TzMinutes }));
        if (sent == Sent.Offline) return (null, "offline");
        QuestReply reply = null;
        try { reply = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<QuestReply>(text); } catch { }
        return (reply, sent == Sent.Ok ? null : reply?.error ?? "failed");
    }

    // ---- the Store and Deals on the server (Docs/ServerRewards.md step 6): it sells (mocked) and pays
    [Serializable]
    public class StoreState
    {
        public List<string> firstBought;
        public List<PlayerDeals.Count> bought;
        public List<PlayerDeals.CardState> cards;
        public int streak, lastGift, today;
        public string giftHero;
    }
    [Serializable] public class StoreReply { public StoreState state; public GachaSummonReply claim; public string error; }
    [Serializable] class StoreBody { public string kind, id; public int tzMinutes, playerLevel; }

    public static async Task<StoreReply> StoreStateAsync()
    {
        if (!Account.SignedIn) return null;
        using var req = AuthGet("/store?tzMinutes=" + TzMinutes);
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        return req.responseCode == 200 ? JsonUtility.FromJson<StoreReply>(req.downloadHandler.text) : null;
    }
    /// <summary>The reply's state comes back with a refusal too.</summary>
    public static async Task<(StoreReply reply, string error)> StoreCallAsync(string path, string kind, string id)
    {
        var (sent, text) = await SendAsync(path, JsonUtility.ToJson(new StoreBody { kind = kind, id = id, tzMinutes = TzMinutes, playerLevel = PlayerXp.Level }));
        if (sent == Sent.Offline) return (null, "offline");
        StoreReply reply = null;
        try { reply = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<StoreReply>(text); } catch { }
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
                "Stone" => RewardItem.Of(SaveSync.Currency.Stone, r.amount),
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
        await Account.Ready();   // just after launch: let the server pay it, not the device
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
