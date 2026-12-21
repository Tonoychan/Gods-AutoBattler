using BattleSim;

/// <summary>Where a team stands on the 4x4 grid (Unity FormationGrid: x = column, 0 = front; y = lane). Who stands in the
/// front column is who gets hit first.</summary>
static class Formation
{
    public const int Size = 4;
    // Unity LocalWorldService.EnemyCells: two in front, two behind them at the sides, one at the back
    static readonly (int x, int y)[] Usual = { (0, 1), (0, 2), (1, 0), (1, 3), (2, 1) };

    /// <summary>The usual places, for bots, beasts and guards.</summary>
    public static List<FightUnit> Place(List<FightUnit> team)
    {
        for (int i = 0; i < team.Count; i++) (team[i].Column, team[i].Row) = Usual[i % Usual.Length];
        return team;
    }

    /// <summary>The place the player gave a hero, else (none, off the grid, taken) the first free usual one.</summary>
    public static (int x, int y) Cell(int x, int y, HashSet<(int, int)> taken)
    {
        bool ok = x is >= 0 and < Size && y is >= 0 and < Size && !taken.Contains((x, y));
        var cell = ok ? (x, y) : Usual.Concat(Enumerable.Range(0, Size * Size).Select(i => (i % Size, i / Size))).First(c => !taken.Contains(c));
        taken.Add(cell);
        return cell;
    }
}
