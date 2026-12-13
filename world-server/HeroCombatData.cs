using BattleSim;

/// <summary>Hero combat stats from <c>server/hero-combat.json</c> (exported from Unity HeroDefinition assets).</summary>
sealed class HeroCombatData
{
    public HeroCombatCatalog Catalog { get; }

    public HeroCombatData(IConfiguration config, ILogger<HeroCombatData> log)
    {
        string path = Path.GetFullPath(config["HeroCombat:DataPath"] ?? "../server/hero-combat.json");
        Catalog = HeroCombatCatalog.Load(path);
        if (Catalog.Count == 0)
            log.LogWarning("Hero combat catalog empty or missing at {Path}", path);
        else
            log.LogInformation("Hero combat catalog: {Count} heroes ({Path})", Catalog.Count, path);
    }
}