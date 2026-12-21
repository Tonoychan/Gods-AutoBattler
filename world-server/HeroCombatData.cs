using BattleSim;

/// <summary>Hero combat stats from <c>server/hero-combat.json</c> (exported from Unity HeroDefinition assets).</summary>
sealed class HeroCombatData
{
    public HeroCombatCatalog Catalog { get; }
    public SkillCombatCatalog Skills { get; }

    public HeroCombatData(IConfiguration config, ILogger<HeroCombatData> log)
    {
        string path = Path.GetFullPath(config["HeroCombat:DataPath"] ?? "../server/hero-combat.json");
        Catalog = HeroCombatCatalog.Load(path);
        HeroCombatCatalog.DefaultPath = path;   // fights read the same files, wherever the server runs from
        if (Catalog.Count == 0)
            log.LogWarning("Hero combat catalog empty or missing at {Path}", path);
        else
            log.LogInformation("Hero combat catalog: {Count} heroes ({Path})", Catalog.Count, path);

        string skillPath = Path.GetFullPath(config["SkillCombat:DataPath"] ?? "../server/skill-combat.json");
        Skills = SkillCombatCatalog.Load(skillPath);
        SkillCombatCatalog.DefaultPath = skillPath;
        if (Skills.SkillCount == 0)
            log.LogWarning("Skill combat catalog empty or missing at {Path}", skillPath);
        else
            log.LogInformation("Skill combat catalog: {Count} skills ({Path})", Skills.SkillCount, skillPath);
    }
}