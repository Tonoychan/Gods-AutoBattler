/// <summary>
/// Every animation a hero can have. The value is what the shared clips write into
/// HeroSpriteAnimator.animationId, so never renumber existing entries; add new ones at the end.
/// </summary>
public enum HeroAnimation
{
    Idle = 0,
    Attack = 1,
    Hit = 2,
    Death = 3,
    RangedAttack = 4,
}
