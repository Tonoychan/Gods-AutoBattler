namespace BattleSim;

public sealed class FightUnit
{
    public string Id { get; init; } = "";
    /// <summary>Blueprint hero id when built from <see cref="HeroCombatFactory"/>.</summary>
    public string? HeroId { get; set; }
    public HeroStats Stats { get; set; }
    public int MaxHp { get; set; }
    public int Hp { get; set; }
    public int Shield { get; set; }
    public bool IsLeft { get; init; }
    public int Column { get; set; }   // formation column for FrontLine targeting (0 = front)
    /// <summary>Formation lane (0 = top), for skills that go by distance.</summary>
    public int Row { get; set; }
    // only for a recorded match (MatchRecord): how the unit looks and is called
    public int Level { get; set; }
    public int Rarity { get; set; }
    public string Look { get; set; } = "";
    public string Name { get; set; } = "";
    public float Scale { get; set; } = 1f;
    public bool IsSummon { get; init; }
    public bool UseUnique { get; set; } = true;
    public string? UniqueSkillId { get; set; }
    public string?[]? EquippedSkillIds { get; set; }
    /// <summary>Level of each equipped skill (same order); missing or 0 = level 1.</summary>
    public int[]? EquippedSkillLevels { get; set; }
    /// <summary>The signature skill's level: players' heroes get Progression.SignatureLevel(hero level); others stay 1.</summary>
    public int UniqueSkillLevel { get; set; } = 1;

    /// <summary>Event rules for the whole fight (FightRules, set by BattleModifier.Apply); empty = none.</summary>
    public float[] Rules { get; set; } = [];

    public SimHealth Health { get; private set; } = new SimHealth(1);
    public SimHitEffects Effects { get; } = new SimHitEffects();
    public FightUnit? LastAttacker { get; set; }

    public bool IsAlive => !Health.IsDead;

    /// <summary>Sync <see cref="Health"/> from serialized hp/max/shield (call before a sim run).</summary>
    public void PrepareForSim()
    {
        int max = Math.Max(1, MaxHp > 0 ? MaxHp : Hp);
        int hp = Math.Max(0, Hp > 0 ? Hp : max);
        Health.Reset(max, hp, Math.Max(0, Shield));
        Health.HealingModifier = () => Effects.HealingMultiplier;
        Hp = hp;
        MaxHp = max;
    }

    public void SyncHpFromHealth() => Hp = Health.Current;
}

public enum SimTargetRule { Random, FrontLine, LowestHealth }

public enum SimOutcome { None, LeftWon, RightWon, Draw }

public sealed class MeleeSimRequest
{
    public List<FightUnit> Left { get; set; } = [];
    public List<FightUnit> Right { get; set; } = [];
    public int Seed { get; set; }
    public int MaxRounds { get; set; } = 30;
    public bool DecideByHealth { get; set; } = true;
    public SimTargetRule Targeting { get; set; } = SimTargetRule.FrontLine;
    public bool KeepLog { get; set; }
}

public sealed class MeleeSimResult
{
    public SimOutcome Outcome { get; set; }
    public int Seed { get; set; }
    public int Rounds { get; set; }
    public int LeftAlive { get; set; }
    public int RightAlive { get; set; }
    public long RightHp { get; set; }
    public List<string>? Log { get; set; }
    public bool LeftWon => Outcome == SimOutcome.LeftWon;
}