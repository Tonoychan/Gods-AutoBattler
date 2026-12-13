using UnityEngine;

namespace BattleSim;

/// <summary>Configurable hit-pipeline bonuses (stand-in for HeroStatusEffects until skills are ported).</summary>
public sealed class SimHitEffects
{
    public float outgoingDamagePercent;
    public float incomingDamagePercent;
    public float lifestealPercent;
    public float reflectPercent;
    public bool reflectsToAllEnemies;
    public float counterChancePercent;
    public float counterPower = 1f;
    public float shareDamagePercent;
    public float critChanceBonusPercent;
    public float critDamageBonusPercent;
    public float dodgeBonusPercent;
    public float ignoreDodgePercent;
    public float missChancePercent;
    public bool guaranteedCrit;
    public float healingReceivedPercent;

    public float OutgoingMultiplier(DamageType type, FightUnit? target)
    {
        _ = type;
        _ = target;
        return Mathf.Max(0f, 1f + outgoingDamagePercent / 100f);
    }

    public float IncomingMultiplier(DamageType type)
    {
        _ = type;
        return Mathf.Max(0f, 1f + incomingDamagePercent / 100f);
    }

    public float ReflectPercent(DamageType type)
    {
        _ = type;
        return reflectPercent;
    }

    public float CritChanceBonus => critChanceBonusPercent / 100f;
    public float CritDamageBonus => critDamageBonusPercent / 100f;
    public float DodgeBonus => dodgeBonusPercent / 100f;
    public float IgnoreDodge => Mathf.Clamp01(ignoreDodgePercent / 100f);
    public float MissChance => Mathf.Clamp01(missChancePercent / 100f);
    public float LifestealPercent => lifestealPercent;
    public float ShareDamagePercent => shareDamagePercent;
    public bool ReflectsToAllEnemies => reflectsToAllEnemies;
    public bool HasGuaranteedCrit => guaranteedCrit;
    public float HealingMultiplier => Mathf.Max(0f, 1f + healingReceivedPercent / 100f);

    public float CounterChance(out float power)
    {
        power = counterPower;
        return counterChancePercent / 100f;
    }
}