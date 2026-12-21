using System.Text.Json;

/// <summary>
/// Development and Technical research (Unity Research.cs: every such line is 1% a level, ids "&lt;line&gt;.&lt;tier&gt;"),
/// read from the research the player's device syncs into player_progress.
/// shortcut: the device's research levels are trusted; move research onto the server when it owns more of the Town.
/// </summary>
static class ResearchBonus
{
    /// <summary>Total percent of a line, e.g. "teleport" or "forager".</summary>
    public static int Percent(GameDatabase db, string playerId, string line)
    {
        var json = db.GetProgress(playerId)?.ResearchJson;
        if (string.IsNullOrEmpty(json)) return 0;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("levels", out var levels) || levels.ValueKind != JsonValueKind.Array) return 0;
            int total = 0;
            foreach (var e in levels.EnumerateArray())
                if (e.TryGetProperty("id", out var id) && id.GetString() is { } s && s.StartsWith(line + ".") && e.TryGetProperty("level", out var lv))
                    total += lv.GetInt32();
            return Math.Clamp(total, 0, 100);
        }
        catch (JsonException) { return 0; }
    }

    /// <summary>A gem price after its Technical line: rounded up, never below 1 (Unity Research.Gems).</summary>
    public static int Gems(GameDatabase db, string playerId, string line, int gems) =>
        gems <= 0 ? 0 : Math.Max(1, (int)Math.Ceiling(gems * (100 - Percent(db, playerId, line)) / 100.0 - 0.0001));
}
