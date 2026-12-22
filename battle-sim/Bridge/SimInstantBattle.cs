using UnityEngine;

namespace BattleSim;

/// <summary>Minimal <see cref="IBattle"/> for instant skill tests and future BattleManager port.</summary>
public sealed class SimInstantBattle : IBattle
{
    readonly List<HeroCombatant> left;
    readonly List<HeroCombatant> right;
    readonly Action<string>? log;
    readonly List<HeroCombatant> extraAttacks = new();

    public int Round { get; set; } = 1;
    public int CycleRound { get; set; } = 1;

    public SimInstantBattle(List<HeroCombatant> left, List<HeroCombatant> right, Action<string>? log = null)
    {
        this.left = left;
        this.right = right;
        this.log = log;
    }

    public IReadOnlyList<HeroCombatant> PendingExtraAttacks => extraAttacks;

    public void Log(string line) => log?.Invoke(line);

    public string NameOf(HeroCombatant hero) => hero.Hero.DisplayName;

    public IEnumerable<HeroCombatant> TeamOf(HeroCombatant hero) => hero == null ? Enumerable.Empty<HeroCombatant>()
        : left.Contains(hero) ? left : right.Contains(hero) ? right : Enumerable.Empty<HeroCombatant>();

    public IEnumerable<HeroCombatant> EnemiesOf(HeroCombatant hero) =>
        left.Contains(hero) ? right : right.Contains(hero) ? left : Enumerable.Empty<HeroCombatant>();

    public HeroCombatant PickDefaultTarget(HeroCombatant attacker, IReadOnlyList<HeroCombatant> candidates) =>
        candidates.FirstOrDefault(h => h != null && !h.Health.IsDead) ?? candidates[0];

    public HeroCombatant GuardOf(HeroCombatant target) => target;

    public void GrantExtraAttack(HeroCombatant hero)
    {
        if (hero != null && !extraAttacks.Contains(hero)) extraAttacks.Add(hero);
    }

    public bool HasLiveSummon(HeroCombatant owner, GameObject prefab) => false;

    public HeroCombatant? Summon(HeroCombatant owner, GameObject prefab, int maxHealth, int lifetimeRounds, Vector2 offset) => null;

    public void Revive(HeroCombatant hero, int health) => hero.Health.Revive(health);

    public bool PullForward(HeroCombatant hero) => false;
}