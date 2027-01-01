using System.Linq;
using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using UnityEngine;

namespace BattleSim;

/// <summary>Combat skill + status data from <c>server/skill-combat.json</c> (Unity export, step 1b.7).</summary>
public sealed class SkillCombatCatalog
{
    readonly Dictionary<string, StatusEffectDefinition> effectsById;
    readonly Dictionary<string, SkillDefinition> skillsById;

    SkillCombatCatalog(
        Dictionary<string, StatusEffectDefinition> effectsById,
        Dictionary<string, SkillDefinition> skillsById)
    {
        this.effectsById = effectsById;
        this.skillsById = skillsById;
    }

    public int SkillCount => skillsById.Count;
    public int EffectCount => effectsById.Count;

    public bool TryGetSkill(string? skillId, out SkillDefinition skill)
    {
        skill = null!;
        if (string.IsNullOrWhiteSpace(skillId)) return false;
        return skillsById.TryGetValue(skillId.Trim(), out skill!);
    }

    public bool TryGetEffect(string? effectId, out StatusEffectDefinition effect)
    {
        effect = null!;
        if (string.IsNullOrWhiteSpace(effectId)) return false;
        return effectsById.TryGetValue(effectId.Trim(), out effect!);
    }

    string? sourceJson;
    readonly ConcurrentDictionary<int, SkillCombatCatalog> levels = new();

    /// <summary>
    /// The same skills at a skill level, as Unity's SkillScaler makes them: chances x SkillChanceFactor,
    /// effect values x SkillPowerFactor, status effects scaled the same way. Level 1 is this catalog. Cached.
    /// </summary>
    public SkillCombatCatalog AtLevel(int level)
    {
        level = Math.Clamp(level, 1, Progression.MaxSkillLevel);
        if (level <= 1 || sourceJson == null) return this;
        return levels.GetOrAdd(level, l =>
        {
            var root = JsonNode.Parse(sourceJson)!;
            float chance = Progression.SkillChanceFactor(l), power = Progression.SkillPowerFactor(l);
            ScaleNode(root["effects"], chance, power);
            ScaleNode(root["skills"], chance, power);
            return FromJson(root.ToJsonString());
        });
    }

    static readonly HashSet<string> ChanceFields = ["chancePercent", "strikeAgainChancePercent", "critChance", "dodgeChance"];
    static readonly HashSet<string> PowerFields = ["multiplier", "percent", "healPercent", "healthPercentOfCaster", "maxHealthPercent",
        "bonusPercent", "fallbackMagicalPower", "armourPenetrationPercent", "power", "critDamage"];

    // Mirrors SkillScaler.Walk field by field (float maths included, so the numbers match Unity's).
    static void ScaleNode(JsonNode? node, float chance, float power)
    {
        if (node is JsonArray arr) { foreach (var item in arr) ScaleNode(item, chance, power); return; }
        if (node is not JsonObject obj) return;
        foreach (var (key, child) in obj.ToList())
        {
            if (child is JsonValue v && v.TryGetValue<double>(out var d))
            {
                float f = (float)d;
                if (ChanceFields.Contains(key) && f > 0f && f < 100f) obj[key] = Math.Min(100f, f * chance);
                else if (PowerFields.Contains(key) && f != 0f)
                {
                    float sc = f * power;
                    if (key.EndsWith("ercent")) sc = Math.Clamp(sc, -100f, Math.Max(100f, f));
                    obj[key] = sc;
                }
                else if (key == "flat") obj[key] = CombatFormulas.Round((int)d * power);
            }
            else ScaleNode(child, chance, power);
        }
    }

    public static SkillCombatCatalog Load(string path) =>
        File.Exists(path) ? FromJson(File.ReadAllText(path)) : FromJson("{}");

    static SkillCombatCatalog FromJson(string json)
    {
        var effects = new Dictionary<string, StatusEffectDefinition>(StringComparer.OrdinalIgnoreCase);
        var skills = new Dictionary<string, SkillDefinition>(StringComparer.OrdinalIgnoreCase);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var effectElements = new List<JsonElement>();
        if (root.TryGetProperty("effects", out var effectsEl) && effectsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var e in effectsEl.EnumerateArray())
            {
                AddEffect(effects, e);
                effectElements.Add(e);
            }
            foreach (var e in effectElements)
            {
                string? id = ReadString(e, "id");
                if (string.IsNullOrWhiteSpace(id) || !effects.TryGetValue(id.Trim(), out var def)) continue;
                def.components = StatusEffectComponentJson.ReadList(e, effects);
            }
        }

