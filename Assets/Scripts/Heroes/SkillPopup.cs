using System;
using UnityEngine;
using static CollectionUi;

/// <summary>
/// The skill details popup (from the Heroes screen): the skill's icon, type / trigger / slot / level, the effect,
/// and CHANGE SKILL / UNEQUIP / UPGRADE (coins; equip slots only).
/// Layout: the SkillPopup prefab (Assets/UI/Prefabs/Screens); this class fills it in.
/// </summary>
public class SkillPopup
{
    readonly SkillPopupView v;
    Action change, unequip;
    Action<string> say;
    SkillDefinition skill;
    string slot, heroName;

    public bool IsOpen => v.gameObject.activeSelf;

    public SkillPopup(UiKit ui, RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.skillPopup, canvasRoot, false);
        v.name = "SkillPopup";
        UiKit.Stretch((RectTransform)v.transform);
        v.dim.onClick.AddListener(Close);
        v.close.onClick.AddListener(Close);
        v.change.onClick.AddListener(() => change?.Invoke());
        v.unequip.onClick.AddListener(() => unequip?.Invoke());
        v.upgrade.onClick.AddListener(Upgrade);
        v.gameObject.SetActive(false);
    }

    /// <param name="slot">"Signature" or "Equip slot 2" etc.</param>
    /// <param name="change">CHANGE SKILL (null hides it).</param>
    /// <param name="unequip">UNEQUIP (null hides it).</param>
    /// <param name="say">Shows a message (upgrades); null for a signature skill, which has no levels.</param>
    public void Show(SkillDefinition s, string slot, string heroName, Action change, Action unequip, Action<string> say)
    {
        skill = s;
        this.slot = slot;
        this.heroName = heroName;
        this.change = change;
        this.unequip = unequip;
        this.say = say;

        v.title.text = s.DisplayName;
        v.cardName.text = s.DisplayName;
        SkillsScreen.SetIcon(v.icon, s);

        string muted = UiKit.Hex(HyperColors.Muted);
        int lvl = PlayerHeroes.Current.SkillLevel(s.name);
        v.info.text = $"<color=#{muted}>Skill type:</color> <color=#{UiKit.Hex(TypeColor(s))}>{TypeName(s)}</color>        " +
                      (say != null ? $"<color=#{muted}>Skill level:</color> {lvl} / {Progression.MaxSkillLevel}\n" : "\n") +
                      $"<color=#{muted}>Slot:</color> {slot} <color=#{muted}>on</color> {heroName}\n" +
                      $"<color=#{muted}>Trigger:</color> {Trigger(s)}";
        v.effect.text = Effect(say != null ? SkillScaler.ForPlayer(s) : s) +
                        (say != null ? $"\n\n<color=#{UiKit.Hex(HyperColors.Title)}>{SkillScaler.LevelBonus(lvl)}</color>" : "");

        v.change.gameObject.SetActive(change != null);
        v.unequip.gameObject.SetActive(unequip != null);
        v.upgrade.gameObject.SetActive(say != null);
        if (say != null)
            v.upgradeLabel.text = lvl >= Progression.MaxSkillLevel ? "MAX LEVEL" : $"UPGRADE · {Progression.SkillUpgradeCost(lvl)} COINS";

        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
    }

    void Upgrade()
    {
        if (skill == null || say == null) return;
        int lvl = PlayerHeroes.Current.SkillLevel(skill.name);
        if (lvl >= Progression.MaxSkillLevel) { say("Already at the max level"); return; }
        if (!PlayerInventory.Current.OwnsSkill(skill.name)) { say("Summon this skill first"); return; }
        if (!PlayerHeroes.Current.UpgradeSkill(skill.name)) { say($"Need {Progression.SkillUpgradeCost(lvl)} coins ({PlayerInventory.Current.coins} now)"); return; }
        say($"{skill.DisplayName} is now level {lvl + 1}");
        Show(skill, slot, heroName, change, unequip, say);
    }

    public void Close() => v.gameObject.SetActive(false);
}
