using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>What one gacha pull gave.</summary>
public enum GachaRewardKind { Hero, Skill, HeroShards, SkillShards }

public class GachaReward
{
    public GachaRewardKind kind;
    public HeroDefinition hero;      // Hero / HeroShards
    public SkillDefinition skill;    // Skill / SkillShards
    public string wireHeroId;        // server id when hero asset missing locally
    public string wireSkillId;
    public int amount = 1;           // shards given (a duplicate hero / skill gives PlayerInventory.ShardsPerUnit)
    public bool isNew;               // a hero / skill the player did not own yet
    public bool duplicate;           // a whole hero / skill already owned: turned into shards

    public bool IsWhole => kind == GachaRewardKind.Hero || kind == GachaRewardKind.Skill;
    public string Name => hero != null ? hero.displayName : skill != null ? skill.DisplayName
        : !string.IsNullOrEmpty(wireHeroId) ? wireHeroId : !string.IsNullOrEmpty(wireSkillId) ? wireSkillId : "?";
}

/// <summary>
/// A summon banner: what one pull costs and the odds of each kind of reward. Every hero / equip skill in the
/// GameCatalog is in the pool, each equally likely within its kind. Lives in Resources/Gacha.
/// </summary>
[CreateAssetMenu(fileName = "GachaBanner", menuName = "Heroes/Gacha Banner")]
public class GachaBanner : ScriptableObject
{
    public const string DefaultPath = "Gacha/StandardSummon";

    public string displayName = "Divine Summon";
    [TextArea] public string description = "Summon heroes, equip skills and their shards.";
    public Color color = new Color(1f, 0.78f, 0.3f);
    [Tooltip("The summon screen's background picture. Empty: a drawn placeholder.")]
    public Sprite background;
    [Tooltip("The portal effect over the altar: Lotus (lotus bloom) or Vortex (the violet swirl).")]
    public PortalStyle portal = PortalStyle.Lotus;

    // cost: coins, set by the Summon Shrine's level (Buildings.SummonCost)

    [Header("Odds (weights, shown as % of their total)")]
    [Min(0)] public float heroWeight = 1f;
    [Min(0)] public float skillWeight = 4f;
    [Min(0)] public float heroShardWeight = 45f;
    [Min(0)] public float skillShardWeight = 50f;

    [Header("Shards per shard reward")]
    [Min(1)] public int shardsMin = 1;
    [Min(1)] public int shardsMax = 3;

    static GachaBanner standard;
    public static GachaBanner Standard => standard != null ? standard : standard = Resources.Load<GachaBanner>(DefaultPath);

    float EffectiveHeroWeight => LiveGameData.LoadedFromServer ? BlueprintLiveOps.HeroWeight : heroWeight;
    float EffectiveSkillWeight => LiveGameData.LoadedFromServer ? BlueprintLiveOps.SkillWeight : skillWeight;
    float EffectiveHeroShardWeight => LiveGameData.LoadedFromServer ? BlueprintLiveOps.HeroShardWeight : heroShardWeight;
    float EffectiveSkillShardWeight => LiveGameData.LoadedFromServer ? BlueprintLiveOps.SkillShardWeight : skillShardWeight;
    int EffectiveShardsMin => LiveGameData.LoadedFromServer ? BlueprintLiveOps.ShardsMin : shardsMin;
    int EffectiveShardsMax => LiveGameData.LoadedFromServer ? BlueprintLiveOps.ShardsMax : shardsMax;

    float Total => EffectiveHeroWeight + EffectiveSkillWeight + EffectiveHeroShardWeight + EffectiveSkillShardWeight;

    public float Percent(GachaRewardKind kind)
    {
        float total = Total;
        if (total <= 0f) return 0f;
        float w = kind switch
        {
            GachaRewardKind.Hero => EffectiveHeroWeight,
            GachaRewardKind.Skill => EffectiveSkillWeight,
            GachaRewardKind.HeroShards => EffectiveHeroShardWeight,
            _ => EffectiveSkillShardWeight,
        };
        return 100f * w / total;
    }

    /// <summary>Coins for a summon of <paramref name="pulls"/>: the Summon Shrine's price per pull (cheaper as it levels up).</summary>
    public int Cost(int pulls) => Buildings.SummonCost(PlayerBuildings.Current.Level(Buildings.SummonShrine)) * pulls;

