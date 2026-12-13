namespace BattleSim;

/// <summary>Seeded rolls for deterministic fights (same role as BattleRandom in Unity).</summary>
public static class SimRng
{
    static Random current = new();

    public static Random Current
    {
        get => current;
        set => current = value ?? new Random();
    }

    public static float Value => (float)current.NextDouble();
    public static int Range(int min, int max) => current.Next(min, max);
}