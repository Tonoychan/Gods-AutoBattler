using BattleSim;
using Xunit;

namespace BattleSim.Tests;

public class BuffPowerTests
{
    [Fact]
    public void Weaken_buffs_halves_buffs_not_debuffs()
    {
        var hero = new HeroCombatant("Zeus", new HeroStats(100, 100, 10, 0, 10, 10), 1000);
        var atkUp = new StatusEffectDefinition { kind = EffectKind.Buff, components = { new StatModifierComponent { percent = 40 } } };
        var defDown = new StatusEffectDefinition { kind = EffectKind.Debuff, components = { new StatModifierComponent { stat = HeroStatType.Defense, percent = -20 } } };
        var curse = new StatusEffectDefinition { kind = EffectKind.Debuff, components = { new BuffPowerComponent { percent = -50 } } };

        hero.Effects.Apply(atkUp, 3, null);
        hero.Effects.Apply(defDown, 3, null);
        Assert.Equal((140, 80), (hero.Hero.Stats.attack, hero.Hero.Stats.defense));

        hero.Effects.Apply(curse, 3, null);
        Assert.Equal((120, 80), (hero.Hero.Stats.attack, hero.Hero.Stats.defense));   // buff halved, debuff untouched
    }
}
