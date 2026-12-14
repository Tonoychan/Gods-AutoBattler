/// <summary>March timing — keep in sync with Unity WorldRules (Assets/Scripts/WorldMap).</summary>
static class WorldMarchRules
{
    public const int MaxSquads = 4;
    public const int SquadSize = 5;
    public const float SecondsPerTile = 3f;
    public const float MinTripSeconds = 3f;
    public const float MaxTripSeconds = 60f;  // Unity WorldRules.MaxTripSeconds
    public const int RallyGatherSeconds = 60;

    public static int MarchSlots(int townHallLevel) =>
        Math.Clamp(1 + (Math.Max(1, townHallLevel) - 1) / 3, 1, MaxSquads);

    public static double TripSeconds(int fromX, int fromY, int toX, int toY)
    {
        double dx = toX - fromX;
        double dy = toY - fromY;
        double tiles = Math.Sqrt(dx * dx + dy * dy);
        return Math.Clamp(tiles * SecondsPerTile, MinTripSeconds, MaxTripSeconds);
    }
}