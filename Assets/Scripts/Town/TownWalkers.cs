using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The player's heroes strolling around the Town along the stone paths. Only heroes the player OWNS walk here,
/// at most <see cref="maxWalkers"/> (picked at random when there are more). A hero combined while the Town is open
/// joins at once. Heroes have no walk cycle, so a walker plays its idle animation with a small hop while moving,
/// and stands (idle, no hop) when it pauses at a junction.
/// </summary>
public class TownWalkers : MonoBehaviour
{
    [Tooltip("Path points in world units (the stone paths of the background).")]
    public List<Vector2> points = new List<Vector2>();
    [Tooltip("Which points are joined by a path: index pairs (a, b).")]
    public List<Vector2Int> links = new List<Vector2Int>();

    [Min(0)] public int maxWalkers = 10;
    [Tooltip("How tall a hero stands in the town, in world units.")]
    public float heroHeight = 0.95f;
    public float walkSpeed = 0.7f;
    [Tooltip("Testing only: walk every hero, owned or not.")]
    public bool showAllHeroes;

    List<int>[] next;
    readonly List<Walker> walkers = new List<Walker>();
    static Material shadowMat;

    class Walker
    {
        public HeroDefinition hero;
        public Transform root, body;
        public SpriteRenderer sprite, shadow;
        public HeroAnimationFrames idle, walk;
        public int from, to;
        public float pauseUntil, animTime, hopPhase, speed;
    }

    /// <summary>The Town's layout (bigger background) brings its own path graph: used instead of the scene's points.</summary>
    void Awake()
    {
        var layout = TownLayout.Instance;
        var bg = GameObject.Find("Background");
        if (layout == null || layout.background == null || layout.pathPoints.Count < 2 || bg == null) return;
        var art = new Bounds(bg.transform.position, new Vector3(layout.background.bounds.size.x, layout.background.bounds.size.y, 1f));
        points = layout.pathPoints.Select(f => TownLayout.ToWorld(f, art)).ToList();
        links = new List<Vector2Int>(layout.pathLinks);
    }

    void Start()
    {
        next = new List<int>[points.Count];
        for (int i = 0; i < points.Count; i++) next[i] = new List<int>();
        foreach (var l in links)
        {
            if (l.x < 0 || l.y < 0 || l.x >= points.Count || l.y >= points.Count) continue;
            next[l.x].Add(l.y);
            next[l.y].Add(l.x);
        }
        PlayerInventory.Changed += Refresh;
        Refresh();
    }

    void OnDestroy() => PlayerInventory.Changed -= Refresh;

    /// <summary>Walk the owned heroes (up to the limit); add any newly owned ones while there is room.</summary>
    void Refresh()
    {
        var cat = GameCatalog.Instance;
        if (cat == null || points.Count < 2) return;
        var pool = (showAllHeroes ? cat.heroes.Where(h => h != null) : PlayerInventory.Current.OwnedHeroes(cat))
                   .Where(h => h.PreviewSprite != null && walkers.All(w => w.hero != h))
                   .OrderBy(_ => Random.value).ToList();
        // heroes no longer owned (e.g. the debug reset) leave
        for (int i = walkers.Count - 1; i >= 0; i--)
            if (!showAllHeroes && !PlayerInventory.Current.OwnsHero(walkers[i].hero.name))
            {
                Destroy(walkers[i].root.gameObject);
                walkers.RemoveAt(i);
            }
        foreach (var h in pool)
        {
            if (walkers.Count >= maxWalkers) break;
            walkers.Add(Spawn(h));
        }
    }