    /// <summary>
    /// Spends the coins and pulls; the rewards are added to the inventory (and saved). Returns null when the player
    /// can't afford it or there is nothing to summon.
    /// </summary>
    public async System.Threading.Tasks.Task<List<GachaReward>> SummonAsync(int pulls, PlayerInventory inv, GameCatalog cat)
    {
        var heroes = LiveGameData.FilterSummon(cat.heroes.Where(h => h != null)).ToList();
        var skills = LiveGameData.FilterSummonSkills(cat.equipSkills.Where(s => s != null)).ToList();
        if (heroes.Count == 0 && skills.Count == 0) return null;

        int cost = Cost(pulls);
        await Account.Ready();   // just after launch: summon on the server, not the device (its hero grants are refused there)
        if (Account.SignedIn && SaveSync.ServerReachable)
        {
            int shrine = PlayerBuildings.Current.Level(Buildings.SummonShrine);
            await SaveSync.DrainAsync();   // the reply replaces the inventory: it must already include earlier changes
            var reply = await WorldServer.GachaSummonAsync(pulls, cost, shrine, ForcedHero, ForcedHeroShards, ForcedSkillShards);
            if (reply != null)
            {
                ForcedHero = ForcedHeroShards = ForcedSkillShards = null;
                SaveSync.ApplyGachaSummon(reply);
                Quests.Report(Quests.Spend, cost);   // the server took the coins, so SpendCoins never ran
                Quests.Report(Quests.Summon, pulls);
                return GachaSummonWire.ToRewards(reply, cat);
            }
            return null;
        }

        if (!inv.SpendCoins(cost)) return null;

        var results = new List<GachaReward>();
        SaveSync.DeferHeroServer++;
        try
        {
            for (int i = 0; i < pulls; i++)
                results.Add(Roll(heroes, skills, inv));
        }
        finally
        {
            SaveSync.DeferHeroServer--;
        }
        ForcedHero = ForcedHeroShards = ForcedSkillShards = null;
        inv.Save();
        Quests.Report(Quests.Summon, pulls);
        return results;
    }

    /// <summary>Set by the tutorial: the next pull gives this whole hero instead of a random roll.</summary>
    public static string ForcedHero;
    /// <summary>Set by the tutorial: every pull of the next summon gives 1 shard of this hero / skill.</summary>
    public static string ForcedHeroShards, ForcedSkillShards;

    GachaReward Roll(List<HeroDefinition> heroes, List<SkillDefinition> skills, PlayerInventory inv)
    {
        var cat = GameCatalog.Instance;
        if (!string.IsNullOrEmpty(ForcedHeroShards))
        {
            var fh = cat?.Hero(ForcedHeroShards) ?? heroes.FirstOrDefault(h => h.name == ForcedHeroShards);
            if (fh != null)
            {
                inv.AddHeroShards(fh.name, 1, false);
                return new GachaReward { kind = GachaRewardKind.HeroShards, hero = fh, amount = 1 };
            }
        }
        if (!string.IsNullOrEmpty(ForcedSkillShards))
        {
            var fs = cat?.Skill(ForcedSkillShards) ?? skills.FirstOrDefault(s => s.name == ForcedSkillShards);
            if (fs != null)
            {
                inv.AddSkillShards(fs.name, 1, false);
                return new GachaReward { kind = GachaRewardKind.SkillShards, skill = fs, amount = 1 };
            }
        }
        var forced = string.IsNullOrEmpty(ForcedHero) ? null : cat?.Hero(ForcedHero) ?? heroes.FirstOrDefault(h => h.name == ForcedHero);
        ForcedHero = null;
        var kind = forced != null ? GachaRewardKind.Hero : RollKind(heroes.Count > 0, skills.Count > 0);
        var r = new GachaReward { kind = kind };
        switch (kind)
        {
            case GachaRewardKind.Hero:
                r.hero = forced ?? heroes[Random.Range(0, heroes.Count)];
                r.isNew = inv.GrantHero(r.hero.name, false);
                r.duplicate = !r.isNew;
                r.amount = r.duplicate ? PlayerInventory.ShardsPerUnit : 1;
                break;
            case GachaRewardKind.Skill:
                r.skill = skills[Random.Range(0, skills.Count)];
                r.isNew = inv.GrantSkill(r.skill.name, false);
                r.duplicate = !r.isNew;
                r.amount = r.duplicate ? PlayerInventory.ShardsPerUnit : 1;
                break;
            case GachaRewardKind.HeroShards:
                r.hero = heroes[Random.Range(0, heroes.Count)];
                r.amount = Random.Range(EffectiveShardsMin, Mathf.Max(EffectiveShardsMin, EffectiveShardsMax) + 1);
                inv.AddHeroShards(r.hero.name, r.amount, false);
                break;
            default:
                r.skill = skills[Random.Range(0, skills.Count)];
                r.amount = Random.Range(EffectiveShardsMin, Mathf.Max(EffectiveShardsMin, EffectiveShardsMax) + 1);
                inv.AddSkillShards(r.skill.name, r.amount, false);
                break;
        }
        return r;
    }

    GachaRewardKind RollKind(bool anyHero, bool anySkill)
    {
        float h = anyHero ? EffectiveHeroWeight : 0f, s = anySkill ? EffectiveSkillWeight : 0f;
        float hs = anyHero ? EffectiveHeroShardWeight : 0f, ss = anySkill ? EffectiveSkillShardWeight : 0f;
        float roll = Random.value * (h + s + hs + ss);
        if ((roll -= h) < 0f) return GachaRewardKind.Hero;
        if ((roll -= s) < 0f) return GachaRewardKind.Skill;
        if ((roll -= hs) < 0f) return GachaRewardKind.HeroShards;
        return anySkill ? GachaRewardKind.SkillShards : GachaRewardKind.HeroShards;
    }
}
