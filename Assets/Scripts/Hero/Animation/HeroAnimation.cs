/// <summary>
/// Every animation a hero can have. The value is what the shared clips write into
/// HeroSpriteAnimator.animationId, so never renumber existing entries; add new ones at the end.
/// A hero may lack any of them except Idle: the game then shows Idle (or skips the pose).
/// </summary>
public enum HeroAnimation
{
    Idle = 0,
    Attack = 1,
    Hit = 2,
    Death = 3,
    RangedAttack = 4,
    /// <summary>Strolling (town walkers).</summary>
    Walk = 5,
    /// <summary>The melee dash to the target and back.</summary>
    Run = 6,
    /// <summary>Using a skill that isn't an attack (buffs, heals, area spells).</summary>
    Cast = 7,
    /// <summary>An attack on this hero missed.</summary>
    Dodge = 8,
    /// <summary>Loops while a stun (or any turn-blocking effect) holds the hero.</summary>
    Stunned = 9,
    /// <summary>The team won: an intro, then loops from HeroAnimationFrames.loopFrom.</summary>
    Victory = 10,
}
