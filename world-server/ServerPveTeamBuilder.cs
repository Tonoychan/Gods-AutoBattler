using BattleSim;

/// <summary>Beast / coin point defender teams (ported from LocalWorldService.Enemies).</summary>
static class ServerPveTeamBuilder
{
    public static List<FightUnit> BuildDefenders(HeroCombatCatalog catalog, MapSiteRow site)
    {
        bool beast = site.Kind == MapSiteKind.Beast;
        var rng = new Random(site.Id.GetHashCode() * 31 + site.Spawn);
        var pool = catalog.ListHeroIds()
            .Where(id => !string.Equals(id, site.Look, StringComparison.OrdinalIgnoreCase))
            .OrderBy(_ => rng.Next())
            .ToList();
        if (pool.Count == 0) pool = catalog.ListHeroIds().ToList();

        int count = beast ? Math.Clamp(3 + site.Level / 10, 3, 5) : 3;
        int level = beast ? Math.Clamp(site.Level * 2, 1, 60) : Math.Clamp(site.Level * 4, 1, 60);
        int rarity = Math.Min(5, level / 12);

        var units = new List<FightUnit>();
        for (int i = 0; i < count; i++)
        {
            string hero = beast && i == 0 && !string.IsNullOrEmpty(site.Look)
                ? site.Look!
                : pool[i % pool.Count];
            if (!HeroCombatFactory.TryBuildFightUnit(catalog, new MeleeUnitDesc
            {
                HeroId = hero,
                Level = level,
                Rarity = rarity,
                Column = i,
            }, isLeft: false, out var unit, out _))
                continue;
            units.Add(unit);
        }
        return units;
    }
}