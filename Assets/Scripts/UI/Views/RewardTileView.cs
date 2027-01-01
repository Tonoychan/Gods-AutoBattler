using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One reward in the Rewards popup: a rarity-coloured tile with an icon, a count in the corner and a name below.</summary>
public class RewardTileView : MonoBehaviour
{
    public Image background, icon;
    public TMP_Text quantity, label;
    [Tooltip("Small crystal in the corner on shard rewards, so a face doesn't read as the whole hero.")] public GameObject shardMark;
    [Tooltip("Tile backs by Rarity (Common..Mythic).")] public Sprite[] tierBacks;
    [Tooltip("Icons for kinds that have no picture of their own.")]
    public Sprite frame, heroChoice;
    [Tooltip("Common, rare, epic, divine.")] public Sprite[] chests;
    public Sprite coins, gems, allianceCoins, heroShard, skillShard, xpScroll, upgradeStone;
    [Tooltip("Gap around item pictures (coins, scrolls) inside the tile; faces and skill art fill it.")]
    public float itemMargin = 6f;

    public void Show(RewardItem r)
    {
        int t = (int)r.Tier;
        if (tierBacks != null && t < tierBacks.Length && tierBacks[t] != null) background.sprite = tierBacks[t];
        icon.sprite = Icon(r);
        icon.preserveAspect = true;
        icon.color = r.kind == RewardKind.Frame ? AvatarFrames.Tint(r.id) : Color.white;
        // a hero's face or a skill's art fills the tile edge to edge; item pictures keep a thin margin
        bool picture = (r.kind is RewardKind.HeroShards or RewardKind.Hero && r.hero != null && r.hero.FaceSprite != null)
                    || (r.kind is RewardKind.SkillShards or RewardKind.Skill && r.skill != null && r.skill.icon != null);
        float m = picture ? 0f : itemMargin;
        var rt = icon.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(m, m);
        rt.offsetMax = new Vector2(-m, -m);
        quantity.text = r.Quantity;
        label.text = r.Label;
        if (shardMark != null) shardMark.SetActive(r.kind == RewardKind.HeroShards || r.kind == RewardKind.SkillShards);
    }

    Sprite Icon(RewardItem r) => r.kind switch
    {
        RewardKind.Coins => coins,
        RewardKind.Gems => gems != null ? gems : coins,
        RewardKind.AllianceCoins => allianceCoins,
        RewardKind.HeroShards or RewardKind.Hero => r.hero != null && HeroMenuArt.Face(r.hero) != null ? HeroMenuArt.Face(r.hero) : heroShard,
        RewardKind.SkillShards or RewardKind.Skill => r.skill != null && r.skill.icon != null ? r.skill.icon : skillShard,
        RewardKind.XpScroll or RewardKind.HeroXp => xpScroll,
        RewardKind.UpgradeStone => upgradeStone,
        RewardKind.Food => UiTheme.Instance.foodIcon,
        RewardKind.Wood => UiTheme.Instance.woodIcon,
        RewardKind.Stone => UiTheme.Instance.stoneIcon,
        RewardKind.EventTokens => UiTheme.Instance.eventTokenIcon,
        RewardKind.Laurels => UiTheme.Instance.laurelIcon,
        RewardKind.Dice => UiTheme.Instance.diceIcon != null ? UiTheme.Instance.diceIcon : UiTheme.Instance.eventTokenIcon,
        RewardKind.Chest when chests != null && chests.Length == 4 => chests[r.id switch { "divine" => 3, "epic" => 2, "rare" => 1, _ => 0 }],
        RewardKind.Frame => frame,
        RewardKind.HeroChoice or RewardKind.Summon => heroChoice,
        _ => coins,
    };
}
