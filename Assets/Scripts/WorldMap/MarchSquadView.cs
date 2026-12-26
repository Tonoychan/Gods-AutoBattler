using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A squad on the World Map: every hero of the march, running in a small group (Run, else Walk, else a hop),
/// swinging at the target when it arrives (Attack), standing (Idle) while a rally gathers.
/// Heroes stand <see cref="HeroHeight"/> tall: a bit under half a castle.
/// </summary>
public class MarchSquadView : MonoBehaviour
{
    public const float HeroHeight = 1.15f;
    /// <summary>Die plays the Death animation once (from when the mode began) and holds its last frame.</summary>
    public enum Mode { Run, Fight, Wait, Die, Dig }
    const float MarchPace = 1.5f;
    const float DigBeat = 0.7f;      // seconds per scoop of a digging squad   // the Walk cycle plays this much faster on a march

    class Body
    {
        public Transform root, body;
        public SpriteRenderer sprite, shadow, dust;
        public HeroAnimationFrames run, idle, attack, death;
        public bool hop;
        public float baseX, baseY, phase;
    }

    readonly List<Body> bodies = new List<Body>();
    Mode lastMode;
    float modeSince;
    static Material shadowMat;

    public static MarchSquadView Create(Transform parent, IReadOnlyList<string> heroIds)
    {
        var view = new GameObject("Squad").AddComponent<MarchSquadView>();
        view.transform.SetParent(parent, false);
        var cat = GameCatalog.Instance;
        for (int i = 0; i < heroIds.Count; i++)
        {
            var h = cat != null ? cat.Hero(heroIds[i]) : null;
            if (h != null && h.PreviewSprite != null) view.bodies.Add(view.Spawn(h, i));
        }
        return view;
    }

    Body Spawn(HeroDefinition hero, int index)
    {
        var b = new Body
        {
            run = hero.Has(HeroAnimation.Walk) ? hero.GetAnimation(HeroAnimation.Walk) : hero.Has(HeroAnimation.Run) ? hero.GetAnimation(HeroAnimation.Run) : null,   // marches walk (brisk, MarchPace)
            idle = hero.GetAnimation(HeroAnimation.Idle),
            attack = hero.Has(HeroAnimation.Attack) ? hero.GetAnimation(HeroAnimation.Attack) : hero.Has(HeroAnimation.RangedAttack) ? hero.GetAnimation(HeroAnimation.RangedAttack) : null,
            death = hero.Has(HeroAnimation.Death) ? hero.GetAnimation(HeroAnimation.Death) : null,
            phase = index * 0.37f,
        };
        b.hop = b.run == null;
        b.root = new GameObject(hero.name).transform;
        b.root.SetParent(transform, false);

        var sh = new GameObject("Shadow");
        sh.transform.SetParent(b.root, false);
        b.shadow = sh.AddComponent<SpriteRenderer>();
        SkillVfxPlayer.BuildAssets();
        b.shadow.sprite = SkillVfxPlayer.GlowSprite;
        b.shadow.sharedMaterial = ShadowMaterial();
        b.shadow.color = new Color(0.1f, 0.05f, 0.15f, 0.45f);
        sh.transform.localScale = new Vector3(HeroHeight * 0.6f, HeroHeight * 0.18f, 1f);
        // digging: a puff of dust kicked up in front of the feet (no Dig art)
        b.dust = new GameObject("Dust").AddComponent<SpriteRenderer>();
        b.dust.transform.SetParent(b.root, false);
        b.dust.sprite = SkillVfxPlayer.GlowSprite;
        b.dust.sharedMaterial = ShadowMaterial();
        b.dust.enabled = false;

        b.body = new GameObject("Body").transform;
        b.body.SetParent(b.root, false);
        b.sprite = b.body.gameObject.AddComponent<SpriteRenderer>();
        b.sprite.sprite = hero.PreviewSprite;
        // stand HeroHeight tall, feet at the root (as TownWalkers: production art has its pivot at the feet)
        var bounds = hero.PreviewSprite.bounds;
        float s = HeroHeight / Mathf.Max(0.01f, bounds.size.y);
        b.body.localScale = Vector3.one * s;
        bool feetPivot = hero.Has(HeroAnimation.Walk) || hero.Has(HeroAnimation.Run);
        b.baseY = feetPivot ? 0f : -bounds.min.y * s;
        b.baseX = feetPivot ? 0f : -bounds.center.x * s;
        b.body.localPosition = new Vector3(b.baseX, b.baseY, 0f);
        return b;
    }

