namespace BattleSim;

public sealed class FightUnit
{
    public string Id { get; init; } = "";
    public HeroStats Stats { get; set; }
    public int MaxHp { get; set; }
    public int Hp { get; set; }
    public bool IsLeft { get; init; }
    public int Column { get; init; }   // formation column for FrontLine targeting (0 = front)

    public bool IsAlive => Hp > 0;
}

public enum SimTargetRule { Random, FrontLine, LowestHealth }

public enum SimOutcome { None, LeftWon, RightWon, Draw }

public sealed class MeleeSimRequest
{
    public List<FightUnit> Left { get; set; } = [];
    public List<FightUnit> Right { get; set; } = [];
    public int Seed { get; set; }
    public int MaxRounds { get; set; } = 30;
    public bool DecideByHealth { get; set; } = true;
    public SimTargetRule Targeting { get; set; } = SimTargetRule.FrontLine;
    public bool KeepLog { get; set; }
}

public sealed class MeleeSimResult
{
    public SimOutcome Outcome { get; set; }
    public int Seed { get; set; }
    public int Rounds { get; set; }
    public int LeftAlive { get; set; }
    public int RightAlive { get; set; }
    public long RightHp { get; set; }
    public List<string>? Log { get; set; }
    public bool LeftWon => Outcome == SimOutcome.LeftWon;
}