using System;
using UnityEngine;
using static CollectionUi;

/// <summary>
/// The skill details popup (from the Heroes screen): the skill's icon, type chip, trigger, slot, level bar and bonus,
/// the effect, and Change / Unequip / Upgrade (one level: skill shards and coins; equip slots only).
/// Layout: the SkillPopup prefab (Assets/UI/Prefabs/Screens, built by HyperCasualKit.MakeSkillPopup); this class fills it in.
/// Messages show in the popup's own speech bubble, pointing at the button that caused them.
/// </summary>
public class SkillPopup
{
    readonly SkillPopupView v;
    Action change, unequip;
    bool upgradable;
    SkillDefinition skill;
    string slot, heroName;

    public bool IsOpen => v.gameObject.activeSelf;

    public SkillPopup(UiKit ui, RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.skillPopup, canvasRoot, false);
        v.name = "SkillPopup";
        UiKit.Stretch((RectTransform)v.transform);
        if (v.dim != null) v.dim.onClick.AddListener(Close);
        v.close.onClick.AddListener(Close);
        v.change.onClick.AddListener(() => change?.Invoke());
        v.unequip.onClick.AddListener(() => unequip?.Invoke());
        v.upgrade.onClick.AddListener(Upgrade);
        v.gameObject.SetActive(false);
    }

    /// <param name="slot">"Signature" or "Equip slot 2" etc.</param>
    /// <param name="change">Change (null hides it).</param>
    /// <param name="unequip">Unequip (null hides it).</param>
    /// <param name="say">Non-null for a levelled skill (shows the level bar and Upgrade); null for a signature skill,
    /// which levels with its hero instead (Progression.SignatureLevel). Upgrade messages show in the popup's own bubble.</param>
    public void Show(SkillDefinition s, string slot, string heroName, Action change, Action unequip, Action<string> say)
    {
        skill = s;
        this.slot = slot;
        this.heroName = heroName;
        this.change = change;
        this.unequip = unequip;
        upgradable = say != null;

        v.title.text = s.DisplayName;
        SkillsScreen.SetIcon(v.icon, s);
        v.typeChip.color = SkillsScreen.ChipColor(s);
        v.typeText.text = TypeName(s);
        v.trigger.text = Trigger(s);
        v.slotText.text = $"{slot} on <color=#9A5A12>{heroName}</color>";

        int lvl = PlayerHeroes.Current.SkillLevel(s.name);
        v.levelRoot.SetActive(upgradable);
        v.signatureNote.gameObject.SetActive(!upgradable);
        v.signatureNote.text = "Signature skill: always on this hero. It gains a level every 6 hero levels, up to 11.";
        if (upgradable)
        {
            v.levelText.text = $"Level {lvl} / {Progression.MaxSkillLevel}";
            v.bonusText.text = SkillScaler.LevelBonus(lvl);
            // just opened: the bar snaps to the level; an upgrade while open: it slides
            v.levelBar.Value = Mathf.Clamp01(lvl / (float)Progression.MaxSkillLevel);
        }
        v.effect.text = Effect(s);

        v.change.gameObject.SetActive(change != null);
        v.unequip.gameObject.SetActive(unequip != null);
        v.upgrade.gameObject.SetActive(upgradable);
        if (upgradable)
        {
            bool max = lvl >= Progression.MaxSkillLevel;
            int shardCost = max ? 0 : Progression.SkillShardCost(lvl);
            int have = PlayerInventory.Current.SkillShards(s.name);
            int coins = max ? 0 : Progression.SkillUpgradeCost(lvl);
            bool can = !max && have >= shardCost && PlayerInventory.Current.coins >= coins;
            v.upgradeImage.sprite = can ? v.upgradeOn : v.upgradeOff;
            v.upgradeLabel.text = max ? "Max level" : "Upgrade";
            v.upgradeCoin.SetActive(!max);
            if (!max)
            {
                v.upgradeCost.text = $"{RewardItem.Short(coins)} · {have}/{shardCost} shards";
                v.upgradeCost.enableAutoSizing = true;
                v.upgradeCost.fontSizeMin = 14;
                v.upgradeCost.fontSizeMax = 28;
            }
        }

        if (!v.gameObject.activeSelf) v.callout.Hide();
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
    }

    void Say(string msg) => v.callout.Say(msg, (RectTransform)v.upgrade.transform);

    void Upgrade()
    {
        if (skill == null || !upgradable) return;
        int lvl = PlayerHeroes.Current.SkillLevel(skill.name);
        if (lvl >= Progression.MaxSkillLevel) { Say("Already at the max level"); return; }
        if (!PlayerInventory.Current.OwnsSkill(skill.name)) { Say("Summon this skill first"); return; }
        int shardCost = Progression.SkillShardCost(lvl);
        int have = PlayerInventory.Current.SkillShards(skill.name);
        if (have < shardCost) { Say($"Need {shardCost} shards to upgrade ({have} now)"); return; }
        int coins = Progression.SkillUpgradeCost(lvl);
        if (!Gems.EnsureCoins(coins, (RectTransform)v.transform, Upgrade)) return;
        if (!PlayerHeroes.Current.UpgradeSkill(skill.name)) { Say($"Need {RewardItem.Short(coins)} coins"); return; }
        Say($"{skill.DisplayName} is now level {lvl + 1}");
        Show(skill, slot, heroName, change, unequip, _ => { });
    }

    public void Close() => v.gameObject.SetActive(false);
}
