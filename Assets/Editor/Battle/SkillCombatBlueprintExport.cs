using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Writes <c>server/skill-combat.json</c> from Skill / StatusEffect assets (step 1b.7).</summary>
public static class SkillCombatBlueprintExport
{
    const string DefaultPath = "server/skill-combat.json";

    [MenuItem("Tools/Gods/Export Skill Combat Blueprint (server JSON)")]
    public static void ExportFromMenu() => Export(reveal: true);

    public static void Export(bool reveal = false)
    {
        var effects = AssetDatabase.FindAssets("t:StatusEffectDefinition")
            .Select(g => AssetDatabase.LoadAssetAtPath<StatusEffectDefinition>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(a => a != null)
            .OrderBy(a => a.name, System.StringComparer.Ordinal)
            .ToList();

        var skills = AssetDatabase.FindAssets("t:SkillDefinition")
            .Select(g => AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(a => a != null)
            .OrderBy(a => a.name, System.StringComparer.Ordinal)
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"schemaVersion\": 1,");
        sb.AppendLine("  \"effects\": [");
        for (int i = 0; i < effects.Count; i++)
        {
            if (i > 0) sb.AppendLine(",");
            sb.Append("    ").Append(SerializeEffect(effects[i]));
        }
        sb.AppendLine();
        sb.AppendLine("  ],");
        sb.AppendLine("  \"skills\": [");
        for (int i = 0; i < skills.Count; i++)
        {
            if (i > 0) sb.AppendLine(",");
            sb.Append("    ").Append(SerializeSkill(skills[i]));
        }
        sb.AppendLine();
        sb.AppendLine("  ]");
        sb.AppendLine("}");

        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", DefaultPath));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        Debug.Log($"Wrote {effects.Count} effects and {skills.Count} skills to {path}");
        if (reveal) EditorUtility.RevealInFinder(path);
    }

    static string SerializeEffect(StatusEffectDefinition e)
    {
        var sb = new StringBuilder();
        sb.Append('{');
        sb.Append(JsonKv("id", e.name));
        sb.Append(',');
        sb.Append(JsonKv("displayName", e.DisplayName));
        sb.Append(',');
        sb.Append(JsonKv("kind", (int)e.kind));
        sb.Append(',');
        sb.Append(JsonKv("defaultDuration", e.defaultDuration));
        sb.Append(',');
        sb.Append(JsonKv("lastsWholeFight", e.lastsWholeFight));
        sb.Append(',');
        sb.Append(JsonKv("survivesCycles", e.survivesCycles));
        sb.Append(',');
        sb.Append(JsonKv("maxStacks", e.maxStacks));
        sb.Append(',');
        sb.Append(JsonKv("isControl", e.isControl));
        sb.Append(',');
        sb.Append(JsonKv("removable", e.removable));
        sb.Append(',');
        sb.Append(JsonKv("countsTurns", e.countsTurns));
        sb.Append(',');
        sb.Append(JsonKv("endsWhenCasterFalls", e.endsWhenCasterFalls));
        sb.Append(',');
        sb.Append("\"color\":").Append(SerializeColor(e.color));
        if (e.components != null && e.components.Count > 0)
        {
            sb.Append(',');
            sb.Append("\"components\":").Append(SerializeComponents(e.components));
        }
        sb.Append('}');
        return sb.ToString();
    }

    static string SerializeComponents(List<StatusEffectComponent> components)
    {
        var parts = components.Where(c => c != null).Select(SerializeComponent).ToList();
        return "[" + string.Join(",", parts) + "]";
    }

    static string SerializeComponent(StatusEffectComponent c)
    {
        switch (c)
        {
            case StatModifierComponent sm:
                return $"{{\"type\":\"StatModifierComponent\",\"stat\":{(int)sm.stat},\"percent\":{F(sm.percent)},\"flat\":{sm.flat}}}";
            case DamageDealtModifierComponent dd:
                return $"{{\"type\":\"DamageDealtModifierComponent\",\"appliesTo\":{(int)dd.appliesTo},\"percent\":{F(dd.percent)}}}";
            case DamageOverTimeComponent dot:
                return $"{{\"type\":\"DamageOverTimeComponent\",\"damageType\":{(int)dot.damageType},\"amount\":{SerializeAmount(dot.amount)}}}";
            case HealOverTimeComponent hot:
                return $"{{\"type\":\"HealOverTimeComponent\",\"amount\":{SerializeAmount(hot.amount)}}}";
            case SkipTurnComponent:
                return "{\"type\":\"SkipTurnComponent\"}";
            case TauntComponent:
                return "{\"type\":\"TauntComponent\"}";
            case GuardCasterComponent:
                return "{\"type\":\"GuardCasterComponent\"}";
            case GuaranteedCritComponent gc:
                return $"{{\"type\":\"GuaranteedCritComponent\",\"usedUpByNextAttack\":{B(gc.usedUpByNextAttack)}}}";
            case DamageTakenModifierComponent dt:
                return $"{{\"type\":\"DamageTakenModifierComponent\",\"appliesTo\":{(int)dt.appliesTo},\"percent\":{F(dt.percent)}" +
                       (dt.belowHealthPercent > 0f ? $",\"belowHealthPercent\":{F(dt.belowHealthPercent)}" : "") + "}";
            case ConditionalDamageComponent cd:
                return $"{{\"type\":\"ConditionalDamageComponent\",\"condition\":{(int)cd.condition},\"healthPercent\":{F(cd.healthPercent)},\"appliesTo\":{(int)cd.appliesTo},\"percent\":{F(cd.percent)}}}";
            case CritModifierComponent cr:
                return $"{{\"type\":\"CritModifierComponent\",\"critChance\":{F(cr.critChance)},\"critDamage\":{F(cr.critDamage)}}}";
            case DodgeModifierComponent dg:
                return $"{{\"type\":\"DodgeModifierComponent\",\"dodgeChance\":{F(dg.dodgeChance)},\"ignoreTargetDodge\":{F(dg.ignoreTargetDodge)}}}";
            case MissChanceComponent mc:
                return $"{{\"type\":\"MissChanceComponent\",\"chancePercent\":{F(mc.chancePercent)}}}";
            case HealingReceivedComponent hr:
                return $"{{\"type\":\"HealingReceivedComponent\",\"percent\":{F(hr.percent)}}}";
            case BuffPowerComponent bp:
                return $"{{\"type\":\"BuffPowerComponent\",\"percent\":{F(bp.percent)}}}";
            case KeenSightComponent ks:
                return $"{{\"type\":\"KeenSightComponent\",\"summonBonusPercent\":{F(ks.summonBonusPercent)}}}";
            case StalwartComponent st:
                return $"{{\"type\":\"StalwartComponent\",\"critChance\":{F(st.critChance)},\"critDamage\":{F(st.critDamage)}}}";
            case PiercingWillComponent pw:
                return $"{{\"type\":\"PiercingWillComponent\",\"ignorePercent\":{F(pw.ignorePercent)}}}";
            case SoulSealComponent or DeathWardComponent or NoExtraAttackComponent or SuppressPassivesComponent:
                return $"{{\"type\":\"{c.GetType().Name}\"}}";
            case LifestealComponent ls:
                return $"{{\"type\":\"LifestealComponent\",\"percent\":{F(ls.percent)}}}";
            case ReflectDamageComponent rf:
                return $"{{\"type\":\"ReflectDamageComponent\",\"appliesTo\":{(int)rf.appliesTo},\"percent\":{F(rf.percent)},\"toAllEnemies\":{B(rf.toAllEnemies)}}}";
            case CounterAttackComponent ca:
                return $"{{\"type\":\"CounterAttackComponent\",\"chancePercent\":{F(ca.chancePercent)},\"power\":{F(ca.power)}}}";
            case ShareDamageComponent sh:
                return $"{{\"type\":\"ShareDamageComponent\",\"percent\":{F(sh.percent)}}}";
            case DisarmComponent:
                return "{\"type\":\"DisarmComponent\"}";
            case SilenceComponent:
                return "{\"type\":\"SilenceComponent\"}";
            case ConfuseComponent cf:
                return $"{{\"type\":\"ConfuseComponent\",\"chancePercent\":{F(cf.chancePercent)},\"target\":{(int)cf.target}}}";
            case ControlResistComponent ctr:
                return $"{{\"type\":\"ControlResistComponent\",\"chancePercent\":{F(ctr.chancePercent)}}}";
            case ImmunityComponent im:
                return $"{{\"type\":\"ImmunityComponent\",\"effectId\":\"{(im.effect != null ? im.effect.name : "")}\",\"allDebuffs\":{B(im.allDebuffs)}}}";
            case MaxHealthModifierComponent mh:
                return $"{{\"type\":\"MaxHealthModifierComponent\",\"percent\":{F(mh.percent)},\"healByGain\":{B(mh.healByGain)}}}";
            case TimedShieldComponent ts:
                return $"{{\"type\":\"TimedShieldComponent\",\"amount\":{SerializeAmount(ts.amount)}}}";
            case BindComponent:
                return "{\"type\":\"BindComponent\"}";
            case CharmComponent:
                return "{\"type\":\"CharmComponent\"}";
            case SkillChanceComponent sc:
                return $"{{\"type\":\"SkillChanceComponent\",\"points\":{F(sc.points)}}}";
            case InterceptComponent ic:
                return $"{{\"type\":\"InterceptComponent\",\"chancePercent\":{F(ic.chancePercent)},\"damageReduction\":{F(ic.damageReduction)}}}";
            case RageComponent rg:
                return $"{{\"type\":\"RageComponent\",\"percent\":{F(rg.percent)}}}";
            default:
                return "{\"type\":\"SkipTurnComponent\"}";
        }
    }

    static string SerializeSkill(SkillDefinition s)
    {
        var sb = new StringBuilder();
        sb.Append('{');
        sb.Append(JsonKv("id", s.name));
        sb.Append(',');
        sb.Append(JsonKv("displayName", s.DisplayName));
        sb.Append(',');
        sb.Append("\"color\":").Append(SerializeColor(s.color));
        sb.Append(',');
        sb.Append(JsonKv("type", (int)s.type)).Append(',');
        sb.Append(JsonKv("cooldownRounds", s.cooldownRounds));
        sb.Append(',');
        sb.Append(JsonKv("maxUsesPerBattle", s.maxUsesPerBattle));
        sb.Append(',');
        sb.Append(JsonKv("resetsEachCycle", s.resetsEachCycle));
        sb.Append(',');
        sb.Append(JsonKv("delivery", (int)s.delivery));
        sb.Append(',');
        sb.Append(JsonKv("vfxStyle", s.vfx != null ? (int)s.vfx.style : 0));   // the sim hits travelling bolts in chain order
        sb.Append(',');
        sb.Append("\"targeting\":").Append(SerializeTargeting(s.targeting));
        sb.Append(',');
        sb.Append("\"trigger\":").Append(SerializeTrigger(s.trigger));
        sb.Append(',');
        sb.Append("\"actions\":").Append(SerializeActions(s.actions));
        if (s.passiveEffect != null)
        {
            sb.Append(',');
            sb.Append(JsonKv("passiveEffectId", s.passiveEffect.name));
            if (s.passiveForTeam) sb.Append(',').Append(JsonKv("passiveForTeam", true));
        }
        sb.Append('}');
        return sb.ToString();
    }

    static string SerializeTargeting(SkillTargeting t)
    {
        if (t == null) return "{}";
        var sb = new StringBuilder();
        sb.Append('{');
        sb.Append(JsonKv("side", (int)t.side));
        sb.Append(',');
        sb.Append(JsonKv("count", (int)t.count));
        sb.Append(',');
        sb.Append(JsonKv("number", t.number));
        sb.Append(',');
        sb.Append(JsonKv("pick", (int)t.pick));
        sb.Append(',');
        sb.Append(JsonKv("includeSelf", t.includeSelf));
        sb.Append(',');
        sb.Append(JsonKv("excludeAttackTarget", t.excludeAttackTarget));
        sb.Append(',');
        sb.Append(JsonKv("includeSummons", t.includeSummons));
        sb.Append(',');
        sb.Append(JsonKv("row", (int)t.row));
        sb.Append(',');
        sb.Append(JsonKv("maxHealthPercent", t.maxHealthPercent));
        sb.Append(",\"moreBelowOwnerHp\":[").Append(string.Join(",", (t.moreBelowOwnerHp ?? new float[0]).Select(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture)))).Append(']');
        sb.Append('}');
        return sb.ToString();
    }

