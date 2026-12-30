using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

public static partial class SaveSync
{
    const string HeroQueueKey = "saveSync.heroQueue";
    internal const string HeroOpGrant = "grant";
    internal const string HeroOpGrantShards = "grant_shards";
    internal const string HeroOpSpendShards = "spend_shards";
    internal const string HeroOpCombine = "combine";
    internal const string HeroOpAddXp = "add_xp";
    internal const string HeroOpStarUp = "star_up";
    // skill ops ride the same queue (heroId holds the skill id)
    internal const string SkillOpGrant = "skill_grant";
    internal const string SkillOpCombine = "skill_combine";
    internal const string SkillOpGrantShards = "skill_grant_shards";
    internal const string SkillOpSpendShards = "skill_spend_shards";
    internal const string SkillOpUpgrade = "skill_upgrade";

    /// <summary>Skip server calls until back to zero (gacha batches many grants with save=false).</summary>
    public static int DeferHeroServer { get; set; }

    static readonly List<HeroOp> pendingHeroOps = new List<HeroOp>();
    static bool flushingHeroes;

    [Serializable]
    class HeroOp
    {
        public string op;
        public string heroId;
        public int amount;
    }

    [Serializable]
    class HeroOpList
    {
        public List<HeroOp> ops = new List<HeroOp>();
    }

    public static async Task SyncHeroesAsync()
    {
        if (!Account.SignedIn || !ServerReachable || GameSave.ServerResetPending) return;   // a pending reset would bring the old data back

        var inv = PlayerInventory.Current;
        var prog = PlayerHeroes.Current;
        var got = await WorldServer.GetHeroesAsync();
        if (got == null) return;

        if (!got.seeded)
        {
            await WorldServer.BootstrapHeroesAsync(BuildBootstrap(inv, prog));
            got = await WorldServer.GetHeroesAsync();
            if (got == null || !got.seeded) return;
        }

        ApplyHeroesFromServer(got);
        await FlushHeroQueuesAsync();
    }

    static WorldServer.HeroesBootstrapBody BuildBootstrap(PlayerInventory inv, PlayerHeroes prog)
    {
        var body = new WorldServer.HeroesBootstrapBody
        {
            owned = new List<string>(inv.heroes),
            shards = inv.heroShards.Where(s => s != null && s.count > 0).Select(s => new ItemCount { id = s.id, count = s.count }).ToList(),
            progress = prog.heroes.Select(h => new WorldServer.HeroProgressWire
            {
                hero = h.hero,
                level = h.level,
                xp = h.xp,
                rarity = (int)h.rarity
            }).ToList()
        };
        return body;
    }

    internal static void EnqueueHeroOp(string op, string heroId, int amount = 0)
    {
        if (applyingFromServer) return;
        pendingHeroOps.Add(new HeroOp { op = op, heroId = heroId, amount = amount });
    }

    /// <summary>Call from PlayerInventory.Save / PlayerHeroes.Save when a batch ends: queues the batch and sends it
    /// in the background.</summary>
    public static void FlushPendingHeroOps()
    {
        if (applyingFromServer || DeferHeroServer > 0 || pendingHeroOps.Count == 0) return;
        PersistHeroQueue(pendingHeroOps);
        pendingHeroOps.Clear();
        if (Account.SignedIn && ServerReachable) _ = FlushHeroQueuesAsync();
    }

    /// <summary>Sends the queued hero and skill changes in order; the server's state is applied once nothing is waiting.</summary>
    static async Task FlushHeroQueuesAsync()
    {
        if (flushingHeroes || !Account.SignedIn || !ServerReachable) return;
        flushingHeroes = true;
        try
        {
            string heroes = null, skills = null;
            while (true)
            {
                var list = LoadHeroQueue();
                if (list.ops.Count == 0) break;
                var op = list.ops[0];
                var (sent, text) = await WorldServer.HeroOpAsync(op.op, op.heroId, op.amount);
                if (sent == WorldServer.Sent.Offline) { ServerReachable = false; return; }
                if (sent == WorldServer.Sent.Refused) { Rejected($"{op.op} {op.heroId} {op.amount}"); return; }
                if (op.op == SkillOpUpgrade)
                {
                    var up = JsonUtility.FromJson<WorldServer.SkillUpgradeReply>(text);
                    if (up?.skills == null || !up.skills.seeded) return;   // the server isn't set up for this player yet: keep it queued
                    skills = JsonUtility.ToJson(up.skills);
                    if (WalletQueueEmpty) ApplyFromServer(up.wallet.coins, up.wallet.gems);
                }
                else if (op.op.StartsWith("skill_")) skills = text;
                else heroes = text;
                list = LoadHeroQueue();   // more may have been queued while this one was on its way
                if (list.ops.Count > 0) list.ops.RemoveAt(0);
                SaveHeroQueue(list);
            }
            if (heroes != null) ApplyHeroesFromServer(JsonUtility.FromJson<WorldServer.HeroesReply>(heroes));
            if (skills != null) ApplySkillsFromServer(JsonUtility.FromJson<WorldServer.SkillsReply>(skills));
        }
        finally
        {
            flushingHeroes = false;
        }
    }

    public static void ApplyHeroesFromServer(WorldServer.HeroesReply snap)
    {
        applyingFromServer = true;
        var inv = PlayerInventory.Current;
        inv.heroes = snap.owned != null ? new List<string>(snap.owned) : new List<string>();
        inv.heroShards = snap.shards != null
            ? snap.shards.Select(s => new ItemCount { id = s.id, count = s.count }).ToList()
            : new List<ItemCount>();

        var prog = PlayerHeroes.Current;
        prog.heroes = snap.progress != null
            ? snap.progress.Select(p => new PlayerHeroes.HeroEntry
            {
                hero = p.hero,
                level = p.level,
                xp = p.xp,
                rarity = (Rarity)Mathf.Clamp(p.rarity, 0, (int)Progression.TopRarity)
            }).ToList()
            : new List<PlayerHeroes.HeroEntry>();

        inv.SaveWithoutHeroFlush();
        prog.SaveWithoutHeroFlush();
        applyingFromServer = false;
    }

    static void PersistHeroQueue(List<HeroOp> extra)
    {
        var list = LoadHeroQueue();
        list.ops.AddRange(extra);
        SaveHeroQueue(list);
    }

    static HeroOpList LoadHeroQueue()
    {
        var json = PlayerPrefs.GetString(HeroQueueKey, "");
        if (string.IsNullOrEmpty(json)) return new HeroOpList();
        try { return JsonUtility.FromJson<HeroOpList>(json) ?? new HeroOpList(); }
        catch { return new HeroOpList(); }
    }

    static void SaveHeroQueue(HeroOpList list)
    {
        if (list.ops.Count == 0) PlayerPrefs.DeleteKey(HeroQueueKey);
        else PlayerPrefs.SetString(HeroQueueKey, JsonUtility.ToJson(list));
        PlayerPrefs.Save();
    }

    public static void ClearHeroQueueForDebug()
    {
        PlayerPrefs.DeleteKey(HeroQueueKey);
        pendingHeroOps.Clear();
    }
}