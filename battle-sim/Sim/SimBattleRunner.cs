using UnityEngine;

namespace BattleSim;

/// <summary>Synchronous port of <see cref="BattleManager.RunBattle"/> / RunInstant (step 1b.4).</summary>
public sealed class SimBattleRunner : IBattle
{
    public enum Outcome { None, LeftWon, RightWon, Draw }

    public enum TargetRule { Random, LowestHealth, Nearest, FrontLine }

    public enum AttackMode { Melee, Ranged, BestDamage, Alternate }

    readonly List<HeroCombatant> left;
    readonly List<HeroCombatant> right;
    readonly List<string>? log;
    readonly List<HeroCombatant> extraAttacks = new();
    readonly Dictionary<HeroCombatant, int> turnsTaken = new();

    public int Round { get; private set; }
    public int MaxRounds { get; set; } = 50;
    public int CycleLength { get; set; } = 10;
    public bool DecideByHealth { get; set; } = true;
    public TargetRule Targeting { get; set; } = TargetRule.FrontLine;
    public AttackMode Attacks { get; set; } = AttackMode.Melee;
    public float MeleePower { get; set; } = 1f;
    public float BeamPower { get; set; } = 1f;
    public bool VerboseLog { get; set; }
    public int Seed { get; set; }
    public Outcome LastOutcome { get; private set; } = Outcome.None;

    public int CycleRound => Round <= 0 ? 0 : (Round - 1) % CycleLength + 1;
    public int Cycle => Round <= 0 ? 0 : (Round - 1) / CycleLength + 1;

    IEnumerable<HeroCombatant> Everyone => left.Concat(right).Where(c => c != null);

    public SimBattleRunner(List<HeroCombatant> left, List<HeroCombatant> right, List<string>? log = null)
    {
        this.left = left;
        this.right = right;
        this.log = log;
    }

    public SimBattleResult Run(int? seed = null)
    {
        var res = new SimBattleResult { Log = log };
        if (left.Count == 0 || right.Count == 0)
        {
            LastOutcome = Outcome.None;
            res.Outcome = LastOutcome;
            return res;
        }

        Seed = seed ?? Environment.TickCount;
        SimRng.Current = new Random(Seed);
        res.Seed = Seed;
        extraAttacks.Clear();
        turnsTaken.Clear();
        Round = 0;
        LastOutcome = Outcome.Draw;

        foreach (var c in Everyone) c.ResetForBattle();

        Log("");
        Log($"<b>══════ Fight · {left.Count}v{right.Count} ══════</b>");
        foreach (var c in left) Log("  " + Describe(c));
        foreach (var c in right) Log("  " + Describe(c));

        bool? leftWon = null;
        while (leftWon == null && Round < MaxRounds)
        {
            Round++;
            if (CycleRound == 1 && Round > 1) StartNewCycle();

            var order = Everyone.Where(c => !c.Health.IsDead && !c.IsSummon).ToList();
            CombatFormulas.SortByTurnOrder(order);
            Log($"<b>Round {Round}</b>" + (Round > CycleLength ? $" <color=#9aa4b5>· cycle {Cycle}, round {CycleRound}/{CycleLength}</color>" : ""));
            UpdateFormationRows();

            foreach (var actor in order)
            {
                if (actor.Health.IsDead) continue;
                actor.Effects.NoteTurn();
                if (actor.Effects.TryBlockTurn(out _))
                {
                    Log($"  {NameOf(actor)} loses the turn");
                    continue;
                }
                if (actor.IsDummy)
                {
                    Log($"  {NameOf(actor)} stands still (dummy)");
                    continue;
                }

                TakeTurn(actor);
                if ((leftWon = Winner()) != null) break;

                RunExtraAttacks();
                if ((leftWon = Winner()) != null) break;
            }
            if (leftWon != null) break;
        }

        if (leftWon != null)
        {
            LastOutcome = leftWon.Value ? Outcome.LeftWon : Outcome.RightWon;
            Log($"<b>{(leftWon.Value ? "Left" : "Right")} wins</b> in {Round} round(s)");
        }
        else
        {
            int lHp = TeamHealth(true), rHp = TeamHealth(false);
            if (DecideByHealth && lHp != rHp)
            {
                LastOutcome = lHp > rHp ? Outcome.LeftWon : Outcome.RightWon;
                Log($"<b>Time's up</b>: {(lHp > rHp ? "Left" : "Right")} wins on HP ({lHp} vs {rHp})");
            }
            else
            {
                LastOutcome = Outcome.Draw;
                Log($"<b>Draw</b> after {Round} rounds");
            }
        }

        res.Outcome = LastOutcome;
        res.Rounds = Round;
        res.LeftAlive = left.Count(c => !c.Health.IsDead && !c.IsSummon);
        res.RightAlive = right.Count(c => !c.Health.IsDead && !c.IsSummon);
        res.RightHp = right.Where(c => !c.Health.IsDead).Sum(c => (long)c.Health.Current);
        return res;
    }

