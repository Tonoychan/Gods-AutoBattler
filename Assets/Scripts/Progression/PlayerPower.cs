using System.Linq;
using UnityEngine;

/// <summary>
/// The player's overall power shown in the Town HUD (placeholder numbers, tune freely).
/// Counts everything the player has built up, not just the current Lineup:
///   Heroes    every owned hero: Max HP + 4 x (ATK + DEF + SPD + Armour + INT + Luck), after level and rarity.
///   Skills    every owned equip skill: 100 + 30 per skill level above 1 (100 at Lv 1, 400 at Lv 11).
///   Buildings each level is worth more than the last: 300 for I, +60 a level (Town Hall double), so an upgrade is a
///             clear jump (Farm II -> III: +420); ruins count nothing; a build in progress counts once it finishes.
///   Research  the extra hero power the Academy's research bonuses give (counted apart from Heroes).
/// </summary>
public static class PlayerPower
{
    public const int HeroStatWeight = 4;
    public const int SkillBase = 100, SkillPerLevel = 30;
    public const int BuildingFirstLevel = 300, BuildingStep = 60;

    public struct Breakdown
    {
        public int heroes, skills, buildings, research;
        public int Total => heroes + skills + buildings + research;
    }

    public static int Total() => Compute().Total;

    public static Breakdown Compute()
    {
        var cat = GameCatalog.Instance;
        var b = new Breakdown();
        if (cat == null) return b;
        var inv = PlayerInventory.Current;
        var ph = PlayerHeroes.Current;

        foreach (var h in inv.OwnedHeroes(cat))
        {
            int bare = HeroPower(h, false);
            b.heroes += bare;
            b.research += HeroPower(h, true) - bare;     // what the Academy's research adds to this hero
        }
        foreach (var s in inv.OwnedSkills(cat)) b.skills += SkillPower(ph.SkillLevel(s.name));

        var pb = PlayerBuildings.Current;
        foreach (var id in Buildings.All)
            if (!pb.IsRuined(id)) b.buildings += BuildingPower(id, pb.Level(id));

        return b;
    }

    /// <summary>A building's power at a level: the sum of its levels' worth (300, 360, 420...), double for the Town Hall.</summary>
    public static int BuildingPower(string id, int level)
    {
        int l = Mathf.Max(0, level);
        int p = BuildingFirstLevel * l + BuildingStep * l * (l - 1) / 2;
        return id == Buildings.TownHall ? p * 2 : p;
    }

    public static int HeroPower(HeroDefinition h, bool research = true)
    {
        var ph = PlayerHeroes.Current;
        var s = ph.StatsOf(h, research);    // level + rarity (+ research)
        return ph.MaxHealthOf(h, research) + HeroStatWeight * (s.attack + s.defense + s.speed + s.armour + s.intelligence + s.luck)
             + SkillPerLevel * (Progression.SignatureLevel(ph.Level(h.name)) - 1);   // the signature skill's levels
    }

    /// <summary>An enemy's power, on the same scale as a hero's (its custom stats, else the hero's base stats).</summary>
    public static int EnemyPower(EnemyUnit u)
    {
        if (u == null || u.hero == null) return 0;
        var s = u.customStats ? u.stats : u.hero.baseStats;
        int hp = u.customStats ? u.maxHealth : u.hero.maxHealth;
        return hp + HeroStatWeight * (s.attack + s.defense + s.speed + s.armour + s.intelligence + s.luck);
    }

    public static int SkillPower(int level) =>
        SkillBase + SkillPerLevel * (Mathf.Clamp(level, 1, Progression.MaxSkillLevel) - 1);
}