    static string SerializeTrigger(SkillTrigger trigger)
    {
        if (trigger == null) return "{\"type\":\"ChanceTrigger\",\"chancePercent\":0}";
        switch (trigger)
        {
            case ChanceTrigger ct:
                return $"{{\"type\":\"ChanceTrigger\",\"chancePercent\":{F(ct.chancePercent)},\"replacesAttack\":{B(ct.replacesAttack)}}}";
            case AttackTrigger at:
                return $"{{\"type\":\"AttackTrigger\",\"chancePercent\":{F(at.chancePercent)},\"everyNthAttack\":{at.everyNthAttack},\"ownerBelowPercent\":{F(at.ownerBelowPercent)},\"replacesAttack\":{B(at.replacesAttack)}}}";
            case AttackedTrigger att:
                return $"{{\"type\":\"AttackedTrigger\",\"chancePercent\":{F(att.chancePercent)}}}";
            case HealthThresholdTrigger ht:
                return $"{{\"type\":\"HealthThresholdTrigger\",\"watch\":{(int)ht.watch},\"healthPercent\":{F(ht.healthPercent)},\"timing\":{(int)ht.timing},\"oncePerHero\":{B(ht.oncePerHero)}}}";
            case WouldDieTrigger wd:
                return $"{{\"type\":\"WouldDieTrigger\",\"watch\":{(int)wd.watch}}}";
            case RoundStartTrigger rs:
                return $"{{\"type\":\"RoundStartTrigger\",\"rounds\":{SerializeIntList(rs.rounds)},\"chancePercent\":{F(rs.chancePercent)}}}";
            case PassiveTrigger:
                return "{\"type\":\"PassiveTrigger\"}";
            case HeroFallsTrigger hf:
                return $"{{\"type\":\"HeroFallsTrigger\",\"watch\":{(int)hf.watch}}}";
            case RoundEndTrigger re:
                return $"{{\"type\":\"RoundEndTrigger\",\"chancePercent\":{F(re.chancePercent)}}}";
            case StartAndHealthTrigger sh:
                return $"{{\"type\":\"StartAndHealthTrigger\",\"healthPercents\":{SerializeFloatList(sh.healthPercents)}}}";
            default:
                return "{\"type\":\"ChanceTrigger\",\"chancePercent\":0}";
        }
    }

