using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Turns server summon JSON into UI rewards (definitions from the local catalog).</summary>
public static class GachaSummonWire
{
    public static List<GachaReward> ToRewards(WorldServer.GachaSummonReply reply, GameCatalog cat)
    {
        var list = new List<GachaReward>();
        if (reply?.results == null || cat == null) return list;

        foreach (var r in reply.results)
        {
            var reward = new GachaReward
            {
                amount = r.amount,
                isNew = r.isNew,
                duplicate = r.duplicate,
            };
            switch (r.kind)
            {
                case "Hero":
                    reward.kind = GachaRewardKind.Hero;
                    reward.wireHeroId = r.heroId;
                    reward.hero = ResolveHero(cat, r.heroId);
                    break;
                case "Skill":
                    reward.kind = GachaRewardKind.Skill;
                    reward.wireSkillId = r.skillId;
                    reward.skill = ResolveSkill(cat, r.skillId);
                    break;
                case "HeroShards":
                    reward.kind = GachaRewardKind.HeroShards;
                    reward.wireHeroId = r.heroId;
                    reward.hero = ResolveHero(cat, r.heroId);
                    break;
                default:
                    reward.kind = GachaRewardKind.SkillShards;
                    reward.wireSkillId = r.skillId;
                    reward.skill = ResolveSkill(cat, r.skillId);
                    break;
            }
            bool missingHero = (reward.kind == GachaRewardKind.Hero || reward.kind == GachaRewardKind.HeroShards)
                && reward.hero == null && !string.IsNullOrEmpty(r.heroId);
            bool missingSkill = (reward.kind == GachaRewardKind.Skill || reward.kind == GachaRewardKind.SkillShards)
                && reward.skill == null && !string.IsNullOrEmpty(r.skillId);
            if (missingHero || missingSkill)
                Debug.LogWarning($"[Gacha] No local asset for server id (refresh Game Catalog?): kind={r.kind} heroId={r.heroId} skillId={r.skillId}");
            list.Add(reward);
        }
        return list;
    }

    static HeroDefinition ResolveHero(GameCatalog cat, string id)
    {
        if (string.IsNullOrEmpty(id) || cat == null) return null;
        var h = cat.Hero(id);
        if (h != null) return h;
        return cat.heroes.FirstOrDefault(x => x != null && string.Equals(x.name, id, System.StringComparison.OrdinalIgnoreCase));
    }

    static SkillDefinition ResolveSkill(GameCatalog cat, string id)
    {
        if (string.IsNullOrEmpty(id) || cat == null) return null;
        var s = cat.Skill(id);
        if (s != null) return s;
        return cat.equipSkills.FirstOrDefault(x => x != null && string.Equals(x.name, id, System.StringComparison.OrdinalIgnoreCase));
    }
}