    void TakeTurn(HeroCombatant attacker)
    {
        var skills = attacker.Skills;
        if (!attacker.Effects.IsSilenced)
        {
            foreach (var state in skills.States.ToList())
            {
                if (attacker.Health.IsDead || Winner() != null) return;
                var trigger = state.Definition.trigger;
                if (trigger == null || !state.IsReady(Round)) continue;
                if (!trigger.CheckOnTurn(state, this, SimRng.Current, out var source)) continue;
                if (TryUseSkill(attacker, state, source, null))
                {
                    if (trigger.ReplacesAttack) return;
                }
            }
        }

        NormalAttack(attacker);
    }

    void NormalAttack(HeroCombatant attacker)
    {
        if (attacker.Health.IsDead || Winner() != null) return;
        if (attacker.Effects.IsDisarmed)
        {
            Log($"  {NameOf(attacker)} is disarmed");
            return;
        }

        var defender = PickTarget(attacker);
        if (defender == null) return;
        attacker.Skills.AttacksMade++;
        BasicAttack(attacker, defender);

        if (attacker.Effects.IsSilenced) return;
        foreach (var state in attacker.Skills.States.ToList())
        {
            if (attacker.Health.IsDead || Winner() != null) return;
            var trigger = state.Definition.trigger;
            if (trigger == null || !state.IsReady(Round)) continue;
            if (!trigger.CheckAfterAttack(state, this, SimRng.Current, defender, out var source)) continue;
            TryUseSkill(attacker, state, source, defender);
        }
    }

    void BasicAttack(HeroCombatant attacker, HeroCombatant defender)
    {
        bool beam = UsesBeam(attacker, defender);
        var type = beam ? DamageType.Magical : DamageType.Physical;
        float raw = CombatFormulas.RawDamage(attacker.Hero.Stats, type) * (beam ? BeamPower : MeleePower);
        Log($"  {NameOf(attacker)} attacks {NameOf(defender)}");
        var spec = HitSpec.Normal(type);
        spec.rng = SimRng.Current;
        spec.onApplied = r => Combat.LogDamage(this, defender, r, "    ");
        Combat.Hit(this, attacker, defender, raw, spec);
    }

    bool TryUseSkill(HeroCombatant caster, SkillState state, HeroCombatant? source, HeroCombatant? attackTarget)
    {
        var ctx = new SkillContext
        {
            Battle = this,
            Caster = caster,
            Skill = state.Definition,
            TriggerSource = source,
            AttackTarget = attackTarget,
            State = state,
            Rng = SimRng.Current,
        };
        var targets = state.Definition.targeting.Resolve(ctx);
        if (targets.Count == 0 || state.Definition.actions.Any(a => a != null && !a.CanExecute(ctx)))
        {
            if (VerboseLog) Log($"  · {state.Definition.DisplayName} ({NameOf(caster)}): no valid target");
            return false;
        }

        caster.Skills.MarkUsed(state, Round, source);
        if (state.Definition.trigger != null && state.Definition.trigger.IsPassive)
        {
            foreach (var t in targets)
                foreach (var action in state.Definition.actions)
                    action?.Execute(ctx, t);
            return true;
        }

        Log($"  {NameOf(caster)} uses <color=#{ColorUtility.ToHtmlStringRGB(state.Definition.color)}><b>{state.Definition.DisplayName}</b></color>");
        foreach (var t in targets)
            foreach (var action in state.Definition.actions)
                action?.Execute(ctx, t);
        return true;
    }

    void RunExtraAttacks()
    {
        while (extraAttacks.Count > 0 && Winner() == null)
        {
            var h = extraAttacks[0];
            extraAttacks.RemoveAt(0);
            if (h == null || h.Health.IsDead || h.IsSummon || h.IsDummy) continue;
            if (h.Effects.IsTurnBlocked) continue;
            Log($"  {NameOf(h)} makes an <color=#ffd27a>extra attack</color>");
            NormalAttack(h);
        }
    }

    void StartNewCycle()
    {
        Log($"<b><color=#ffd27a>══ Cycle {Cycle} begins</color></b>");
        foreach (var c in Everyone)
        {
            c.Effects.ClearForCycle();
            c.Skills.ResetForCycle();
        }
    }

    void UpdateFormationRows()
    {
        foreach (var team in new[] { left, right })
        {
            var grid = team.Where(c => c.OnGrid).ToList();
            var alive = grid.Where(c => !c.Health.IsDead).ToList();
            if (alive.Count == 0) continue;
            int front = alive.Min(c => c.GridCell.x);
            foreach (var c in grid)
                c.Row = c.GridCell.x == front ? FormationRow.Front : FormationRow.Back;
        }
    }

    bool? Winner()
    {
        if (!right.Any(c => !c.IsSummon && !c.Health.IsDead)) return true;
        if (!left.Any(c => !c.IsSummon && !c.Health.IsDead)) return false;
        return null;
    }

