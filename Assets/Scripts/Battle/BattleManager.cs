using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Auto battle between two teams of heroes (1v1, 2v2, 3v2...). Press Fight: every round all living
/// heroes act in Speed order (CombatFormulas.SortByTurnOrder). On its turn a hero picks an enemy
/// (Target Rule) and attacks it (Attack Mode: melee swing, physical from ATK / energy beam, magical
/// from INT). The team with someone still standing wins. Everything is written to the battle log,
/// with a win tally so stat changes can be compared across fights.
/// </summary>
public class BattleManager : MonoBehaviour, IBattle
{
    public enum AttackMode
    {
        [Tooltip("Always the melee swing (physical, ATK).")] Melee,
        [Tooltip("Always the beam (magical, INT).")] Ranged,
        [Tooltip("Whichever does more damage against the chosen target.")] BestDamage,
        [Tooltip("Melee, beam, melee, beam...")] Alternate,
    }

    public enum TargetRule
    {
        [Tooltip("Any living enemy, at random.")] Random,
        [Tooltip("The living enemy with the least HP (finish them off).")] LowestHealth,
        [Tooltip("The living enemy closest to the attacker.")] Nearest,
        [Tooltip("Formation grid: a random enemy in the front-most column that still has someone alive. " +
                 "Without a grid: the front row first.")] FrontLine,
    }

    [Header("Teams")]
    [SerializeField] string leftTeamName = "Left team";
    [SerializeField] List<HeroCombatant> leftTeam = new List<HeroCombatant>();
    [SerializeField] Color leftColor = new Color(1f, 0.72f, 0.3f);
    [SerializeField] string rightTeamName = "Right team";
    [SerializeField] List<HeroCombatant> rightTeam = new List<HeroCombatant>();
    [SerializeField] Color rightColor = new Color(0.5f, 0.75f, 1f);

    [Header("Rules")]
    [Tooltip("Which attack the heroes use on their turn.")]
    [SerializeField] AttackMode attackMode = AttackMode.Melee;
    [Tooltip("Which enemy a hero attacks on its turn.")]
    [SerializeField] TargetRule targetRule = TargetRule.Random;
    [Tooltip("Skill multiplier of the melee swing (physical, from Attack).")]
    [SerializeField] float meleePower = 1f;
    [Tooltip("Skill multiplier of the beam (magical, from Intelligence).")]
    [SerializeField] float beamPower = 1f;
    [SerializeField, Min(1)] int maxRounds = 50;
    [Tooltip("At the round limit, the team with more total HP wins (off = draw).")]
    [SerializeField] bool decideByHealth = true;
    [Tooltip("Rounds per cycle. When a cycle ends with both teams standing, every buff, debuff and stack clears " +
             "and once-per-cycle skills reset (HP carries over). Command skills count rounds within the cycle.")]
    [SerializeField, Min(1)] int cycleLength = 10;
    [Tooltip("Also log skills that rolled and didn't trigger, and skills that found no target (for testing).")]
    [SerializeField] bool verboseLog;
    [SerializeField] float pauseBetweenTurns = 0.35f;
    [SerializeField] float pauseBeforeFight = 0.4f;
    [Tooltip("Pause before and after an Instant skill takes effect (seconds).")]
    [SerializeField] float instantSkillDelay = 0.35f;

    [Header("UI")]
    [SerializeField] Button fightButton;
    [SerializeField] TMP_Text fightLabel;
    [SerializeField] Button speedButton;
    [SerializeField] TMP_Text speedLabel;
    [SerializeField] TMP_Text statusText;
    [SerializeField] TMP_Text tallyText;
    [SerializeField] Button clearLogButton;
    [SerializeField] BattleLog log;

    static readonly float[] Speeds = { 1f, 2f, 4f, 8f };
    public const string SpeedKey = "battle.speed";   // the last speed picked: the next battle starts at it
    int speedIndex;
    int fights, leftWins, rightWins, draws;
    bool fighting;

    /// <summary>No animations, pauses, sounds or effects: the fight runs to the end at once (see RunInstant).</summary>
    public bool Instant { get; private set; }
    /// <summary>Seed for the next fight's rolls; null = a new random seed. The same seed and teams give the same fight.</summary>
    public int? Seed { get; set; }
    /// <summary>The seed the last fight used (to replay it).</summary>
    public int LastSeed { get; private set; }
    /// <summary>The last fight, to watch it again: teams as they started, seed, and (once over) how it ended.</summary>
    public MatchRecord LastRecord { get; private set; }
    /// <summary>When set, every log line is also added here (plain list, works without a log panel).</summary>
    public List<string> Recorded { get; set; }
    readonly Dictionary<HeroCombatant, int> turnsTaken = new Dictionary<HeroCombatant, int>();
    readonly HashSet<HeroCombatant> announcedDead = new HashSet<HeroCombatant>();

    public int Round { get; private set; }
    public int CycleRound => Round <= 0 ? 0 : (Round - 1) % cycleLength + 1;
    public int Cycle => Round <= 0 ? 0 : (Round - 1) / cycleLength + 1;

    public bool IsFighting => fighting;
    public int MaxRounds { get => maxRounds; set => maxRounds = Mathf.Max(1, value); }
    public bool DecideByHealth { get => decideByHealth; set => decideByHealth = value; }
    public bool VerboseLog { get => verboseLog; set => verboseLog = value; }
    public BattleLog BattleLog => log;
    public TargetRule Targeting { get => targetRule; set => targetRule = value; }
    public AttackMode Attacks { get => attackMode; set => attackMode = value; }

    public enum Outcome { None, LeftWon, RightWon, Draw, Stopped }
    /// <summary>How the last fight ended (read it in FightEnded).</summary>
    public Outcome LastOutcome { get; private set; }

    /// <summary>Raised when a fight starts / ends (the test scene locks its setup panel meanwhile).</summary>
    public event System.Action FightStarted, FightEnded;
    /// <summary>A hero used a skill (not passives switching on): the HUD's recent-skills list.</summary>
    public event System.Action<HeroCombatant, SkillDefinition> SkillUsed;
    /// <summary>Raised at the start of every round (round number).</summary>
    public event System.Action<int> RoundStarted;

    bool stopRequested;
    readonly List<HeroCombatant> extraAttacks = new List<HeroCombatant>();

    /// <summary>A skill set off by a hero falling (Bloodlust, Vengeful Spirits), run with the next reactions.</summary>
    class PendingSkill
    {
        public HeroCombatant hero;
        public SkillState state;
        public HeroCombatant source;
    }
    readonly List<PendingSkill> pendingSkills = new List<PendingSkill>();

    /// <summary>Replaces both teams (only between fights).</summary>
    public void SetTeams(IEnumerable<HeroCombatant> left, IEnumerable<HeroCombatant> right)
    {
        if (fighting) return;
        leftTeam = left.Where(c => c != null).ToList();
        rightTeam = right.Where(c => c != null).ToList();
    }

    public void SetTeamNames(string left, string right)
    {
        leftTeamName = left;
        rightTeamName = right;
        UpdateTally();
    }

    /// <summary>Ends the fight after the current turn.</summary>
    public void Stop()
    {
        if (fighting) stopRequested = true;
    }

    public void ResetTally()
    {
        fights = leftWins = rightWins = draws = 0;
        UpdateTally();
    }

    /// <summary>Team members plus their current summons.</summary>
    IEnumerable<HeroCombatant> Left => leftTeam.Where(c => c != null).Concat(SummonsOf(true));
    IEnumerable<HeroCombatant> Right => rightTeam.Where(c => c != null).Concat(SummonsOf(false));
    IEnumerable<HeroCombatant> Everyone => Left.Concat(Right);
    IEnumerable<HeroCombatant> SummonsOf(bool left) => summons.Where(s => s.left == left && s.unit != null).Select(s => s.unit);

    bool IsLeft(HeroCombatant c) => leftTeam.Contains(c) || summons.Any(s => s.left && s.unit == c);
    IEnumerable<HeroCombatant> EnemiesOf(HeroCombatant c) => IsLeft(c) ? Right : Left;
    /// <summary>A team is still in the fight while one of its heroes (not summons) lives.</summary>
    static bool AnyAlive(IEnumerable<HeroCombatant> team) => team.Any(c => !c.Health.IsDead && !c.IsSummon);

    void Awake()
    {
        speedIndex = Mathf.Clamp(PlayerPrefs.GetInt(SpeedKey, 0), 0, Speeds.Length - 1);
        if (fightButton != null) fightButton.onClick.AddListener(Fight);
        if (speedButton != null) speedButton.onClick.AddListener(CycleSpeed);
        if (clearLogButton != null && log != null) clearLogButton.onClick.AddListener(log.Clear);
    }

    void Start()
    {
        if (Instant) return;
        ApplySpeed();
        UpdateTally();
        SetStatus("Press FIGHT to start");
        if (log != null) log.Add("<color=#9aa4b5>Change stats in Tools > Heroes > Hero Creator (works in Play Mode), then press FIGHT.</color>");
    }

