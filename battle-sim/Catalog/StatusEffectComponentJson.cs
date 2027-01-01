using System.Text.Json;
using UnityEngine;

namespace BattleSim;

static class StatusEffectComponentJson
{
    public static List<StatusEffectComponent> ReadList(JsonElement parent, Dictionary<string, StatusEffectDefinition> effects)
    {
        var list = new List<StatusEffectComponent>();
        if (!parent.TryGetProperty("components", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return list;
        foreach (var el in arr.EnumerateArray())
        {
            var c = ReadOne(el, effects);
            if (c != null) list.Add(c);
        }
        return list;
    }

    static StatusEffectComponent? ReadOne(JsonElement el, Dictionary<string, StatusEffectDefinition> effects)
    {
        string type = el.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() ?? "" : "";
        return type switch
        {
            "StatModifierComponent" => new StatModifierComponent
            {
                stat = (HeroStatType)SkillCombatCatalogReadInt(el, "stat"),
                percent = SkillCombatCatalogReadFloat(el, "percent", 25f),
                flat = SkillCombatCatalogReadInt(el, "flat"),
            },
            "DamageDealtModifierComponent" => new DamageDealtModifierComponent
            {
                appliesTo = (DamageFilter)SkillCombatCatalogReadInt(el, "appliesTo"),
                percent = SkillCombatCatalogReadFloat(el, "percent", 15f),
            },
            "DamageOverTimeComponent" => new DamageOverTimeComponent
            {
                damageType = (DamageType)SkillCombatCatalogReadInt(el, "damageType", (int)DamageType.Magical),
                amount = ReadAmount(el, "amount"),
            },
            "HealOverTimeComponent" => new HealOverTimeComponent { amount = ReadAmount(el, "amount") },
            "SkipTurnComponent" => new SkipTurnComponent(),
            "TauntComponent" => new TauntComponent(),
            "GuardCasterComponent" => new GuardCasterComponent(),
            "GuaranteedCritComponent" => new GuaranteedCritComponent
            {
                usedUpByNextAttack = !el.TryGetProperty("usedUpByNextAttack", out var u) || u.ValueKind != JsonValueKind.False,
            },
            "DamageTakenModifierComponent" => new DamageTakenModifierComponent
            {
                appliesTo = (DamageFilter)SkillCombatCatalogReadInt(el, "appliesTo"),
                percent = SkillCombatCatalogReadFloat(el, "percent", -10f),
                belowHealthPercent = SkillCombatCatalogReadFloat(el, "belowHealthPercent", 0f),
            },
            "ConditionalDamageComponent" => new ConditionalDamageComponent
            {
                condition = (DamageCondition)SkillCombatCatalogReadInt(el, "condition"),
                healthPercent = SkillCombatCatalogReadFloat(el, "healthPercent", 30f),
                appliesTo = (DamageFilter)SkillCombatCatalogReadInt(el, "appliesTo"),
                percent = SkillCombatCatalogReadFloat(el, "percent", 30f),
            },
            "CritModifierComponent" => new CritModifierComponent
            {
                critChance = SkillCombatCatalogReadFloat(el, "critChance"),
                critDamage = SkillCombatCatalogReadFloat(el, "critDamage"),
            },
            "DodgeModifierComponent" => new DodgeModifierComponent
            {
                dodgeChance = SkillCombatCatalogReadFloat(el, "dodgeChance"),
                ignoreTargetDodge = SkillCombatCatalogReadFloat(el, "ignoreTargetDodge"),
            },
            "MissChanceComponent" => new MissChanceComponent
            {
                chancePercent = SkillCombatCatalogReadFloat(el, "chancePercent", 30f),
            },
            "HealingReceivedComponent" => new HealingReceivedComponent
            {
                percent = SkillCombatCatalogReadFloat(el, "percent", -30f),
            },
            "BuffPowerComponent" => new BuffPowerComponent
            {
                percent = SkillCombatCatalogReadFloat(el, "percent", -50f),
            },
            "SoulSealComponent" => new SoulSealComponent(),
            "DeathWardComponent" => new DeathWardComponent(),
            "KeenSightComponent" => new KeenSightComponent { summonBonusPercent = SkillCombatCatalogReadFloat(el, "summonBonusPercent", 50f) },
            "StalwartComponent" => new StalwartComponent
            {
                critChance = SkillCombatCatalogReadFloat(el, "critChance", 10f),
                critDamage = SkillCombatCatalogReadFloat(el, "critDamage", 25f),
            },
            "PiercingWillComponent" => new PiercingWillComponent { ignorePercent = SkillCombatCatalogReadFloat(el, "ignorePercent", 100f) },
            "NoExtraAttackComponent" => new NoExtraAttackComponent(),
            "SuppressPassivesComponent" => new SuppressPassivesComponent(),
            "LifestealComponent" => new LifestealComponent { percent = SkillCombatCatalogReadFloat(el, "percent", 15f) },
            "ReflectDamageComponent" => new ReflectDamageComponent
            {
                appliesTo = (DamageFilter)SkillCombatCatalogReadInt(el, "appliesTo"),
                percent = SkillCombatCatalogReadFloat(el, "percent", 10f),
                toAllEnemies = SkillCombatCatalogReadBool(el, "toAllEnemies"),
            },
            "CounterAttackComponent" => new CounterAttackComponent
            {
                chancePercent = SkillCombatCatalogReadFloat(el, "chancePercent", 20f),
                power = SkillCombatCatalogReadFloat(el, "power", 0.7f),
            },
            "ShareDamageComponent" => new ShareDamageComponent { percent = SkillCombatCatalogReadFloat(el, "percent", 20f) },
            "DisarmComponent" => new DisarmComponent(),
            "SilenceComponent" => new SilenceComponent(),
            "ConfuseComponent" => new ConfuseComponent
            {
                chancePercent = SkillCombatCatalogReadFloat(el, "chancePercent", 50f),
                target = (ConfuseTarget)SkillCombatCatalogReadInt(el, "target"),
            },
            "ControlResistComponent" => new ControlResistComponent
            {
                chancePercent = SkillCombatCatalogReadFloat(el, "chancePercent", 30f),
            },
            "ImmunityComponent" => new ImmunityComponent
            {
                effect = ResolveEffect(el, effects),
                allDebuffs = SkillCombatCatalogReadBool(el, "allDebuffs"),
            },
            "MaxHealthModifierComponent" => new MaxHealthModifierComponent
            {
                percent = SkillCombatCatalogReadFloat(el, "percent", 10f),
                healByGain = !el.TryGetProperty("healByGain", out var hb) || hb.ValueKind != JsonValueKind.False,
            },
            "TimedShieldComponent" => new TimedShieldComponent { amount = ReadAmount(el, "amount") },
            "BindComponent" => new BindComponent(),
            "CharmComponent" => new CharmComponent(),
            "SkillChanceComponent" => new SkillChanceComponent { points = SkillCombatCatalogReadFloat(el, "points", 10f) },
            "InterceptComponent" => new InterceptComponent
            {
                chancePercent = SkillCombatCatalogReadFloat(el, "chancePercent", 30f),
                damageReduction = SkillCombatCatalogReadFloat(el, "damageReduction", 50f),
            },
            "RageComponent" => new RageComponent { percent = SkillCombatCatalogReadFloat(el, "percent", 3f) },
            _ => null,
        };
    }

    static StatusEffectDefinition? ResolveEffect(JsonElement el, Dictionary<string, StatusEffectDefinition> effects)
    {
        if (el.TryGetProperty("effectId", out var id) && id.ValueKind == JsonValueKind.String)
        {
            string? s = id.GetString();
            if (!string.IsNullOrWhiteSpace(s) && effects.TryGetValue(s.Trim(), out var d)) return d;
        }
        return null;
    }

    static SkillAmount ReadAmount(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var a)) return new SkillAmount();
        return new SkillAmount(
            (ValueSource)SkillCombatCatalogReadInt(a, "source"),
            (HeroStatType)SkillCombatCatalogReadInt(a, "stat"),
            SkillCombatCatalogReadFloat(a, "multiplier", 1f),
            SkillCombatCatalogReadInt(a, "flat"));
    }

    static int SkillCombatCatalogReadInt(JsonElement el, string name, int fallback = 0) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number ? p.GetInt32() : fallback;

    static float SkillCombatCatalogReadFloat(JsonElement el, string name, float fallback = 0f) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number ? (float)p.GetDouble() : fallback;

    static bool SkillCombatCatalogReadBool(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.True;
}