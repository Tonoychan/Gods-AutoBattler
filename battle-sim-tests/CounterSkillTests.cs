using BattleSim;
using Xunit;

namespace BattleSim.Tests;

/// <summary>The counter skills (2027-01-01): each one switches off the mechanic it answers.</summary>
public class CounterSkillTests
{
    static HeroCombatant Hero(string id) => new(id, new HeroStats(100, 100, 10, 0, 10, 10), 1000);
    static StatusEffectDefinition Fx(EffectKind kind, params StatusEffectComponent[] c)
    {
        var d = new StatusEffectDefinition { kind = kind };
        d.components.AddRange(c);
        return d;
    }
    // isReaction skips the team-only steps (shared damage, counters), so a hit needs no battle
    static int Hit(HeroCombatant a, HeroCombatant t) =>
        Combat.Hit(null!, a, t, 100, new HitSpec { type = DamageType.True, canDodge = false, canCrit = false, isReaction = true }).amount;

    [Fact]
    public void Suppress_switches_off_passive_effects_only()
    {
        var h = Hero("h");
        h.Effects.Apply(Fx(EffectKind.Buff, new StatModifierComponent { percent = 40 }), 3, null);
        h.Effects.Get(h.Effects.Active[0].Definition)!.FromPassive = true;
        h.Effects.Apply(Fx(EffectKind.Buff, new StatModifierComponent { stat = HeroStatType.Defense, percent = 20 }), 3, null);
        Assert.Equal((140, 120), (h.Hero.Stats.attack, h.Hero.Stats.defense));
        h.Effects.Apply(Fx(EffectKind.Debuff, new SuppressPassivesComponent()), 2, null);
        Assert.Equal((100, 120), (h.Hero.Stats.attack, h.Hero.Stats.defense));   // the passive is off, the normal buff stays
    }

    [Fact]
    public void Stalwart_lowers_crits_against_the_hero()
    {
        var h = Hero("h");
        h.Effects.Apply(Fx(EffectKind.Buff, new StalwartComponent { critChance = 10, critDamage = 25 }), 3, null);
        Assert.Equal((-0.10f, -0.25f), (h.Effects.CritChanceAgainst, h.Effects.CritDamageAgainst));
    }

    [Fact]
    public void Piercing_Will_ignores_damage_reduction_and_breaks_immunity()
    {
        HeroCombatant attacker = Hero("a"), tank = Hero("t"), immune = Hero("i");
        tank.Effects.Apply(Fx(EffectKind.Buff, new DamageTakenModifierComponent { percent = -40 }), 3, null);
        immune.Effects.Apply(Fx(EffectKind.Buff, new DamageTakenModifierComponent { percent = -100 }), 3, null);
        Assert.Equal((60, 0), (Hit(attacker, tank), Hit(attacker, immune)));
        attacker.Effects.Apply(Fx(EffectKind.Buff, new PiercingWillComponent { ignorePercent = 50 }), 3, null);
        Assert.Equal((80, 50), (Hit(attacker, tank), Hit(attacker, immune)));   // half ignored
    }

    [Fact]
    public void Soul_Seal_stops_revives_and_saves()
    {
        HeroCombatant owner = Hero("o"), sealedHero = Hero("s");
        sealedHero.Effects.Apply(Fx(EffectKind.Debuff, new SoulSealComponent()), 3, null);
        Assert.True(sealedHero.Effects.BlocksRevive);
        sealedHero.Health.TakeDamage(new DamageResult { type = DamageType.True, amount = 5000 });
        Assert.True(sealedHero.Health.IsDead);
        Assert.False(new ReviveAction { healthPercent = 50 }.CanExecute(new SkillContext { Caster = owner, TriggerSource = sealedHero }));

        var free = Hero("f");
        free.Health.TakeDamage(new DamageResult { type = DamageType.True, amount = 5000 });
        Assert.True(new ReviveAction { healthPercent = 50 }.CanExecute(new SkillContext { Caster = owner, TriggerSource = free }));
    }

    [Fact]
    public void Death_Ward_stops_instant_kills()
    {
        HeroCombatant killer = Hero("k"), warded = Hero("w"), plain = Hero("p");
        foreach (var h in new[] { warded, plain }) h.Health.TakeDamage(new DamageResult { type = DamageType.True, amount = 900 });   // 10% HP left
        warded.Effects.Apply(Fx(EffectKind.Buff, new DeathWardComponent()), 3, null);
        var execute = new ExecuteAction { healthPercent = 20 };
        Assert.True(execute.CanExecute(new SkillContext { Caster = killer, AttackTarget = plain }));
        Assert.False(execute.CanExecute(new SkillContext { Caster = killer, AttackTarget = warded }));
    }

    [Fact]
    public void Damage_reduction_can_wait_for_low_health()
    {
        HeroCombatant a = Hero("a"), h = Hero("h");
        h.Effects.Apply(Fx(EffectKind.Buff, new DamageTakenModifierComponent { percent = -20, belowHealthPercent = 30 }), 3, null);
        Assert.Equal(100, Hit(a, h));
        h.Health.TakeDamage(new DamageResult { type = DamageType.True, amount = 750 });   // 25% HP left
        Assert.Equal(80, Hit(a, h));
    }

    [Fact]
    public void Chilling_Wind_blocks_extra_attacks()
    {
        var h = Hero("h");
        Assert.False(h.Effects.BlocksExtraAttacks);
        h.Effects.Apply(Fx(EffectKind.Debuff, new StatModifierComponent { stat = HeroStatType.Speed, percent = -30 }, new NoExtraAttackComponent()), 2, null);
        Assert.True(h.Effects.BlocksExtraAttacks);
        Assert.Equal(7, h.Hero.Stats.speed);
    }

    [Fact]
    public void Stun_stops_active_and_assault_skills_only()
    {
        var h = Hero("h");
        SkillState Of(SkillType t) => new() { Definition = new SkillDefinition { type = t }, Owner = h };
        Assert.False(StunRule.Stops(Of(SkillType.Active)));   // not stunned yet
        h.Effects.Apply(Fx(EffectKind.Debuff, new SkipTurnComponent()), 2, null);
        Assert.True(h.Effects.IsTurnBlocked);
        Assert.True(StunRule.Stops(Of(SkillType.Active)) && StunRule.Stops(Of(SkillType.Assault)));
        Assert.False(StunRule.Stops(Of(SkillType.Command)) || StunRule.Stops(Of(SkillType.Passive)) || StunRule.Stops(Of(SkillType.None)));
    }
}
