using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A hero's three skill slots: one unique skill and two equipable ones.</summary>
[Serializable]
public class SkillLoadout
{
    public const int EquipSlotCount = 2;

    [Tooltip("Slot 1: the hero's signature skill (Unique category).")]
    public SkillDefinition unique;
    [Tooltip("Slots 2-3: equipable skills.")]
    public SkillDefinition[] equipped = new SkillDefinition[EquipSlotCount];

    public SkillDefinition GetEquipped(int index) =>
        equipped != null && index >= 0 && index < equipped.Length ? equipped[index] : null;

    public void SetEquipped(int index, SkillDefinition skill)
    {
        if (index < 0 || index >= EquipSlotCount) throw new ArgumentOutOfRangeException(nameof(index));
        if (equipped == null || equipped.Length != EquipSlotCount) Array.Resize(ref equipped, EquipSlotCount);
        equipped[index] = skill;
    }

    /// <summary>Slot order = priority when several skills could fire: unique, then equip slot 1, then 2.</summary>
    public IEnumerable<SkillDefinition> All()
    {
        if (unique != null) yield return unique;
        for (int i = 0; i < EquipSlotCount; i++)
        {
            var s = GetEquipped(i);
            if (s != null) yield return s;
        }
    }

    /// <summary>Empty when fine; otherwise why the loadout is wrong (wrong category / duplicate).</summary>
    public List<string> Problems()
    {
        var list = new List<string>();
        if (unique != null && unique.category != SkillCategory.Unique)
            list.Add($"'{unique.DisplayName}' is Equipable but sits in the Unique slot.");
        var seen = new HashSet<SkillDefinition>();
        if (unique != null) seen.Add(unique);
        for (int i = 0; i < EquipSlotCount; i++)
        {
            var s = GetEquipped(i);
            if (s == null) continue;
            if (s.category != SkillCategory.Equipable) list.Add($"'{s.DisplayName}' is a Unique skill but sits in equip slot {i + 1}.");
            if (!seen.Add(s)) list.Add($"'{s.DisplayName}' is equipped twice.");
        }
        return list;
    }

    public SkillLoadout Clone() => new SkillLoadout
    {
        unique = unique,
        equipped = equipped != null ? (SkillDefinition[])equipped.Clone() : new SkillDefinition[EquipSlotCount],
    };
}

/// <summary>Per-battle state of one equipped skill (cooldown, uses, trigger memory).</summary>
public class SkillState
{
    public SkillDefinition Definition;
    public HeroCombatant Owner;
    public int Uses;
    public int LastUsedRound = int.MinValue / 2;
    /// <summary>Heroes a condition trigger already fired for (re-armed when they recover).</summary>
    public readonly HashSet<HeroCombatant> FiredFor = new HashSet<HeroCombatant>();
    /// <summary>Free-form memory for triggers and actions; cleared with the cycle (e.g. "full moon already healed").</summary>
    public readonly HashSet<string> Flags = new HashSet<string>();
    /// <summary>Like Flags, but kept for the whole match (e.g. "the 75% HP threshold already fired").</summary>
    public readonly HashSet<string> MatchFlags = new HashSet<string>();

    public bool IsReady(int round) =>
        (Definition.maxUsesPerBattle == 0 || Uses < Definition.maxUsesPerBattle) &&
        (round - LastUsedRound > Definition.cooldownRounds ||
         (Definition.cooldownRounds == 0 && Definition.trigger != null && Definition.trigger.RepeatsInRound));

    /// <summary>New 10-round cycle: uses and "once" memory reset (e.g. Second Wind can fire again).</summary>
    public void ResetForCycle()
    {
        if (!Definition.resetsEachCycle) return;     // e.g. "once per match"
        Uses = 0;
        FiredFor.Clear();
        Flags.Clear();
        Definition.trigger?.OnCycleStart(this);
    }
}

/// <summary>
/// The skills a hero brings into battle. Uses the HeroDefinition's loadout unless this instance overrides it
/// (e.g. an enemy version of a hero with different skills). Can also be changed from code with Equip().
/// </summary>
[RequireComponent(typeof(Hero))]
public class HeroSkills : MonoBehaviour
{
    [Tooltip("Use the loadout below instead of the hero definition's.")]
    [SerializeField] bool overrideLoadout;
    [SerializeField] SkillLoadout loadout = new SkillLoadout();

    readonly List<SkillState> states = new List<SkillState>();
    Hero hero;
    HeroCombatant self;

    public IReadOnlyList<SkillState> States => states;

    /// <summary>Normal attacks made this fight (counts attacks replaced by a skill too). Drives 'every Nth attack'.</summary>
    public int AttacksMade { get; set; }

    /// <summary>The loadout in use (this instance's override, or the definition's).</summary>
    public SkillLoadout Loadout
    {
        get
        {
            if (overrideLoadout) return loadout;
            if (hero == null) hero = GetComponent<Hero>();
            return hero != null && hero.Definition != null ? hero.Definition.skills : loadout;
        }
    }

    void Awake()
    {
        hero = GetComponent<Hero>();
        self = GetComponent<HeroCombatant>();
    }

    /// <summary>Gives this hero its own loadout (copied from the definition the first time).</summary>
    public void Equip(int equipSlot, SkillDefinition skill)
    {
        MakeOverride();
        loadout.SetEquipped(equipSlot, skill);
    }

    public void SetUnique(SkillDefinition skill)
    {
        MakeOverride();
        loadout.unique = skill;
    }

    void MakeOverride()
    {
        if (overrideLoadout) return;
        loadout = Loadout.Clone();
        overrideLoadout = true;
    }

    /// <summary>Fresh cooldowns, uses and trigger memory for a new battle.</summary>
    public void ResetForBattle()
    {
        states.Clear();
        AttacksMade = 0;
        foreach (var def in Loadout.All())
        {
            var s = new SkillState { Definition = def, Owner = self };
            def.trigger?.OnBattleStart(s);
            states.Add(s);
        }
    }

    /// <summary>After something happened in the battle: the first ready skill that reacts, or null.</summary>
    public SkillState ChooseReaction(IBattle battle, out HeroCombatant source)
    {
        source = null;
        foreach (var s in states)
        {
            if (s.Definition.trigger == null || !s.IsReady(battle.Round) || StunRule.Stops(s)) continue;
            if (s.Definition.trigger.CheckReaction(s, battle, out source)) return s;
        }
        return null;
    }

    public void ResetForCycle()
    {
        foreach (var s in states) s.ResetForCycle();
    }

    public void MarkUsed(SkillState s, int round, HeroCombatant source)
    {
        s.Uses++;
        s.LastUsedRound = round;
        if (source != null) s.FiredFor.Add(source);
    }
}
