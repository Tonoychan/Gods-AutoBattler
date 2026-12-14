using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

public static partial class SaveSync
{
    public static async Task SyncSkillsAsync()
    {
        if (!Account.SignedIn || !ServerReachable) return;

        var inv = PlayerInventory.Current;
        var got = await WorldServer.GetSkillsAsync();
        if (got == null) return;

        if (!got.seeded)
        {
            await WorldServer.BootstrapSkillsAsync(new WorldServer.SkillsBootstrapBody
            {
                owned = new List<string>(inv.skills),
                shards = inv.skillShards.Where(s => s != null && s.count > 0)
                    .Select(s => new ItemCount { id = s.id, count = s.count }).ToList(),
                levels = LocalSkillLevels()
            });
            got = await WorldServer.GetSkillsAsync();
            if (got == null || !got.seeded) return;
        }
        // an account seeded before the server kept skill levels sends its levels once
        if (!got.levelsSeeded)
            got = await WorldServer.BootstrapSkillLevelsAsync(LocalSkillLevels()) ?? got;

        ApplySkillsFromServer(got);
    }

    static List<WorldServer.SkillLevelWire> LocalSkillLevels() =>
        PlayerHeroes.Current.skills.Where(s => s != null && s.level > 1)
            .Select(s => new WorldServer.SkillLevelWire { id = s.skill, level = s.level }).ToList();

    static bool ReplaySkillOp(HeroOp op, bool online)
    {
        if (op.op == SkillOpUpgrade)
        {
            var up = WorldServer.SkillUpgrade(op.heroId);
            if (up == null) { if (online) ServerReachable = false; return false; }
            if (up.skills == null || !up.skills.seeded) return false;   // server not set up for this player yet: keep it queued
            // done or refused: either way the server's skills and wallet are the truth (a refusal undoes the local level-up)
            ApplySkillsFromServer(up.skills);
            ApplyFromServer(up.wallet.coins, up.wallet.gems);
            if (!string.IsNullOrEmpty(up.error)) Debug.LogWarning($"SaveSync: skill upgrade {op.heroId} refused ({up.error})");
            return true;
        }
        var after = op.op switch
        {
            SkillOpGrant => WorldServer.SkillGrant(op.heroId),
            SkillOpGrantShards => WorldServer.SkillGrantShards(op.heroId, op.amount),
            SkillOpSpendShards => WorldServer.SkillSpendShards(op.heroId, op.amount),
            _ => null
        };
        if (after == null) { if (online) ServerReachable = false; return false; }
        ApplySkillsFromServer(after);
        return true;
    }

    public static void ApplySkillsFromServer(WorldServer.SkillsReply snap)
    {
        applyingFromServer = true;
        var inv = PlayerInventory.Current;
        inv.skills = snap.owned != null ? new List<string>(snap.owned) : new List<string>();
        inv.skillShards = snap.shards != null
            ? snap.shards.Select(s => new ItemCount { id = s.id, count = s.count }).ToList()
            : new List<ItemCount>();
        inv.SaveWithoutHeroFlush();
        if (snap.levelsSeeded && snap.levels != null)
        {
            var prog = PlayerHeroes.Current;
            prog.skills = snap.levels.Select(l => new PlayerHeroes.SkillEntry { skill = l.id, level = l.level }).ToList();
            prog.SaveWithoutHeroFlush();
        }
        applyingFromServer = false;
    }

    public static void ApplyGachaSummon(WorldServer.GachaSummonReply reply)
    {
        pendingHeroOps.Clear();
        applyingFromServer = true;
        var inv = PlayerInventory.Current;
        inv.coins = reply.wallet.coins;
        inv.gems = reply.wallet.gems;
        inv.heroes = reply.heroes.owned != null ? new List<string>(reply.heroes.owned) : new List<string>();
        inv.heroShards = reply.heroes.shards != null
            ? reply.heroes.shards.Select(s => new ItemCount { id = s.id, count = s.count }).ToList()
            : new List<ItemCount>();
        inv.skills = reply.skills.owned != null ? new List<string>(reply.skills.owned) : new List<string>();
        inv.skillShards = reply.skills.shards != null
            ? reply.skills.shards.Select(s => new ItemCount { id = s.id, count = s.count }).ToList()
            : new List<ItemCount>();

        var prog = PlayerHeroes.Current;
        prog.heroes = reply.heroes.progress != null
            ? reply.heroes.progress.Select(p => new PlayerHeroes.HeroEntry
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
}