    int TeamHealth(bool isLeft) =>
        (isLeft ? left : right).Where(c => !c.IsSummon && !c.Health.IsDead).Sum(c => c.Health.Current);

    HeroCombatant? PickTarget(HeroCombatant attacker)
    {
        var alive = EnemiesOf(attacker).Where(c => !c.Health.IsDead && (!c.IsSummon || c.Effects.IsTaunting)).ToList();
        if (alive.Count == 0) return null;
        var pick = PickFrom(attacker, alive);
        var guard = GuardOf(pick);
        if (guard != pick) Log($"  {NameOf(guard)} steps in front of {NameOf(pick)}");
        return guard;
    }

    HeroCombatant PickFrom(HeroCombatant attacker, List<HeroCombatant> alive)
    {
        var taunters = alive.Where(c => c.Effects.IsTaunting).ToList();
        if (taunters.Count > 0) alive = taunters;
        return Targeting switch
        {
            TargetRule.LowestHealth => alive.OrderBy(c => c.Health.Current).ThenBy(_ => BattleRandom.Value).First(),
            TargetRule.Nearest => alive.OrderBy(c => MathF.Abs(c.PositionX - attacker.PositionX)).First(),
            TargetRule.FrontLine => FrontLineOf(alive, attacker),
            _ => alive[BattleRandom.Range(0, alive.Count)],
        };
    }

    static HeroCombatant FrontLineOf(List<HeroCombatant> alive, HeroCombatant attacker)
    {
        var onGrid = alive.Where(c => c.OnGrid).ToList();
        List<HeroCombatant> front;
        if (onGrid.Count > 0)
        {
            int col = onGrid.Min(c => c.GridCell.x);
            front = onGrid.Where(c => c.GridCell.x == col).ToList();
            front.AddRange(alive.Where(c => !c.OnGrid));
        }
        else
        {
            front = alive.Where(c => c.Row == FormationRow.Front).ToList();
            if (front.Count == 0) front = alive;
        }
        return front[BattleRandom.Range(0, front.Count)];
    }

    bool UsesBeam(HeroCombatant attacker, HeroCombatant defender)
    {
        turnsTaken.TryGetValue(attacker, out int n);
        turnsTaken[attacker] = n + 1;
        return Attacks switch
        {
            AttackMode.Ranged => true,
            AttackMode.BestDamage => PrefersBeam(attacker, defender),
            AttackMode.Alternate => n % 2 == 1,
            _ => false,
        };
    }

    static bool PrefersBeam(HeroCombatant attacker, HeroCombatant defender)
    {
        var a = attacker.Hero.Stats;
        var d = defender.Hero.Stats;
        float melee = a.attack * CombatFormulas.DamageTakenMultiplier(d, DamageType.Physical);
        float magic = a.intelligence * CombatFormulas.DamageTakenMultiplier(d, DamageType.Magical);
        return magic > melee;
    }

    static string Describe(HeroCombatant c) =>
        $"{c.Hero.DisplayName} {c.Health.Current}/{c.Health.Max} ATK {c.Hero.Stats.attack} SPD {c.Hero.Stats.speed}";

    // ---- IBattle ----
    public IEnumerable<HeroCombatant> TeamOf(HeroCombatant hero) => left.Contains(hero) ? left : right.Contains(hero) ? right : Enumerable.Empty<HeroCombatant>();
    public IEnumerable<HeroCombatant> EnemiesOf(HeroCombatant hero) => left.Contains(hero) ? right : right.Contains(hero) ? left : Enumerable.Empty<HeroCombatant>();

    public HeroCombatant PickDefaultTarget(HeroCombatant attacker, IReadOnlyList<HeroCombatant> candidates) =>
        PickFrom(attacker, candidates.Where(c => c != null && !c.Health.IsDead).ToList());

    public void Log(string line)
    {
        if (log != null && line != null) log.Add(line);
    }

    public string NameOf(HeroCombatant hero) => hero.Hero.DisplayName;

    public HeroCombatant GuardOf(HeroCombatant target)
    {
        if (target == null) return null!;
        var guard = TeamOf(target).FirstOrDefault(c => c != target && !c.Health.IsDead && c.Effects.Guards(target));
        return guard ?? target;
    }

    public void GrantExtraAttack(HeroCombatant hero)
    {
        if (hero != null) extraAttacks.Add(hero);
    }

    public bool HasLiveSummon(HeroCombatant owner, GameObject prefab) => false;

    public HeroCombatant? Summon(HeroCombatant owner, GameObject prefab, int maxHealth, int lifetimeRounds, Vector2 offset) => null;
}

public sealed class SimBattleResult
{
    public SimBattleRunner.Outcome Outcome { get; set; }
    public int Seed { get; set; }
    public int Rounds { get; set; }
    public int LeftAlive { get; set; }
    public int RightAlive { get; set; }
    public long RightHp { get; set; }
    public List<string>? Log { get; set; }
    public bool LeftWon => Outcome == SimBattleRunner.Outcome.LeftWon;
}