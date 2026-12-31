using System.Collections;
using UnityEngine;

/// <summary>
/// Sun Wukong's Seventy-Two Transformations (user, 2026-12-31): a copy of the caster pops up beside a target in a puff,
/// swings once with the caster's own Attack animation (the hit lands at <see cref="HitAt"/>) and vanishes in a puff.
/// The copy is the caster's Visual (sprite + animator + sprite animator) without the beam script; its animation events
/// go nowhere (sent without a receiver).
/// </summary>
public class ClonePop : MonoBehaviour
{
    /// <summary>When the swing lands (the battle applies the damage then).</summary>
    public const float HitAt = 0.4f;
    const float Stay = 0.8f;   // then it vanishes

    public static void Play(HeroCombatant caster, HeroCombatant target, SkillVfx vfx)
    {
        if (BattleVisuals.Quiet || caster == null || target == null || caster.Visual == null) return;
        var src = caster.Visual.GetComponent<SpriteRenderer>();
        var tBody = target.Visual != null ? target.Visual.GetComponent<SpriteRenderer>() : null;
        if (src == null) return;

        // beside the target, on the caster's side of it, facing it
        float dir = Mathf.Sign(target.transform.position.x - caster.transform.position.x);
        var tb = SkillVfxPlayer.BoundsOf(target);
        var spot = new Vector3(target.transform.position.x - dir * tb.size.x * 0.75f, target.transform.position.y, 0f);
        var clone = Instantiate(caster.Visual.gameObject, spot + (caster.Visual.transform.position - caster.transform.position), Quaternion.identity);
        clone.name = caster.name + "_Clone";
        clone.transform.localScale = caster.Visual.transform.lossyScale;
        var beam = clone.GetComponent<RangedBeamAttack>();
        if (beam != null) Destroy(beam);
        var body = clone.GetComponent<SpriteRenderer>();
        body.flipX = dir < 0f;
        body.sortingLayerID = tBody != null ? tBody.sortingLayerID : src.sortingLayerID;
        body.sortingOrder = (tBody != null ? tBody.sortingOrder : src.sortingOrder) + 1;   // in front of its target
        var anim = clone.GetComponent<HeroSpriteAnimator>();
        if (anim != null) anim.UseDefinition(caster.Hero.Definition);

        clone.AddComponent<ClonePop>().StartCoroutine(BattleVisuals.Track(clone.GetComponent<ClonePop>().Run(vfx, body)));
        BattleVisuals.BusyFor(Stay + 0.1f);
    }

    IEnumerator Run(SkillVfx vfx, SpriteRenderer body)
    {
        Puff(vfx, body);
        BattleSfx.Play(BattleFxLibrary.Instance != null ? BattleFxLibrary.Instance.meleeSwing : null, 0.8f);
        var animator = GetComponent<Animator>();
        if (animator != null) animator.SetTrigger("Attack");
        yield return new WaitForSeconds(Stay);
        Puff(vfx, body);
        Destroy(gameObject);
    }

    static void Puff(SkillVfx vfx, SpriteRenderer body)
    {
        if (vfx == null || vfx.impactPrefab == null) return;
        var b = body.bounds;
        var go = BattleFx.Spawn(vfx.impactPrefab, b.center, b.size.y * vfx.impactPrefabSize * 0.5f, body.sortingOrder + 1);
        BattleFx.EndLoopsAfter(go, 0.6f);
    }
}
