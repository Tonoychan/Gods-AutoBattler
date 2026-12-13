using System.Collections.Generic;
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
                    reward.hero = ResolveHero(cat, r.heroId);
                    break;
                case "Skill":
                    reward.kind = GachaRewardKind.Skill;
                    reward.skill = ResolveSkill(cat, r.skillId);
                    break;
                case "HeroShards":
                    reward.kind = GachaRewardKind.HeroShards;
                    reward.hero = ResolveHero(cat, r.heroId);
                    break;
                default:
                    reward.kind = GachaRewardKind.SkillShards;
                    reward.skill = ResolveSkill(cat, r.skillId);
                    break;
            }
            list.Add(reward);
        }
        return list;
    }

    static HeroDefinition ResolveHero(GameCatalog cat, string id) =>
        string.IsNullOrEmpty(id) ? null : cat.Hero(id);

    static SkillDefinition ResolveSkill(GameCatalog cat, string id) =>
        string.IsNullOrEmpty(id) ? null : cat.Skill(id);
}