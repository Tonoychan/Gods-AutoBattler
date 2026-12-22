using BattleSim;

/// <summary>Bot defender teams from hero-combat catalog (approximates Unity TeamOfPower). Only teams a player
/// could own: past five level 60 Mythic heroes a bot just stays below the power asked for.</summary>
static class BotTeamGenerator
{
    public static List<FightUnit> TeamOfPower(
        HeroCombatCatalog catalog,
        string key,
        int targetPower,
        IReadOnlyList<string>? heroes = null,   // the heroes to use (a rally ally's, as the game shows them); null = any
        bool villains = false,   // building guards: villains picked by the key, with their own skills
        IReadOnlyList<string>? cast = null)   // these villains instead
    {
        var ids = catalog.ListHeroIds().OrderBy(_ => Random.Shared.Next()).Take(WorldCastleRules.MaxSimHeroes).ToList();
        if (ids.Count == 0)
            ids = new[] { "Rama", "Athena", "Hanuman", "Krishna", "Lakshmi" }.Where(id => catalog.TryGet(id, out _)).ToList();

        var rng = new Random(key.GetHashCode());
        ids = ids.OrderBy(_ => rng.Next()).Take(WorldCastleRules.MaxSimHeroes).ToList();
        if (heroes?.Where(h => catalog.TryGet(h, out var e) && e.Playable).Distinct().Take(WorldCastleRules.MaxSimHeroes).ToList() is { Count: > 0 } given) ids = given;
        if (villains) ids = (cast ?? BeastTypes.Villains(key, WorldCastleRules.MaxSimHeroes)).ToList();
        int level = 1, rarity = 0;
        for (; level < Progression.MaxLevel; level++)
        {
            rarity = Math.Min(5, (level - 1) / Progression.LevelsPerRarity);   // the lowest rarity a player's hero could have this level at
            int sum = ids.Sum(h =>
            {
                if (!catalog.TryGet(h, out var e)) return 0;
                var st = Progression.Stats(e.BaseStats, level, (Rarity)rarity);
                int hp = Progression.MaxHealth(e.MaxHealth, level, (Rarity)rarity);
                return WorldCastleRules.UnitPower(st, hp);
            });
            if (sum >= targetPower) break;
        }

        var units = new List<FightUnit>();
        int col = 0;
        foreach (var id in ids)
        {
            if (!catalog.TryGet(id, out var entry)) continue;
            var st = Progression.Stats(entry.BaseStats, level, (Rarity)rarity);
            int hp = Progression.MaxHealth(entry.MaxHealth, level, (Rarity)rarity);
            units.Add(new FightUnit
            {
                Id = id,
                HeroId = id,
                UseUnique = villains,   // bots are tuned to fight without signature skills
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

    /// <summary>The strongest squad a player could own (level 60, Mythic, before research): no bot goes past it.</summary>
    public static int MaxTeamPower(HeroCombatCatalog catalog) =>
        catalog.ListHeroIds().Select(id => catalog.TryGet(id, out var e) && e.Playable
                ? WorldCastleRules.UnitPower(Progression.Stats(e.BaseStats, Progression.MaxLevel, Rarity.Mythic), Progression.MaxHealth(e.MaxHealth, Progression.MaxLevel, Rarity.Mythic)) : 0)
            .OrderByDescending(p => p).Take(WorldCastleRules.MaxSimHeroes).Sum();
}