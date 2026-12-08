using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Lets a hero act in a battle: dash in and swing (melee), or fire the beam (ranged).
/// The battle resolves the damage up front; this component calls onHit at the moment the
/// attack connects (the "Strike" event of the melee swing, or the beam's impact).
/// </summary>
public enum FormationRow { Front, Back }

[RequireComponent(typeof(Hero), typeof(HeroHealth))]
public class HeroCombatant : MonoBehaviour
{
    [Header("Formation")]
    [Tooltip("Front or back row (skills like 'leap onto a back-row enemy' use it).")]
    [SerializeField] FormationRow row = FormationRow.Front;
    [Header("Animator")]
    [SerializeField] string meleeTrigger = "Attack";
    [SerializeField] string meleeState = "Attack";
    [SerializeField] string rangedTrigger = "RangedAttack";
    [SerializeField] string rangedState = "RangedAttack";
    [Tooltip("Animation event of the melee swing on which the hit lands.")]
    [SerializeField] string strikeEvent = "Strike";

    [Header("Melee movement")]
    [Tooltip("How far from the target the hero stops to swing (world units).")]
    [SerializeField] float meleeDistance = 2f;
    [SerializeField] float dashTime = 0.22f;
    [Tooltip("How far the attacker's name/health bar moves up while it stands next to its target, so the two don't overlap.")]
    [SerializeField] float meleeHudLift = 0.6f;

    public Hero Hero { get; private set; }
    public HeroHealth Health { get; private set; }
    public FormationRow Row { get => row; set => row = value; }
    /// <summary>Spot on the 4x4 formation grid (x = column, 0 = front line; y = lane). (-1,-1) = not on a grid.</summary>
    public Vector2Int GridCell { get; set; } = new Vector2Int(-1, -1);
    public bool OnGrid => GridCell.x >= 0;
    /// <summary>Spawned by a skill (e.g. Hamsa): takes no turns and doesn't count for winning.</summary>
    public bool IsSummon { get; set; }
    /// <summary>The hero that summoned this unit (null for heroes).</summary>
    public HeroCombatant SummonOwner { get; set; }
    /// <summary>Training dummy: takes its turns but never attacks or uses skills (FightTest).</summary>
    public bool IsDummy { get; set; }
    /// <summary>The last hero that damaged this one (who gets credit for a kill).</summary>
    public HeroCombatant LastAttacker { get; set; }
    /// <summary>Buffs / debuffs on this hero (null if the prefab has no HeroStatusEffects).</summary>
    public HeroStatusEffects Effects { get; private set; }
    /// <summary>Equipped skills (null if the prefab has no HeroSkills).</summary>
    public HeroSkills Skills { get; private set; }
    public Transform Visual => Hero != null && Hero.Visual != null ? Hero.Visual : transform;

    Animator animator;
    SpriteRenderer spriteRenderer;
    HeroSpriteAnimator spriteAnimator;
    RangedBeamAttack beam;
    HeroHUD hud;
    Action pendingHit;
    Vector3 home;
    bool homeSet;
    /// <summary>Where the hero stands between attacks (its spot in the formation).</summary>
    public Vector3 HomePosition => homeSet ? home : transform.position;
    bool homeFacesLeft;
    int homeSortingOrder;
    float hudHomeY;

    void Awake()
    {
        Hero = GetComponent<Hero>();
        Health = GetComponent<HeroHealth>();
        Effects = GetComponent<HeroStatusEffects>();
        Skills = GetComponent<HeroSkills>();
        animator = GetComponentInChildren<Animator>();
        spriteRenderer = Visual.GetComponent<SpriteRenderer>();
        spriteAnimator = GetComponentInChildren<HeroSpriteAnimator>();
        beam = GetComponentInChildren<RangedBeamAttack>();
        hud = GetComponentInChildren<HeroHUD>(true);
        if (hud != null) hudHomeY = hud.transform.localPosition.y;

        home = transform.position; homeSet = true;
        homeFacesLeft = spriteRenderer != null && spriteRenderer.flipX;
        homeSortingOrder = spriteRenderer != null ? spriteRenderer.sortingOrder : 0;
        if (spriteAnimator != null) spriteAnimator.EventFired += OnAnimationEvent;
        if (GetComponent<HeroStatusVfx>() == null) gameObject.AddComponent<HeroStatusVfx>();   // stun stars, shield bubble, heal glow
    }

    void OnDestroy()
    {
        if (spriteAnimator != null) spriteAnimator.EventFired -= OnAnimationEvent;
    }

    void OnAnimationEvent(string eventName)
    {
        if (eventName == strikeEvent) LandHit();
    }

    void LandHit()
    {
        var hit = pendingHit;
        pendingHit = null;
        hit?.Invoke();
    }

    /// <summary>Remembers the current spot, facing and draw order as 'home' (used by spawned summons).</summary>
    public void RecordHome()
    {
        home = transform.position; homeSet = true;
        homeFacesLeft = spriteRenderer != null && spriteRenderer.flipX;
        homeSortingOrder = spriteRenderer != null ? spriteRenderer.sortingOrder : 0;
    }

    /// <summary>The next ranged shots use this beam color and size (1 = normal) until ResetBeamLook.</summary>
    public void SetBeamLook(Color color, float size) { if (beam != null) beam.SetLook(color, size); }
    public void ResetBeamLook() { if (beam != null) beam.ResetLook(); }

