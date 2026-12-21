using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A fight decided at once, hidden, with the real battle rules: for bot fights and quick resolves (World Map).
/// The same request and seed always give the same result, and the Battle scene plays that same fight when it is
/// given the same seed (BattleManager.Seed).
/// </summary>
public static class QuickBattle
{
    public class Result
    {
        public BattleManager.Outcome outcome;
        public int seed;
        public int rounds;
        public int leftAlive, rightAlive;
        /// <summary>The player's heroes that died (asset names).</summary>
        public List<string> leftFallen = new List<string>();
        /// <summary>HP the right side has left at the end (a boss's HP carries over between rally fights).</summary>
        public long rightHp;
        /// <summary>The fight, to watch it again (Replays.Save).</summary>
        public MatchRecord record;
        /// <summary>Damage dealt by each hero, in team order.</summary>
        public List<int> leftDamage, rightDamage;
        /// <summary>The colours of each side's names in the log (RRGGBB).</summary>
        public string leftHex, rightHex;
        /// <summary>The battle log (only when asked for).</summary>
        public List<string> lines;
        public bool LeftWon => outcome == BattleManager.Outcome.LeftWon;
    }

    /// <summary>The player's team (request.playerTeam) against request.enemies, like the Battle scene sets it up.</summary>
    public static Result Run(CustomBattle.Request request, int seed, bool keepLog = false) => Run(request, null, seed, keepLog);

    /// <summary>Two generated teams (bot against bot): <paramref name="left"/> takes the player's side of the field.</summary>
    public static Result Run(List<CustomBattle.Unit> left, List<CustomBattle.Unit> right, int seed, string leftName = "Attackers", string rightName = "Defenders", bool keepLog = false) =>
        Run(new CustomBattle.Request { enemies = right, enemyName = rightName, maxRounds = 30 }, left, seed, keepLog, leftName);

    /// <summary>A recorded match once more, unseen (Replays.Check).</summary>
    public static Result Run(MatchRecord match, bool keepLog = false) =>
        Run(new CustomBattle.Request { replay = match, enemyName = match.rightName, maxRounds = match.maxRounds }, null, match.seed, keepLog, match.leftName);

    static Result Run(CustomBattle.Request request, List<CustomBattle.Unit> leftUnits, int seed, bool keepLog, string leftName = "Your team")
    {
        var res = new Result { lines = keepLog ? new List<string>() : null };
        var root = new GameObject("QuickBattle");
        var damage = new Dictionary<HeroCombatant, int>();
        void Count(HeroCombatant source, int amount)
        {
            if (source != null) damage[source] = Dealt(source) + amount;
        }
        int Dealt(HeroCombatant c) => damage.TryGetValue(c, out int d) ? d : 0;
        Combat.DamageDealt += Count;
        try
        {
            var left = new List<HeroCombatant>();
            var right = new List<HeroCombatant>();
            var mine = new List<(string hero, HeroCombatant c)>();
            if (request.replay != null)
                foreach (var u in request.replay.left)
                {
                    var c = BattleSetup.SpawnRecorded(u, true, root.transform);
                    if (c != null) left.Add(c);
                }
            else if (leftUnits != null)
                foreach (var u in leftUnits)
                {
                    var c = BattleSetup.SpawnUnit(u, true, root.transform, out _);
                    if (c != null) left.Add(c);
                }
            else if (request.playerTeam != null)
                foreach (var e in request.playerTeam)
                {
                    var c = BattleSetup.SpawnPlayerHero(e, root.transform);
                    if (c == null) continue;
                    left.Add(c);
                    mine.Add((e.hero, c));
                }
            if (request.replay != null)
                foreach (var u in request.replay.right)
                {
                    var c = BattleSetup.SpawnRecorded(u, false, root.transform);
                    if (c != null) right.Add(c);
                }
            else foreach (var u in request.enemies)
            {
                var c = BattleSetup.SpawnUnit(u, false, root.transform, out _);
                if (c != null) right.Add(c);
            }

            var battle = root.AddComponent<BattleManager>();
            battle.SetTeams(left, right);
            battle.SetTeamNames(leftName, request.enemyName);
            battle.MaxRounds = request.maxRounds;
            battle.DecideByHealth = true;
            battle.Targeting = BattleManager.TargetRule.FrontLine;   // as LevelBattleController
            battle.Seed = seed;
            battle.Recorded = res.lines;

            res.outcome = battle.RunInstant();
            res.seed = battle.LastSeed;
            res.record = battle.LastRecord;
            res.rounds = battle.Round;
            res.leftDamage = left.ConvertAll(Dealt);
            res.rightDamage = right.ConvertAll(Dealt);
            (res.leftHex, res.rightHex) = (battle.Hex(true), battle.Hex(false));
            res.leftAlive = left.FindAll(c => !c.Health.IsDead).Count;
            res.rightAlive = right.FindAll(c => !c.Health.IsDead).Count;
            foreach (var (hero, c) in mine) if (c.Health.IsDead) res.leftFallen.Add(hero);
            foreach (var c in right) res.rightHp += c.Health.IsDead ? 0 : c.Health.Current;
        }
        finally
        {
            Combat.DamageDealt -= Count;
            Object.DestroyImmediate(root);   // same frame: never drawn, nothing left behind
        }
        return res;
    }

    /// <summary>
    /// Self-check (run in Play mode): the same request and seed twice must give the same log, line for line.
    /// Returns null when it holds, else what differed.
    /// </summary>
    public static string SelfCheck(CustomBattle.Request request, int seed)
    {
        var a = Run(request, seed, true);
        var b = Run(request, seed, true);
        if (a.outcome == BattleManager.Outcome.None) return "the fight did not start (empty team?)";
        if (a.lines.Count != b.lines.Count) return $"log length differs: {a.lines.Count} vs {b.lines.Count}";
        for (int i = 0; i < a.lines.Count; i++)
            if (a.lines[i] != b.lines[i]) return $"line {i} differs:\n{a.lines[i]}\n{b.lines[i]}";
        return a.outcome != b.outcome ? "outcome differs" : null;
    }
}
