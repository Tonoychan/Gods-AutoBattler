using UnityEngine;

/// <summary>
/// Puts heroes on the 4x4 battle grid with their real stats and skills. The Battle scene and instant fights
/// (QuickBattle) both use it, so a hidden fight sets every hero up exactly as the animated one does.
/// </summary>
public static class BattleSetup
{
    // grid layout (world units): the front column is nearest the middle of the screen
    const float FrontX = 2.2f, ColumnSpacing = 2.2f, TopLaneY = -0.6f, LaneSpacing = 1.5f, LaneSkew = 0.3f;

    /// <summary>World position of a grid cell. Some skills pick the nearest enemy by x, so both sides must match.</summary>
    public static Vector3 CellPosition(Vector2Int cell, bool leftSide)
    {
        float outward = FrontX + cell.x * ColumnSpacing + (FormationGrid.Rows - 1 - cell.y) * LaneSkew;
        return new Vector3(leftSide ? -outward : outward, TopLaneY - cell.y * LaneSpacing, 0f);
    }

    public static HeroCombatant Spawn(HeroDefinition def, Vector2Int cell, bool leftSide, Transform parent)
    {
        var go = Object.Instantiate(GameCatalog.Instance.heroPrefab, CellPosition(cell, leftSide), Quaternion.identity, parent);
        go.name = (leftSide ? "P_" : "E_") + def.name;
        var hero = go.GetComponent<Hero>();
        var c = go.GetComponent<HeroCombatant>();
        hero.Initialize(def);
        var sr = hero.Visual != null ? hero.Visual.GetComponent<SpriteRenderer>() : null;
        if (sr != null)
        {
            sr.flipX = !leftSide;                     // enemies face left
            sr.sortingOrder = 2 + cell.y * 2;         // lower lanes stand in front
        }
        var hud = go.GetComponentInChildren<HeroHUD>(true);
        if (hud != null) hud.SetSide(leftSide);   // green bars for your team, red for the enemy
        c.GridCell = cell;
        c.Row = cell.x == 0 ? FormationRow.Front : FormationRow.Back;
        c.RecordHome();
        return c;
    }

    /// <summary>One of the player's own heroes: level, rarity and research stats, skill levels. Null if unknown.</summary>
    public static HeroCombatant SpawnPlayerHero(LineupEntry e, Transform parent)
    {
        var cat = GameCatalog.Instance;
        var def = cat.Hero(e.hero);
        if (def == null) return null;
        var progress = PlayerHeroes.Current;
        var c = Spawn(def, e.cell, true, parent);
        c.Hero.Initialize(def, progress.StatsOf(def), progress.MaxHealthOf(def));     // level + rarity stats
        c.Hero.Level = progress.Level(def.name);
        c.Skills.SetUnique(SkillScaler.Scaled(def.skills.unique, Progression.SignatureLevel(progress.Level(def.name))));   // grows with the hero
        for (int i = 0; i < SkillLoadout.EquipSlotCount; i++) c.Skills.Equip(i, SkillScaler.ForPlayer(cat.Skill(e.GetEquipped(i))));   // skill levels
        return c;
    }

    /// <summary>A hero of a recorded match, exactly as it started. Null if the hero is gone from the game.</summary>
    public static HeroCombatant SpawnRecorded(MatchUnit u, bool leftSide, Transform parent)
    {
        var cat = GameCatalog.Instance;
        var def = (string.IsNullOrEmpty(u.look) ? null : cat.Hero(u.look)) ?? cat.Hero(u.hero);
        if (def == null) return null;
        var c = Spawn(def, new Vector2Int(u.x, u.y), leftSide, parent);
        c.Hero.Initialize(def, new HeroStats(u.attack, u.defense, u.speed, u.armour, u.intelligence, u.luck), u.hp, string.IsNullOrEmpty(u.name) ? null : u.name);
        c.Hero.Level = u.level;
        c.Effects.Rules = u.rules ?? new float[0];
        c.Health.ResetHealth(FightRules.StartHp(c.Effects.Rules, c.Health.Max));   // its bar is right before the fight starts
        c.Health.AddShield(FightRules.StartShieldPoints(c.Effects.Rules, c.Health.Max));   // Kemet's perk
        c.Kit = cat.Hero(u.hero);   // a server beast attacks like its stand-in
        c.Skills.SetUnique(SkillScaler.Scaled(Signature(def, u), u.uniqueLevel));
        for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
            c.Skills.Equip(i, i < u.skills.Length && !string.IsNullOrEmpty(u.skills[i])
                ? SkillScaler.Scaled(cat.Skill(u.skills[i]), i < u.skillLevels.Length ? u.skillLevels[i] : 1) : null);
        if (u.scale > 0f && u.scale != 1f) c.transform.localScale *= u.scale;
        return c;
    }

    /// <summary>A recorded signature skill: the shown hero's own, or the stand-in's it fought with.</summary>
    static SkillDefinition Signature(HeroDefinition shown, MatchUnit u)
    {
        if (string.IsNullOrEmpty(u.unique)) return null;
        if (shown.skills.unique != null && shown.skills.unique.name == u.unique) return shown.skills.unique;
        var own = GameCatalog.Instance.Hero(u.hero);
        return own != null && own.skills.unique != null && own.skills.unique.name == u.unique ? own.skills.unique : null;
    }

    /// <summary>A unit described by data (enemies, bots, bosses). Null if the hero is unknown.</summary>
    public static HeroCombatant SpawnUnit(CustomBattle.Unit u, bool leftSide, Transform parent, out int hp)
    {
        hp = 0;
        var cat = GameCatalog.Instance;
        var def = cat.Hero(u.hero);
        if (def == null) return null;
        var c = Spawn(def, u.cell, leftSide, parent);
        var stats = Progression.Stats(def.baseStats, u.level, (Rarity)u.rarity);
        if (u.power != 1f)
        {
            stats.attack = Mathf.RoundToInt(stats.attack * u.power);
            stats.intelligence = Mathf.RoundToInt(stats.intelligence * u.power);
        }
        hp = u.hp > 0 ? u.hp : Progression.MaxHealth(def.maxHealth, u.level, (Rarity)u.rarity);
        c.Hero.Initialize(def, stats, hp, string.IsNullOrEmpty(u.displayName) ? null : u.displayName);
        c.Hero.Level = u.level;
        c.Effects.Rules = u.rules;
        c.Skills.SetUnique(u.useUnique ? SkillScaler.Scaled(def.skills.unique, u.uniqueLevel) : null);
        for (int i = 0; i < SkillLoadout.EquipSlotCount && u.skills != null && i < u.skills.Length; i++)
            c.Skills.Equip(i, SkillScaler.Scaled(cat.Skill(u.skills[i]), u.skillLevel));
        if (u.scale != 1f) c.transform.localScale *= u.scale;
        var sr = c.Hero.Visual != null ? c.Hero.Visual.GetComponent<SpriteRenderer>() : null;
        // the tint marks a hero stand-in as a boss; real beast art keeps its own colours (red turns a green Hydra black)
        if (sr != null && u.tint != Color.white && !cat.beasts.Contains(def)) sr.color = u.tint;
        return c;
    }
}
