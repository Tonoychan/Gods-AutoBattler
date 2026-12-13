namespace BattleSim;

public interface ISimBattle
{
    void Log(string line);
    string NameOf(FightUnit unit);
    IReadOnlyList<FightUnit> TeamOf(FightUnit unit);
    IReadOnlyList<FightUnit> EnemiesOf(FightUnit unit);
}

public sealed class SimMeleeBattle : ISimBattle
{
    readonly List<FightUnit> left;
    readonly List<FightUnit> right;
    readonly Action<string>? log;

    public SimMeleeBattle(List<FightUnit> left, List<FightUnit> right, Action<string>? log)
    {
        this.left = left;
        this.right = right;
        this.log = log;
    }

    public void Log(string line) => log?.Invoke(line);

    public string NameOf(FightUnit unit) => unit.Id;

    public IReadOnlyList<FightUnit> TeamOf(FightUnit unit) => unit.IsLeft ? left : right;

    public IReadOnlyList<FightUnit> EnemiesOf(FightUnit unit) => unit.IsLeft ? right : left;
}