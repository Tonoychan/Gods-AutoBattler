using System.Collections.Generic;
using UnityEngine;

/// <summary>What kind of thing a reward is: picks its tile's icon and colour in the Rewards popup.</summary>
public enum RewardKind { Coins, Gems, AllianceCoins, HeroShards, SkillShards, Hero, Skill, XpScroll, UpgradeStone, HeroXp, Food, Wood, Stone, EventTokens, Chest, Frame, HeroChoice, Laurels, Dice, Summon }   // saved as numbers in Mail: only add at the end

/// <summary>One reward to show in the "Rewards Obtained" popup (RewardsPopup.Show). Only describes it: the game
/// has already given it to the player.</summary>
public class RewardItem
{
    public RewardKind kind;
    public int amount;
    public HeroDefinition hero;     // Hero, HeroShards
    public SkillDefinition skill;   // Skill, SkillShards
    public string id;               // Chest: common, rare, epic, divine; Frame: which

    public static RewardItem Coins(int n) => new RewardItem { kind = RewardKind.Coins, amount = n };
    public static RewardItem Gems(int n) => new RewardItem { kind = RewardKind.Gems, amount = n };
    /// <summary>A wallet amount as a reward: coins, gems, Food, Wood or Stone.</summary>
    public static RewardItem Of(SaveSync.Currency c, int n) => new RewardItem
    {
        kind = c switch
        {
            SaveSync.Currency.Gems => RewardKind.Gems, SaveSync.Currency.Food => RewardKind.Food,
            SaveSync.Currency.Wood => RewardKind.Wood, SaveSync.Currency.Stone => RewardKind.Stone, _ => RewardKind.Coins,
        },
        amount = n,
    };
    /// <summary>XP every hero of the squad got (shown only: it is already added).</summary>
    public static RewardItem HeroXp(int n) => new RewardItem { kind = RewardKind.HeroXp, amount = n };
    public static RewardItem EventTokens(int n) => new RewardItem { kind = RewardKind.EventTokens, amount = n };
    public static RewardItem Laurels(int n) => new RewardItem { kind = RewardKind.Laurels, amount = n };
    /// <summary>Moksha Patam's dice (the token shop sells them while it runs).</summary>
    public static RewardItem Dice(int n) => new RewardItem { kind = RewardKind.Dice, amount = n };
    public static RewardItem AllianceCoins(int n) => new RewardItem { kind = RewardKind.AllianceCoins, amount = n };
    public static RewardItem HeroShards(HeroDefinition h, int n) => new RewardItem { kind = RewardKind.HeroShards, hero = h, amount = n };
    public static RewardItem SkillShards(SkillDefinition s, int n) => new RewardItem { kind = RewardKind.SkillShards, skill = s, amount = n };
    public static RewardItem NewHero(HeroDefinition h) => new RewardItem { kind = RewardKind.Hero, hero = h, amount = 1 };
    public static RewardItem NewSkill(SkillDefinition s) => new RewardItem { kind = RewardKind.Skill, skill = s, amount = 1 };

    /// <summary>The name under the tile.</summary>
    public string Label => kind switch
    {
        RewardKind.Coins => "Coins",
        RewardKind.Gems => "Gems",
        RewardKind.AllianceCoins => "Alliance coins",
        RewardKind.EventTokens => "Event tokens",
        RewardKind.Dice => "Moksha Patam dice",
        RewardKind.Chest => id switch { "divine" => "Divine chest", "epic" => "Epic chest", "rare" => "Rare chest", _ => "Chest" },
        RewardKind.Frame => AvatarFrames.Name(id),
        RewardKind.HeroChoice => "Choose a hero",
        RewardKind.Summon => "Free summons",
        RewardKind.HeroShards => hero != null ? $"{hero.displayName} shards" : "Hero shards",
        RewardKind.SkillShards => skill != null ? $"{skill.DisplayName} shards" : "Skill shards",
        RewardKind.Hero => hero != null ? hero.displayName : "Hero",
        RewardKind.Skill => skill != null ? skill.DisplayName : "Skill",
        RewardKind.XpScroll => "XP scroll",
        RewardKind.UpgradeStone => "Stone",
        RewardKind.HeroXp => "XP each hero",
        _ => kind.ToString(),
    };

