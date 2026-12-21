namespace BattleSim;

public static class HeroCombatFactory
{
    /// <summary>Build a fight unit from blueprint id + level/rarity (same rules as Unity BattleSetup.SpawnUnit).</summary>
    public static bool TryBuildFightUnit(
        HeroCombatCatalog catalog,
        MeleeUnitDesc desc,
        bool isLeft,
        out FightUnit unit,
        out string? error)
    {
        error = null;
        unit = null!;
        if (string.IsNullOrWhiteSpace(desc.HeroId))
        {
            error = "missing_hero_id";
            return false;
        }

        if (!catalog.TryGet(desc.HeroId, out var entry))
        {
            error = "unknown_hero:" + desc.HeroId.Trim();
            return false;
        }

        int level = desc.Level > 0 ? desc.Level : 1;
        var rarity = (Rarity)Math.Clamp(desc.Rarity, 0, (int)Rarity.Mythic);
        var stats = Progression.Stats(entry.BaseStats, level, rarity);
        int maxHp = desc.MaxHp > 0
            ? desc.MaxHp
            : Progression.MaxHealth(entry.MaxHealth, level, rarity);
        int hp = desc.Hp > 0 ? desc.Hp : maxHp;

        unit = new FightUnit
        {
            Id = string.IsNullOrEmpty(desc.Id) ? entry.Id : desc.Id,
            IsLeft = isLeft,
            Column = desc.Column,
            Level = level,
            Rarity = (int)rarity,
            MaxHp = Math.Max(1, maxHp),
            Hp = Math.Max(1, hp),
            Shield = Math.Max(0, desc.Shield),
            Stats = stats,
            HeroId = entry.Id,
            UseUnique = desc.UseUnique,
            UniqueSkillId = desc.UniqueSkillId ?? entry.UniqueSkillId,
            EquippedSkillIds = CopyEquipIds(desc.EquippedSkillIds),
        };
        ApplyReactions(unit, desc);
        return true;
    }

    public static FightUnit BuildFromRawStats(MeleeUnitDesc desc, bool isLeft)
    {
        var unit = new FightUnit
        {
            Id = string.IsNullOrEmpty(desc.Id) ? "?" : desc.Id,
            IsLeft = isLeft,
            Column = desc.Column,
            MaxHp = Math.Max(1, desc.MaxHp > 0 ? desc.MaxHp : desc.Hp),
            Hp = Math.Max(1, desc.Hp > 0 ? desc.Hp : desc.MaxHp),
            Shield = Math.Max(0, desc.Shield),
            Stats = new HeroStats(desc.Attack, desc.Defense, desc.Speed, desc.Armour, desc.Intelligence, desc.Luck),
            UseUnique = desc.UseUnique,
            UniqueSkillId = desc.UniqueSkillId,
            EquippedSkillIds = CopyEquipIds(desc.EquippedSkillIds),
        };
        ApplyReactions(unit, desc);
        return unit;
    }

    static string?[]? CopyEquipIds(string?[]? ids)
    {
        if (ids == null) return null;
        var copy = new string?[SkillLoadout.EquipSlotCount];
        for (int i = 0; i < SkillLoadout.EquipSlotCount && i < ids.Length; i++)
            copy[i] = ids[i];
        return copy;
    }

    static void ApplyReactions(FightUnit unit, MeleeUnitDesc desc)
    {
        if (desc.ReflectPercent > 0f) unit.Effects.reflectPercent = desc.ReflectPercent;
        if (desc.LifestealPercent > 0f) unit.Effects.lifestealPercent = desc.LifestealPercent;
        if (desc.CounterChancePercent > 0f)
        {
            unit.Effects.counterChancePercent = desc.CounterChancePercent;
            unit.Effects.counterPower = desc.CounterPower > 0f ? desc.CounterPower : 1f;
        }
        if (desc.ShareDamagePercent > 0f) unit.Effects.shareDamagePercent = desc.ShareDamagePercent;
    }
}

/// <summary>Portable description of one combatant for server JSON (raw stats or blueprint hero).</summary>
public sealed class MeleeUnitDesc
{
    public string Id { get; set; } = "";
    public string? HeroId { get; set; }
    public int Level { get; set; } = 1;
    public int Rarity { get; set; }
    public int Column { get; set; }
    public int Hp { get; set; }
    public int MaxHp { get; set; }
    public int Shield { get; set; }
    public int Attack { get; set; }
    public int Defense { get; set; }
    public int Speed { get; set; }
    public int Armour { get; set; }
    public int Intelligence { get; set; }
    public int Luck { get; set; }
    public float ReflectPercent { get; set; }
    public float LifestealPercent { get; set; }
    public float CounterChancePercent { get; set; }
    public float CounterPower { get; set; }
    public float ShareDamagePercent { get; set; }
    public bool UseUnique { get; set; } = true;
    public string? UniqueSkillId { get; set; }
    public string?[]? EquippedSkillIds { get; set; }
}