    /// <summary>order: layer by where each hero's feet are, like the map's castles, trees and beasts (WorldMapController.Place: -y * 20), so a
    /// squad walks behind what stands lower on screen (user).</summary>
    public const int ByFeet = int.MinValue;

    /// <summary>Places the group with its leader at <paramref name="feet"/> and plays <paramref name="mode"/>.</summary>
    /// <param name="order">ByFeet, or a fixed layer (the Hamsa, flying over everything).</param>
    /// <param name="lift">Raises the bodies (not their shadows), e.g. the Hamsa bobbing in the air.</param>
    public void Tick(Vector3 feet, bool faceLeft, Mode mode, int order, float lift = 0f)
    {
        transform.position = feet;
        float t = Time.time, back = faceLeft ? 1f : -1f;
        if (mode != lastMode) { lastMode = mode; modeSince = t; }
        for (int i = 0; i < bodies.Count; i++)
        {
            var b = bodies[i];
            // leader in front, the rest in pairs behind it; spread into a line when fighting
            int row = (i + 1) / 2;
            float side = i == 0 ? 0f : i % 2 == 1 ? 1f : -1f;
            Vector2 slot = mode == Mode.Fight
                ? new Vector2(back * row * 0.35f, side * 0.42f)
                : new Vector2(back * row * 0.55f, side * 0.26f);
            b.root.localPosition = slot;

            var anim = mode == Mode.Run ? b.run ?? b.idle : mode == Mode.Fight ? b.attack ?? b.idle : mode == Mode.Die ? b.death ?? b.idle : b.idle;
            float time = t + b.phase;
            if (anim != null && anim.HasFrames && anim.Duration > 0f)
            {
                int tick = mode == Mode.Die ? Mathf.Min(Mathf.FloorToInt((t - modeSince) * anim.fps), anim.TotalTicks - 1)
                                            : Mathf.FloorToInt(time * anim.fps * (mode == Mode.Run ? MarchPace : 1f)) % Mathf.Max(1, anim.TotalTicks);
                var sprite = anim.frames[anim.FrameAtTick(tick)].sprite;
                if (sprite != null) b.sprite.sprite = sprite;
            }
            // no Death art: sink and fade instead
            var col = b.sprite.color;
            col.a = mode == Mode.Die && b.death == null ? Mathf.Clamp01(1f - (t - modeSince)) : 1f;
            b.sprite.color = col;
            b.sprite.flipX = faceLeft;   // art faces right

            // a hop for heroes without a run cycle; a lunge for heroes without an attack
            float hop = mode == Mode.Run && b.hop ? Mathf.Abs(Mathf.Sin(time * 11f)) * HeroHeight * 0.08f : 0f;
            float lunge = mode == Mode.Fight && b.attack == null ? Mathf.Max(0f, Mathf.Sin(time * 7f)) * 0.18f * -back : 0f;
            b.body.localPosition = new Vector3((faceLeft ? -b.baseX : b.baseX) + lunge, b.baseY + hop + lift, 0f);

            // digging: a dip with every scoop and a puff of dust that swells and fades (one scoop per DigBeat)
            b.dust.enabled = mode == Mode.Dig;
            if (mode == Mode.Dig)
            {
                float k = Mathf.Repeat(time / DigBeat, 1f);
                b.body.localPosition += Vector3.down * (Mathf.Sin(k * Mathf.PI) * HeroHeight * 0.04f);
                float size = HeroHeight * Mathf.Lerp(0.35f, 1.1f, k);
                b.dust.transform.localPosition = new Vector3(-back * HeroHeight * 0.3f, HeroHeight * Mathf.Lerp(0.05f, 0.3f, k), 0f);
                b.dust.transform.localScale = new Vector3(size, size * 0.7f, 1f);
                b.dust.color = new Color(0.85f, 0.72f, 0.5f, Mathf.Min(1f, 4f * k) * (1f - k) * 1.6f);
            }

            // lower on screen = in front: within the squad, and (ByFeet) among the map's objects; +1 = in front of a piece on the same row
            int o = order == ByFeet ? Mathf.RoundToInt(-(feet.y + slot.y) * 20f) + 1 : order + Mathf.RoundToInt(-slot.y * 10f) * 2;
            b.dust.sortingOrder = o + 1;
            b.sprite.sortingOrder = o;
            b.shadow.sortingOrder = o - 1;
        }
    }

    /// <summary>Colours every body (e.g. a rally boss's red tint).</summary>
    public void Tint(Color c)
    {
        foreach (var b in bodies) b.sprite.color = c;
    }

    static Material ShadowMaterial()
    {
        if (shadowMat != null) return shadowMat;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        shadowMat = new Material(shader) { name = "MarchShadow" };
        return shadowMat;
    }
}
