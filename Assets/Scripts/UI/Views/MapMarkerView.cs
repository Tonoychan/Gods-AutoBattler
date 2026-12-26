using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The player on the campaign map: their avatar hero standing on the current level playing its idle loop, with a
/// bobbing "Me" bubble overhead. <see cref="WalkFrom"/> makes it walk along the road from the level just cleared.
/// </summary>
public class MapMarkerView : MonoBehaviour
{
    [Tooltip("The hero figure; its pivot follows each frame's feet.")]
    public Image hero;
    [Tooltip("The \"Me\" bubble over the hero's head.")]
    public RectTransform me;
    [Tooltip("How tall the figure stands on the map (canvas units).")]
    public float height = 170f;
    [Tooltip("Walking speed along the road (canvas units per second).")]
    public float walkSpeed = 260f;
    // older prefabs
    public RectTransform ping, pin;
    public AvatarIconView avatar;

    HeroDefinition h;
    Sprite[] idle, walk;
    float idleScale, walkScale, idleTime, walkTime;
    HeroAnimationFrames idleAnim, walkAnim;
    int shown = -1;
    bool walking, pacing;   // pacing: the walk cycle on the spot (Pace), where something else moves the figure
    Sprite[] current;

    // the walk: anchor positions on the map, and the time it takes
    Vector2 from, to;
    float walkDuration, walked;
    Action arrived;

    public void Show(HeroDefinition hero)
    {
        HeroMenuArt.Release(idle);
        h = hero;
        idle = hero != null ? HeroMenuArt.Idle(hero) : null;
        this.hero.gameObject.SetActive(idle != null && idle.Length > 0);
        if (me != null) me.gameObject.SetActive(true);
        if (idle == null || idle.Length == 0) return;
        idleAnim = hero.GetAnimation(HeroAnimation.Idle);
        idleScale = height / Tallest(idle);
        // walk frames are the battle sprites: scale them like the battle Idle, so both stand the same height
        walkAnim = hero.GetAnimation(HeroAnimation.Walk);
        walk = walkAnim != null ? walkAnim.frames.Where(f => f.sprite != null).Select(f => f.sprite).ToArray() : null;
        var battleIdle = idleAnim != null ? idleAnim.frames.Where(f => f.sprite != null).Select(f => f.sprite).ToArray() : null;
        walkScale = battleIdle != null && battleIdle.Length > 0 ? height / Tallest(battleIdle) : idleScale;
        walking = pacing = false;
        SetFrames(idle);
    }

    /// <summary>Starts at one map position and walks to another (0-1 anchors of the map content), then idles.</summary>
    public void WalkFrom(Vector2 start, Vector2 end, RectTransform map, Action done = null)
    {
        from = start;
        to = end;
        var size = map.rect.size;
        walkDuration = Mathf.Max(0.4f, Vector2.Scale(end - start, size).magnitude / walkSpeed);
        walked = 0f;
        arrived = done;
        Place(start);
        if (walk == null || walk.Length == 0) { Place(end); done?.Invoke(); return; }
        walking = true;
        hero.transform.localScale = new Vector3(end.x < start.x ? -1f : 1f, 1f, 1f);   // the art faces right
        SetFrames(walk);
    }

    /// <summary>Walks on the spot (walking) or idles, facing left or right; whoever holds it moves it (a squad on the Samudra Manthan field).</summary>
    public void Pace(bool walking, bool faceLeft)
    {
        if (h == null || this.walking) return;
        var want = walking && walk != null && walk.Length > 0 ? walk : idle;
        if (want != null && want != current) { pacing = want == walk; SetFrames(want); }
        hero.transform.localScale = new Vector3(faceLeft ? -1f : 1f, 1f, 1f);   // the art faces right
    }

    static float Tallest(Sprite[] frames)
    {
        float t = 1f;
        foreach (var f in frames) if (f != null) t = Mathf.Max(t, f.rect.height);
        return t;
    }

    void Place(Vector2 anchor)
    {
        var rt = (RectTransform)transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.anchoredPosition = Vector2.zero;
    }

    void SetFrames(Sprite[] frames)
    {
        current = frames;
        shown = -1;
        idleTime = walkTime = 0f;
        Frame(0);
    }

    void OnDestroy() => HeroMenuArt.Release(idle);

    void Frame(int i)
    {
        if (i == shown || current == null || i < 0 || i >= current.Length) return;
        shown = i;
        var sp = current[i];
        hero.sprite = sp;
        hero.preserveAspect = false;
        var rt = hero.rectTransform;
        rt.pivot = new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height);
        rt.sizeDelta = sp.rect.size * (walking || pacing ? walkScale : idleScale);
    }

    static int At(HeroAnimationFrames anim, int count, float time)
    {
        if (anim != null && anim.Duration > 0f && anim.frames.Count == count) return Mathf.Max(0, anim.FrameAtLoopTime(time / anim.Duration));
        return (int)(time * 8f) % Mathf.Max(1, count);
    }

    void Update()
    {
        if (me != null) me.anchoredPosition = new Vector2(0f, height + 46f + Mathf.Sin(Time.unscaledTime * 3f) * 6f);
        if (current == null || current.Length == 0) return;
        float dt = Time.unscaledDeltaTime;
        // after a win the map opens under the loading clouds: the walk waits until they have opened (user)
        if (walking && SceneTransition.Busy) return;
        if (walking)
        {
            walked += dt;
            walkTime += dt;
            float t = Mathf.Clamp01(walked / walkDuration);
            Place(Vector2.Lerp(from, to, t));
            Frame(At(walkAnim, current.Length, walkTime));
            if (t >= 1f)
            {
                walking = false;
                hero.transform.localScale = Vector3.one;
                SetFrames(idle);
                var a = arrived;
                arrived = null;
                a?.Invoke();
            }
            return;
        }
        idleTime += dt;
        Frame(At(pacing ? walkAnim : idleAnim, current.Length, idleTime));
    }
}
