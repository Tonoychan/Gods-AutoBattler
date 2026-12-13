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

        if (!got.Value.seeded)
        {
            await WorldServer.BootstrapSkillsAsync(new WorldServer.SkillsBootstrapBody
            {
                owned = new List<string>(inv.skills),
                shards = inv.skillShards.Where(s => s != null && s.count > 0)
                    .Select(s => new ItemCount { id = s.id, count = s.count }).ToList()
            });
            got = await WorldServer.GetSkillsAsync();
            if (got == null || !got.Value.seeded) return;
        }

        ApplySkillsFromServer(got.Value);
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