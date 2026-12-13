namespace BattleSim;

/// <summary>Quick sanity checks for the ported Combat.Hit pipeline (run from tests or a dev harness).</summary>
public static class CombatPipelineCheck
{
    public static bool RunAll()
    {
        return ShieldAbsorbs() && ThornsReflect() && LifestealHeals() && SkillDamageActionRuns() && TurnLoopResolves();
    }

    static bool TurnLoopResolves()
    {
        var fast = new HeroCombatant("a", new HeroStats(50, 5, 20, 0, 10, 10), 100, column: 0);
        var slow = new HeroCombatant("b", new HeroStats(30, 5, 5, 0, 10, 10), 100, column: 0);
        var res = QuickBattleSim.Run(new List<HeroCombatant> { fast }, new List<HeroCombatant> { slow }, 42, maxRounds: 20);
        return res.LeftWon && res.Rounds > 0 && res.Rounds <= 20;
    }

    static bool ShieldAbsorbs()
    {
        var battle = new SimMeleeBattle([], [], _ => { });
        var target = Unit("t", hp: 100, shield: 30);
        target.PrepareForSim();
        var r = CombatHit.Hit(battle, null, target, 50,
            new SimHitSpec { type = DamageType.True, canDodge = false, canCrit = false });
        return r.absorbed == 30 && target.Health.Current == 80 && target.Health.Shield == 0;
    }

    static bool ThornsReflect()
    {
        var log = new List<string>();
        var atk = Unit("atk", left: true, atk: 100, hp: 200);
        var def = Unit("def", left: false, def: 0, hp: 500);
        def.Effects.reflectPercent = 25f;
        var left = new List<FightUnit> { atk };
        var right = new List<FightUnit> { def };
        atk.PrepareForSim();
        def.PrepareForSim();
        var battle = new SimMeleeBattle(left, right, log.Add);
        CombatHit.Hit(battle, atk, def, 100,
            new SimHitSpec { type = DamageType.True, canDodge = false, canCrit = false });
        return atk.Health.Current < 200 && log.Any(l => l.Contains("thorns"));
    }

    static bool LifestealHeals()
    {
        var atk = Unit("atk", left: true, atk: 100, hp: 50, maxHp: 100);
        var def = Unit("def", left: false, hp: 500);
        atk.Effects.lifestealPercent = 50f;
        atk.PrepareForSim();
        def.PrepareForSim();
        var battle = new SimMeleeBattle([atk], [def], _ => { });
        CombatHit.Hit(battle, atk, def, 40,
            new SimHitSpec { type = DamageType.True, canDodge = false, canCrit = false });
        return def.Health.Current == 460 && atk.Health.Current == 70;
    }

    static bool SkillDamageActionRuns()
    {
        var atk = new HeroCombatant("atk", new HeroStats(100, 10, 10, 0, 10, 10), 200, 200);
        var def = new HeroCombatant("def", new HeroStats(10, 5, 10, 0, 10, 10), 500, 500);
        var left = new List<HeroCombatant> { atk };
        var right = new List<HeroCombatant> { def };
        var battle = new SimInstantBattle(left, right);
        var skill = new SkillDefinition
        {
            displayName = "Test Bolt",
            actions = { new DamageAction { amount = new SkillAmount(ValueSource.CasterStat, HeroStatType.Attack, 1f), canDodge = false, canCrit = false } },
        };
        SkillExecutor.ExecuteInstant(skill, battle, atk, new[] { def });
        return def.Health.Current < 500;
    }

    static FightUnit Unit(string id, bool left = true, int hp = 100, int maxHp = 0, int shield = 0, int atk = 10, int def = 10) =>
        new()
        {
            Id = id,
            IsLeft = left,
            Hp = hp,
            MaxHp = maxHp > 0 ? maxHp : hp,
            Shield = shield,
            Stats = new HeroStats(atk, def, 10, 0, 10, 10),
        };
}