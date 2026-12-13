namespace BattleSim;

public struct SimHitSpec
{
    public DamageType type;
    public bool canDodge;
    public bool canCrit;
    public bool forceCrit;
    public float armourPenetration;
    public bool isReaction;
    public bool ownImpact;
    public Random? rng;
    public Action<DamageResult>? onApplied;
}