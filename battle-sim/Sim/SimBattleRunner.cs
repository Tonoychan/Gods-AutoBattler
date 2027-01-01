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
    readonly HashSet<HeroCombatant> announcedDead = new();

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
    public HeroCombatCatalog? HeroCatalog { get; set; }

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
        pendingSkills.Clear();
        turnsTaken.Clear();
        announcedDead.Clear();
        summons.Clear();
        sweptLeft = sweptRight = false;
        Round = 0;
        LastOutcome = Outcome.Draw;

        foreach (var c in Everyone)
        {
            if (c.OnGrid) PlaceOnGrid(c, left.Contains(c));
            c.ResetForBattle();
            var hero = c;
            c.Health.LethalDamageInterceptor = _ => TrySaveFromDeath(hero);
        }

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
            RoundStartSkills(order);
            if ((leftWon = Winner()) != null) break;

            foreach (var actor in order)
            {
                if (actor.Health.IsDead) continue;
                actor.Effects.NoteTurn();
                if (actor.Effects.TryBlockTurn(out var blocker))
                {
                    Log($"  {NameOf(actor)} loses the turn <color=#9aa4b5>({blocker?.ColoredName})</color>");
                    continue;
                }
                if (actor.Effects.IsBound)
                {
                    Log($"  {NameOf(actor)} is bound and can't act");
                    continue;
                }
                if (actor.IsDummy)
                {
                    Log($"  {NameOf(actor)} stands still (dummy)");
                    continue;
                }

                TakeTurn(actor);
                AnnounceDeaths();
                if ((leftWon = Winner()) != null) break;

                RunExtraAttacks();
                AnnounceDeaths();
                if ((leftWon = Winner()) != null) break;
                ResolveReactions();
                AnnounceDeaths();
                if ((leftWon = Winner()) != null) break;
            }
            if (leftWon != null) break;

            RoundEndSkills(order);
            RoundHeals();
            if ((leftWon = Winner()) != null) break;
            if (TickEffectsEndOfRound())
            {
                AnnounceDeaths();
                AgeSummons();
                AnnounceDeaths();
                if ((leftWon = Winner()) != null) break;
                ResolveReactions();
                AnnounceDeaths();
                leftWon = Winner();
            }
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
        res.RightHp = right.Where(c => !c.Health.IsDead && !c.IsSummon).Sum(c => (long)c.Health.Current);   // as Unity: summons don't count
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
                if (!TryUseSkill(attacker, state, source, null)) continue;
                AnnounceDeaths();
                ResolveReactions();
                if (trigger.ReplacesAttack)
                {
                    skills.AttacksMade++;   // a replaced attack still counts for "every Nth attack"
                    return;
                }
            }
        }

        NormalAttack(attacker);
    }

    /// <summary>A Mirror / With Attack skill rolled before the attack: it lands on the same hit.</summary>
    sealed record MirrorStrike(SkillState State, SkillContext Ctx, List<HeroCombatant> Targets);

    void NormalAttack(HeroCombatant attacker)
    {
        if (attacker.Health.IsDead || Winner() != null) return;
        if (attacker.Effects.IsDisarmed)
        {
            Log($"  {NameOf(attacker)} is disarmed");
            return;
        }

        var skills = attacker.Skills;
        bool silenced = attacker.Effects.IsSilenced;
        var defender = PickTarget(attacker);
        if (defender == null) return;
        // a confused hit on its own side carries no skills
        if (!EnemiesOf(attacker).Contains(defender)) { skills.AttacksMade++; BasicAttack(attacker, defender, null); return; }

        float factor = 1f;
        if (!defender.IsSummon && !attacker.Effects.IgnoresTaunt) defender = Combat.Intercept(this, defender, out factor);
        skills.AttacksMade++;
        var mirrors = new List<MirrorStrike>();
        if (!silenced)
            foreach (var state in skills.States)
            {
                var trigger = state.Definition.trigger;
                if ((state.Definition.delivery != SkillDelivery.Mirror && state.Definition.delivery != SkillDelivery.WithAttack) || trigger == null || !state.IsReady(Round)) continue;
                if (!trigger.CheckAfterAttack(state, this, SimRng.Current, defender, out var source)) continue;
                var ctx = NewContext(attacker, state, source, defender);
                var targets = state.Definition.targeting.Resolve(ctx);
                if (targets.Count == 0 || state.Definition.actions.Any(a => a != null && !a.CanExecute(ctx))) continue;
                mirrors.Add(new MirrorStrike(state, ctx, targets));
            }

        BasicAttack(attacker, defender, mirrors, factor);
        AnnounceDeaths();
        if (mirrors.Count > 0) ResolveReactions();
        AnswerAttack(defender, attacker);
        if (silenced) return;

        foreach (var state in skills.States.ToList())
        {
            if (attacker.Health.IsDead || Winner() != null) return;
            if (mirrors.Any(m => m.State == state)) continue;
            var trigger = state.Definition.trigger;
            if (trigger == null || !state.IsReady(Round)) continue;
            if (!trigger.CheckAfterAttack(state, this, SimRng.Current, defender, out var source)) continue;
            TryUseSkill(attacker, state, source, defender);
            AnnounceDeaths();
        }
    }

    /// <summary>The attacked hero's "When Attacked" skills answer the attacker at once.</summary>
    void AnswerAttack(HeroCombatant defender, HeroCombatant attacker)
    {
        if (defender.Health.IsDead || defender.Effects.IsSilenced) return;
        foreach (var state in defender.Skills.States.ToList())
        {
            if (defender.Health.IsDead || attacker.Health.IsDead || Winner() != null) return;
            var trigger = state.Definition.trigger;
            if (trigger == null || !state.IsReady(Round) || StunRule.Stops(state)) continue;
            if (!trigger.CheckAttacked(state, this, SimRng.Current, attacker, out var source)) continue;
            TryUseSkill(defender, state, source, attacker);
            AnnounceDeaths();
        }
    }

    void BasicAttack(HeroCombatant attacker, HeroCombatant defender, List<MirrorStrike>? mirrors, float factor = 1f)
    {
        bool beam = UsesBeam(attacker, defender);
        bool arrow = beam && attacker.ArrowShot;   // an archer's arrow: physical, like a melee swing
        bool magic = beam ? !arrow : attacker.MagicalMelee;
        var type = magic ? DamageType.Magical : DamageType.Physical;
        float raw = CombatFormulas.RawDamage(attacker.Hero.Stats, type) * (beam && magic ? BeamPower : MeleePower) * factor;
        Log($"  {NameOf(attacker)} attacks {NameOf(defender)}");
        bool sureCrit = attacker.Effects.HasGuaranteedCrit;
        attacker.Effects.ConsumeOnAttack(this);
        if (mirrors != null)
            foreach (var m in mirrors) attacker.Skills.MarkUsed(m.State, Round, m.Ctx.TriggerSource);
        var spec = HitSpec.Normal(type);
        spec.rng = SimRng.Current;
        spec.forceCrit = sureCrit;
        spec.onApplied = r => Combat.LogDamage(this, defender, r, "    ");
        Combat.Hit(this, attacker, defender, raw, spec);
        FirstSweep(attacker, defender, raw, type);
        if (mirrors == null) return;
        foreach (var m in mirrors)
        {
            var skill = m.State.Definition;
            Log($"  {NameOf(attacker)} uses <color=#{ColorUtility.ToHtmlStringRGB(skill.color)}><b>{skill.DisplayName}</b></color>");
            SkillAction.RunAll(m.Ctx, m.Targets);
        }
    }

    bool sweptLeft, sweptRight;

    /// <summary>FightRules.FirstSweep: the team's first normal attack also hits the other enemies.</summary>
    void FirstSweep(HeroCombatant attacker, HeroCombatant defender, float raw, DamageType type)
    {
        bool isLeft = left.Contains(attacker);
        float share = FightRules.Sweep(attacker.Effects.Rules);
        if (share <= 0f || (isLeft ? sweptLeft : sweptRight) || !EnemiesOf(attacker).Contains(defender)) return;
        if (isLeft) sweptLeft = true; else sweptRight = true;
        foreach (var other in EnemiesOf(attacker).Where(c => c != defender && !c.Health.IsDead).ToList())
        {
            var spec = HitSpec.Normal(type);
            spec.rng = SimRng.Current;
            spec.onApplied = r => Combat.LogDamage(this, other, r, "    ");
            Combat.Hit(this, attacker, other, raw * share, spec);
        }
    }

    /// <summary>FightRules.RoundHeal.</summary>
    void RoundHeals()
    {
        foreach (var c in Everyone.Where(c => !c.Health.IsDead && !c.IsSummon).ToList())
        {
            int healed = c.Health.Heal(FightRules.HealEachRound(c.Effects.Rules, c.Health.Max));
            if (healed > 0) Log($"  {NameOf(c)} recovers {healed} ({c.Health.Current}/{c.Health.Max} HP)");
        }
    }

    SkillContext NewContext(HeroCombatant caster, SkillState state, HeroCombatant? source, HeroCombatant? attackTarget) => new()
    {
        Battle = this,
        Caster = caster,
        Skill = state.Definition,
        TriggerSource = source,
        AttackTarget = attackTarget,
        State = state,
        Rng = SimRng.Current,
    };

    bool TryUseSkill(HeroCombatant caster, SkillState state, HeroCombatant? source, HeroCombatant? attackTarget)
    {
        var ctx = NewContext(caster, state, source, attackTarget);
        var targets = state.Definition.targeting.Resolve(ctx);
        if (targets.Count == 0 || state.Definition.actions.Any(a => a != null && !a.CanExecute(ctx)))
        {
            if (VerboseLog) Log($"  · {state.Definition.DisplayName} ({NameOf(caster)}): no valid target");
            return false;
        }

        caster.Skills.MarkUsed(state, Round, source);
        if (state.Definition.trigger != null && state.Definition.trigger.IsPassive)
        {
            SkillAction.RunAll(ctx, targets);
            return true;
        }

        Log($"  {NameOf(caster)} uses <color=#{ColorUtility.ToHtmlStringRGB(state.Definition.color)}><b>{state.Definition.DisplayName}</b></color>");
        // Unity UseSkill: a skill cast on the spot whose bolt travels hits its targets in chain order
        var def = state.Definition;
        bool dashes = def.delivery is SkillDelivery.Melee or SkillDelivery.Mirror or SkillDelivery.WithAttack;
        bool moves = def.delivery != SkillDelivery.Instant && targets[0] != caster && !(dashes && !EnemiesOf(caster).Contains(targets[0]));
        if (!moves && def.vfx != null && SkillVfxPlayer.Travels(def.vfx.style)) targets = SkillVfxPlayer.TravelOrder(def.vfx.style, caster, targets);
        SkillAction.RunAll(ctx, targets);
        if (state.Definition.actions.Any(a => a != null && a.DealsDamage)) caster.Effects.ConsumeOnAttack(this);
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

    void ApplyPassiveEffects(HeroCombatant c)
    {
        foreach (var state in c.Skills.States)
        {
            var fx = state.Definition.passiveEffect;
            if (fx == null) continue;
            foreach (var h in state.Definition.passiveForTeam ? TeamOf(c).Where(x => !x.IsSummon && !x.Health.IsDead).ToList() : [c])
            {
                h.Effects.Apply(fx, fx.defaultDuration, c);
                var inst = h.Effects.Get(fx);
                if (inst != null) inst.FromPassive = true;
            }
        }
    }

    void RoundStartSkills(List<HeroCombatant> order)
    {
        foreach (var c in order)
        {
            if (c.Health.IsDead || c.IsDummy) continue;
            if (CycleRound == 1) ApplyPassiveEffects(c);
            foreach (var state in c.Skills.States.ToList())
            {
                if (Winner() != null || c.Health.IsDead) return;
                var trigger = state.Definition.trigger;
                if (trigger == null || !state.IsReady(Round) || !trigger.CheckRoundStart(state, this, out var source)) continue;
                if (!trigger.IsPassive && c.Effects.IsSilenced) continue;
                if (TryUseSkill(c, state, source, null))
                {
                    AnnounceDeaths();   // as Unity: a hero killed by a round-start skill falls now, so "when a hero falls" skills go off at once
                    RunExtraAttacks();
                    ResolveReactions();
                }
            }
        }
    }

    void RoundEndSkills(List<HeroCombatant> order)
    {
        foreach (var c in order)
        {
            if (c.Health.IsDead || c.IsDummy) continue;
            foreach (var state in c.Skills.States.ToList())
            {
                if (Winner() != null || c.Health.IsDead) return;
                var trigger = state.Definition.trigger;
                if (trigger == null || !state.IsReady(Round) || !trigger.CheckRoundEnd(state, this, out var source)) continue;
                if (c.Effects.IsSilenced) continue;
                if (TryUseSkill(c, state, source, null)) { AnnounceDeaths(); ResolveReactions(); }   // as Unity RoundEndSkills
            }
        }
    }

    void AnnounceDeaths()
    {
        foreach (var c in Everyone.ToList())
        {
            if (!c.Health.IsDead || !announcedDead.Add(c)) continue;
            if (c.IsSummon)
            {
                Log($"  {NameOf(c)} is destroyed");
                RemoveSummonUnit(c);
                continue;
            }

            var killer = c.LastAttacker;
            Log($"  <b>{NameOf(c)} is defeated!</b>" +
                (killer != null && killer != c ? $" <color=#9aa4b5>(by {NameOf(killer)})</color>" : ""));
            RemoveAurasFromCaster(c);
            QueueFallTriggers(c, killer);
            UpdateFormationRows();
        }
    }

    void RemoveAurasFromCaster(HeroCombatant fallen)
    {
        foreach (var c in Everyone)
        {
            if (c == null || c == fallen || c.Effects == null) continue;
            if (c.Effects.RemoveAurasFrom(fallen) > 0)
                Log($"  {NameOf(c)} loses {NameOf(fallen)}'s aura");
        }
    }

    void QueueFallTriggers(HeroCombatant fallen, HeroCombatant? killer)
    {
        foreach (var h in Everyone.Where(x => !x.Health.IsDead && !x.IsSummon && !x.IsDummy && x.Skills != null).ToList())
        {
            foreach (var s in h.Skills.States)
            {
                var trigger = s.Definition.trigger;
                if (trigger == null || !s.IsReady(Round)) continue;
                // queued as Unity: they go off at the next ResolveReactions, not in the middle of the hit
                if (trigger.CheckDeath(s, this, fallen, killer, out var source))
                    pendingSkills.Add((h, s, source));
            }
        }
    }

    readonly List<(HeroCombatant hero, SkillState state, HeroCombatant? source)> pendingSkills = new();

    void RemoveSummonUnit(HeroCombatant unit)
    {
        summons.RemoveAll(s => s.unit == unit);
        if (left.Remove(unit) || right.Remove(unit)) return;
    }

    void ResolveReactions()
    {
        // skills set off by a hero falling (Bloodlust, Vengeful Spirits)
        while (pendingSkills.Count > 0 && Winner() == null)
        {
            var p = pendingSkills[0];
            pendingSkills.RemoveAt(0);
            if (p.hero.Health.IsDead || p.hero.Effects.IsSilenced || !p.state.IsReady(Round)) continue;
            TryUseSkill(p.hero, p.state, p.source, null);
            AnnounceDeaths();
        }

        for (int guard = 0; guard < 20 && Winner() == null; guard++)
        {
            var reactors = Everyone.Where(c => !c.Health.IsDead && !c.IsSummon && !c.IsDummy && !c.Effects.IsSilenced)
                .OrderByDescending(c => c.Hero.Stats.speed).ToList();
            bool reacted = false;
            foreach (var c in reactors)
            {
                var state = c.Skills.ChooseReaction(this, out var source);
                if (state == null) continue;
                if (!TryUseSkill(c, state, source, null)) { c.Skills.MarkUsed(state, Round, source); continue; }
                AnnounceDeaths();
                reacted = true;
                break;
            }
            if (!reacted) break;
        }
    }

    bool TickEffectsEndOfRound()
    {
        if (!Everyone.Any(c => c.Effects.Active.Count > 0) && summons.Count == 0) return false;
        Log($"<color=#9aa4b5>End of round {Round}</color>");
        foreach (var c in Everyone.ToList())
            if (!c.Health.IsDead) c.Effects.TickRoundEnd(this);
        return true;
    }

    // Unity BattleSetup.CellPosition: world spot of a grid cell (nearest picks and chain order use it)
    const float FrontX = 2.2f, ColumnSpacing = 2.2f, TopLaneY = -0.6f, LaneSpacing = 1.5f, LaneSkew = 0.3f;
    const int GridRows = 4;

    static void PlaceOnGrid(HeroCombatant c, bool isLeft)
    {
        float outward = FrontX + c.GridCell.x * ColumnSpacing + (GridRows - 1 - c.GridCell.y) * LaneSkew;
        c.PositionX = isLeft ? -outward : outward;
        c.PositionY = TopLaneY - c.GridCell.y * LaneSpacing;
    }

    /// <summary>Unity BattleManager.TrySaveFromDeath: a ready "Ally Would Die" skill keeps the hero at 1 HP.</summary>
    Action? TrySaveFromDeath(HeroCombatant dying)
    {
        foreach (var saver in TeamOf(dying).Where(c => !c.Health.IsDead && !c.IsSummon && !c.IsDummy && !c.Effects.IsSilenced).ToList())
        {
            foreach (var state in saver.Skills.States)
            {
                var trigger = state.Definition.trigger;
                if (trigger == null || !state.IsReady(Round) || !trigger.WouldSave(state, this, dying)) continue;
                var ctx = NewContext(saver, state, dying, null);
                return () =>
                {
                    var targets = state.Definition.targeting.Resolve(ctx);
                    if (targets.Count == 0) targets.Add(dying);
                    saver.Skills.MarkUsed(state, Round, dying);
                    var skill = state.Definition;
                    Log($"  {NameOf(saver)} uses <color=#{ColorUtility.ToHtmlStringRGB(skill.color)}><b>{skill.DisplayName}</b></color> <color=#9aa4b5>— {NameOf(dying)} would have died</color>");
                    SkillAction.RunAll(ctx, targets);
                };
            }
        }
        return null;
    }

    readonly List<SummonTrack> summons = new();

    sealed class SummonTrack
    {
        public HeroCombatant unit = null!;
        public HeroCombatant owner = null!;
        public string prefabId = "";
        public int roundsLeft;
    }

    void AgeSummons()
    {
        foreach (var s in summons.ToList())
        {
            if (s.unit.Health.IsDead || s.roundsLeft <= 0) continue;
            if (--s.roundsLeft == 0)
            {
                Log($"  {NameOf(s.unit)} vanishes");
                s.unit.Health.TakeDamage(new DamageResult { type = DamageType.True, amount = s.unit.Health.Current });
                summons.Remove(s);
            }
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
        float confuse = attacker.Effects.ConfuseChance;
        if (confuse > 0f)
        {
            float roll = (float)SimRng.Current.NextDouble();
            if (roll < confuse)
            {
                bool ownSide = attacker.Effects.ConfuseHitsOwnSide;
                var pool = (ownSide ? TeamOf(attacker) : Everyone).Where(c => c != attacker && !c.Health.IsDead && !c.IsSummon).ToList();
                if (ownSide && pool.Count == 0)
                {
                    Log($"  {NameOf(attacker)} is confused and, with no ally to hit, strikes itself!");
                    return attacker;
                }
                if (pool.Count > 0)
                    return pool[BattleRandom.Range(0, pool.Count)];
            }
        }

        bool keen = attacker.Effects.IgnoresTaunt;   // Keen Sight: no taunts, no bodyguards
        var alive = EnemiesOf(attacker).Where(c => !c.Health.IsDead && (!c.IsSummon || (!keen && c.Effects.IsTaunting))).ToList();
        if (alive.Count == 0) return null;
        var pick = PickFrom(attacker, alive, keen);
        var guard = keen ? pick : GuardOf(pick);
        if (guard != pick) Log($"  {NameOf(guard)} steps in front of {NameOf(pick)}");
        return guard;
    }

    HeroCombatant PickFrom(HeroCombatant attacker, List<HeroCombatant> alive, bool ignoreTaunt = false)
    {
        var taunters = ignoreTaunt ? new List<HeroCombatant>() : alive.Where(c => c.Effects.IsTaunting).ToList();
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
        if (attacker.AttackStyle == 1) return true;    // ranged only (an archer)
        if (attacker.AttackStyle == 2) return false;   // melee only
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
        if (hero != null && !hero.Effects.BlocksExtraAttacks) extraAttacks.Add(hero);   // Chilling Wind
    }

    public void Revive(HeroCombatant hero, int health)
    {
        announcedDead.Remove(hero);
        hero.Health.Revive(health);
        UpdateFormationRows();
    }

    public bool PullForward(HeroCombatant hero)
    {
        if (!SkillTargeting.FreeFrontCell(TeamOf(hero), hero, out var cell)) return false;
        hero.GridCell = cell;
        PlaceOnGrid(hero, left.Contains(hero));
        UpdateFormationRows();
        return true;
    }

    public bool HasLiveSummon(HeroCombatant owner, GameObject prefab)
    {
        string id = prefab != null ? prefab.name : "";
        return summons.Any(s => s.owner == owner && s.prefabId == id && !s.unit.Health.IsDead);
    }

    public HeroCombatant? Summon(HeroCombatant owner, GameObject prefab, int maxHealth, int lifetimeRounds, Vector2 offset)
    {
        string id = prefab != null ? prefab.name : "Summon";
        bool isLeft = left.Contains(owner);
        var stats = new HeroStats(10, 5, 10, 0, 5, 5);
        string display = id;
        int hp = Math.Max(1, maxHealth);
        if (HeroCatalog != null && HeroCatalog.TryGet(id, out var entry))
        {
            stats = Progression.Stats(entry.BaseStats, 1, Rarity.Common);
            display = string.IsNullOrEmpty(entry.DisplayName) ? entry.Id : entry.DisplayName;
        }

        // as Unity: in front of the team's front line, at the caster's height; off the grid
        float dir = isLeft ? 1f : -1f;
        var line = (isLeft ? left : right).Select(c => c.PositionX).DefaultIfEmpty(owner.PositionX);
        var unit = new HeroCombatant(display, stats, hp, hp, owner.GridCell.x + 1)
        {
            IsSummon = true,
            SummonOwner = owner,
            GridCell = new Vector2Int(-1, -1),
            Row = FormationRow.Front,
            PositionX = (isLeft ? line.Max() : line.Min()) + offset.x * dir,
            PositionY = owner.PositionY + offset.y,
        };
        unit.Hero.StatModifier = baseStats => unit.Effects.ModifyStats(baseStats);
        unit.Hero.StatModifierTarget = unit.Effects;
        (isLeft ? left : right).Add(unit);
        summons.Add(new SummonTrack { unit = unit, owner = owner, prefabId = id, roundsLeft = lifetimeRounds });
        Log($"  {NameOf(owner)} summons {NameOf(unit)}");
        return unit;
    }
}

public sealed class SimBattleResult
{
    public SimBattleRunner.Outcome Outcome { get; set; }
    public int Seed { get; set; }
    public int Rounds { get; set; }
    public int LeftAlive { get; set; }
    /// <summary>Hero ids of the left side's dead (QuickBattleSim.RunMelee; summons don't count).</summary>
    public List<string> LeftFallen { get; set; } = new();
    public int RightAlive { get; set; }
    public long RightHp { get; set; }
    public List<string>? Log { get; set; }
    /// <summary>The match, to watch it again (QuickBattleSim.RunMelee).</summary>
    public MatchRecord? Record { get; set; }
    public bool LeftWon => Outcome == SimBattleRunner.Outcome.LeftWon;
}