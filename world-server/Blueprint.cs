using System.Text.Json;

/// <summary>
/// The live game data of the admin page (server/), the same version the game loads: summon price and odds, Town Hall
/// features, the Town systems' numbers. Read again when the file changes, so a saved version applies without a restart.
/// Development reads the dev version (appsettings.Development.json), else server/blueprint.json (the active Production one).
/// </summary>
static class Blueprint
{
    static readonly object Gate = new();
    static string path = "";
    static ILogger? log;
    static DateTime stamp;
    static JsonElement? root;

    /// <summary>Goes up each time the file is read again.</summary>
    public static int Version { get; private set; }

    public static void Use(IConfiguration config, ILogger logger)
    {
        log = logger;
        string wanted = Path.GetFullPath(config["Gacha:BlueprintPath"] ?? "../server/blueprint.json");
        path = File.Exists(wanted) ? wanted : Path.GetFullPath("../server/blueprint.json");   // server/data is not in git
        logger.LogInformation("Blueprint: {Path}", path);
        _ = Root;
    }

    /// <summary>The blueprint now, or null when there is none. A file that can't be read (half written) keeps the last one.</summary>
    public static JsonElement? Root
    {
        get
        {
            lock (Gate)
            {
                try
                {
                    var t = File.GetLastWriteTimeUtc(path);
                    if (path.Length == 0 || t == stamp || !File.Exists(path)) return root;
                    using var doc = JsonDocument.Parse(File.ReadAllText(path));
                    root = doc.RootElement.Clone();
                    stamp = t;
                    Version++;
                }
                catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { log?.LogWarning("Blueprint not read: {Error}", e.Message); }
                return root;
            }
        }
    }

    /// <summary>A number at a path ("townSystems", "yagna", "baseDurationMinutes"); the fallback when it is missing or not
    /// above 0, as in the game (BlueprintLiveOps.Or).</summary>
    public static float Number(float fallback, params string[] at) => Raw(at) is { } v && v > 0 ? v : fallback;

    /// <summary>A switch at a path; the fallback when it is missing.</summary>
    public static bool On(bool fallback, params string[] at) => At(at) is { ValueKind: JsonValueKind.True or JsonValueKind.False } e ? e.GetBoolean() : fallback;

    /// <summary>A number at a path as it is (0 counts), or null when missing.</summary>
    public static float? Raw(params string[] at) => At(at) is { ValueKind: JsonValueKind.Number } e ? e.GetSingle() : null;

    static JsonElement? At(string[] at)
    {
        if (Root is not { } e) return null;
        foreach (var name in at)
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out e)) return null;
        return e;
    }
}
