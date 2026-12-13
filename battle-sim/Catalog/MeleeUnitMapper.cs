namespace BattleSim;

public static class MeleeUnitMapper
{
    public static bool TryMap(
        IReadOnlyList<MeleeUnitDesc>? list,
        bool isLeft,
        HeroCombatCatalog catalog,
        out List<FightUnit> units,
        out string? error)
    {
        units = [];
        error = null;
        if (list == null || list.Count == 0) return true;

        foreach (var d in list)
        {
            FightUnit unit;
            if (!string.IsNullOrWhiteSpace(d.HeroId))
            {
                if (!HeroCombatFactory.TryBuildFightUnit(catalog, d, isLeft, out unit, out error))
                {
                    units = [];
                    return false;
                }
            }
            else
                unit = HeroCombatFactory.BuildFromRawStats(d, isLeft);

            units.Add(unit);
        }

        return true;
    }
}