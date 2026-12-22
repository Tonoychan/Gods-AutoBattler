using BattleSim;

/// <summary>Beast / coin point defender teams (ported from LocalWorldService.Enemies).</summary>
static class ServerPveTeamBuilder
{
    public static List<FightUnit> BuildDefenders(HeroCombatCatalog catalog, MapSiteRow site)
    {
        bool beast = site.Kind == MapSiteKind.Beast;
        // the beast art has no combat stats here: its stand-in hero fights
        string? lead = beast ? BeastTypes.BeastOf(site.Name).Stats : site.Look;
        var rng = new Random(site.Id.GetHashCode() * 31 + site.Spawn);
        var pool = catalog.ListHeroIds()
            .Where(id => !string.Equals(id, lead, StringComparison.OrdinalIgnoreCase))
            .OrderBy(_ => rng.Next())
            .ToList();
        if (pool.Count == 0) pool = catalog.ListHeroIds().ToList();

        int count = beast ? Math.Clamp(3 + site.Level / 10, 3, 5) : 3;
        int level = beast ? Math.Clamp(site.Level * 2, 1, 60) : Math.Clamp(site.Level * 4, 1, 60);
        int rarity = Math.Min(5, level / 12);

        var units = new List<FightUnit>();
        for (int i = 0; i < count; i++)
        {
            string hero = beast && i == 0 ? lead! : pool[i % pool.Count];
            if (!HeroCombatFactory.TryBuildFightUnit(catalog, new MeleeUnitDesc
            {
                HeroId = hero,
                Level = level,
                Rarity = rarity,
                Column = i,
            }, isLeft: false, out var unit, out _))
                continue;
            if (beast && i == 0) BeastTypes.UseMonsterStats(unit, level, rarity);
            if (beast && i == 0) (unit.Look, unit.Name, unit.Scale) = (BeastTypes.BeastOf(site.Name).Look, site.Name, 1.2f);
            units.Add(unit);
        }
        return Formation.Place(units);
    }
}