    static string SerializeActions(List<SkillAction> actions)
    {
        if (actions == null || actions.Count == 0) return "[]";
        var parts = actions.Where(a => a != null).Select(SerializeAction).ToList();
        return "[" + string.Join(",", parts) + "]";
    }

    static string SerializeAction(SkillAction action)
    {
        string json = SerializePart(action);
        return !action.elsewhere ? json
            : json.Substring(0, json.Length - 1) + ",\"elsewhere\":true,\"elsewhereTargets\":" + SerializeTargeting(action.elsewhereTargets) + "}";
    }

    static string SerializePart(SkillAction action)
    {
        switch (action)
        {
            case DamageAction d:
                return $"{{\"type\":\"DamageAction\",\"damageType\":{(int)d.damageType},\"amount\":{SerializeAmount(d.amount)},\"canDodge\":{B(d.canDodge)},\"canCrit\":{B(d.canCrit)},\"bonusIfTargetBelowPercent\":{F(d.bonusIfTargetBelowPercent)},\"bonusPercent\":{F(d.bonusPercent)},\"armourPenetrationPercent\":{F(d.armourPenetrationPercent)},\"strikeAgainChancePercent\":{F(d.strikeAgainChancePercent)}}}";
            case HealAction h:
                return $"{{\"type\":\"HealAction\",\"amount\":{SerializeAmount(h.amount)},\"overflowToShield\":{B(h.overflowToShield)}}}";
            case ApplyEffectAction ae:
                return $"{{\"type\":\"ApplyEffectAction\",\"effectId\":\"{(ae.effect != null ? ae.effect.name : "")}\",\"durationRounds\":{ae.durationRounds},\"chancePercent\":{F(ae.chancePercent)},\"onlyIfDamageLanded\":{B(ae.onlyIfDamageLanded)}}}";
            case RemoveEffectsAction re:
                return $"{{\"type\":\"RemoveEffectsAction\",\"kind\":{(int)re.kind},\"count\":{re.count},\"onlyIfSomethingToRemove\":{B(re.onlyIfSomethingToRemove)}}}";
            case ShieldAction sh:
                return $"{{\"type\":\"ShieldAction\",\"amount\":{SerializeAmount(sh.amount)},\"chancePercent\":{F(sh.chancePercent)},\"maxStacks\":{sh.maxStacks},\"randomAllyInstead\":{B(sh.randomAllyInstead)}}}";
            case SummonAction su:
                return $"{{\"type\":\"SummonAction\",\"prefabId\":\"{(su.prefab != null ? su.prefab.name : "")}\",\"healthPercentOfCaster\":{F(su.healthPercentOfCaster)},\"lifetimeRounds\":{su.lifetimeRounds},\"onlyOneAtATime\":{B(su.onlyOneAtATime)},\"offset\":{{\"x\":{F(su.offset.x)},\"y\":{F(su.offset.y)}}},\"applyEffectId\":\"{(su.applyEffect != null ? su.applyEffect.name : "")}\"}}";
            case ShatterShieldAction ss:
                return $"{{\"type\":\"ShatterShieldAction\",\"percent\":{F(ss.percent)},\"onlyIfShielded\":{B(ss.onlyIfShielded)},\"fallbackMagicalPower\":{F(ss.fallbackMagicalPower)}}}";
            case ReviveAction rv:
                return $"{{\"type\":\"ReviveAction\",\"healthPercent\":{F(rv.healthPercent)}}}";
            case StealBuffAction:
                return "{\"type\":\"StealBuffAction\"}";
            case PullForwardAction:
                return "{\"type\":\"PullForwardAction\"}";
            case ExtraAttackAction:
                return "{\"type\":\"ExtraAttackAction\"}";
            case ExecuteAction ex:
                return $"{{\"type\":\"ExecuteAction\",\"healthPercent\":{F(ex.healthPercent)}}}";
            case HealTeamAtStacksAction ht:
                return $"{{\"type\":\"HealTeamAtStacksAction\",\"effectId\":\"{(ht.effect != null ? ht.effect.name : "")}\",\"stacks\":{ht.stacks},\"healPercent\":{F(ht.healPercent)}}}";
            default:
                return "{\"type\":\"DamageAction\",\"damageType\":0,\"amount\":{\"source\":3,\"stat\":0,\"multiplier\":0,\"flat\":0}}";
        }
    }

