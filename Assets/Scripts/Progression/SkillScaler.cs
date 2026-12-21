using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Makes a battle copy of an equip skill at a skill level: its chances (trigger chance, "strike again", crit and
/// dodge chances...) grow by <see cref="Progression.SkillChanceFactor"/> and its effect values (damage multipliers,
/// heal / shield amounts, buff and debuff percentages, flat amounts) by <see cref="Progression.SkillPowerFactor"/>.
/// Durations, stacks, cooldowns and conditions are left alone. Status effects the skill applies are copied and
/// scaled the same way. Level 1 returns the skill itself. Copies are cached per skill and level.
/// </summary>
public static class SkillScaler
{
    static readonly HashSet<string> ChanceFields = new HashSet<string>
        { "chancePercent", "strikeAgainChancePercent", "critChance", "dodgeChance" };
    static readonly HashSet<string> PowerFields = new HashSet<string>
        { "multiplier", "percent", "healPercent", "healthPercentOfCaster", "maxHealthPercent", "bonusPercent",
          "fallbackMagicalPower", "armourPenetrationPercent", "power", "critDamage" };

    static readonly Dictionary<(SkillDefinition, int), SkillDefinition> cache = new Dictionary<(SkillDefinition, int), SkillDefinition>();
    static readonly Dictionary<SkillDefinition, int> copies = new Dictionary<SkillDefinition, int>();   // and the level they are at

    /// <summary>True for a copy <see cref="Scaled"/> made (e.g. a signature skill at its hero's level): its fields are the fight's numbers.</summary>
    public static bool IsScaled(SkillDefinition skill) => skill != null && copies.ContainsKey(skill);

    /// <summary>The level a battle skill is at (1 = the skill itself).</summary>
    public static int LevelOf(SkillDefinition skill) => skill != null && copies.TryGetValue(skill, out int level) ? level : 1;

    /// <summary>The skill as the player's copy at its saved level.</summary>
    public static SkillDefinition ForPlayer(SkillDefinition skill) =>
        skill == null ? null : Scaled(skill, PlayerHeroes.Current.SkillLevel(skill.name));

    public static SkillDefinition Scaled(SkillDefinition skill, int level)
    {
        if (skill == null || level <= 1) return skill;
        if (cache.TryGetValue((skill, level), out var c) && c != null) return c;
        var copy = UnityEngine.Object.Instantiate(skill);
        copy.name = skill.name;   // ownership and logs go by name
        var effects = new Dictionary<StatusEffectDefinition, StatusEffectDefinition>();
        Walk(copy, Progression.SkillChanceFactor(level), Progression.SkillPowerFactor(level), effects, 0);
        copies[copy] = level;
        return cache[(skill, level)] = copy;
    }

    static void Walk(object o, float chance, float power, Dictionary<StatusEffectDefinition, StatusEffectDefinition> effects, int depth)
    {
        if (o == null || depth > 8) return;
        foreach (var f in o.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (f.IsNotSerialized || (!f.IsPublic && f.GetCustomAttribute<SerializeField>() == null && f.GetCustomAttribute<SerializeReference>() == null)) continue;
            var t = f.FieldType;
            if (t == typeof(float))
            {
                float v = (float)f.GetValue(o);
                if (ChanceFields.Contains(f.Name) && v > 0f && v < 100f) f.SetValue(o, Mathf.Min(100f, v * chance));
                else if (PowerFields.Contains(f.Name) && v != 0f)
                {
                    float s = v * power;
                    if (f.Name.EndsWith("ercent")) s = Mathf.Clamp(s, -100f, Mathf.Max(100f, v));
                    f.SetValue(o, s);
                }
            }
            else if (t == typeof(int))
            {
                if (f.Name == "flat") f.SetValue(o, CombatFormulas.Round((int)f.GetValue(o) * power));
            }
            else if (typeof(StatusEffectDefinition).IsAssignableFrom(t))
            {
                var e = (StatusEffectDefinition)f.GetValue(o);
                if (e == null) continue;
                if (!effects.TryGetValue(e, out var ec))
                {
                    ec = UnityEngine.Object.Instantiate(e);
                    ec.name = e.name;
                    effects[e] = ec;
                    Walk(ec, chance, power, effects, depth + 1);
                }
                f.SetValue(o, ec);
            }
            else if (typeof(UnityEngine.Object).IsAssignableFrom(t) || t.IsPrimitive || t.IsEnum || t == typeof(string)) continue;
            else if (typeof(IList).IsAssignableFrom(t))
            {
                if (f.GetValue(o) is IList list)
                    foreach (var item in list)
                        if (item != null && !(item is UnityEngine.Object) && !item.GetType().IsPrimitive && !(item is string))
                            Walk(item, chance, power, effects, depth + 1);
            }
            else if (t.IsClass && t.GetCustomAttribute<SerializableAttribute>() != null || f.GetCustomAttribute<SerializeReference>() != null)
            {
                var v = f.GetValue(o);
                if (v != null && !(v is UnityEngine.Object)) Walk(v, chance, power, effects, depth + 1);
            }
        }
    }

    /// <summary>"Lv 3 · chance +8% · effect +12%" style summary of what the level adds.</summary>
    public static string LevelBonus(int level) =>
        level <= 1 ? "No level bonus yet"
        : $"Chance +{Mathf.RoundToInt((Progression.SkillChanceFactor(level) - 1f) * 100f)}%  ·  Effect +{Mathf.RoundToInt((Progression.SkillPowerFactor(level) - 1f) * 100f)}%";
}
