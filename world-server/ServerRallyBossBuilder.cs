using BattleSim;

static class ServerRallyBossBuilder
{
    /// <summary>The High Beast first, then its two villains behind it at 5 levels a tier (Unity LocalWorldService.BossTeam).
    /// Only the beast's HP carries over in a rally: every squad meets fresh villains.</summary>
    public static List<FightUnit> BossTeam(HeroCombatCatalog catalog, MapBossRow boss, long hp)
    {
        string heroId = BeastTypes.BossOf(boss.Name).Stats;   // the beast's look has no combat stats here
        if (!catalog.TryGet(heroId, out _))
            heroId = catalog.ListHeroIds().FirstOrDefault() ?? heroId;

        int level = Math.Min(Progression.MaxLevel, 10 + 10 * boss.Level);
        int rarity = Math.Min(5, boss.Level);
        if (!HeroCombatFactory.TryBuildFightUnit(catalog, new MeleeUnitDesc
            {
                HeroId = heroId,
                Level = level,
                Rarity = rarity,
                Column = 1,
            }, isLeft: false, out var unit, out _))
            return [];

        // Bloodthirst heals 15% of max HP for every fallen hero: on a boss's HP that undid whole squads
        if (catalog.TryGet(heroId, out var entry) && entry.UniqueSkillId == "Bloodthirst") unit.UseUnique = false;
        const float powerBoost = 1.6f;
        BeastTypes.UseMonsterStats(unit, level, rarity);
        unit.Stats = ScaleStats(unit.Stats, powerBoost);
        int current = (int)Math.Min(int.MaxValue, Math.Max(1, hp));
        unit.MaxHp = current;
        unit.Hp = current;
        unit.Row = 1;
        unit.Look = boss.Look;
        unit.Name = boss.Name;
        unit.Scale = 1.45f;   // as the game shows it
        var team = new List<FightUnit> { unit };
        int escort = 5 * boss.Level, k = 0;
        foreach (var villain in BeastTypes.Villains($"{boss.Id}:{boss.Spawn}", 2))
            if (HeroCombatFactory.TryBuildFightUnit(catalog, new MeleeUnitDesc { HeroId = villain, Level = escort, Rarity = (escort - 1) / Progression.LevelsPerRarity },
                    isLeft: false, out var v, out _))
            {
                (v.Column, v.Row) = (2, 2 * k++);
                team.Add(v);
            }
        return team;
    }

    static HeroStats ScaleStats(HeroStats s, float boost)
    {
        if (boost <= 1.001f) return s;
        int M(int v) => Math.Max(1, (int)MathF.Round(v * boost));
        return new HeroStats(M(s.attack), M(s.defense), M(s.speed), M(s.armour), M(s.intelligence), M(s.luck));
    }
}