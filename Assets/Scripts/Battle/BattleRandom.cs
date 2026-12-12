/// <summary>
/// The one source of chance for battle rules (hits, dodges, crits, skill rolls, target picks). A fight seeds it at
/// the start, so the same lineups and seed always play out the same (instant bot fights, replays, a server later).
/// Visuals keep using UnityEngine.Random, so effects never shift the rolls.
/// </summary>
public static class BattleRandom
{
    static System.Random current = new System.Random();

    /// <summary>The generator the running fight uses (setting null gives an unseeded one).</summary>
    public static System.Random Current
    {
        get => current;
        set => current = value ?? new System.Random();
    }

    /// <summary>0 (inclusive) to 1 (exclusive).</summary>
    public static float Value => (float)current.NextDouble();

    /// <summary>min (inclusive) to max (exclusive).</summary>
    public static int Range(int min, int max) => current.Next(min, max);
}
