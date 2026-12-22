using BattleSim;

/// <summary>Bot defender teams from hero-combat catalog (approximates Unity TeamOfPower).</summary>
static class BotTeamGenerator
{
    public static List<FightUnit> TeamOfPower(
        HeroCombatCatalog catalog,
        string key,
        int targetPower,
        float powerBoost = 1f,
        IReadOnlyList<string>? heroes = null)   // the heroes to use (a rally ally's, as the game shows them); null = any
    {
        var ids = catalog.ListHeroIds().OrderBy(_ => Random.Shared.Next()).Take(WorldCastleRules.MaxSimHeroes).ToList();
        if (ids.Count == 0)
            ids = new[] { "Rama", "Athena", "Hanuman", "Krishna", "Lakshmi" }.Where(id => catalog.TryGet(id, out _)).ToList();

        var rng = new Random(key.GetHashCode());
        ids = ids.OrderBy(_ => rng.Next()).Take(WorldCastleRules.MaxSimHeroes).ToList();
        if (heroes?.Where(h => catalog.TryGet(h, out var e) && e.Playable).Distinct().Take(WorldCastleRules.MaxSimHeroes).ToList() is { Count: > 0 } given) ids = given;
        int level = 1, rarity = 0;
        for (; level < Progression.MaxLevel; level++)
        {
            rarity = Math.Min(5, level / 12);
            int sum = ids.Sum(h =>
            {
                if (!catalog.TryGet(h, out var e)) return 0;
                var st = Progression.Stats(e.BaseStats, level, (Rarity)rarity);
                int hp = Progression.MaxHealth(e.MaxHealth, level, (Rarity)rarity);
                return WorldCastleRules.UnitPower(st, hp);
            });
            if (sum >= targetPower) break;
        }

        float boost = powerBoost;
        int reached = ids.Sum(id =>
        {
            if (!catalog.TryGet(id, out var e)) return 0;
            var st = Progression.Stats(e.BaseStats, level, (Rarity)rarity);
            int hp = Progression.MaxHealth(e.MaxHealth, level, (Rarity)rarity);
            return WorldCastleRules.UnitPower(st, hp);
        });
        if (reached > 0 && reached < targetPower) boost = (float)targetPower / reached;

        var units = new List<FightUnit>();
        int col = 0;
        foreach (var id in ids)
        {
            if (!catalog.TryGet(id, out var entry)) continue;
            var st = Progression.Stats(entry.BaseStats, level, (Rarity)rarity);
            st = ScaleStats(st, boost);
            int hp = Progression.MaxHealth(entry.MaxHealth, level, (Rarity)rarity);
            hp = Math.Max(1, (int)MathF.Round(hp * boost));
            units.Add(new FightUnit
            {
                Id = id,
                HeroId = id,
                UseUnique = false,   // bots are tuned to fight without signature skills
                Level = level,
                Rarity = rarity,
                IsLeft = false,
                Column = col++,
                Stats = st,
                MaxHp = hp,
                Hp = hp,
            });
        }
        return Formation.Place(units);
    }

    static HeroStats ScaleStats(HeroStats s, float boost)
    {
        if (boost <= 1.001f) return s;
        int M(int v) => Math.Max(1, (int)MathF.Round(v * boost));
        return new HeroStats(M(s.attack), M(s.defense), M(s.speed), M(s.armour), M(s.intelligence), M(s.luck));
    }
}