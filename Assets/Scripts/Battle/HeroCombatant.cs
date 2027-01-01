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
    [Tooltip("Dash time for heroes with a Run animation: a little longer, so the run cycle reads.")]
    [SerializeField] float runDashTime = 0.34f;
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
    HeroDefinition kit;
    /// <summary>Whose attack style it fights with: its own hero's, or the stand-in's of a recorded server beast.</summary>
    public HeroDefinition Kit { get => kit != null ? kit : Hero != null ? Hero.Definition : null; set => kit = value; }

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
        Health.Damaged += OnDamaged;
        visualHome = Visual.localPosition;
        if (GetComponent<HeroStatusVfx>() == null) gameObject.AddComponent<HeroStatusVfx>();   // stun stars, shield bubble, heal glow
    }

    void OnDestroy()
    {
        if (spriteAnimator != null) spriteAnimator.EventFired -= OnAnimationEvent;
        if (Health != null) Health.Damaged -= OnDamaged;
    }

    // ---------------- dodge: a quick hop back, made in code so every hero has one ----------------

    [Header("Dodge")]
    [Tooltip("How far the hero hops back when an attack misses (world units).")]
    [SerializeField] float dodgeDistance = 0.55f;
    [SerializeField] float dodgeHeight = 0.18f;
    [SerializeField] float dodgeTime = 0.42f;
    Coroutine dodgeHop;
    Vector3 visualHome;

    void OnDamaged(DamageResult result)
    {
        if (!result.dodged || Health.IsDead || Visual == transform) return;
        if (dodgeHop != null) StopCoroutine(dodgeHop);
        dodgeHop = StartCoroutine(DodgeHop());
    }

    IEnumerator DodgeHop()
    {
        var visual = Visual;
        // away from the enemy: the art faces right, so a hero facing right hops left
        float back = spriteRenderer != null && spriteRenderer.flipX ? 1f : -1f;
        for (float t = 0f; t < dodgeTime; t += Time.deltaTime)
        {
            float k = t / dodgeTime;
            // out fast (first 30%), a short hang, then glide back home
            float x = k < 0.3f ? Mathf.SmoothStep(0f, 1f, k / 0.3f) : 1f - Mathf.SmoothStep(0f, 1f, (k - 0.3f) / 0.7f);
            float y = k < 0.3f ? Mathf.Sin(k / 0.3f * Mathf.PI) * dodgeHeight : 0f;
            visual.localPosition = visualHome + new Vector3(back * dodgeDistance * x, y, 0f);
            yield return null;
        }
        visual.localPosition = visualHome;
        dodgeHop = null;
    }

    void OnAnimationEvent(string eventName)
    {
        if (eventName == strikeEvent) LandHit();
        else if (eventName == CastEvent) castPeaked = true;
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
        dodgeHop = null;
        if (Visual != transform) Visual.localPosition = visualHome;
        pendingHit = null;
        if (beam != null) { beam.OverrideImpact = null; beam.ResetLook(); beam.ExtraTargets = null; }
        LastAttacker = null;

        transform.position = home;
        if (Effects != null) Effects.Clear();
        Hero.ApplyDefinition();          // picks up stat changes made in the Hero Creator
        Health.ResetHealth(Effects != null ? FightRules.StartHp(Effects.Rules, Health.Max) : 0);
        if (Effects != null) Health.AddShield(FightRules.StartShieldPoints(Effects.Rules, Health.Max));   // Kemet's perk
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

    /// <summary>Back on its feet at this HP.</summary>
    public void Revive(int health)
    {
        Health.Revive(health);
        if (hud != null) hud.ResetView();
        // seen: the death animation plays backwards (it gets back up), then it snaps to Idle (user, 2026-12-31)
        if (!BattleVisuals.Quiet && isActiveAndEnabled && spriteAnimator != null && spriteRenderer != null && HasAnim(HeroAnimation.Death))
            StartCoroutine(BattleVisuals.Track(RiseFromDeath()));
        else StandUp();
    }

    void StandUp()
    {
        if (animator != null) { animator.Rebind(); animator.Update(0f); }
        if (spriteAnimator != null) spriteAnimator.Refresh();
    }

    IEnumerator RiseFromDeath()
    {
        var data = Hero.Definition.GetAnimation(HeroAnimation.Death);
        // hold the Animator and the frame copier still while the frames are stepped by hand
        bool animatorOn = animator != null && animator.enabled;
        if (animator != null) animator.enabled = false;
        spriteAnimator.enabled = false;
        float time = Mathf.Clamp(data.Duration * 0.8f, 0.35f, 0.8f);
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            var sprite = data.frames[data.FrameAtProgress(1f - t / time)].sprite;
            if (sprite != null) spriteRenderer.sprite = sprite;
            yield return null;
        }
        spriteAnimator.enabled = true;
        if (animator != null) animator.enabled = animatorOn;
        StandUp();
    }

    /// <summary>A new spot on the field: it slides there, or stands there at once.</summary>
    public void MoveHome(Vector3 position, int sortingOrder, bool atOnce)
    {
        home = position; homeSet = true;
        homeSortingOrder = sortingOrder;
        if (spriteRenderer != null) spriteRenderer.sortingOrder = sortingOrder;
        if (atOnce || !isActiveAndEnabled) transform.position = position;
        else StartCoroutine(SlideHome());
    }

    IEnumerator SlideHome()
    {
        var from = transform.position;
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            transform.position = Vector3.Lerp(from, home, t / 0.25f);
            yield return null;
        }
        transform.position = home;
    }

    /// <summary>After a skipped fight: lying down if it fell, else standing; the hits it took are not acted out.</summary>
    public void ShowEndPose()
    {
        if (animator == null) return;
        animator.Rebind();
        if (Health.IsDead) animator.Play("Death", 0, 1f);
        animator.Update(0f);
        if (spriteAnimator != null) spriteAnimator.Refresh();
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
    /// <summary>Set for one melee strike: dash past the target and strike it from behind (Assassinate). Cleared once used.</summary>
    [NonSerialized] public bool StrikeFromBehind;

    /// <summary>True while this hero's own attack plays (a hit taken now can only flinch once the swing ends).</summary>
    public bool IsAttacking { get; private set; }
    /// <summary>Set when this attacker is countered mid-swing: it flinches right after the swing, before going home.</summary>
    public bool FlinchAfterSwing { get; set; }

    IEnumerator FlinchIfCountered()
    {
        if (!FlinchAfterSwing) yield break;
        FlinchAfterSwing = false;
        if (Health.IsDead || animator == null || !animator.HasState(0, Animator.StringToHash("Hit"))) yield break;
        animator.ResetTrigger("Hit");          // the trigger TakeDamage set would fire late, on the run home
        animator.Play("Hit", 0, 0f);
        yield return WaitForState("Hit");
    }

    public IEnumerator Attack(HeroCombatant target, bool ranged, Action onHit, Action onArrive = null,
                              Action<Vector3, Vector3, Action> projectile = null)
    {
        IsAttacking = true;
        FlinchAfterSwing = false;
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
            yield return FlinchIfCountered();
        }
        else
        {
            Vector3 start = transform.position;
            float dir = Mathf.Sign(target.transform.position.x - start.x);
            bool behind = StrikeFromBehind;
            StrikeFromBehind = false;
            // stand beside the target on its row (formations put heroes at different depths); from behind: on its far side
            Vector3 spot = new Vector3(target.transform.position.x + (behind ? dir * meleeDistance * 0.7f : -dir * meleeDistance),
                                       target.transform.position.y, start.z);

            // a melee attacker dashes past allies: draw it over everyone while it is away from home.
            // (ranged attackers stay in place and keep their depth order, so heroes in front still cover them)
            if (spriteRenderer != null) spriteRenderer.sortingOrder = homeSortingOrder + AttackSortingBoost;

            SetHudLifted(true);               // stack our HUD above the target's while we stand next to it
            yield return Move(start, spot);
            if (behind && spriteRenderer != null) spriteRenderer.flipX = !spriteRenderer.flipX;   // turn round to face the target's back
            onArrive?.Invoke();
            BattleSfx.Play(BattleFxLibrary.Instance != null ? BattleFxLibrary.Instance.meleeSwing : null, 0.8f);
            animator.SetTrigger(meleeTrigger);
            yield return WaitForState(meleeState);
            LandHit();                        // in case the swing had no Strike event
            yield return FlinchIfCountered();   // countered: take the hit where it landed, then go home
            // run back facing home (a hero with a run cycle turns around; others step back as before;
            // from behind it already faces home)
            bool turn = !behind && HasAnim(HeroAnimation.Run) && spriteRenderer != null;
            if (turn) spriteRenderer.flipX = !spriteRenderer.flipX;
            yield return Move(spot, start);
            if (turn) spriteRenderer.flipX = !spriteRenderer.flipX;
            SetHudLifted(false);
        }

        LandHit();                            // never leave a hit unapplied (e.g. interrupted beam)
        IsAttacking = false;
        FlinchAfterSwing = false;
        // back to facing the other team (a charmed or confused hero turned to hit an ally)
        if (spriteRenderer != null) { spriteRenderer.sortingOrder = homeSortingOrder; spriteRenderer.flipX = homeFacesLeft; }
    }

    /// <summary>Intercept: dashes to stand just in front of <paramref name="ally"/> (on the attacker's side) and faces the attacker.</summary>
    public IEnumerator StepInFront(HeroCombatant ally, HeroCombatant attacker)
    {
        float dir = Mathf.Sign(attacker.transform.position.x - ally.transform.position.x);
        var spot = new Vector3(ally.transform.position.x + dir * meleeDistance * 0.5f, ally.transform.position.y - 0.05f, transform.position.z);
        if (spriteRenderer != null) spriteRenderer.sortingOrder = homeSortingOrder + AttackSortingBoost - 1;   // over the ally, under the attacker
        SetHudLifted(true);
        if (spriteRenderer != null) spriteRenderer.flipX = spot.x < transform.position.x;
        yield return Move(transform.position, spot);
        Face(attacker.transform);
    }

    /// <summary>After an intercept: back to its own spot, facing the other team again.</summary>
    public IEnumerator StepBack()
    {
        if (spriteRenderer != null) spriteRenderer.flipX = HomePosition.x < transform.position.x;
        yield return Move(transform.position, HomePosition);
        SetHudLifted(false);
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
        bool run = HasAnim(HeroAnimation.Run);
        float time = run ? runDashTime : dashTime;
        if (run) animator.SetBool(RunningBool, true);
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            // a running hero moves at a steady pace (easing would make the legs slide); a dash eases in and out
            float k = run ? Mathf.Lerp(t / time, Mathf.SmoothStep(0f, 1f, t / time), 0.35f) : Mathf.SmoothStep(0f, 1f, t / time);
            transform.position = Vector3.Lerp(from, to, k);
            yield return null;
        }
        transform.position = to;
        if (run) animator.SetBool(RunningBool, false);
    }

    // ---------------- optional poses (heroes without the art skip them) ----------------

    const string RunningBool = "Running", StunnedBool = "Stunned", CastTrigger = "Cast", VictoryTrigger = "Victory";
    const string CastEvent = "Cast";

    bool HasAnim(HeroAnimation a) => Hero != null && Hero.Definition != null && Hero.Definition.Has(a);

    bool castPeaked;

    /// <summary>Plays the Cast pose (skills that aren't attacks) and waits for its peak, where the spell should go off.</summary>
    public IEnumerator CastPose()
    {
        if (animator == null || Health.IsDead || !HasAnim(HeroAnimation.Cast)) yield break;
        // cast from a standing pose: let a flinch finish (a trigger set mid-flinch would play later, out of place)
        for (float t = 0f; t < 0.5f && !InState("Idle"); t += Time.deltaTime) yield return null;
        if (!InState("Idle")) yield break;
        castPeaked = false;
        animator.SetTrigger(CastTrigger);
        for (float t = 0f; t < 1.2f && !castPeaked; t += Time.deltaTime) yield return null;
    }

    /// <summary>The team won: cheer (loops until the next battle resets the hero).</summary>
    public void Celebrate()
    {
        if (animator == null || Health.IsDead || !HasAnim(HeroAnimation.Victory)) return;
        animator.SetBool(StunnedBool, false);
        animator.SetTrigger(VictoryTrigger);
    }

    /// <summary>Dazed while a stun (or another turn-blocking effect) holds the hero.</summary>
    public void SetStunned(bool stunned)
    {
        if (animator == null || !HasAnim(HeroAnimation.Stunned)) return;
        animator.SetBool(StunnedBool, stunned && !Health.IsDead);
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
