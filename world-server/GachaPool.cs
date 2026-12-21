using System.Text.Json;

/// <summary>Summon pool ids from the Node blueprint (same flags as Unity LiveGameData), listed again when it changes.</summary>
sealed class GachaPool(ILogger<GachaPool> log)
{
    sealed record Lists(int Version, bool Allow, List<string> Heroes, List<string> Skills);
    volatile Lists now = new(-1, true, [], []);

    Lists Now
    {
        get
        {
            var root = Blueprint.Root;
            int version = Blueprint.Version;
            if (now.Version == version) return now;
            if (root is not { } r) { log.LogWarning("No blueprint: the summon pool is empty."); return now = new(version, true, [], []); }
            bool allow = !r.TryGetProperty("featureFlags", out var ff) || !ff.TryGetProperty("allowSummon", out var a) || a.GetBoolean();
            var lists = new Lists(version, allow, Ids(r, "heroes"), Ids(r, "skills"));
            log.LogInformation("Gacha pool: {HeroCount} heroes, {SkillCount} skills (allowSummon={Allow})", lists.Heroes.Count, lists.Skills.Count, allow);
            return now = lists;
        }
    }

    static List<string> Ids(JsonElement root, string list)
    {
        var ids = new List<string>();
        if (!root.TryGetProperty(list, out var rows)) return ids;
        foreach (var row in rows.EnumerateArray())
        {
            string? id = row.GetProperty("id").GetString();
            if (string.IsNullOrEmpty(id)) continue;
            bool live = !row.TryGetProperty("live", out var l) || l.GetBoolean();
            bool pool = !row.TryGetProperty("inSummonPool", out var p) || p.GetBoolean();
            if (live && pool) ids.Add(id);
        }
        return ids;
    }

    public bool AllowSummon => Now.Allow;
    public IReadOnlyList<string> Heroes => Now.Heroes;
    public IReadOnlyList<string> Skills => Now.Skills;
}