    Walker Spawn(HeroDefinition hero)
    {
        var w = new Walker { hero = hero, idle = hero.GetAnimation(HeroAnimation.Idle), walk = hero.Has(HeroAnimation.Walk) ? hero.GetAnimation(HeroAnimation.Walk) : null };
        w.root = new GameObject("Walker_" + hero.name).transform;
        w.root.SetParent(transform, false);

        // a soft shadow at the feet
        var sh = new GameObject("Shadow");
        sh.transform.SetParent(w.root, false);
        w.shadow = sh.AddComponent<SpriteRenderer>();
        SkillVfxPlayer.BuildAssets();
        w.shadow.sprite = SkillVfxPlayer.GlowSprite;
        w.shadow.sharedMaterial = ShadowMaterial();
        w.shadow.color = new Color(0.1f, 0.05f, 0.15f, 0.45f);
        sh.transform.localScale = new Vector3(heroHeight * 0.6f, heroHeight * 0.18f, 1f);

        w.body = new GameObject("Body").transform;
        w.body.SetParent(w.root, false);
        w.sprite = w.body.gameObject.AddComponent<SpriteRenderer>();
        w.sprite.sprite = hero.PreviewSprite;
        // scale so the hero stands heroHeight tall, feet at the root
        var b = hero.PreviewSprite.bounds;
        float s = heroHeight / Mathf.Max(0.01f, b.size.y);
        w.body.localScale = Vector3.one * s;
        // production art has its pivot between the feet already; older sheets are centered on their bounds
        w.body.localPosition = new Vector3(w.walk != null ? 0f : -b.center.x * s, -b.min.y * s, 0f);

        // start at a random point, heading somewhere next to it
        var linked = Enumerable.Range(0, points.Count).Where(i => next[i].Count > 0).ToList();
        w.from = linked.Count > 0 ? linked[Random.Range(0, linked.Count)] : 0;
        w.to = Pick(w.from, -1);
        w.root.position = Vector2.Lerp(points[w.from], points[w.to], Random.value);
        w.hopPhase = Random.value * 10f;
        w.animTime = Random.value * 5f;
        w.speed = walkSpeed * Random.Range(0.85f, 1.15f);
        return w;
    }

    int Pick(int at, int cameFrom)
    {
        var options = next[at];
        if (options.Count == 0) return at;
        // don't turn straight back unless it's a dead end
        var forward = options.Where(o => o != cameFrom).ToList();
        var list = forward.Count > 0 ? forward : options;
        return list[Random.Range(0, list.Count)];
    }

    void Update()
    {
        float dt = Time.deltaTime, t = Time.time;
        foreach (var w in walkers)
        {
            w.animTime += dt;
            bool moving = t >= w.pauseUntil;
            if (moving)
            {
                Vector2 pos = w.root.position, target = points[w.to];
                Vector2 step = Vector2.MoveTowards(pos, target, w.speed * dt);
                w.root.position = step;
                float dx = target.x - pos.x;
                if (Mathf.Abs(dx) > 0.001f) w.sprite.flipX = dx < 0f;   // face the way it walks (art faces right)
                if ((step - target).sqrMagnitude < 0.0001f)
                {
                    int came = w.from;
                    w.from = w.to;
                    w.to = Pick(w.from, came);
                    if (Random.value < 0.35f) w.pauseUntil = t + Random.Range(1.2f, 3.5f);   // stop and look around
                }
            }

            // walk cycle while moving (heroes with the art), idle frames otherwise
            bool walking = moving && w.walk != null;
            var anim = walking ? w.walk : w.idle;
            if (anim != null && anim.frames.Count > 0)
            {
                // the walk cycle's pace follows the walker's speed, so the feet don't slide
                float rate = walking ? anim.fps * w.speed / Mathf.Max(0.01f, walkSpeed) : anim.fps;
                int ticks = Mathf.FloorToInt(w.animTime * rate), total = 0;
                foreach (var f in anim.frames) total += Mathf.Max(1, f.hold);
                int tick = total > 0 ? ticks % total : 0;
                foreach (var f in anim.frames)
                {
                    tick -= Mathf.Max(1, f.hold);
                    if (tick < 0) { if (f.sprite != null) w.sprite.sprite = f.sprite; break; }
                }
            }

            // a little hop while walking (only for heroes without a walk cycle)
            float hop = moving && !walking ? Mathf.Abs(Mathf.Sin(t * 9f + w.hopPhase)) * heroHeight * 0.07f : 0f;
            var bp = w.body.localPosition;
            w.body.localPosition = new Vector3(bp.x, BodyBase(w) + hop, 0f);
            w.shadow.transform.localScale = new Vector3(heroHeight * 0.6f, heroHeight * 0.18f, 1f) * (1f - hop / heroHeight);

            // lower on screen = in front (the same rule the buildings use)
            int order = Mathf.RoundToInt(-w.root.position.y * 10f);
            w.sprite.sortingOrder = order;
            w.shadow.sortingOrder = order - 1;
        }
    }

    float BodyBase(Walker w)
    {
        var b = w.hero.PreviewSprite.bounds;
        return -b.min.y * w.body.localScale.y;
    }

    static Material ShadowMaterial()
    {
        if (shadowMat != null) return shadowMat;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        shadowMat = new Material(shader) { name = "TownWalkerShadow" };
        return shadowMat;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        foreach (var l in links)
            if (l.x >= 0 && l.y >= 0 && l.x < points.Count && l.y < points.Count)
                Gizmos.DrawLine(points[l.x], points[l.y]);
        foreach (var p in points) Gizmos.DrawWireSphere(p, 0.12f);
    }
}
