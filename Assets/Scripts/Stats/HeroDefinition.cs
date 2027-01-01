using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everything that makes one hero different from another: name, health, stats and its animations
/// (any number of frames, its own FPS, per-frame holds and the frames its events fire on).
/// All heroes share one prefab and one Animator Controller.
/// Create and edit these with Tools > Heroes > Hero Creator.
/// </summary>
[CreateAssetMenu(fileName = "NewHero", menuName = "Heroes/Hero Definition")]
public class HeroDefinition : ScriptableObject
{
    [Header("Identity")]
    public string displayName = "Hero";

    [Tooltip("What it does in a team: the icon on its card, and how Auto builds a lineup.")]
    public HeroRole role = HeroRole.Attacker;
    [Tooltip("Not playable now: out of the roster, summons, shops and bot teams (a seasonal hero for later). Players keep the ones they own, hidden. " +
             "Tools > Levels > Refresh Game Catalog after changing it.")]
    public bool seasonal;
    [Tooltip("Placeholder art: menus use this hero's pictures until this one has its own.")]
    public HeroDefinition artFrom;

    [Header("Stats")]
    [Min(1)] public int maxHealth = 100;
    public HeroStats baseStats = new HeroStats(10, 5, 10, 5, 10, 5);

    [Header("Skills")]
    [Tooltip("Default skills: 1 unique + 2 equip slots. A Hero in the scene can override them (HeroSkills component).")]
    public SkillLoadout skills = new SkillLoadout();

    [Header("Attack")]
    [Tooltip("How the normal attack is made. Battle Default = the battle's attack mode decides (melee / beam / alternate).")]
    public HeroAttackStyle attackStyle = HeroAttackStyle.BattleDefault;
    [Tooltip("What its ranged attack shoots: the magic beam (magical damage) or arrows (physical damage, like a melee swing).")]
    public RangedShot rangedShot = RangedShot.Beam;
    [Tooltip("Its melee attack deals magical damage from Intelligence.")]
    public bool magicalMelee;
    [Tooltip("Looks only: its ranged attack throws this picture (drawn pointing right) at the target, and it flies back to the hand " +
             "(Zeus's bolt). Its RangedAttack art shows the hand empty while it is away. Empty = the beam or arrow.")]
    public Sprite thrownWeapon;

    /// <summary>Its attacks use Intelligence (magical) rather than Attack (physical).</summary>
    public bool Magical => attackStyle == HeroAttackStyle.RangedOnly ? rangedShot == RangedShot.Beam : magicalMelee;

    [Header("Animations")]
    public List<HeroAnimationFrames> animations = new List<HeroAnimationFrames>();

    [Header("Presentation")]
    [Min(0.01f)] public float visualScale = 2f;
    [Tooltip("Sideways shift of the overhead HUD when facing right, for art not centered on its pivot.")]
    public float hudOffsetX = 0f;
    [Tooltip("Where the ranged beam starts, in the sprite's local space (facing right).")]
    public Vector2 firePoint = new Vector2(0.6f, 0.74f);
    [Tooltip("Scenic backdrop behind the hero's face in avatars (profile, HUD, hero tiles). Set by Tools > UI > Assign Avatar Backdrops.")]
    public Sprite avatarBackground;

    public HeroAnimationFrames GetAnimation(HeroAnimation animation)
    {
        for (int i = 0; i < animations.Count; i++)
            if (animations[i] != null && animations[i].animation == animation) return animations[i];
        return null;
    }

    /// <summary>True when the hero has art for this animation (the new poses are optional).</summary>
    public bool Has(HeroAnimation animation)
    {
        var a = GetAnimation(animation);
        return a != null && a.HasFrames;
    }

    /// <summary>First idle sprite (or any sprite) for thumbnails and edit-mode display.</summary>
    [Tooltip("Pixel rect of the face inside the preview (idle) sprite's texture, for portraits. " +
             "Filled by Tools > Heroes > Generate Face Portraits; zero = use the whole preview sprite.")]
    public Rect faceRect;
    [Tooltip("The face as a fraction of the preview (idle) sprite's rect (0-1, from its bottom left). Pixel rects break " +
             "when a sheet imports at another size (the Android 2048 cap); this doesn't. Written with faceRect by the tool.")]
    public Rect faceUv;

    [System.NonSerialized] Sprite faceSprite;
    [System.NonSerialized] Rect faceSpriteRect;

    /// <summary>Head-and-shoulders crop of the preview sprite (falls back to the whole sprite).</summary>
    public Sprite FaceSprite
    {
        get
        {
            var preview = PreviewSprite;
            if (preview == null || faceUv.width <= 0f || faceUv.height <= 0f) return preview;
            var r = FaceIn(preview.rect);
            if (faceSprite == null || faceSpriteRect != r)
            {
                faceSprite = Sprite.Create(preview.texture, r, new Vector2(0.5f, 0.5f), preview.pixelsPerUnit);
                faceSprite.name = name + "_Face";
                faceSpriteRect = r;
            }
            return faceSprite;
        }
    }

