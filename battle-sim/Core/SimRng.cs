namespace BattleSim;

/// <summary>Seeded rolls for deterministic fights (same role as BattleRandom in Unity).</summary>
public static class SimRng
{
    [ThreadStatic] static Random? current;   // two fights at once on the server must not share rolls

    public static Random Current
    {
        get => current ??= new Random();
        set => current = value ?? new Random();
    }

    public static float Value => (float)Current.NextDouble();
    public static int Range(int min, int max) => Current.Next(min, max);
}