    /// <summary>The count in the tile's corner: "12K" for currencies, "x10" for items.</summary>
    public string Quantity => kind is RewardKind.Coins or RewardKind.Gems or RewardKind.AllianceCoins or RewardKind.HeroXp or RewardKind.Food or RewardKind.Wood or RewardKind.Stone or RewardKind.EventTokens or RewardKind.Laurels ? Short(amount) : kind is RewardKind.Frame or RewardKind.HeroChoice ? "" : $"x{amount}";

    /// <summary>The tile colour, by how special the reward is.</summary>
    public Rarity Tier => kind switch
    {
        RewardKind.Hero or RewardKind.HeroChoice or RewardKind.Frame or RewardKind.Summon => Rarity.Legendary,
        RewardKind.Chest => id switch { "divine" => Rarity.Legendary, "epic" => Rarity.Epic, "rare" => Rarity.Rare, _ => Rarity.Common },
        RewardKind.HeroShards => Rarity.Legendary,
        RewardKind.Skill => Rarity.Epic,
        RewardKind.SkillShards => Rarity.Epic,
        RewardKind.Gems => Rarity.Epic,
        RewardKind.AllianceCoins or RewardKind.EventTokens or RewardKind.Laurels or RewardKind.Dice => Rarity.Rare,
        RewardKind.XpScroll or RewardKind.HeroXp => Rarity.Uncommon,
        _ => Rarity.Common,
    };

    /// <summary>For toasts and logs: "600 coins", "2 Kali shards".</summary>
    public override string ToString() => kind switch
    {
        RewardKind.Coins => $"{RewardItem.Short(amount)} coins",
        RewardKind.Gems => $"{RewardItem.Short(amount)} gem{(amount == 1 ? "" : "s")}",
        RewardKind.AllianceCoins => $"{RewardItem.Short(amount)} alliance coins",
        RewardKind.EventTokens => $"{amount:N0} event token{(amount == 1 ? "" : "s")}",
        RewardKind.Laurels => $"{amount:N0} laurel{(amount == 1 ? "" : "s")}",
        RewardKind.Dice => $"{amount} Moksha Patam {(amount == 1 ? "die" : "dice")}",
        RewardKind.HeroShards => $"{amount} {(hero != null ? hero.displayName : "hero")} shard{(amount == 1 ? "" : "s")}",
        RewardKind.SkillShards => $"{amount} {(skill != null ? skill.DisplayName : "skill")} shard{(amount == 1 ? "" : "s")}",
        RewardKind.Hero => $"{Label} (new hero)",
        RewardKind.Skill => $"{Label} (new skill)",
        RewardKind.Summon => $"{amount} free summon{(amount == 1 ? "" : "s")}",
        _ => $"{amount:N0} {Label}",
    };

    /// <summary>Adds up rewards of the same kind (and the same hero / skill): 3 coin gifts become one coin tile.
    /// Order of first appearance is kept.</summary>
    public static List<RewardItem> Merge(IEnumerable<RewardItem> items)
    {
        var list = new List<RewardItem>();
        foreach (var r in items)
        {
            if (r == null) continue;
            bool stacks = r.kind is not (RewardKind.Hero or RewardKind.Skill or RewardKind.Frame or RewardKind.HeroChoice);
            var same = stacks ? list.Find(x => x.kind == r.kind && x.hero == r.hero && x.skill == r.skill && x.id == r.id) : null;
            if (same != null) same.amount += r.amount;
            else list.Add(new RewardItem { kind = r.kind, amount = r.amount, hero = r.hero, skill = r.skill, id = r.id });
        }
        return list;
    }

    /// <summary>999 · 6.6K · 386.2K · 3.4M. Rounds down, so a balance never looks bigger than it is.</summary>
    public static string Short(long n) =>
        n >= 1_000_000 ? (n / 100_000 / 10f).ToString("0.#") + "M"
        : n >= 1_000 ? (n / 100 / 10f).ToString("0.#") + "K"   // from a thousand (user, canvas): 6,660 is 6.6K
        : n.ToString("N0");
}
