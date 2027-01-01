using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Why a campaign fight was lost and what to do (Docs/RetentionPlan.md step 6), read from the two teams as they started:
/// a level gap, an enemy trick one of the 7 counter skills answers, a healer in the front row, upgrades waiting.
/// The most useful first; the result screen shows the first two, each with a GO.
/// </summary>
public static class DefeatAdvice
{
    public enum Go { Heroes, Skills, Lineup, Summon }
    public readonly struct Tip
    {
        public readonly string text;
        public readonly Go go;
        public Tip(string text, Go go) { this.text = text; this.go = go; }
    }

    /// <summary>An enemy trick and the counter skill that answers it (the skill asset names, as the catalog knows them).</summary>
    enum Trick { Revive, Execute, Taunt, Crit, ExtraAttack, DamageReduction, Passive }
    static readonly Dictionary<Trick, (string skill, string what)> Counters = new()
    {
        [Trick.Revive] = ("61_SoulSeal", "revives its heroes"),
        [Trick.Execute] = ("62_DeathWard", "finishes heroes off at once"),
        [Trick.Taunt] = ("63_KeenSight", "hides behind taunts and summons"),
        [Trick.Crit] = ("64_Stalwart", "hits with big crits"),
        [Trick.ExtraAttack] = ("65_ChillingWind", "gets extra attacks"),
        [Trick.DamageReduction] = ("66_PiercingWill", "shrugs off damage"),
        [Trick.Passive] = ("67_Suppress", "leans on passive skills"),
    };

    public static List<Tip> For(IEnumerable<HeroCombatant> mine, IEnumerable<HeroCombatant> theirs)
    {
        var me = mine.Where(c => c != null && !c.IsSummon && c.Hero != null).ToList();
        var foe = theirs.Where(c => c != null && !c.IsSummon && c.Hero != null).ToList();
        var tips = new List<Tip>();
        if (me.Count == 0 || foe.Count == 0) return tips;

        // 1. a power gap: the surest reason (campaign enemies have set stats and no real level, so power, not levels)
        int myPower = me.Sum(Power), theirPower = foe.Sum(Power);
        if (theirPower > myPower * 1.15f)
            tips.Add(new Tip($"The enemy team has {theirPower:N0} power, yours {myPower:N0}: level up your heroes.", Go.Heroes));

        // 2. the enemy's main trick, when no hero of mine carries its counter
        var mySkills = me.SelectMany(c => c.Skills.Loadout.All()).Where(s => s != null).Select(s => s.name).ToHashSet();   // scaled copies keep the asset name
        var trick = foe.SelectMany(c => c.Skills.Loadout.All()).Where(s => s != null).SelectMany(Tricks)
            .GroupBy(t => t).OrderByDescending(g => g.Count()).Select(g => g.Key).Cast<Trick?>()
            .FirstOrDefault(t => !mySkills.Contains(Counters[t!.Value].skill));
        if (trick is { } t)
        {
            var (skill, what) = Counters[t];
            var def = GameCatalog.Instance != null ? GameCatalog.Instance.Skill(skill) : null;
            string name = def != null ? def.DisplayName : skill;
            bool have = PlayerInventory.Current.OwnsSkill(skill);
            tips.Add(new Tip($"The enemy {what}: {(have ? "equip" : "summon for")} {name}.", have ? Go.Lineup : Go.Summon));
        }

        // 3. a healer in the front row while someone stands behind
        int front = me.Min(c => c.GridCell.x);
        var healer = me.FirstOrDefault(c => c.Hero.Definition != null && c.Hero.Definition.role == HeroRole.Healer && c.GridCell.x == front);
        if (healer != null && me.Any(c => c.GridCell.x > front && c.Hero.Definition != null && c.Hero.Definition.role != HeroRole.Healer))
            tips.Add(new Tip($"{healer.Hero.DisplayName}, your healer, stood in the front row: put a tank there.", Go.Lineup));

        // 4. upgrades waiting
        var heroes = PlayerHeroes.Current;
        var starUp = me.FirstOrDefault(c => c.Hero.Definition != null && heroes.CanStarUp(c.Hero.Definition.name));
        if (starUp != null) tips.Add(new Tip($"{starUp.Hero.DisplayName} can star up now.", Go.Heroes));
        if (mySkills.Any(heroes.CanUpgradeSkill)) tips.Add(new Tip("A skill in your team can be upgraded now.", Go.Skills));
        return tips;
    }

    /// <summary>On the Town's power scale (PlayerPower): health plus the stats, as the fight started.</summary>
    static int Power(HeroCombatant c)
    {
        var s = c.Hero.BaseStats;
        return c.Health.Max + PlayerPower.HeroStatWeight * (s.attack + s.defense + s.speed + s.armour + s.intelligence + s.luck);
    }

    static IEnumerable<Trick> Tricks(SkillDefinition s)
    {
        if (s.type == SkillType.Passive || s.passiveEffect != null) yield return Trick.Passive;
        foreach (var a in s.actions)
        {
            switch (a)
            {
                case ReviveAction: yield return Trick.Revive; break;
                case ExecuteAction: yield return Trick.Execute; break;
                case SummonAction: yield return Trick.Taunt; break;
                case ExtraAttackAction: yield return Trick.ExtraAttack; break;
                case ApplyEffectAction e when e.effect != null:
                    foreach (var t in EffectTricks(e.effect)) yield return t;
                    break;
            }
        }
        if (s.passiveEffect != null) foreach (var t in EffectTricks(s.passiveEffect)) yield return t;
    }

    static IEnumerable<Trick> EffectTricks(StatusEffectDefinition e)
    {
        foreach (var c in e.components)
        {
            switch (c)
            {
                case TauntComponent or GuardCasterComponent: yield return Trick.Taunt; break;
                case GuaranteedCritComponent: yield return Trick.Crit; break;
                case CritModifierComponent m when m.critChance > 0 || m.critDamage > 0: yield return Trick.Crit; break;
                case DamageTakenModifierComponent d when d.percent < 0: yield return Trick.DamageReduction; break;
                case ImmunityComponent: yield return Trick.DamageReduction; break;
            }
        }
    }
}
