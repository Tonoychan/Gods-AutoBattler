using BattleSim;

public static class BattleRandom
{
    public static float Value => SimRng.Value;
    public static int Range(int min, int max) => SimRng.Range(min, max);
}