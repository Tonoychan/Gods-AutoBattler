using UnityEngine;

/// <summary>Sum of every active stat change on a hero: percent of base + flat, per stat.</summary>
public class StatModifiers
{
    readonly float[] percent = new float[6];
    readonly int[] flat = new int[6];

    public void Clear()
    {
        System.Array.Clear(percent, 0, percent.Length);
        System.Array.Clear(flat, 0, flat.Length);
    }

    public void Add(HeroStatType stat, float pct, int add)
    {
        percent[(int)stat] += pct;
        flat[(int)stat] += add;
    }

    public HeroStats Apply(HeroStats baseStats)
    {
        var s = baseStats;
        for (int i = 0; i < 6; i++)
        {
            var t = (HeroStatType)i;
            if (percent[i] == 0f && flat[i] == 0) continue;
            s.Set(t, CombatFormulas.Round(baseStats.Get(t) * (1f + percent[i] / 100f)) + flat[i]);
        }
        return s;
    }
}

/// <summary>One active buff/debuff on a hero.</summary>
public class StatusEffectInstance
{
    public StatusEffectDefinition Definition = null!;
    public HeroCombatant Target = null!;
    public HeroCombatant? Caster;
    public HeroStats CasterStats;
    public int CasterMaxHealth;
    public int RoundsLeft;
    public int Stacks = 1;
    public int TurnsBlockedThisRound;
    public int TurnsSeenThisRound;
    public DamageResult LastTick;
    public int ShieldGranted;
    public int StacksSeen;

    public bool Permanent => Definition.lastsWholeFight;
    public float Power =>
        FromPassive && Target.Effects.PassivesSuppressed ? 0f
        : Definition.kind == EffectKind.Buff ? Stacks * Target.Effects.BuffPower : Stacks;
    public bool FromPassive;
    public SkillDefinition? Source;

    public bool BlocksTurn
    {
        get
        {
            foreach (var c in Definition.components)
                if (c != null && c.BlocksTurn(this)) return true;
            return false;
        }
    }
}