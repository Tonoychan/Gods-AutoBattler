using BattleSim;
using Xunit;

namespace BattleSim.Tests;

[Collection("BattleSim")]
public class HeroCombatCatalogTests
{
    static string HeroCombatPath =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "server", "hero-combat.json"));

    [Fact]
    public void Catalog_loads_repo_hero_combat_json()
    {
        Assert.True(File.Exists(HeroCombatPath), HeroCombatPath);
        var cat = HeroCombatCatalog.Load(HeroCombatPath);
        Assert.True(cat.Count >= 20, $"expected heroes in catalog, got {cat.Count}");
        Assert.True(cat.TryGet("Rama", out var rama));
        Assert.Equal(100, rama.MaxHealth);
        Assert.Equal(10, rama.BaseStats.attack);
    }

    [Fact]
    public void Blueprint_unit_matches_Progression_stats()
    {
        var cat = HeroCombatCatalog.Load(HeroCombatPath);
        Assert.True(cat.TryGet("Rama", out var rama));
        var expected = Progression.Stats(rama.BaseStats, 10, Rarity.Common);
        Assert.True(HeroCombatFactory.TryBuildFightUnit(cat, new MeleeUnitDesc
        {
            HeroId = "Rama",
            Level = 10,
            Rarity = 0,
            Column = 0,
        }, isLeft: true, out var unit, out var err), err);
        Assert.Equal(expected.attack, unit.Stats.attack);
        Assert.Equal(Progression.MaxHealth(rama.MaxHealth, 10, Rarity.Common), unit.MaxHp);
        Assert.Equal(unit.MaxHp, unit.Hp);
    }

    [Fact]
    public void Unknown_hero_id_fails_mapping()
    {
        var cat = HeroCombatCatalog.Load(HeroCombatPath);
        var ok = MeleeUnitMapper.TryMap(
            [new MeleeUnitDesc { HeroId = "NotARealHero", Level = 1 }],
            true,
            cat,
            out _,
            out var error);
        Assert.False(ok);
        Assert.Contains("unknown_hero", error);
    }
}