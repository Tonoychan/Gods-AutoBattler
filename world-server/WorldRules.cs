/// <summary>March timing — keep in sync with Unity WorldRules (Assets/Scripts/WorldMap).</summary>
static class WorldMarchRules
{
    public const int MaxSquads = 4;
    public const int SquadSize = 5;
    public const float SecondsPerTile = 3f;
    /// <summary>The Hamsa flies this many times faster than a march (Unity WorldRules.ScoutSpeed).</summary>
    public const float ScoutSpeed = 5f;
    public const float MinTripSeconds = 3f;
    public const float MaxTripSeconds = 60f;  // Unity WorldRules.MaxTripSeconds
    /// <summary>A squad sent to empty ground camps there until it is sent on or called home: no time limit (user, 2026-12-26; was 5 minutes).
    /// shortcut: ten years stand for "forever" so the march keeps an end time; a real "open end" if a march is ever meant to outlive that (Unity WorldRules.CampDays).</summary>
    public const int CampDays = 3650;

    /// <summary>The tile of a "t:x,y" target (empty ground), or null for anything else or off the map.</summary>
    public static (int x, int y)? Tile(string targetId)
    {
        if (!targetId.StartsWith("t:", StringComparison.Ordinal)) return null;
        var p = targetId[2..].Split(',');
        return p.Length == 2 && int.TryParse(p[0], out int x) && int.TryParse(p[1], out int y)
            && x >= 0 && y >= 0 && x < WorldMapService.MapSize && y < WorldMapService.MapSize ? (x, y) : null;
    }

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