    /// <summary>The face inside a sprite rect of this hero's first Idle frame (the battle sprite or the sharp portrait),
    /// kept inside it.</summary>
    public Rect FaceIn(Rect sprite)
    {
        var r = new Rect(sprite.x + faceUv.x * sprite.width, sprite.y + faceUv.y * sprite.height, faceUv.width * sprite.width, faceUv.height * sprite.height);
        r.width = Mathf.Min(r.width, sprite.width);
        r.height = Mathf.Min(r.height, sprite.height);
        r.x = Mathf.Clamp(r.x, sprite.x, sprite.xMax - r.width);
        r.y = Mathf.Clamp(r.y, sprite.y, sprite.yMax - r.height);
        return r;
    }

    public Sprite PreviewSprite
    {
        get
        {
            var idle = GetAnimation(HeroAnimation.Idle);
            if (idle != null) foreach (var f in idle.frames) if (f.sprite != null) return f.sprite;
            foreach (var a in animations) if (a != null) foreach (var f in a.frames) if (f.sprite != null) return f.sprite;
            return null;
        }
    }
}

/// <summary>One frame of a hero animation: a sprite and how many ticks (1 / FPS) it stays on screen.</summary>
[Serializable]
public struct HeroFrame
{
    public Sprite sprite;
    [Min(1)] public int hold;

    public HeroFrame(Sprite sprite, int hold = 1)
    {
        this.sprite = sprite;
        this.hold = Mathf.Max(1, hold);
    }
}

/// <summary>A named event (e.g. "Fire") and the frame it fires on. Sent with SendMessage to the sprite's GameObject.</summary>
[Serializable]
public class HeroAnimationEvent
{
    public string name;
    [Min(0)] public int frame;
}

/// <summary>A hero's version of one animation.</summary>
[Serializable]
public class HeroAnimationFrames
{
    public HeroAnimation animation;
    [Min(0.1f)] public float fps = 10f;
    public List<HeroFrame> frames = new List<HeroFrame>();
    public List<HeroAnimationEvent> events = new List<HeroAnimationEvent>();
    [Tooltip("Looping animations only: after the first pass, loop from this frame (0 = loop everything). " +
             "E.g. Victory: frames before it are the intro.")]
    [Min(0)] public int loopFrom;

    public bool HasFrames => frames != null && frames.Count > 0;

    /// <summary>Frame index for a looping animation after 'cycles' passes (normalized time, may be past 1).</summary>
    public int FrameAtLoopTime(float normalizedTime)
    {
        int ticks = TotalTicks;
        if (ticks == 0) return -1;
        int tick = Mathf.FloorToInt(normalizedTime * ticks);
        if (tick < ticks) return FrameAtTick(Mathf.Max(0, tick));
        int from = Mathf.Clamp(loopFrom, 0, frames.Count - 1);
        int startTick = 0;
        for (int i = 0; i < from; i++) startTick += Mathf.Max(1, frames[i].hold);
        int loopTicks = ticks - startTick;
        return FrameAtTick(startTick + (tick - ticks) % Mathf.Max(1, loopTicks));
    }

    /// <summary>Length in ticks: the sum of every frame's hold.</summary>
    public int TotalTicks
    {
        get
        {
            int t = 0;
            for (int i = 0; i < frames.Count; i++) t += Mathf.Max(1, frames[i].hold);
            return t;
        }
    }

    /// <summary>Length in seconds.</summary>
    public float Duration => fps > 0f ? TotalTicks / fps : 0f;

    /// <summary>Frame index shown at a tick (0-based).</summary>
    public int FrameAtTick(int tick)
    {
        for (int i = 0; i < frames.Count; i++)
        {
            tick -= Mathf.Max(1, frames[i].hold);
            if (tick < 0) return i;
        }
        return frames.Count - 1;
    }

    /// <summary>Frame index at a point of the animation (0 = start, 1 = end). -1 when there are no frames.</summary>
    public int FrameAtProgress(float progress)
    {
        int ticks = TotalTicks;
        if (ticks == 0) return -1;
        int tick = Mathf.Clamp(Mathf.FloorToInt(progress * ticks), 0, ticks - 1);
        return FrameAtTick(tick);
    }

    /// <summary>Time (seconds) at which a frame starts.</summary>
    public float FrameStartTime(int frame)
    {
        int tick = 0;
        for (int i = 0; i < frame && i < frames.Count; i++) tick += Mathf.Max(1, frames[i].hold);
        return fps > 0f ? tick / fps : 0f;
    }
}

/// <summary>A hero's job in the team ("Launch 40 Roles").</summary>
public enum HeroRole { Attacker, Tank, Healer, Support }

/// <summary>How a hero makes its normal attack.</summary>
public enum HeroAttackStyle
{
    [Tooltip("The battle's attack mode decides.")] BattleDefault,
    [Tooltip("Always from range (e.g. an archer).")] RangedOnly,
    [Tooltip("Always melee.")] MeleeOnly,
}

/// <summary>What a hero's ranged attack shoots.</summary>
public enum RangedShot
{
    [Tooltip("The magic beam (magical damage).")] Beam,
    [Tooltip("An arrow (physical damage).")] Arrow,
}
