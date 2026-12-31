using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays a hero's own animations on the shared Animator Controller.
/// The shared clips write (animationId, progress 0..1); this component picks the hero's frame for that
/// point, sets each state's playback speed from the hero's FPS and holds, and fires the hero's events
/// (e.g. "Fire") on the frames the hero chose, with SendMessage on this GameObject.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class HeroSpriteAnimator : MonoBehaviour
{
    [Tooltip("Written by the shared clips (HeroAnimation value). Don't edit by hand.")]
    public float animationId;
    [Tooltip("Written by the shared clips (0 = start, 1 = end). Don't edit by hand.")]
    public float progress;

    [Tooltip("Optional: use these animations instead of the parent Hero's definition.")]
    [SerializeField] HeroDefinition definitionOverride;

    /// <summary>Raised whenever a hero animation event fires (after SendMessage).</summary>
    public event Action<string> EventFired;

    SpriteRenderer spriteRenderer;
    Animator animator;
    Hero hero;

    bool speedsDirty = true;
    HashSet<string> speedParameters;
    int lastAnimation = -1, lastFiredFrame = -1;
    float lastProgress;

    public static string SpeedParameter(HeroAnimation animation) => "Speed_" + animation;

    public HeroDefinition Definition
    {
        get
        {
            if (definitionOverride != null) return definitionOverride;
            if (hero == null) hero = GetComponentInParent<Hero>();
            return hero != null ? hero.Definition : null;
        }
    }

    public HeroAnimation CurrentAnimation => (HeroAnimation)Mathf.RoundToInt(animationId);

    /// <summary>Index of the frame showing now, or -1.</summary>
    public int CurrentFrame
    {
        get
        {
            var data = Definition != null ? Definition.GetAnimation(CurrentAnimation) : null;
            return data != null ? data.FrameAtProgress(progress) : -1;
        }
    }

    void OnEnable()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        hero = GetComponentInParent<Hero>();
        lastAnimation = -1;
        Refresh();
    }

    /// <summary>Plays this hero's animations (for a copy outside the hero, e.g. a clone).</summary>
    public void UseDefinition(HeroDefinition definition) { definitionOverride = definition; speedsDirty = true; Refresh(); }

    /// <summary>Call after the definition changed: re-applies speeds and the current sprite.</summary>
    public void Refresh()
    {
        speedsDirty = true;
        UpdateSprite(out _, out _);
    }

    void LateUpdate()
    {
        if (Application.isPlaying) ApplySpeeds();
        if (UpdateSprite(out var data, out int frame) && Application.isPlaying)
            FireEvents(data, frame);
    }

    bool UpdateSprite(out HeroAnimationFrames data, out int frame)
    {
        frame = -1;
        data = null;
        var def = Definition;
        if (def == null) return false;

        data = def.GetAnimation(CurrentAnimation);
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (data == null || !data.HasFrames)
        {
            // a pose this hero has no art for (older heroes: Run, Stunned, Victory...): keep breathing in Idle
            data = null;
            var idle = def.GetAnimation(HeroAnimation.Idle);
            if (idle == null || !idle.HasFrames || idle.Duration <= 0f) return false;
            float t = (Application.isPlaying ? Time.time : 0f) / idle.Duration;
            var idleSprite = idle.frames[idle.FrameAtProgress(t - Mathf.Floor(t))].sprite;
            if (idleSprite != null && spriteRenderer.sprite != idleSprite) spriteRenderer.sprite = idleSprite;
            return false;
        }

        frame = data.loopFrom > 0 && Application.isPlaying && TryStateTime(out float normalized)
            ? data.FrameAtLoopTime(normalized)      // e.g. Victory: the intro once, then loop its last frames
            : data.FrameAtProgress(progress);
        var sprite = data.frames[frame].sprite;
        // missing art: keep the last sprite rather than flashing empty
        if (sprite != null && spriteRenderer.sprite != sprite) spriteRenderer.sprite = sprite;
        return true;
    }

    /// <summary>Normalized time of the current Animator state (keeps counting past 1 while a state loops).</summary>
    bool TryStateTime(out float normalized)
    {
        normalized = 0f;
        if (animator == null) animator = GetComponent<Animator>();
        // a disabled Animator (FightTest preview drives progress itself) keeps a frozen clock: use progress instead
        if (animator == null || !animator.enabled || !animator.isInitialized || animator.IsInTransition(0)) return false;
        normalized = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
        return true;
    }

    void FireEvents(HeroAnimationFrames data, int frame)
    {
        int anim = (int)data.animation;
        // a new state, or the same one restarting / looping, starts a fresh cycle
        if (anim != lastAnimation || progress < lastProgress - 0.0001f) lastFiredFrame = -1;
        lastAnimation = anim;
        lastProgress = progress;
        if (frame <= lastFiredFrame) return;

        int last = data.frames.Count - 1;
        foreach (var e in data.events)
        {
            if (e == null || string.IsNullOrEmpty(e.name)) continue;
            int f = Mathf.Clamp(e.frame, 0, last);
            if (f > lastFiredFrame && f <= frame)
            {
                SendMessage(e.name, SendMessageOptions.DontRequireReceiver);
                EventFired?.Invoke(e.name);
            }
        }
        lastFiredFrame = frame;
    }

    /// <summary>Each shared clip lasts 1 s, so its state speed is 1 / this hero's duration.</summary>
    void ApplySpeeds()
    {
        if (!speedsDirty) return;
        if (animator == null) animator = GetComponent<Animator>();
        var def = Definition;
        if (def == null || animator == null || !animator.isInitialized || animator.runtimeAnimatorController == null) return;

        if (speedParameters == null)
        {
            speedParameters = new HashSet<string>();
            foreach (var p in animator.parameters)
                if (p.type == AnimatorControllerParameterType.Float) speedParameters.Add(p.name);
        }

        foreach (var a in def.animations)
        {
            if (a == null) continue;
            string param = SpeedParameter(a.animation);
            if (!speedParameters.Contains(param)) continue;
            float duration = a.Duration;
            animator.SetFloat(param, duration > 0.0001f ? 1f / duration : 1f);
        }
        speedsDirty = false;
    }
}
