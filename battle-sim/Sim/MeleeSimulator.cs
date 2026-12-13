namespace BattleSim;

/// <summary>
/// Melee-only auto-battle using <see cref="CombatFormulas"/> (no skills, status, summons yet).
/// Step 1b slice 1 — expand toward full BattleManager parity in later slices.
/// </summary>
public static class MeleeSimulator
{
    public static MeleeSimResult Run(MeleeSimRequest req)
    {
        var res = new MeleeSimResult { Log = req.KeepLog ? [] : null };
        if (req.Left.Count == 0 || req.Right.Count == 0) return res;

        var rng = new Random(req.Seed);
        SimRng.Current = rng;
        res.Seed = req.Seed;

        foreach (var u in req.Left.Concat(req.Right)) u.PrepareForSim();

        void Log(string line) => res.Log?.Add(line);
        var battle = new SimMeleeBattle(req.Left, req.Right, Log);

        int round = 0;
        for (; round < req.MaxRounds; round++)
        {
            if (!AnyAlive(req.Left) || !AnyAlive(req.Right)) break;

            var order = req.Left.Where(u => u.IsAlive).Concat(req.Right.Where(u => u.IsAlive)).ToList();
            SortTurnOrder(order, rng);

            foreach (var actor in order)
            {
                if (!actor.IsAlive) continue;
                var enemies = actor.IsLeft ? req.Right : req.Left;
                var target = PickTarget(actor, enemies.Where(e => e.IsAlive).ToList(), req.Targeting, rng);
                if (target == null) continue;

                float raw = CombatFormulas.RawDamage(actor.Stats, DamageType.Physical);
                Log($"{actor.Id} attacks {target.Id}");
                CombatHit.Hit(battle, actor, target, raw,
                    new SimHitSpec
                    {
                        type = DamageType.Physical,
                        canDodge = true,
                        canCrit = true,
                        rng = rng,
                        onApplied = r => CombatHit.LogDamage(battle, target, r, "  "),
                    });
                actor.SyncHpFromHealth();
                target.SyncHpFromHealth();
                if (!AnyAlive(req.Left) || !AnyAlive(req.Right)) break;
            }
        }

        res.Rounds = round;
        res.LeftAlive = req.Left.Count(u => u.IsAlive);
        res.RightAlive = req.Right.Count(u => u.IsAlive);
        res.RightHp = req.Right.Where(u => u.IsAlive).Sum(u => (long)u.Health.Current);
        res.Outcome = ResolveOutcome(req, res);
        return res;
    }

    static SimOutcome ResolveOutcome(MeleeSimRequest req, MeleeSimResult res)
    {
        bool left = AnyAlive(req.Left);
        bool right = AnyAlive(req.Right);
        if (left && !right) return SimOutcome.LeftWon;
        if (right && !left) return SimOutcome.RightWon;
        if (left && right) return SimOutcome.Draw;
        if (!req.DecideByHealth) return SimOutcome.Draw;
        long lHp = req.Left.Where(u => u.IsAlive).Sum(u => (long)u.Health.Current);
        long rHp = req.Right.Where(u => u.IsAlive).Sum(u => (long)u.Health.Current);
        if (lHp > rHp) return SimOutcome.LeftWon;
        if (rHp > lHp) return SimOutcome.RightWon;
        return SimOutcome.Draw;
    }

    static bool AnyAlive(IEnumerable<FightUnit> team) => team.Any(u => u.IsAlive);

    static void SortTurnOrder(List<FightUnit> units, Random rng)
    {
        var tie = units.ToDictionary(u => u, _ => rng.Next());
        units.Sort((a, b) =>
        {
            int c = b.Stats.speed.CompareTo(a.Stats.speed);
            if (c != 0) return c;
            c = b.Stats.luck.CompareTo(a.Stats.luck);
            if (c != 0) return c;
            return tie[a].CompareTo(tie[b]);
        });
    }

    static FightUnit? PickTarget(FightUnit actor, List<FightUnit> living, SimTargetRule rule, Random rng)
    {
        if (living.Count == 0) return null;
        return rule switch
        {
            SimTargetRule.LowestHealth => living.OrderBy(u => u.Health.Current).First(),
            SimTargetRule.FrontLine => PickFrontLine(actor, living, rng),
            _ => living[rng.Next(living.Count)],
        };
    }

    static FightUnit PickFrontLine(FightUnit actor, List<FightUnit> living, Random rng)
    {
        int front = living.Min(u => u.Column);
        var row = living.Where(u => u.Column == front).ToList();
        return row[rng.Next(row.Count)];
    }
}