    static string SerializeAmount(SkillAmount a)
    {
        if (a == null) return "{\"source\":0,\"stat\":0,\"multiplier\":1,\"flat\":0}";
        return $"{{\"source\":{(int)a.source},\"stat\":{(int)a.stat},\"multiplier\":{F(a.multiplier)},\"flat\":{a.flat}}}";
    }

    static string SerializeColor(Color c) =>
        $"{{\"r\":{F(c.r)},\"g\":{F(c.g)},\"b\":{F(c.b)},\"a\":{F(c.a)}}}";

    static string SerializeIntList(List<int> list)
    {
        if (list == null || list.Count == 0) return "[]";
        return "[" + string.Join(",", list) + "]";
    }

    static string SerializeFloatList(List<float> list)
    {
        if (list == null || list.Count == 0) return "[]";
        return "[" + string.Join(",", list.Select(F)) + "]";
    }

    static string JsonKv(string key, string value) =>
        "\"" + key + "\":\"" + Escape(value ?? "") + "\"";

    static string JsonKv(string key, int value) => "\"" + key + "\":" + value.ToString(CultureInfo.InvariantCulture);
    static string JsonKv(string key, float value) => "\"" + key + "\":" + F(value);
    static string JsonKv(string key, bool value) => "\"" + key + "\":" + (value ? "true" : "false");

    static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
    static string B(bool v) => v ? "true" : "false";

    static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
}