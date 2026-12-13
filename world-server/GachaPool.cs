using System.Text.Json;

/// <summary>Summon pool ids from the Node blueprint (same flags as Unity LiveGameData).</summary>
sealed class GachaPool
{
    readonly ILogger<GachaPool> log;
    readonly List<string> heroes = [];
    readonly List<string> skills = [];
    bool allowSummon = true;

    public GachaPool(IConfiguration config, ILogger<GachaPool> log)
    {
        this.log = log;
        string path = Path.GetFullPath(config["Gacha:BlueprintPath"] ?? "../server/blueprint.json");
        if (!File.Exists(path))
        {
            log.LogWarning("Gacha blueprint not found at {Path}; summon pool empty until the file exists.", path);
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            if (root.TryGetProperty("featureFlags", out var ff) && ff.TryGetProperty("allowSummon", out var a))
                allowSummon = a.GetBoolean();
            if (root.TryGetProperty("heroes", out var hList))
                foreach (var h in hList.EnumerateArray())
                {
                    string? id = h.GetProperty("id").GetString();
                    if (string.IsNullOrEmpty(id)) continue;
                    bool live = !h.TryGetProperty("live", out var l) || l.GetBoolean();
                    bool pool = !h.TryGetProperty("inSummonPool", out var p) || p.GetBoolean();
                    if (live && pool) heroes.Add(id);
                }
            if (root.TryGetProperty("skills", out var sList))
                foreach (var s in sList.EnumerateArray())
                {
                    string? id = s.GetProperty("id").GetString();
                    if (string.IsNullOrEmpty(id)) continue;
                    bool live = !s.TryGetProperty("live", out var l) || l.GetBoolean();
                    bool pool = !s.TryGetProperty("inSummonPool", out var p) || p.GetBoolean();
                    if (live && pool) skills.Add(id);
                }
            log.LogInformation("Gacha pool: {HeroCount} heroes, {SkillCount} skills (allowSummon={Allow})", heroes.Count, skills.Count, allowSummon);
        }
        catch (Exception e)
        {
            log.LogError(e, "Failed to read gacha blueprint");
        }
    }

    public bool AllowSummon => allowSummon;
    public IReadOnlyList<string> Heroes => heroes;
    public IReadOnlyList<string> Skills => skills;
}