    void OnDestroy()
    {
        if (!Instant) Time.timeScale = 1f;
    }

    // ---------------- controls ----------------

    public void Fight()
    {
        if (fighting || !Left.Any() || !Right.Any()) return;
        StartCoroutine(RunBattle());
    }

    /// <summary>
    /// Plays the whole fight now, in this frame, with no visuals (bot fights, quick resolves). Same rules and rolls as
    /// an animated fight with the same seed. Returns how it ended.
    /// </summary>
    public Outcome RunInstant()
    {
        if (fighting || !Left.Any() || !Right.Any()) return Outcome.None;
        Instant = true;
        bool wasQuiet = BattleVisuals.Quiet;
        var outerRng = BattleRandom.Current;      // an animated fight may be running: give its rolls back afterwards
        BattleVisuals.Quiet = true;
        try
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(RunBattle());
            for (int steps = 0; stack.Count > 0; steps++)
            {
                if (steps > 5_000_000) throw new System.InvalidOperationException("Instant battle did not finish");
                var top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is IEnumerator inner) stack.Push(inner);
                else if (top.Current != null) throw new System.InvalidOperationException("Instant battle waited on " + top.Current);
            }
        }
        finally
        {
            foreach (var s in summons) if (s.unit != null) DestroyImmediate(s.unit.gameObject);
            summons.Clear();
            BattleVisuals.Quiet = wasQuiet;
            BattleRandom.Current = outerRng;
            fighting = false;
        }
        return LastOutcome;
    }

    /// <summary>An animated fight is on and can jump to its end.</summary>
    public bool CanSkip => fighting && !Instant;

    /// <summary>
    /// Jumps to the end of the animated fight: it is fought again at once from the same seed, so it ends exactly as it
    /// would have, and FightEnded follows as usual. False when there is nothing to skip.
    /// </summary>
    public bool SkipToEnd()
    {
        if (!CanSkip) return false;
        StopAllCoroutines();   // hits still in the air belong to the old run: ResetForBattle drops them
        foreach (var image in FindObjectsByType<MirrorImage>()) Destroy(image.gameObject);
        Paused = false;
        fighting = false;
        fights--;              // the same fight, not another one
        Seed = LastSeed;
        try { RunInstant(); }
        finally { Instant = false; }
        foreach (var c in leftTeam.Concat(rightTeam)) if (c != null) c.ShowEndPose();
        if (LastOutcome == Outcome.LeftWon || LastOutcome == Outcome.RightWon)
            BattleFx.Victory((LastOutcome == Outcome.LeftWon ? leftTeam : rightTeam).Where(c => c != null && !c.Health.IsDead));
        return true;
    }

    /// <summary>A pause in an animated fight; nothing in an instant one.</summary>
    object Wait(float seconds) => Instant ? null : new WaitForSeconds(seconds);

    IEnumerator VisualsDone()
    {
        if (!Instant) yield return BattleVisuals.WaitUntilDone();
    }

    /// <summary>An attack connecting: animated (dash / beam, then onHit) or, instant, straight to onArrive and onHit.</summary>
    IEnumerator Strike(HeroCombatant attacker, HeroCombatant target, bool ranged, System.Action onHit, System.Action onArrive = null,
                       System.Action<Vector3, Vector3, System.Action> projectile = null)
    {
        if (Instant)
        {
            onArrive?.Invoke();
            onHit?.Invoke();
            yield break;
        }
        yield return attacker.Attack(target, ranged, onHit, onArrive, projectile);
    }

    /// <summary>Next speed: 1x, 2x, 4x, 8x, then back to 1x.</summary>
    public void CycleSpeed()
    {
        speedIndex = (speedIndex + 1) % Speeds.Length;
        PlayerPrefs.SetInt(SpeedKey, speedIndex);
        PlayerPrefs.Save();
        ApplySpeed();
    }

    /// <summary>The current speed as shown on a button ("2×").</summary>
    public string SpeedText => Speeds[speedIndex] + "×";

    bool paused;
    /// <summary>Freezes the battle (time stops) until set back to false.</summary>
    public bool Paused
    {
        get => paused;
        set { paused = value; ApplySpeed(); }
    }

    void ApplySpeed()
    {
        Time.timeScale = paused ? 0f : Speeds[speedIndex];
        if (speedLabel != null) speedLabel.text = SpeedText;
    }

    /// <summary>Hides this scene's own test controls (speed button, status line, tally), for a game screen with its own HUD.</summary>
    public void HideBuiltInUi()
    {
        foreach (var g in new Component[] { speedButton, statusText, tallyText, fightButton, clearLogButton })
            if (g != null) g.gameObject.SetActive(false);
    }

    // ---------------- battle ----------------

    IEnumerator RunBattle()
    {
        fights++;
        fighting = true;
        stopRequested = false;
        LastSeed = Seed ?? System.Environment.TickCount;
        Seed = null;
        BattleRandom.Current = new System.Random(LastSeed);
        BattleSfx.Preload();   // the sounds in memory before the first hit
        if (fightButton != null) fightButton.interactable = false;
        if (fightLabel != null) fightLabel.text = "FIGHTING…";
        FightStarted?.Invoke();

        ClearSummons();
        fighting = false;   // back to their own cells at once (a skipped fight starts over)
        foreach (var p in pulled) if (p.Key != null) MoveTo(p.Key, p.Value);
        fighting = true;
        pulled.Clear();
        foreach (var c in Everyone)
        {
            c.ResetForBattle();
            var hero = c;
            c.Health.LethalDamageInterceptor = r => TrySaveFromDeath(hero);
        }
        BattleVisuals.Reset();
        LastRecord = new MatchRecord
        {
            seed = LastSeed, maxRounds = maxRounds, leftName = leftTeamName, rightName = rightTeamName,
            left = leftTeam.Select(MatchUnit.Of).ToList(), right = rightTeam.Select(MatchUnit.Of).ToList(),
        };
        turnsTaken.Clear();
        extraAttacks.Clear();
        pendingSkills.Clear();
        sweptLeft = sweptRight = false;

        Log("");
        Log($"<b>══════ Fight #{fights} · {Left.Count()}v{Right.Count()} ══════</b>");
        EnforceUniqueEquips(true);
        EnforceUniqueEquips(false);
        Log(TeamName(true));
        foreach (var c in Left) Log("  " + Describe(c));
        Log(TeamName(false));
        foreach (var c in Right) Log("  " + Describe(c));
        Log($"<color=#9aa4b5>Attack: {ModeText()} · Targets: {TargetText()}</color>");

        yield return Wait(pauseBeforeFight);

        Round = 0;
        announcedDead.Clear();
        bool? leftWon = null;

        while (leftWon == null && Round < maxRounds && !stopRequested)
        {
            Round++;
            if (CycleRound == 1 && Round > 1) StartNewCycle();
            var order = Everyone.Where(c => !c.Health.IsDead && !c.IsSummon).Select(c => c.Hero).ToList();
            CombatFormulas.SortByTurnOrder(order);
            Log($"<b>Round {Round}</b>" + (Round > cycleLength || maxRounds > cycleLength
                ? $" <color=#9aa4b5>· cycle {Cycle}, round {CycleRound}/{cycleLength}</color>" : ""));
            UpdateFormationRows();
            RoundStarted?.Invoke(Round);

            // command skills and passives go off before anyone acts
            yield return RoundStartSkills(order);
            if ((leftWon = Winner()) != null) break;
            // let every buff / debuff they put on (outlines, bursts, callouts) finish before the first turn
            yield return VisualsDone();

            foreach (var hero in order)
            {
                if (stopRequested) break;
                var actor = hero.GetComponent<HeroCombatant>();
                if (actor.Health.IsDead) continue;            // fell earlier this round
                SetStatus($"Round {Round} · {Name(actor)}'s turn");
                if (actor.Effects != null) actor.Effects.NoteTurn();

                if (actor.Effects != null && actor.Effects.TryBlockTurn(out var blocker))
                {
                    Log($"  {Name(actor)} loses the turn <color=#9aa4b5>(</color>{blocker.ColoredName}<color=#9aa4b5>)</color>");
                    actor.ShowCallout(blocker.DisplayName, blocker.color);
                    yield return Wait(pauseBetweenTurns);
                    continue;
                }

                if (actor.IsDummy)
                {
                    Log($"  {Name(actor)} <color=#9aa4b5>stands still (training dummy)</color>");
                    yield return Wait(pauseBetweenTurns * 0.5f);
                    continue;
                }

                yield return TakeTurn(actor);
                AnnounceDeaths();
                if ((leftWon = Winner()) != null) break;

                yield return RunExtraAttacks();
                if ((leftWon = Winner()) != null) break;

                yield return ResolveReactions();
                if ((leftWon = Winner()) != null) break;

                yield return Wait(pauseBetweenTurns);
            }
            if (leftWon != null || stopRequested) break;

            // end of round skills (Endless Feast...) go before effects tick
            yield return RoundEndSkills(order);
            RoundHeals();
            if ((leftWon = Winner()) != null) break;

            // end of round: every buff/debuff ticks (burn, poison, regen...) and counts down; summons age
            bool anyEffects = Everyone.Any(c => c.Effects != null && c.Effects.Active.Count > 0) || summons.Count > 0;
            if (anyEffects)
            {
                Log($"<color=#9aa4b5>End of round {Round}</color>");
                foreach (var c in Everyone.ToList())
                    if (c.Effects != null && !c.Health.IsDead) c.Effects.TickRoundEnd(this);
                AnnounceDeaths();
                AgeSummons();
                yield return Wait(pauseBetweenTurns);
                if ((leftWon = Winner()) != null) break;
                yield return ResolveReactions();
                leftWon = Winner();
            }
            // the round's last effects (ticks, end-of-round heals) finish before the next round starts
            if (leftWon == null) yield return VisualsDone();
        }
        int round = Round;
        LastOutcome = Outcome.Draw;
        if (leftWon != null)
        {
            bool l = leftWon.Value;
            LastOutcome = l ? Outcome.LeftWon : Outcome.RightWon;
            if (l) leftWins++; else rightWins++;
            var survivors = (l ? Left : Right).Where(c => !c.Health.IsDead && !c.IsSummon)
                .Select(c => $"{Name(c)} {c.Health.Current}/{c.Health.Max}");
            Log($"<b>{TeamName(l)} wins</b> in {round} round{(round == 1 ? "" : "s")}. Still standing: {string.Join(", ", survivors)}");
            SetStatus($"<color=#{Hex(l)}><b>{ShortName(l)}</b></color> wins!");
            BattleFx.Victory((l ? Left : Right).Where(c => !c.IsSummon));
        }
        else if (stopRequested)
        {
            LastOutcome = Outcome.Stopped;
            Log($"<b>Stopped</b> after {round} round{(round == 1 ? "" : "s")}. " +
                string.Join(" · ", Everyone.Where(c => !c.IsSummon).Select(c => $"{Name(c)} {c.Health.Current}/{c.Health.Max}")));
            SetStatus("Stopped");
        }
        else
        {
            // round limit: the team with more HP left wins (summons and shields don't count)
            int leftHp = TeamHealth(true), rightHp = TeamHealth(false);
            string hpText = $"{ShortName(true)} {leftHp} HP vs {ShortName(false)} {rightHp} HP";
            Log($"<b>Time's up</b> after {maxRounds} rounds: both teams still standing. Total HP: {hpText}");
            Log("  " + string.Join(" · ", Everyone.Where(c => !c.IsSummon).Select(c => $"{Name(c)} {c.Health.Current}/{c.Health.Max}")));
            if (decideByHealth && leftHp != rightHp)
            {
                bool l = leftHp > rightHp;
                LastOutcome = l ? Outcome.LeftWon : Outcome.RightWon;
                if (l) leftWins++; else rightWins++;
                Log($"<b>{TeamName(l)} wins on HP</b>");
                SetStatus($"<color=#{Hex(l)}><b>{ShortName(l)}</b></color> wins on HP!");
                BattleFx.Victory((l ? Left : Right).Where(c => !c.IsSummon && !c.Health.IsDead));
            }
            else
            {
                draws++;
                Log($"<b>Draw</b>: {(decideByHealth ? "both teams have the same HP" : "no team fell")}");
                SetStatus("Draw");
            }
        }

        LastRecord.outcome = LastOutcome.ToString();
        LastRecord.rounds = round;
        LastRecord.leftHp = leftTeam.Select(c => Mathf.Max(0, c.Health.Current)).ToList();
        LastRecord.rightHp = rightTeam.Select(c => Mathf.Max(0, c.Health.Current)).ToList();

        UpdateTally();
        if (fightButton != null) fightButton.interactable = true;
        if (fightLabel != null) fightLabel.text = "FIGHT";
        fighting = false;
        stopRequested = false;
        FightEnded?.Invoke();
    }

    int TeamHealth(bool left) => (left ? Left : Right).Where(c => !c.IsSummon && !c.Health.IsDead).Sum(c => c.Health.Current);

    /// <summary>Lineup rule: each equip skill can be on only one hero per team. Later heroes lose the duplicate.</summary>
    void EnforceUniqueEquips(bool left)
    {
        var taken = new Dictionary<SkillDefinition, HeroCombatant>();
        foreach (var c in (left ? Left : Right).Where(c => !c.IsSummon && c.Skills != null).ToList())
            for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
            {
                var s = c.Skills.Loadout != null ? c.Skills.Loadout.GetEquipped(i) : null;
                if (s == null) continue;
                if (taken.TryGetValue(s, out var owner))
                {
                    c.Skills.Equip(i, null);
                    c.Skills.ResetForBattle();
                    Log($"<color=#ffb347>  {Name(c)} can't also equip {SkillName(s)}: {Name(owner)} already has it (1 hero per lineup)</color>");
                    Debug.LogWarning($"[Battle] {s.DisplayName} is equipped on {c.name} and {owner.name}; removed from {c.name}.");
                }
                else taken[s] = c;
            }
    }

    /// <summary>A new 10-round cycle: buffs, debuffs and stacks clear; once-per-cycle skills reset. HP carries over.</summary>
    void StartNewCycle()
    {
        Log($"<b><color=#ffd27a>══ Cycle {Cycle} begins</color></b> <color=#9aa4b5>— buffs, debuffs and stacks clear, " +
            "once-per-cycle skills reset, HP carries over</color>");
        foreach (var c in Everyone)
        {
            if (c.Effects != null) c.Effects.ClearForCycle();
            if (c.Skills != null) c.Skills.ResetForCycle();
        }
    }

    /// <summary>Start of a round: every hero's Round Start / Passive skills, in turn order.</summary>
    IEnumerator RoundStartSkills(List<Hero> order)
    {
        foreach (var hero in order)
        {
            var c = hero.GetComponent<HeroCombatant>();
            if (c == null || c.Health.IsDead || c.Skills == null || c.IsDummy) continue;
            if (CycleRound == 1) ApplyPassiveEffects(c);
            foreach (var state in c.Skills.States.ToList())
            {
                if (Winner() != null || c.Health.IsDead) yield break;
                var trigger = state.Definition.trigger;
                if (trigger == null || !state.IsReady(Round)) continue;
                if (!trigger.CheckRoundStart(state, this, out var source))
                {
                    if (trigger is RoundStartTrigger rs && rs.chancePercent < 100f && (rs.rounds == null || rs.rounds.Count == 0 || rs.rounds.Contains(CycleRound)))
                        Verbose($"  · {SkillName(state.Definition)} ({Name(c)}) didn't trigger <color=#6f7891>({trigger.Describe()})</color>");
                    continue;
                }
                if (!trigger.IsPassive && IsSilenced(c))
                {
                    Log($"  {Name(c)} is silenced: {SkillName(state.Definition)} can't go off");
                    continue;
                }
                bool used = false;
                yield return TryUseSkill(c, state, source, null, ok => used = ok);
                if (!used) { Verbose($"  · {SkillName(state.Definition)} ({Name(c)}): no valid target this time"); continue; }
                AnnounceDeaths();
                yield return RunExtraAttacks();
                yield return ResolveReactions();
            }
        }
    }

    /// <summary>End of a round: every hero's Round End skills, in turn order (before effects tick).</summary>
    IEnumerator RoundEndSkills(List<Hero> order)
    {
        foreach (var hero in order)
        {
            var c = hero.GetComponent<HeroCombatant>();
            if (c == null || c.Health.IsDead || c.Skills == null || c.IsDummy) continue;
            foreach (var state in c.Skills.States.ToList())
            {
                if (Winner() != null || c.Health.IsDead) yield break;
                var trigger = state.Definition.trigger;
                if (trigger == null || !state.IsReady(Round) || !trigger.CheckRoundEnd(state, this, out var source)) continue;
                if (IsSilenced(c)) { Log($"  {Name(c)} is silenced: {SkillName(state.Definition)} can't go off"); continue; }
                bool used = false;
                yield return TryUseSkill(c, state, source, null, ok => used = ok);
                if (!used) { Verbose($"  · {SkillName(state.Definition)} ({Name(c)}): no valid target this time"); continue; }
                AnnounceDeaths();
                yield return ResolveReactions();
            }
        }
    }

    /// <summary>A hero fell: auras it gave (Ends When Caster Falls) end on everyone.</summary>
    void RemoveAuras(HeroCombatant fallen)
    {
        foreach (var c in Everyone)
            if (c != null && c != fallen && c.Effects != null && c.Effects.RemoveAurasFrom(fallen) > 0)
                Log($"  {Name(c)} loses {Name(fallen)}'s aura");
    }

    /// <summary>Start of the battle / a cycle: skills' extra always-on self effects (Skill.passiveEffect).</summary>
    void ApplyPassiveEffects(HeroCombatant c)
    {
        foreach (var state in c.Skills.States)
        {
            var fx = state.Definition.passiveEffect;
            if (fx == null || c.Effects == null) continue;
            foreach (var h in state.Definition.passiveForTeam ? TeamOf(c).Where(x => !x.IsSummon && !x.Health.IsDead).ToList() : new List<HeroCombatant> { c })
            {
                h.Effects.Apply(fx, fx.defaultDuration, c);
                var inst = h.Effects.Get(fx);
                if (inst != null) { inst.FromPassive = true; inst.Source = state.Definition; }   // Suppress switches it off; the badge shows the skill's icon
                SkillVfxPlayer.EffectApplied(h, fx);
            }
            string from = fx.DisplayName == state.Definition.DisplayName ? "" : $" <color=#9aa4b5>({SkillName(state.Definition)})</color>";
            Log($"  {Name(c)}'s passive {fx.ColoredName}{from} is active");
        }
    }

    static bool IsSilenced(HeroCombatant c) => c.Effects != null && c.Effects.IsSilenced;

    public void GrantExtraAttack(HeroCombatant hero)
    {
        if (hero != null && !(hero.Effects != null && hero.Effects.BlocksExtraAttacks)) extraAttacks.Add(hero);   // Chilling Wind
    }

    /// <summary>Extra normal attacks granted this turn (Rally).</summary>
    IEnumerator RunExtraAttacks()
    {
        while (extraAttacks.Count > 0 && Winner() == null)
        {
            var h = extraAttacks[0];
            extraAttacks.RemoveAt(0);
            if (h == null || h.Health.IsDead || h.IsSummon || h.IsDummy) continue;
            if (h.Effects != null && h.Effects.IsTurnBlocked) { Log($"  {Name(h)} can't use the extra attack (stunned)"); continue; }
            yield return Wait(pauseBetweenTurns * 0.5f);
            Log($"  {Name(h)} makes an <color=#ffd27a>extra attack</color>");
            yield return NormalAttack(h);
            AnnounceDeaths();
        }
    }

    /// <summary>
    /// A hero's turn:
    ///   1. skills that roll on the turn ("each round"), in slot order - each rolls on its own;
    ///      one that replaces the attack ends the turn there
    ///   2. the normal attack
    ///   3. skills that fire on the attack ("each attack", "every Nth attack")
    /// </summary>
    IEnumerator TakeTurn(HeroCombatant attacker)
    {
        if (attacker.Effects != null && attacker.Effects.IsBound)
        {
            var b = attacker.Effects.Find((c, e) => c.BlocksTurnActions(e));
            Log($"  {Name(attacker)} is bound <color=#9aa4b5>(</color>{(b != null ? b.ColoredName : "Bind")}<color=#9aa4b5>)</color>: can't attack this turn");
            attacker.ShowCallout("Bound", b != null ? b.color : Color.gray);
            yield return Wait(pauseBetweenTurns);
            yield break;
        }
        var skills = attacker.Skills;
        bool silenced = IsSilenced(attacker);
        if (silenced && skills != null && skills.States.Count > 0)
        {
            var s = attacker.Effects.Find((c, e) => c.BlocksSkills(e));
            Log($"  {Name(attacker)} is silenced <color=#9aa4b5>(</color>{(s != null ? s.ColoredName : "Silence")}<color=#9aa4b5>)</color>: no skills this turn");
            attacker.ShowCallout("Silenced", s != null ? s.color : Color.gray);
        }
        if (skills != null && !silenced)
        {
            foreach (var state in skills.States.ToList())
            {
                if (attacker.Health.IsDead || Winner() != null) yield break;
                var trigger = state.Definition.trigger;
                if (trigger == null || !state.IsReady(Round)) continue;
                if (!trigger.CheckOnTurn(state, this, null, out var source))
                {
                    if (trigger is ChanceTrigger || (trigger is AttackTrigger rt && rt.replacesAttack && rt.chancePercent < 100f))
                        Verbose($"  · {SkillName(state.Definition)} didn't trigger <color=#6f7891>({trigger.Describe()})</color>");
                    continue;
                }

                bool used = false;
                yield return TryUseSkill(attacker, state, source, null, ok => used = ok);
                if (!used) { Verbose($"  · {SkillName(state.Definition)} rolled, but had no valid target"); continue; }
                AnnounceDeaths();
                yield return ResolveReactions();
                if (trigger.ReplacesAttack)
                {
                    skills.AttacksMade++;
                    yield break;
                }
            }
        }
        yield return NormalAttack(attacker);
    }

    /// <summary>
    /// The normal attack, with the skills that ride on it (mirror strikes, "after attack" skills).
    /// Disarmed heroes skip it; silenced heroes attack without skills.
    /// </summary>
    IEnumerator NormalAttack(HeroCombatant attacker)
    {
        if (attacker.Health.IsDead || Winner() != null) yield break;
        if (attacker.Effects != null && attacker.Effects.IsDisarmed)
        {
            var d = attacker.Effects.Find((c, e) => c.BlocksAttack(e));
            Log($"  {Name(attacker)} is disarmed <color=#9aa4b5>(</color>{(d != null ? d.ColoredName : "Disarm")}<color=#9aa4b5>)</color>: no normal attack");
            attacker.ShowCallout("Disarmed", d != null ? d.color : Color.gray);
            yield return Wait(pauseBetweenTurns);
            yield break;
        }

        var skills = attacker.Skills;
        bool silenced = IsSilenced(attacker);
        var defender = PickTarget(attacker);
        if (defender == null) yield break;
        // a confused hit on its own side carries no skills
        if (skills == null || !EnemiesOf(attacker).Contains(defender)) { if (skills != null) skills.AttacksMade++; yield return BasicAttack(attacker, defender, null); yield break; }

        float factor = 1f;
        var guarded = defender;
        if (!defender.IsSummon && !(attacker.Effects != null && attacker.Effects.IgnoresTaunt)) defender = Combat.Intercept(this, defender, out factor);
        bool stepIn = defender != guarded && !Instant;   // the guard is seen stepping in front of the ally
        if (stepIn) yield return defender.StepInFront(guarded, attacker);
        // Mirror skills that fire on this attack roll now, so their mirror images strike together with it
        skills.AttacksMade++;
        var mirrors = new List<MirrorStrike>();
        if (!silenced)
            foreach (var state in skills.States)
            {
                var trigger = state.Definition.trigger;
                if ((state.Definition.delivery != SkillDelivery.Mirror && state.Definition.delivery != SkillDelivery.WithAttack) || trigger == null || !state.IsReady(Round)) continue;
                if (!trigger.CheckAfterAttack(state, this, null, defender, out var source)) continue;
                var ctx = NewContext(attacker, state.Definition, source, defender);
                ctx.State = state;
                var targets = state.Definition.targeting.Resolve(ctx);
                if (targets.Count == 0 || state.Definition.actions.Any(a => a != null && !a.CanExecute(ctx))) continue;
                mirrors.Add(new MirrorStrike { State = state, Ctx = ctx, Targets = targets });
            }

        yield return BasicAttack(attacker, defender, mirrors, factor);
        if (stepIn) yield return defender.StepBack();
        AnnounceDeaths();
        if (mirrors.Count > 0) yield return ResolveReactions();
        yield return AnswerAttack(defender, attacker);
        if (silenced) yield break;

        foreach (var state in skills.States.ToList())
        {
            if (attacker.Health.IsDead || Winner() != null) yield break;
            if (mirrors.Any(m => m.State == state)) continue;     // already struck with the attack
            var trigger = state.Definition.trigger;
            if (trigger == null || !state.IsReady(Round)) continue;
            if (!trigger.CheckAfterAttack(state, this, null, defender, out var source))
            {
                if (trigger is AttackTrigger at && !at.replacesAttack && at.chancePercent < 100f)
                    Verbose($"  · {SkillName(state.Definition)} didn't trigger <color=#6f7891>({trigger.Describe()})</color>");
                continue;
            }
            bool used = false;
            yield return TryUseSkill(attacker, state, source, defender, ok => used = ok);
            if (!used) Verbose($"  · {SkillName(state.Definition)} rolled, but had nothing to do (no valid target)");
            AnnounceDeaths();
        }
    }

    /// <summary>The attacked hero's "When Attacked" skills answer the attacker at once (e.g. confuse it).</summary>
    IEnumerator AnswerAttack(HeroCombatant defender, HeroCombatant attacker)
    {
        if (defender == null || defender.Skills == null || defender.Health.IsDead || IsSilenced(defender)) yield break;
        foreach (var state in defender.Skills.States.ToList())
        {
            if (defender.Health.IsDead || attacker.Health.IsDead || Winner() != null) yield break;
            var trigger = state.Definition.trigger;
            if (trigger == null || !state.IsReady(Round) || StunRule.Stops(state)) continue;
            if (!trigger.CheckAttacked(state, this, null, attacker, out var source)) continue;
            bool used = false;
            yield return TryUseSkill(defender, state, source, attacker, ok => used = ok);
            if (!used) Verbose($"  · {SkillName(state.Definition)} rolled, but had nothing to do (no valid target)");
            AnnounceDeaths();
        }
    }

    /// <summary>A Mirror skill rolled before the attack: its images strike its targets on the same hit.</summary>
    class MirrorStrike
    {
        public SkillState State;
        public SkillContext Ctx;
        public List<HeroCombatant> Targets;
    }

    IEnumerator BasicAttack(HeroCombatant attacker, HeroCombatant defender, List<MirrorStrike> mirrors, float factor = 1f)
    {
        bool beam = UsesBeam(attacker, defender);
        // an archer's ranged attack shoots an arrow: physical damage like a melee swing
        var kit = attacker.Kit;
        bool arrow = beam && kit != null && kit.rangedShot == RangedShot.Arrow;
        bool magic = beam ? !arrow : kit != null && kit.magicalMelee;
        var type = magic ? DamageType.Magical : DamageType.Physical;
        var fx = attacker.Effects;
        float raw = CombatFormulas.RawDamage(attacker.Hero.Stats, type) * (beam && magic ? beamPower : meleePower) * factor;
        bool sureCrit = fx != null && fx.HasGuaranteedCrit;
        if (fx != null) fx.ConsumeOnAttack(this);

        var images = new List<MirrorImage>();
        if (mirrors != null && mirrors.Count > 0)
        {
            foreach (var m in mirrors)
            {
                attacker.Skills.MarkUsed(m.State, Round, m.Ctx.TriggerSource);
                if (m.State.Definition.delivery == SkillDelivery.Mirror)
                    images.AddRange(SpawnMirrors(attacker, defender, m.Targets, m.State.Definition.color));
            }
            var first = mirrors[0].State.Definition;
            attacker.ShowCallout(first.DisplayName, first.color);
            SkillVfxPlayer.Glow(attacker, first.color);
            if (images.Count > 0) SkillVfxPlayer.Flash(attacker, first.color);   // the images appear in a flash
            BattleSfx.Play(BattleFxLibrary.Instance != null ? BattleFxLibrary.Instance.skillCastSound : null);
        }

        void Land()
        {
            var spec = HitSpec.Normal(type);
            spec.forceCrit = sureCrit;
            spec.onApplied = r => LogHit(attacker, defender, beam, r, arrow);
            Combat.Hit(this, attacker, defender, raw, spec);
            FirstSweep(attacker, defender, raw, type);
        }
        if (defender == attacker)
        {
            // confused with nobody else on its side: it hurts itself (no dash)
            yield return Wait(instantSkillDelay);
            Land();
            yield return Wait(instantSkillDelay);
            yield break;
        }
        yield return Strike(attacker, defender, beam, () =>
        {
            Land();
            if (mirrors == null) return;
            foreach (var m in mirrors)
            {
                var skill = m.State.Definition;
                Log($"  {Name(attacker)} uses <color=#{ColorUtility.ToHtmlStringRGB(skill.color)}><b>{skill.DisplayName}</b></color>");
                if (skill.vfx != null && skill.vfx.Enabled)
                    SkillVfxPlayer.PlayImpacts(skill.vfx, skill.vfx.ColorFor(skill), m.Targets, attacker);
                else if (skill.delivery == SkillDelivery.Mirror)   // With Attack skills without their own vfx show nothing extra
                    SkillVfxPlayer.PlayImpacts(DefaultMirrorVfx, skill.color, m.Targets, attacker);
                SkillAction.RunAll(m.Ctx, m.Targets);
            }
        }, null, arrow ? BasicArrow(attacker) : beam && kit != null && kit.thrownWeapon != null ? BasicThrow(attacker, kit.thrownWeapon) : null);
        foreach (var img in images) if (img != null) img.Dismiss();
    }

    bool sweptLeft, sweptRight;

    /// <summary>FightRules.FirstSweep: the team's first normal attack also hits the other enemies.</summary>
    void FirstSweep(HeroCombatant attacker, HeroCombatant defender, float raw, DamageType type)
    {
        bool isLeft = IsLeft(attacker);
        float share = attacker.Effects != null ? FightRules.Sweep(attacker.Effects.Rules) : 0f;
        if (share <= 0f || (isLeft ? sweptLeft : sweptRight) || !EnemiesOf(attacker).Contains(defender)) return;
        if (isLeft) sweptLeft = true; else sweptRight = true;
        var others = EnemiesOf(attacker).Where(c => c != defender && !c.Health.IsDead).ToList();
        if (others.Count > 0) SkillVfxPlayer.PlayImpacts(DefaultMirrorVfx, new Color(1f, 0.85f, 0.35f), others, attacker);
        foreach (var other in others)
        {
            var spec = HitSpec.Normal(type);
            spec.onApplied = r => Combat.LogDamage(this, other, r);
            Combat.Hit(this, attacker, other, raw * share, spec);
        }
    }

    /// <summary>FightRules.RoundHeal.</summary>
    void RoundHeals()
    {
        foreach (var c in Everyone.Where(c => !c.Health.IsDead && !c.IsSummon && c.Effects != null).ToList())
        {
            int healed = c.Health.Heal(FightRules.HealEachRound(c.Effects.Rules, c.Health.Max));
            if (healed > 0) Log($"  {Name(c)} recovers <color=#66ff77><b>{healed}</b></color> <color=#9aa4b5>({c.Health.Current}/{c.Health.Max} HP)</color>");
        }
    }

    static readonly SkillVfx DefaultMirrorVfx = new SkillVfx { style = SkillVfxStyle.Shockwave, cameraShake = false, size = 0.8f };

    /// <summary>An archer's normal shot: a plain arrow, smaller than a skill's, with a faint pale streak.</summary>
    static System.Action<Vector3, Vector3, System.Action> BasicArrow(HeroCombatant archer)
    {
        float length = SkillVfxPlayer.BoundsOf(archer).size.y * 0.38f;
        return (from, to, arrive) => ArrowShot.Fire(from, to, new Color(1f, 0.92f, 0.7f, 0.6f), length, arrive);
    }

    /// <summary>A hero that throws its own weapon (HeroDefinition.thrownWeapon): it flies to the target and back.</summary>
    static System.Action<Vector3, Vector3, System.Action> BasicThrow(HeroCombatant thrower, Sprite weapon)
    {
        float length = SkillVfxPlayer.BoundsOf(thrower).size.y * 0.55f;
        return (from, to, arrive) => ThrownWeapon.Fire(from, to, weapon, length, new Color(0.55f, 0.85f, 1f, 0.55f), arrive);
    }

    /// <summary>One mirror image per target other than the one the hero itself goes for.</summary>
    List<MirrorImage> SpawnMirrors(HeroCombatant caster, HeroCombatant heroTarget, List<HeroCombatant> targets, Color color)
    {
        var list = new List<MirrorImage>();
        foreach (var t in targets)
        {
            if (t == null || t == heroTarget) continue;
            var img = MirrorImage.Spawn(caster, t.transform.position - heroTarget.transform.position, color);
            if (img != null) list.Add(img);
        }
        return list;
    }

    SkillContext NewContext(HeroCombatant caster, SkillDefinition skill, HeroCombatant source, HeroCombatant attackTarget = null) =>
        new SkillContext { Battle = this, Caster = caster, Skill = skill, TriggerSource = source, AttackTarget = attackTarget };

    /// <summary>Resolves targets; if the skill can go, plays it. done(true) when it was used.</summary>
    IEnumerator TryUseSkill(HeroCombatant caster, SkillState state, HeroCombatant source, HeroCombatant attackTarget, System.Action<bool> done)
    {
        var ctx = NewContext(caster, state.Definition, source, attackTarget);
        ctx.State = state;
        var targets = state.Definition.targeting.Resolve(ctx);
        if (targets.Count == 0 || state.Definition.actions.Any(a => a != null && !a.CanExecute(ctx)))
        {
            done?.Invoke(false);
            yield break;
        }
        yield return UseSkill(ctx, state, targets);
        done?.Invoke(true);
    }

    /// <summary>Plays a skill: name popup, the delivery animation, then every action on every target.</summary>
    IEnumerator UseSkill(SkillContext ctx, SkillState state, List<HeroCombatant> targets)
    {
        var skill = state.Definition;
        var caster = ctx.Caster;
        caster.Skills.MarkUsed(state, Round, ctx.TriggerSource);
        if (skill.trigger == null || !skill.trigger.IsPassive) SkillUsed?.Invoke(caster, skill);

        if (skill.trigger != null && skill.trigger.IsPassive)
        {
            // passives switch on quietly: no pause, just the popup and the effect
            Log($"  {Name(caster)}'s passive {SkillName(skill)} is active");
            caster.ShowCallout(skill.DisplayName, skill.color);
            SkillAction.RunAll(ctx, targets);
            yield return Wait(0.15f);
            yield break;
        }

        string why = ctx.TriggerSource != null && ctx.TriggerSource != caster ? $" <color=#9aa4b5>(triggered by {Name(ctx.TriggerSource)})</color>" : "";
        Log($"  {Name(caster)} uses <color=#{ColorUtility.ToHtmlStringRGB(skill.color)}><b>{skill.DisplayName}</b></color>{why}");
        void Callout()
        {
            caster.ShowCallout(skill.DisplayName, skill.color);
            SkillVfxPlayer.Glow(caster, skill.color);   // every cast: the caster's outline flares in the skill's colour
            BattleSfx.Play(BattleFxLibrary.Instance != null ? BattleFxLibrary.Instance.skillCastSound : null);
        }

        void Apply()
        {
            SkillAction.RunAll(ctx, targets);
            if (caster.Effects != null && skill.actions.Any(a => a != null && a.DealsDamage)) caster.Effects.ConsumeOnAttack(this);
        }

        var primary = targets[0];
        bool dashes = skill.delivery == SkillDelivery.Melee || skill.delivery == SkillDelivery.Mirror || skill.delivery == SkillDelivery.WithAttack;
        bool moves = skill.delivery != SkillDelivery.Instant && primary != caster &&
                     !(dashes && !EnemiesOf(caster).Contains(primary));   // no dashing at allies
        var vfx = skill.vfx;
        bool hasVfx = vfx != null && vfx.Enabled;
        // a melee skill with several enemies: the hero charges each one in turn and strikes it himself
        // (the same hits in the same order as Apply(): every target, then the "elsewhere" actions)
        if (moves && skill.delivery == SkillDelivery.Melee && targets.Count > 1 && targets.All(t => EnemiesOf(caster).Contains(t)))
        {
            bool first = true;
            foreach (var t in targets.ToList())
            {
                if (t == null || t.Health.IsDead) continue;
                var target = t;
                if (!first) SkillVfxPlayer.Glow(caster, skill.color);   // the outline flares on every charge (the first: with the callout)
                yield return Strike(caster, target, false, () =>
                {
                    if (hasVfx) SkillVfxPlayer.PlayImpacts(vfx, vfx.ColorFor(skill), new[] { target }, caster);
                    SkillAction.RunOn(ctx, target);
                }, first ? Callout : null);
                first = false;
            }
            SkillAction.RunElsewhere(ctx);
            if (caster.Effects != null && skill.actions.Any(a => a != null && a.DealsDamage)) caster.Effects.ConsumeOnAttack(this);
            yield return Wait(instantSkillDelay);
            yield break;
        }
        if (moves)
        {
            var images = skill.delivery == SkillDelivery.Mirror ? SpawnMirrors(caster, primary, targets, skill.color) : null;
            if (images != null && images.Count > 0) SkillVfxPlayer.Flash(caster, skill.color);
            // a ranged skill with the Arrow style shoots a real arrow instead of the beam
            System.Action<Vector3, Vector3, System.Action> arrow = null;
            if (hasVfx && vfx.style == SkillVfxStyle.Arrow && skill.delivery == SkillDelivery.Ranged)
            {
                var arrowColor = vfx.ColorFor(skill);
                float arrowLength = SkillVfxPlayer.BoundsOf(caster).size.y * 0.55f * vfx.size;
                var others = targets.Where(t => t != null && t != primary).ToList();
                arrow = (from, to, arrive) =>
                {
                    ArrowShot.Fire(from, to, arrowColor, arrowLength, arrive);
                    // one arrow to each other target too (e.g. Fire Arrow Volley); the hits land with the main arrow
                    foreach (var t in others)
                    {
                        var b = SkillVfxPlayer.BoundsOf(t);
                        ArrowShot.Fire(from, new Vector3(b.center.x, b.min.y + b.size.y * 0.55f, from.z), arrowColor, arrowLength, null);
                    }
                };
            }
            // a ranged skill may tint / resize the hero's beam (e.g. a small red beam)
            bool beamLook = arrow == null && skill.delivery == SkillDelivery.Ranged && vfx != null && vfx.HasBeamLook;
            if (beamLook) caster.SetBeamLook(vfx.beamColor.a > 0f ? vfx.beamColor : skill.color, vfx.beamSize);
            bool split = arrow == null && skill.delivery == SkillDelivery.Ranged && vfx != null && vfx.beamEveryTarget && targets.Count > 1;
            if (split) caster.SetBeamSplit(targets.Where(t => t != primary));
            caster.StrikeFromBehind = skill.delivery == SkillDelivery.Melee && vfx != null && vfx.fromBehind;   // e.g. Assassinate
            yield return Strike(caster, primary, skill.delivery == SkillDelivery.Ranged, () =>
            {
                if (hasVfx) SkillVfxPlayer.PlayImpacts(vfx, vfx.ColorFor(skill), targets, caster);
                else if (images != null) SkillVfxPlayer.PlayImpacts(DefaultMirrorVfx, skill.color, targets, caster);
                Apply();
            }, Callout, arrow);
            if (beamLook) caster.ResetBeamLook();
            if (split) caster.SetBeamSplit(null);
            if (images != null) foreach (var img in images) if (img != null) img.Dismiss();
        }
        else
        {
            Callout();
            // the caster strikes its spell pose first; the spell goes off at the pose's peak
            if (!Instant) yield return caster.CastPose();
            // with a VFX the damage lands when its wave reaches the targets
            float hitAt = hasVfx ? Mathf.Max(instantSkillDelay, SkillVfxPlayer.LeadTime(vfx)) : instantSkillDelay;
            if (hasVfx && SkillVfxPlayer.Travels(vfx.style))
            {
                // the bolt / chakra goes target to target: each one is hit as it arrives
                var chain = SkillVfxPlayer.TravelOrder(vfx.style, caster, targets);
                float hop = SkillVfxPlayer.HopTime(vfx.style);
                SkillVfxPlayer.Play(vfx, vfx.ColorFor(skill), caster, chain, 0f);
                foreach (var t in chain)
                {
                    yield return Wait(hop);
                    SkillAction.RunOn(ctx, t);
                }
                SkillAction.RunElsewhere(ctx);
                if (caster.Effects != null && skill.actions.Any(a => a != null && a.DealsDamage)) caster.Effects.ConsumeOnAttack(this);
                yield return Wait(instantSkillDelay);
                yield break;
            }
            if (hasVfx && vfx.style == SkillVfxStyle.SoulDrain)
                hitAt = Mathf.Max(hitAt, SoulWisp.Play(ctx.TriggerSource, caster, vfx.ColorFor(skill)));   // lands with the soul
            else if (hasVfx) SkillVfxPlayer.Play(vfx, vfx.ColorFor(skill), caster, targets, hitAt);
            yield return Wait(hitAt);
            Apply();
            yield return Wait(instantSkillDelay);
        }
    }

    /// <summary>Lets heroes react out of turn (e.g. heal an ally whose health just dropped), until nobody reacts.</summary>
    IEnumerator ResolveReactions()
    {
        // skills set off by a hero falling (Bloodlust, Vengeful Spirits)
        while (pendingSkills.Count > 0 && Winner() == null)
        {
            var p = pendingSkills[0];
            pendingSkills.RemoveAt(0);
            if (p.hero == null || p.hero.Health.IsDead || IsSilenced(p.hero) || !p.state.IsReady(Round)) continue;
            bool used = false;
            yield return TryUseSkill(p.hero, p.state, p.source, null, ok => used = ok);
            if (!used) Verbose($"  · {SkillName(p.state.Definition)}: no valid target");
            AnnounceDeaths();
        }

        for (int guard = 0; guard < 20 && Winner() == null; guard++)
        {
            // stunned heroes still react with Command and Passive skills (StunRule, checked in ChooseReaction)
            var reactors = Everyone.Where(c => c.Skills != null && !c.Health.IsDead && !c.IsSummon && !c.IsDummy && !IsSilenced(c))
                                   .OrderByDescending(c => c.Hero.Stats.speed).ToList();
            bool reacted = false;
            foreach (var c in reactors)
            {
                var state = c.Skills.ChooseReaction(this, out var source);
                if (state == null) continue;
                bool used = false;
                yield return TryUseSkill(c, state, source, null, ok => used = ok);
                if (!used) { c.Skills.MarkUsed(state, Round, source); continue; }   // nothing to do: don't retry for this hero
                AnnounceDeaths();
                reacted = true;
                break;
            }
            if (!reacted) yield break;
        }
    }

    /// <summary>
    /// Called by a hero's health right before a hit would kill it. A ready "Ally Would Die" skill on its team
    /// saves it: the hero stays at 1 HP and the skill's actions run on it straight away (no animation).
    /// </summary>
    System.Action TrySaveFromDeath(HeroCombatant dying)
    {
        if (!fighting) return null;
        foreach (var saver in TeamOf(dying).Where(c => !c.Health.IsDead && !c.IsSummon && !c.IsDummy && c.Skills != null && !IsSilenced(c)).ToList())
        {
            foreach (var state in saver.Skills.States)
            {
                var trigger = state.Definition.trigger;
                if (trigger == null || !state.IsReady(Round) || !trigger.WouldSave(state, this, dying)) continue;

                var ctx = NewContext(saver, state.Definition, dying);
                return () =>
                {
                    var targets = state.Definition.targeting.Resolve(ctx);
                    if (targets.Count == 0) targets.Add(dying);
                    saver.Skills.MarkUsed(state, Round, dying);
                    var skill = state.Definition;
                    Log($"  {Name(saver)} uses <color=#{ColorUtility.ToHtmlStringRGB(skill.color)}><b>{skill.DisplayName}</b></color> " +
                        $"<color=#9aa4b5>— {Name(dying)} would have died</color>");
                    saver.ShowCallout(skill.DisplayName, skill.color);
                    SkillVfxPlayer.Glow(saver, skill.color);
                    SkillAction.RunAll(ctx, targets);
                };
            }
        }
        return null;
    }

    bool? Winner()
    {
        if (!AnyAlive(Right)) return true;
        if (!AnyAlive(Left)) return false;
        return null;
    }

    void AnnounceDeaths()
    {
        foreach (var c in Everyone.ToList())
        {
            if (!c.Health.IsDead || !announcedDead.Add(c)) continue;
            if (c.IsSummon)
            {
                Log($"  {Name(c)} is destroyed");
                DespawnSummon(c, 1.2f);
            }
            else
            {
                var killer = c.LastAttacker;
                Log($"  <b>{Name(c)} is defeated!</b>" + (killer != null && killer != c ? $" <color=#9aa4b5>(by {Name(killer)})</color>" : ""));
                QueueFallTriggers(c, killer);
                RemoveAuras(c);
                UpdateFormationRows();
            }
        }
    }

    void QueueFallTriggers(HeroCombatant fallen, HeroCombatant killer)
    {
        foreach (var h in Everyone.Where(x => !x.Health.IsDead && !x.IsSummon && !x.IsDummy && x.Skills != null).ToList())
            foreach (var s in h.Skills.States)
            {
                var trigger = s.Definition.trigger;
                if (trigger == null || !s.IsReady(Round)) continue;
                if (trigger.CheckDeath(s, this, fallen, killer, out var source))
                    pendingSkills.Add(new PendingSkill { hero = h, state = s, source = source });
            }
    }

    // ---------------- summons ----------------

    class SummonInfo
    {
        public HeroCombatant unit;
        public HeroCombatant owner;
        public GameObject prefab;
        public bool left;
        public int roundsLeft;   // 0 = no limit
    }

    readonly List<SummonInfo> summons = new List<SummonInfo>();

    public bool HasLiveSummon(HeroCombatant owner, GameObject prefab) =>
        summons.Any(s => s.owner == owner && s.prefab == prefab && s.unit != null && !s.unit.Health.IsDead);

    public HeroCombatant Summon(HeroCombatant owner, GameObject prefab, int maxHealth, int lifetimeRounds, Vector2 offset)
    {
        if (owner == null || prefab == null) return null;
        bool left = IsLeft(owner);
        float dir = left ? 1f : -1f;
        // stand in front of the team's front line (the open middle), at the caster's height, so it can soak hits
        var line = (left ? leftTeam : rightTeam).Where(c => c != null).Select(c => c.HomePosition.x).DefaultIfEmpty(owner.transform.position.x);
        float frontX = left ? line.Max() : line.Min();
        var pos = new Vector3(frontX + offset.x * dir, owner.HomePosition.y + offset.y, owner.transform.position.z);

        var go = Instantiate(prefab, pos, Quaternion.identity);
        var unit = go.GetComponent<HeroCombatant>();
        var hero = go.GetComponent<Hero>();
        if (unit == null || hero == null) { Destroy(go); return null; }

        hero.Initialize(hero.Definition, null, maxHealth);
        unit.IsSummon = true;
        unit.SummonOwner = owner;
        unit.Row = FormationRow.Front;
        var sr = hero.Visual != null ? hero.Visual.GetComponent<SpriteRenderer>() : null;
        if (sr != null) { sr.flipX = !left; sr.sortingOrder = 3; }
        unit.RecordHome();              // remember this spot / facing (Initialize already set its health)
        var u = unit;

        summons.Add(new SummonInfo { unit = u, owner = owner, prefab = prefab, left = left, roundsLeft = lifetimeRounds });
        u.Health.Died += () => OnSummonDied(u);
        return unit;
    }

    /// <summary>
    /// A summon whose HP hits 0 vanishes from the field at once, on the hit that killed it. Being dead, it can't be
    /// targeted or guard anyone; AnnounceDeaths logs it and removes the object after the hit line is written.
    /// </summary>
    void OnSummonDied(HeroCombatant unit)
    {
        if (unit != null && summons.Any(s => s.unit == unit)) unit.gameObject.SetActive(false);
    }

    void AgeSummons()
    {
        foreach (var s in summons.ToList())
        {
            if (s.unit == null || s.unit.Health.IsDead || s.roundsLeft <= 0) continue;
            if (--s.roundsLeft == 0)
            {
                Log($"  {Name(s.unit)} vanishes");
                BattleFx.Vanish(s.unit);
                DespawnSummon(s.unit, 0f);
            }
        }
    }

    void DespawnSummon(HeroCombatant unit, float delay)
    {
        var s = summons.Find(x => x.unit == unit);
        if (s == null) return;
        summons.Remove(s);
        if (unit != null) Destroy(unit.gameObject, Instant ? 0f : delay);
    }

    void ClearSummons()
    {
        foreach (var s in summons) if (s.unit != null) Destroy(s.unit.gameObject);
        summons.Clear();
    }

    // ---------------- IBattle ----------------

    public void Revive(HeroCombatant hero, int health)
    {
        announcedDead.Remove(hero);
        hero.Revive(health);
        UpdateFormationRows();
    }

    readonly Dictionary<HeroCombatant, Vector2Int> pulled = new Dictionary<HeroCombatant, Vector2Int>();   // where they stood at the start

    public bool PullForward(HeroCombatant hero)
    {
        if (!SkillTargeting.FreeFrontCell(TeamOf(hero), hero, out var cell)) return false;
        if (!pulled.ContainsKey(hero)) pulled[hero] = hero.GridCell;
        MoveTo(hero, cell);
        UpdateFormationRows();
        return true;
    }

    void MoveTo(HeroCombatant hero, Vector2Int cell)
    {
        hero.GridCell = cell;
        hero.MoveHome(BattleSetup.CellPosition(cell, IsLeft(hero)), 2 + cell.y * 2, Instant || !fighting);
    }

    public IEnumerable<HeroCombatant> TeamOf(HeroCombatant hero) => IsLeft(hero) ? Left : Right;
    IEnumerable<HeroCombatant> IBattle.EnemiesOf(HeroCombatant hero) => EnemiesOf(hero);
    void IBattle.Log(string line) => Log(line);
    public string NameOf(HeroCombatant hero) => Name(hero);

    public HeroCombatant PickDefaultTarget(HeroCombatant attacker, IReadOnlyList<HeroCombatant> candidates) =>
        PickFrom(attacker, candidates.Where(c => c != null && !c.Health.IsDead).ToList());

    HeroCombatant PickTarget(HeroCombatant attacker)
    {
        // confused: a chance to swing at any unit at all, allies included
        float confuse = attacker.Effects != null ? attacker.Effects.ConfuseChance : 0f;
        if (confuse > 0f)
        {
            var conf = attacker.Effects.Find((c, e) => c.ConfuseChancePercent(e) > 0f);
            if (BattleRandom.Value < confuse)
            {
                bool ownSide = attacker.Effects.ConfuseHitsOwnSide;
                var anyone = (ownSide ? TeamOf(attacker) : Everyone).Where(c => c != attacker && !c.Health.IsDead && !c.IsSummon).ToList();
                if (ownSide && anyone.Count == 0)
                {
                    Log($"  {Name(attacker)} is under {ConfName(conf)} and, with no ally to hit, strikes itself!");
                    attacker.ShowCallout((conf != null ? conf.DisplayName : "Confused") + "!", conf != null ? conf.color : new Color(0.85f, 0.55f, 1f));
                    return attacker;
                }
                if (anyone.Count > 0)
                {
                    var t = anyone[BattleRandom.Range(0, anyone.Count)];
                    Log($"  {Name(attacker)} is under {ConfName(conf)} and attacks {(ownSide ? "its own ally " : "")}{Name(t)}!");
                    attacker.ShowCallout((conf != null ? conf.DisplayName : "Confused") + "!", conf != null ? conf.color : new Color(0.85f, 0.55f, 1f));
                    return t;
                }
            }
            else Verbose($"  · {Name(attacker)} shakes off {ConfName(conf)} this time");
        }

        // summons are only attacked when they taunt, or when they guard the hero that was picked
        bool keen = attacker.Effects != null && attacker.Effects.IgnoresTaunt;   // Keen Sight: no taunts, no bodyguards
        var pick = PickFrom(attacker, EnemiesOf(attacker)
            .Where(c => !c.Health.IsDead && (!c.IsSummon || (!keen && c.Effects != null && c.Effects.IsTaunting))).ToList(), keen);
        var guard = keen ? pick : GuardOf(pick);
        if (guard != pick) Log($"  {Name(guard)} steps in front of {Name(pick)}");
        return guard;
    }

    static string ConfName(StatusEffectDefinition e) => e != null ? e.ColoredName : "<color=#d98cff>Confuse</color>";

    public HeroCombatant GuardOf(HeroCombatant target)
    {
        if (target == null) return null;
        var guard = TeamOf(target).FirstOrDefault(c => c != target && !c.Health.IsDead && c.Effects != null && c.Effects.Guards(target));
        return guard != null ? guard : target;
    }

    HeroCombatant PickFrom(HeroCombatant attacker, List<HeroCombatant> alive, bool ignoreTaunt = false)
    {
        if (alive.Count == 0) return null;
        // taunt: if any candidate taunts, attacks must go to one of them
        var taunters = ignoreTaunt ? new List<HeroCombatant>() : alive.Where(c => c.Effects != null && c.Effects.IsTaunting).ToList();
        if (taunters.Count > 0) alive = taunters;
        switch (targetRule)
        {
            case TargetRule.LowestHealth:
                return alive.OrderBy(c => c.Health.Current).ThenBy(_ => BattleRandom.Value).First();
            case TargetRule.Nearest:
                float x = attacker.transform.position.x;
                return alive.OrderBy(c => Mathf.Abs(c.transform.position.x - x)).First();
            case TargetRule.FrontLine:
                return FrontLineOf(alive, attacker);
            default:
                return alive[BattleRandom.Range(0, alive.Count)];
        }
    }

    /// <summary>A random candidate in the front-most living column (grid), or in the front row.</summary>
    static HeroCombatant FrontLineOf(List<HeroCombatant> alive, HeroCombatant attacker)
    {
        List<HeroCombatant> front;
        var onGrid = alive.Where(c => c.OnGrid).ToList();
        if (onGrid.Count > 0)
        {
            int col = onGrid.Min(c => c.GridCell.x);
            front = onGrid.Where(c => c.GridCell.x == col).ToList();
            front.AddRange(alive.Where(c => !c.OnGrid));          // summons stand in front of the line
        }
        else
        {
            front = alive.Where(c => c.Row == FormationRow.Front).ToList();
            if (front.Count == 0) front = alive;
        }
        return front[BattleRandom.Range(0, front.Count)];
    }

    /// <summary>
    /// Grid teams: the front-most living column is the Front row, everyone behind it the Back row
    /// (front / back row skills use this). Re-checked at the start of each round and after every fall.
    /// </summary>
    void UpdateFormationRows()
    {
        foreach (var team in new[] { leftTeam, rightTeam })
        {
            var grid = team.Where(c => c != null && c.OnGrid).ToList();
            var alive = grid.Where(c => !c.Health.IsDead).ToList();
            if (alive.Count == 0) continue;
            int front = alive.Min(c => c.GridCell.x);
            foreach (var c in grid) c.Row = c.GridCell.x == front ? FormationRow.Front : FormationRow.Back;
        }
    }

    /// <summary>Picks this turn's attack according to the attack mode.</summary>
    bool UsesBeam(HeroCombatant attacker, HeroCombatant defender)
    {
        turnsTaken.TryGetValue(attacker, out int n);
        turnsTaken[attacker] = n + 1;
        var def = attacker.Kit;
        if (def != null && def.attackStyle == HeroAttackStyle.RangedOnly) return true;    // e.g. an archer
        if (def != null && def.attackStyle == HeroAttackStyle.MeleeOnly) return false;
        switch (attackMode)
        {
            case AttackMode.Ranged: return true;
            case AttackMode.BestDamage: return PrefersBeam(attacker, defender);
            case AttackMode.Alternate: return n % 2 == 1;
            default: return false;
        }
    }

    /// <summary>Uses the beam when its expected damage beats the melee swing against this defender.</summary>
    bool PrefersBeam(HeroCombatant attacker, HeroCombatant defender)
    {
        var a = attacker.Hero.Stats;
        var d = defender.Hero.Stats;
        float melee = a.attack * meleePower * CombatFormulas.DamageTakenMultiplier(d, DamageType.Physical);
        float magic = a.intelligence * beamPower * CombatFormulas.DamageTakenMultiplier(d, DamageType.Magical);
        return magic > melee;
    }

    string ModeText()
    {
        switch (attackMode)
        {
            case AttackMode.Ranged: return "beam only";
            case AttackMode.Alternate: return "melee and beam, alternating";
            case AttackMode.BestDamage: return "best damage against the target";
            default: return "melee only";
        }
    }

    string TargetText()
    {
        switch (targetRule)
        {
            case TargetRule.LowestHealth: return "lowest HP enemy";
            case TargetRule.Nearest: return "nearest enemy";
            case TargetRule.FrontLine: return "front line first";
            default: return "random enemy";
        }
    }

    // ---------------- log ----------------

    void LogHit(HeroCombatant attacker, HeroCombatant defender, bool beam, DamageResult r, bool arrow = false)
    {
        string move = arrow ? "shoots an arrow at" : beam ? "fires the beam at" : "strikes";
        if (r.missed)
        {
            Log($"  {Name(attacker)} {move} {Name(defender)}… <color=#b0b0b0>misses! (blind)</color>");
            return;
        }
        if (r.dodged)
        {
            Log($"  {Name(attacker)} {move} {Name(defender)}… <color=#b0b0b0>dodged!</color>");
            return;
        }
        if (r.immune)
        {
            Log($"  {Name(attacker)} {move} {Name(defender)}… <color=#ffd966>immune!</color> " +
                $"<color=#9aa4b5>({defender.Health.Current}/{defender.Health.Max} HP left)</color>");   // the server parity test reads every HP
            return;
        }
        string kind = r.type == DamageType.Magical ? "magical" : "physical";
        string amount = r.critical ? $"<color=#ffb020><b>{r.amount} CRIT!</b></color>" : $"<b>{r.amount}</b>";
        string shield = r.absorbed > 0 ? $" <color=#9fd8ff>({r.absorbed} absorbed by shield)</color>" : "";
        Log($"  {Name(attacker)} {move} {Name(defender)} for {amount} {kind} damage{shield} " +
            $"<color=#9aa4b5>({defender.Health.Current}/{defender.Health.Max} HP left)</color>");
    }

    string Describe(HeroCombatant c)
    {
        var s = c.Hero.Stats;
        string lv = c.Hero.Level > 0 ? $" <color=#ffd27a>Lv {c.Hero.Level}</color>" : "";
        return $"{Name(c)}{lv} <color=#9aa4b5>HP {c.Health.Max} · ATK {s.attack} · DEF {s.defense} · SPD {s.speed} · " +
               $"ARM {s.armour} · INT {s.intelligence} · LUK {s.luck}</color>" + SkillsText(c);
    }

    static string SkillsText(HeroCombatant c)
    {
        if (c.Skills == null) return "";
        var names = c.Skills.Loadout.All().Select(sk => $"<color=#{ColorUtility.ToHtmlStringRGB(sk.color)}>{sk.DisplayName}</color> <color=#9aa4b5>Lv {SkillScaler.LevelOf(sk)}</color>").ToList();
        return names.Count > 0 ? " <color=#9aa4b5>· Skills:</color> " + string.Join(", ", names) : "";
    }

    /// <summary>The colour of a side's names in the log.</summary>
    public string Hex(bool left) => ColorUtility.ToHtmlStringRGB(left ? leftColor : rightColor);

    string Name(HeroCombatant c) => $"<color=#{Hex(IsLeft(c))}>{c.Hero.DisplayName}</color>";

    string TeamName(bool left)
    {
        var team = left ? Left : Right;
        string members = string.Join(" & ", team.Select(c => c.Hero.DisplayName));
        string label = left ? leftTeamName : rightTeamName;
        return $"<color=#{Hex(left)}><b>{(string.IsNullOrEmpty(label) ? members : label)}</b></color>" +
               (string.IsNullOrEmpty(label) ? "" : $" <color=#9aa4b5>({members})</color>");
    }

    void Log(string line)
    {
        Recorded?.Add(line);
        if (log != null) log.Add(line);
    }

    /// <summary>Test-only detail (failed rolls, skills without a target).</summary>
    void Verbose(string line)
    {
        if (verboseLog) Log($"<color=#6f7891>{line}</color>");
    }

    static string SkillName(SkillDefinition s) => $"<color=#{ColorUtility.ToHtmlStringRGB(s.color)}><b>{s.DisplayName}</b></color>";

    /// <summary>Clears the status line (the level battles start on their own: no "Press FIGHT" hint).</summary>
    public void ClearStatus() => SetStatus("");

    void SetStatus(string s)
    {
        if (statusText != null) statusText.text = s;
    }

    void UpdateTally()
    {
        if (tallyText == null) return;
        tallyText.text = $"<color=#{Hex(true)}>{ShortName(true)}</color> {leftWins}  –  {rightWins} <color=#{Hex(false)}>{ShortName(false)}</color>" +
                         (draws > 0 ? $"   <color=#9aa4b5>({draws} draw{(draws == 1 ? "" : "s")})</color>" : "");
    }

    string ShortName(bool left)
    {
        string label = left ? leftTeamName : rightTeamName;
        return string.IsNullOrEmpty(label) ? string.Join(" & ", (left ? Left : Right).Select(c => c.Hero.DisplayName)) : label;
    }
}
