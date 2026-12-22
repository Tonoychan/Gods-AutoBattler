namespace BattleSim;

/// <summary>Server-side counterpart to Unity <c>QuickBattle.Run</c> (hero combatants already built).</summary>
public static class QuickBattleSim
{
    public static SimBattleResult Run(
        List<HeroCombatant> left,
        List<HeroCombatant> right,
        int seed,
        bool keepLog = false,
        int maxRounds = 30,
        SimBattleRunner.TargetRule targeting = SimBattleRunner.TargetRule.FrontLine)
    {
        var lines = keepLog ? new List<string>() : null;
        var battle = new SimBattleRunner(left, right, lines)
        {
            MaxRounds = maxRounds,
            DecideByHealth = true,
            Targeting = targeting,
        };
        return battle.Run(seed);
    }

    public static SimBattleResult RunMelee(
        List<FightUnit> leftUnits,
        List<FightUnit> rightUnits,
        MeleeSimRequest options,
        HeroCombatCatalog? heroCatalog = null,
        SkillCombatCatalog? skillCatalog = null)
    {
        heroCatalog ??= HeroCombatCatalog.Load(HeroCombatCatalog.ResolveDefaultDataPath());
        skillCatalog ??= SkillCombatCatalog.LoadDefault();
        var left = UnitsToCombatants(leftUnits, true, heroCatalog, skillCatalog);
        var right = UnitsToCombatants(rightUnits, false, heroCatalog, skillCatalog);
        var lines = options.KeepLog ? new List<string>() : null;
        var battle = new SimBattleRunner(left, right, lines)
        {
            MaxRounds = options.MaxRounds,
            DecideByHealth = true,
            Targeting = SimBattleRunner.TargetRule.FrontLine,
            HeroCatalog = heroCatalog,
        };
        List<HeroCombatant> units = left.ToList(), foes = right.ToList();   // the fight adds summons to its teams
        var record = new MatchRecord
        {
            seed = options.Seed, maxRounds = options.MaxRounds,
            left = leftUnits.Select(MatchUnit.Of).ToList(), right = rightUnits.Select(MatchUnit.Of).ToList(),
        };
        var res = battle.Run(options.Seed);
        record.outcome = res.Outcome.ToString();
        record.rounds = res.Rounds;
        record.leftHp = units.Select(c => Math.Max(0, c.Health.Current)).ToList();
        record.rightHp = foes.Select(c => Math.Max(0, c.Health.Current)).ToList();
        res.Record = record;
        for (int i = 0; i < units.Count; i++)
            if (units[i].Health.IsDead) res.LeftFallen.Add(leftUnits[i].HeroId ?? leftUnits[i].Id);
        return res;
    }

    static List<HeroCombatant> UnitsToCombatants(
        List<FightUnit> units,
        bool isLeft,
        HeroCombatCatalog heroCatalog,
        SkillCombatCatalog skillCatalog)
    {
        var list = new List<HeroCombatant>();
        foreach (var u in units)
        {
            u.PrepareForSim();
            var c = new HeroCombatant(u.Id, u.Stats, u.MaxHp, u.Hp, u.Column)
            {
                GridCell = new UnityEngine.Vector2Int(u.Column, u.Row),
                IsSummon = u.IsSummon,
            };
            var fx = c.Effects.Modifiers;
            fx.lifestealPercent = u.Effects.lifestealPercent;
            fx.reflectPercent = u.Effects.reflectPercent;
            fx.counterChancePercent = u.Effects.counterChancePercent;
            fx.counterPower = u.Effects.counterPower;
            fx.shareDamagePercent = u.Effects.shareDamagePercent;
            c.Effects.Rules = u.Rules;
            if (u.Shield > 0) c.Health.Reset(u.MaxHp, u.Hp, u.Shield);
            HeroCombatEntry? heroEntry = null;
            if (!string.IsNullOrWhiteSpace(u.HeroId))
                heroCatalog.TryGet(u.HeroId, out heroEntry);
            if (u.UseUnique && string.IsNullOrWhiteSpace(u.UniqueSkillId)) u.UniqueSkillId = heroEntry?.UniqueSkillId;   // the record must name it, or a replay fights without it
            CombatantSkillsFactory.ApplyLoadout(u, c, heroEntry, skillCatalog);
            list.Add(c);
        }
        return list;
    }
}