        if (root.TryGetProperty("skills", out var skillsEl) && skillsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var s in skillsEl.EnumerateArray())
                AddSkill(skills, effects, s);
        }

        return new SkillCombatCatalog(effects, skills) { sourceJson = json };
    }

    /// <summary>The file fights read when none is given (the server sets its own); null = look for server/ above the program.</summary>
    public static string? DefaultPath { get; set; }

    public static string ResolveDefaultDataPath()
    {
        if (DefaultPath != null) return DefaultPath;
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++)
        {
            var candidate = Path.Combine(dir, "server", "skill-combat.json");
            if (File.Exists(candidate)) return candidate;
            dir = Directory.GetParent(dir)?.FullName;
        }

        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "server", "skill-combat.json"));
    }

    public static SkillCombatCatalog LoadDefault() => Load(ResolveDefaultDataPath());

    static void AddEffect(Dictionary<string, StatusEffectDefinition> map, JsonElement e)
    {
        string? id = ReadString(e, "id");
        if (string.IsNullOrWhiteSpace(id)) return;
        id = id.Trim();
        var def = new StatusEffectDefinition
        {
            name = id,
            displayName = ReadString(e, "displayName") ?? id,
            kind = (EffectKind)ReadInt(e, "kind", (int)EffectKind.Debuff),
            defaultDuration = Math.Max(1, ReadInt(e, "defaultDuration", 2)),
            lastsWholeFight = ReadBool(e, "lastsWholeFight"),
            survivesCycles = ReadBool(e, "survivesCycles"),
            maxStacks = Math.Max(1, ReadInt(e, "maxStacks", 1)),
            isControl = ReadBool(e, "isControl"),
            countsTurns = ReadBool(e, "countsTurns"),
            endsWhenCasterFalls = ReadBool(e, "endsWhenCasterFalls"),
            removable = !e.TryGetProperty("removable", out var rem) || rem.ValueKind != JsonValueKind.False,
            color = ReadColor(e, "color"),
        };
        map[id] = def;
    }

    static void AddSkill(
        Dictionary<string, SkillDefinition> map,
        Dictionary<string, StatusEffectDefinition> effects,
        JsonElement s)
    {
        string? id = ReadString(s, "id");
        if (string.IsNullOrWhiteSpace(id)) return;
        id = id.Trim();

        var skill = new SkillDefinition
        {
            displayName = ReadString(s, "displayName") ?? id,
            color = ReadColor(s, "color"),
            cooldownRounds = Math.Max(0, ReadInt(s, "cooldownRounds")),
            type = (SkillType)ReadInt(s, "type"),
            maxUsesPerBattle = Math.Max(0, ReadInt(s, "maxUsesPerBattle")),
            resetsEachCycle = !s.TryGetProperty("resetsEachCycle", out var rc) || rc.ValueKind != JsonValueKind.False,
            delivery = (SkillDelivery)ReadInt(s, "delivery"),
            vfx = new SkillVfx { style = (SkillVfxStyle)ReadInt(s, "vfxStyle") },
            targeting = ReadTargeting(s),
            trigger = ReadTrigger(s) ?? new ChanceTrigger(),
        };

        if (s.TryGetProperty("actions", out var actionsEl) && actionsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var a in actionsEl.EnumerateArray())
            {
                var action = ReadAction(a, effects);
                if (action != null) skill.actions.Add(action);
            }
        }

        if (s.TryGetProperty("passiveEffectId", out var pe) || s.TryGetProperty("passiveEffect", out pe))
        {
            string? effId = pe.ValueKind == JsonValueKind.String ? pe.GetString() : ReadString(pe, "id");
            if (!string.IsNullOrWhiteSpace(effId) && effects.TryGetValue(effId.Trim(), out var eff))
                skill.passiveEffect = eff;
            skill.passiveForTeam = ReadBool(s, "passiveForTeam");
        }

        map[id] = skill;
    }

    static SkillTargeting ReadTargeting(JsonElement s, string name = "targeting")
    {
        if (!s.TryGetProperty(name, out var t))
            return new SkillTargeting();
        return new SkillTargeting
        {
            side = (TargetSide)ReadInt(t, "side"),
            count = (TargetCount)ReadInt(t, "count"),
            number = Math.Max(1, ReadInt(t, "number", 1)),
            pick = (TargetPick)ReadInt(t, "pick"),
            includeSelf = !t.TryGetProperty("includeSelf", out var inc) || inc.ValueKind != JsonValueKind.False,
            excludeAttackTarget = ReadBool(t, "excludeAttackTarget"),
            includeSummons = ReadBool(t, "includeSummons"),
            row = (RowFilter)ReadInt(t, "row"),
            maxHealthPercent = ReadFloat(t, "maxHealthPercent"),
            moreBelowOwnerHp = t.TryGetProperty("moreBelowOwnerHp", out var more) && more.ValueKind == JsonValueKind.Array
                ? more.EnumerateArray().Select(v => v.GetSingle()).ToArray() : new float[0],
        };
    }

    static SkillTrigger? ReadTrigger(JsonElement s)
    {
        if (!s.TryGetProperty("trigger", out var t)) return null;
        string type = ReadString(t, "type") ?? "";
        return type switch
        {
            "ChanceTrigger" => new ChanceTrigger
            {
                chancePercent = ReadFloat(t, "chancePercent", 20f),
                replacesAttack = ReadBool(t, "replacesAttack"),
            },
            "AttackTrigger" => new AttackTrigger
            {
                chancePercent = ReadFloat(t, "chancePercent", 100f),
                everyNthAttack = Math.Max(1, ReadInt(t, "everyNthAttack", 1)),
                ownerBelowPercent = ReadFloat(t, "ownerBelowPercent"),
                replacesAttack = ReadBool(t, "replacesAttack"),
            },
            "AttackedTrigger" => new AttackedTrigger { chancePercent = ReadFloat(t, "chancePercent", 20f) },
            "HealthThresholdTrigger" => new HealthThresholdTrigger
            {
                watch = (HealthWatch)ReadInt(t, "watch"),
                healthPercent = ReadFloat(t, "healthPercent", 70f),
                timing = (TriggerTiming)ReadInt(t, "timing"),
                oncePerHero = ReadBool(t, "oncePerHero"),
            },
            "WouldDieTrigger" => new WouldDieTrigger { watch = (HealthWatch)ReadInt(t, "watch") },
            "RoundStartTrigger" => new RoundStartTrigger
            {
                rounds = ReadIntList(t, "rounds") ?? new List<int> { 1 },
                chancePercent = ReadFloat(t, "chancePercent", 100f),
            },
            "PassiveTrigger" => new PassiveTrigger(),
            "HeroFallsTrigger" => new HeroFallsTrigger { watch = (FallWatch)ReadInt(t, "watch") },
            "RoundEndTrigger" => new RoundEndTrigger { chancePercent = ReadFloat(t, "chancePercent", 100f) },
            "StartAndHealthTrigger" => new StartAndHealthTrigger
            {
                healthPercents = ReadFloatList(t, "healthPercents") ?? new List<float> { 75f, 20f },
            },
            _ => new ChanceTrigger(),
        };
    }

    static SkillAction? ReadAction(JsonElement a, Dictionary<string, StatusEffectDefinition> effects)
    {
        var action = ReadActionPart(a, effects);
        if (action == null || !ReadBool(a, "elsewhere")) return action;
        action.elsewhere = true;
        action.elsewhereTargets = ReadTargeting(a, "elsewhereTargets");
        return action;
    }

    static SkillAction? ReadActionPart(JsonElement a, Dictionary<string, StatusEffectDefinition> effects)
    {
        string type = ReadString(a, "type") ?? "";
        return type switch
        {
            "DamageAction" => new DamageAction
            {
                damageType = (DamageType)ReadInt(a, "damageType"),
                amount = ReadAmount(a, "amount"),
                canDodge = !a.TryGetProperty("canDodge", out var d) || d.ValueKind != JsonValueKind.False,
                canCrit = !a.TryGetProperty("canCrit", out var c) || c.ValueKind != JsonValueKind.False,
                bonusIfTargetBelowPercent = ReadFloat(a, "bonusIfTargetBelowPercent"),
                bonusPercent = ReadFloat(a, "bonusPercent", 50f),
                armourPenetrationPercent = ReadFloat(a, "armourPenetrationPercent"),
                strikeAgainChancePercent = ReadFloat(a, "strikeAgainChancePercent"),
            },
            "HealAction" => new HealAction
            {
                amount = ReadAmount(a, "amount"),
                overflowToShield = ReadBool(a, "overflowToShield"),
            },
            "ApplyEffectAction" => ReadApplyEffect(a, effects),
            "RemoveEffectsAction" => new RemoveEffectsAction
            {
                kind = (EffectKind)ReadInt(a, "kind"),
                count = ReadInt(a, "count"),
                onlyIfSomethingToRemove = !a.TryGetProperty("onlyIfSomethingToRemove", out var o) || o.ValueKind != JsonValueKind.False,
            },
            "ShieldAction" => new ShieldAction
            {
                amount = ReadAmount(a, "amount"),
                chancePercent = ReadFloat(a, "chancePercent", 100f),
                maxStacks = ReadInt(a, "maxStacks"),
                randomAllyInstead = ReadBool(a, "randomAllyInstead"),
            },
            "SummonAction" => new SummonAction
            {
                // the summon's hero id; the battle builds it from hero-combat.json
                prefab = ReadString(a, "prefabId") is { Length: > 0 } pid ? new GameObject { name = pid } : null,
                healthPercentOfCaster = ReadFloat(a, "healthPercentOfCaster", 20f),
                lifetimeRounds = ReadInt(a, "lifetimeRounds"),
                onlyOneAtATime = !a.TryGetProperty("onlyOneAtATime", out var one) || one.ValueKind != JsonValueKind.False,
                offset = ReadVector2(a, "offset"),
                applyEffect = ResolveEffectRef(a, effects, "applyEffectId", "applyEffect"),
            },
            "ShatterShieldAction" => new ShatterShieldAction
            {
                percent = ReadFloat(a, "percent", 50f),
                onlyIfShielded = !a.TryGetProperty("onlyIfShielded", out var sh) || sh.ValueKind != JsonValueKind.False,
                fallbackMagicalPower = ReadFloat(a, "fallbackMagicalPower"),
            },
            "ExtraAttackAction" => new ExtraAttackAction(),
            "ReviveAction" => new ReviveAction { healthPercent = ReadFloat(a, "healthPercent", 50f) },
            "StealBuffAction" => new StealBuffAction(),
            "PullForwardAction" => new PullForwardAction(),
            "ExecuteAction" => new ExecuteAction { healthPercent = ReadFloat(a, "healthPercent", 15f) },
            "HealTeamAtStacksAction" => new HealTeamAtStacksAction
            {
                effect = ResolveEffectRef(a, effects, "effectId", "effect")!,
                stacks = Math.Max(1, ReadInt(a, "stacks", 1)),
                healPercent = ReadFloat(a, "healPercent", 20f),
            },
            _ => null,
        };
    }

    static ApplyEffectAction ReadApplyEffect(JsonElement a, Dictionary<string, StatusEffectDefinition> effects)
    {
        return new ApplyEffectAction
        {
            effect = ResolveEffectRef(a, effects, "effectId", "effect")!,
            durationRounds = ReadInt(a, "durationRounds"),
            chancePercent = ReadFloat(a, "chancePercent", 100f),
            onlyIfDamageLanded = ReadBool(a, "onlyIfDamageLanded"),
        };
    }

    static StatusEffectDefinition? ResolveEffectRef(
        JsonElement a,
        Dictionary<string, StatusEffectDefinition> effects,
        string idProp,
        string objProp)
    {
        if (a.TryGetProperty(idProp, out var idEl) && idEl.ValueKind == JsonValueKind.String)
        {
            string? id = idEl.GetString();
            if (!string.IsNullOrWhiteSpace(id) && effects.TryGetValue(id.Trim(), out var e))
                return e;
        }

        if (a.TryGetProperty(objProp, out var obj) && obj.ValueKind == JsonValueKind.String)
        {
            string? id = obj.GetString();
            if (!string.IsNullOrWhiteSpace(id) && effects.TryGetValue(id.Trim(), out var e))
                return e;
        }

        return null;
    }

    static SkillAmount ReadAmount(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var a))
            return new SkillAmount();
        return new SkillAmount(
            (ValueSource)ReadInt(a, "source"),
            (HeroStatType)ReadInt(a, "stat"),
            ReadFloat(a, "multiplier", 1f),
            ReadInt(a, "flat"));
    }

    static Color ReadColor(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var c) || c.ValueKind != JsonValueKind.Object)
            return new Color(1f, 0.85f, 0.3f);
        return new Color(
            ReadFloat(c, "r", 1f),
            ReadFloat(c, "g", 0.85f),
            ReadFloat(c, "b", 0.3f),
            ReadFloat(c, "a", 1f));
    }

    static Vector2 ReadVector2(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.Object)
            return new Vector2(0f, 0f);
        return new Vector2(ReadFloat(v, "x"), ReadFloat(v, "y"));
    }

    static List<int>? ReadIntList(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array)
            return null;
        var list = new List<int>();
        foreach (var item in arr.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Number) list.Add(item.GetInt32());
        }
        return list;
    }

    static List<float>? ReadFloatList(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array)
            return null;
        var list = new List<float>();
        foreach (var item in arr.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Number) list.Add((float)item.GetDouble());
        }
        return list;
    }

    static string? ReadString(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    static int ReadInt(JsonElement el, string name, int fallback = 0) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number ? p.GetInt32() : fallback;

    static float ReadFloat(JsonElement el, string name, float fallback = 0f) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number ? (float)p.GetDouble() : fallback;

    static bool ReadBool(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.True;
}