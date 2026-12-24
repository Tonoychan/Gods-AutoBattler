using UnityEngine;

/// <summary>
/// A hero's own weapon thrown as its ranged attack (HeroDefinition.thrownWeapon, e.g. Zeus's bolt): it leaves the
/// hand, flies straight at the target pointing the way it goes, the hit lands as it arrives (onArrive), then it flies
/// back to the hand and is gone (the RangedAttack art shows it caught). Replaces the beam for that shot
/// (RangedBeamAttack.ProjectileOverride), like ArrowShot.
/// </summary>
public class ThrownWeapon : MonoBehaviour
{
    // the same time out and back at any distance, so the RangedAttack art (empty hand, then the catch) can be timed once
    public const float Leg = 0.26f;      // seconds each way
    const float Pause = 0.06f;           // a beat at the target before it turns back

    // crackling sparks (the user's pick, look C): small arcs that jump around the weapon all the way out and back
    const int Arcs = 4, ArcPoints = 5;
    const float ArcEvery = 0.06f;

    Vector3 from, to;
    float leg, age, length, nextArc;
    System.Action onArrive;
    bool arrived;
    SpriteRenderer art, glow;
    readonly LineRenderer[] arcs = new LineRenderer[Arcs];
    static Material arcMat;

    /// <summary>Seconds from the throw until it is back in the hand (the RangedAttack art holds its empty hand this long).</summary>
    public const float RoundTrip = 2f * Leg + Pause;

    /// <param name="length">The weapon's length in world units.</param>
    public static void Fire(Vector3 from, Vector3 to, Sprite sprite, float length, Color glowColor, System.Action onArrive)
    {
        SkillVfxPlayer.BuildAssets();
        var go = new GameObject("ThrownWeapon");
        var t = go.AddComponent<ThrownWeapon>();
        (t.from, t.to, t.onArrive) = (from, to, onArrive);
        t.leg = Leg;
        int order = SkillVfxPlayer.Order + 3;
        t.glow = SkillVfxPlayer.MakeSprite(go.transform, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, glowColor, order);
        float size = length / Mathf.Max(0.01f, SkillVfxPlayer.GlowSprite.bounds.size.x);
        t.glow.transform.localScale = new Vector3(size, size * 0.45f, 1f);
        var a = new GameObject("Art");
        a.transform.SetParent(go.transform, false);
        t.art = a.AddComponent<SpriteRenderer>();
        t.art.sprite = sprite;
        t.art.sortingOrder = order + 1;
        float s = length / Mathf.Max(0.01f, sprite.bounds.size.x);
        a.transform.localScale = Vector3.one * s;
        t.length = length;
        if (arcMat == null) arcMat = new Material(Shader.Find("Custom/AdditiveSprite") ?? Shader.Find("Sprites/Default"));   // the skill VFX's shader
        for (int i = 0; i < Arcs; i++)
        {
            var lr = new GameObject("Arc").AddComponent<LineRenderer>();
            lr.transform.SetParent(go.transform, false);
            lr.useWorldSpace = false;
            lr.positionCount = ArcPoints;
            lr.sharedMaterial = arcMat;
            lr.sortingOrder = order + 2;
            lr.numCapVertices = 2;
            float w = length * (i % 2 == 0 ? 0.022f : 0.014f);
            lr.startWidth = lr.endWidth = w;
            lr.startColor = lr.endColor = i % 2 == 0 ? new Color(0.75f, 0.92f, 1f, 0.95f) : Color.white;
            t.arcs[i] = lr;
        }
        t.Crackle();
        t.Place(0f, from, to);
    }

    /// <summary>New random arcs, each a short zigzag somewhere along the weapon; now and then one skips a beat (the flicker).</summary>
    void Crackle()
    {
        foreach (var lr in arcs)
        {
            lr.enabled = Random.value > 0.25f;
            float x = Random.Range(-0.5f, 0.35f) * length, y = Random.Range(-1f, 1f) * 0.14f * length;
            float step = Random.Range(0.06f, 0.09f) * length;
            for (int p = 0; p < ArcPoints; p++)
                lr.SetPosition(p, new Vector3(x + p * step, y + (p % 2 == 0 ? -1f : 1f) * Random.Range(0.02f, 0.06f) * length, 0f));
        }
    }

    void Place(float u, Vector3 a, Vector3 b)
    {
        transform.position = Vector3.Lerp(a, b, u);
        var d = b - a;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= nextArc) { nextArc = age + ArcEvery; Crackle(); }
        if (age < leg) { Place(age / leg, from, to); return; }
        if (!arrived)
        {
            arrived = true;
            Place(1f, from, to);
            var cb = onArrive; onArrive = null;
            cb?.Invoke();
        }
        float back = age - leg - Pause;
        if (back < 0f) return;
        if (back >= leg) { Destroy(gameObject); return; }
        Place(back / leg, to, from);   // flies home pointing the way it goes
    }

    void OnDestroy()
    {
        if (!arrived) onArrive?.Invoke();   // never lose a hit, even if the battle is torn down mid-flight
    }
}
