using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The one shared animation setup every hero uses: the Animator Controller and, per animation,
/// its generic 1-second clip, default FPS and the events it can fire.
/// The clips hold no sprites: they animate HeroSpriteAnimator.animationId and .progress (0 to 1).
/// Each hero brings its own frames, FPS and event frames; its playback speed is set through the
/// controller's "Speed_&lt;Animation&gt;" float parameters.
/// </summary>
[CreateAssetMenu(fileName = "HeroAnimationLibrary", menuName = "Heroes/Animation Library")]
public class HeroAnimationLibrary : ScriptableObject
{
    public RuntimeAnimatorController controller;
    public List<Entry> animations = new List<Entry>();

    [Serializable]
    public class Entry
    {
        public HeroAnimation animation;
        [Tooltip("Generic 1 s clip: animationId (constant) and progress (0 to 1).")]
        public AnimationClip clip;
        [Min(0.1f)] public float defaultFps = 10f;
        [Tooltip("Heroes may leave it empty (they show Idle or skip the pose instead).")]
        public bool optional;
        [Tooltip("Events this animation sends (method names called on the sprite's GameObject), " +
                 "with where they fall by default (0 = start, 1 = end) for a new hero.")]
        public List<EventInfo> events = new List<EventInfo>();
        [TextArea(1, 4)]
        [Tooltip("What the art for this animation should show. Shown in the Hero Creator.")]
        public string notes;
    }

    [Serializable]
    public class EventInfo
    {
        public string name;
        [Range(0f, 1f)] public float defaultPosition;
        [Tooltip("What happens when it fires. Shown in the Hero Creator.")]
        public string description;
    }

    public Entry Get(HeroAnimation animation)
    {
        foreach (var e in animations)
            if (e != null && e.animation == animation) return e;
        return null;
    }
}