    /// <summary>The next beam also splits off to these heroes (null = a single beam again).</summary>
    public void SetBeamSplit(IEnumerable<HeroCombatant> extraTargets)
    {
        if (beam == null) return;
        beam.ExtraTargets = extraTargets?.Where(t => t != null && t != this).Select(t => t.Visual).ToList();
    }

    /// <summary>Back to the start spot, full health, idle, fresh stats from the definition.</summary>
    public void ResetForBattle()
    {
        StopAllCoroutines();
        pendingHit = null;
        if (beam != null) { beam.OverrideImpact = null; beam.ResetLook(); beam.ExtraTargets = null; }
        LastAttacker = null;

        transform.position = home;
        if (Effects != null) Effects.Clear();
        Hero.ApplyDefinition();          // picks up stat changes made in the Hero Creator
        Health.ResetHealth();
        if (Skills != null) Skills.ResetForBattle();

        if (animator != null)
        {
            animator.Rebind();
            animator.Update(0f);
        }
        if (spriteRenderer != null) { spriteRenderer.flipX = homeFacesLeft; spriteRenderer.sortingOrder = homeSortingOrder; }
        if (spriteAnimator != null) spriteAnimator.Refresh();
        SetHudLifted(false);
        if (hud != null) hud.ResetView();
    }

    /// <summary>Pops a line of text above the hero's name (e.g. the skill it is using).</summary>
    public void ShowCallout(string text, Color color)
    {
        if (hud != null) hud.ShowCallout(text, color);
    }

    public void Face(Transform target)
    {
        if (spriteRenderer != null && target != null)
            spriteRenderer.flipX = target.position.x < transform.position.x;
    }

    /// <summary>Plays one attack on the target; onHit runs once, when it connects.</summary>
    /// <param name="onArrive">Optional: runs when the attack starts (after the dash for melee), e.g. to show the skill name.</param>
    /// <param name="projectile">Optional, ranged only: shoots this instead of the beam (from, to, arrive), e.g. an arrow.</param>
    public IEnumerator Attack(HeroCombatant target, bool ranged, Action onHit, Action onArrive = null,
                              Action<Vector3, Vector3, Action> projectile = null)
    {
        pendingHit = onHit;
        Face(target.transform);
        if (ranged && beam != null)
        {
            beam.target = target.Visual;
            beam.OverrideImpact = LandHit;
            beam.ProjectileOverride = projectile;
            onArrive?.Invoke();
            animator.SetTrigger(rangedTrigger);
            yield return WaitForState(rangedState);
            // a projectile may still be in the air when the animation ends: let it land (briefly)
            for (float t = 0f; projectile != null && pendingHit != null && t < 1f; t += Time.deltaTime) yield return null;
            beam.OverrideImpact = null;
            beam.ProjectileOverride = null;
        }
        else
        {
            Vector3 start = transform.position;
            float dir = Mathf.Sign(target.transform.position.x - start.x);
            // stand beside the target on its row (formations put heroes at different depths)
            Vector3 spot = new Vector3(target.transform.position.x - dir * meleeDistance, target.transform.position.y, start.z);

            // a melee attacker dashes past allies: draw it over everyone while it is away from home.
            // (ranged attackers stay in place and keep their depth order, so heroes in front still cover them)
            if (spriteRenderer != null) spriteRenderer.sortingOrder = homeSortingOrder + AttackSortingBoost;

            SetHudLifted(true);               // stack our HUD above the target's while we stand next to it
            yield return Move(start, spot);
            onArrive?.Invoke();
            BattleSfx.Play(BattleFxLibrary.Instance != null ? BattleFxLibrary.Instance.meleeSwing : null, 0.8f);
            animator.SetTrigger(meleeTrigger);
            yield return WaitForState(meleeState);
            LandHit();                        // in case the swing had no Strike event
            yield return Move(spot, start);
            SetHudLifted(false);
        }

        LandHit();                            // never leave a hit unapplied (e.g. interrupted beam)
        // back to facing the other team (a charmed or confused hero turned to hit an ally)
        if (spriteRenderer != null) { spriteRenderer.sortingOrder = homeSortingOrder; spriteRenderer.flipX = homeFacesLeft; }
    }

    void SetHudLifted(bool lifted)
    {
        if (hud == null) return;
        var p = hud.transform.localPosition;
        p.y = hudHomeY + (lifted ? meleeHudLift : 0f);
        hud.transform.localPosition = p;
    }

    const int AttackSortingBoost = 10;

    IEnumerator Move(Vector3 from, Vector3 to)
    {
        for (float t = 0f; t < dashTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / dashTime);
            transform.position = Vector3.Lerp(from, to, k);
            yield return null;
        }
        transform.position = to;
    }

    IEnumerator WaitForState(string state)
    {
        // wait for the state to start (the trigger is consumed next update), then to finish
        for (float t = 0f; t < 0.5f && !InState(state); t += Time.deltaTime) yield return null;
        for (float t = 0f; t < 6f && InState(state); t += Time.deltaTime) yield return null;
    }

    bool InState(string state) =>
        animator.GetCurrentAnimatorStateInfo(0).IsName(state) ||
        (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(state));
}
