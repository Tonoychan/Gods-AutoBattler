using UnityEngine;

/// <summary>
/// Shows a hero's ongoing states (added to every HeroCombatant at runtime):
///   Stun   - stars circle above the head while an effect blocks its turns (the effect's color).
///   Shield - a bubble around the body while it has shield points; pops in when gained, shatters when broken.
///   Heal   - a heal burst on every heal (skills and heal-over-time).
///   Hits   - an impact burst + sound on every hit, dodge and crit, and a death effect (BattleFx).
///   Shadow - a soft shadow under the feet that keeps the hero grounded on the backdrop.
/// </summary>
[DisallowMultipleComponent]
public class HeroStatusVfx : MonoBehaviour
{
    const int StarCount = 3;

    HeroCombatant hero;
    HeroHealth health;
    HeroStatusEffects effects;
    SpriteRenderer heroSprite;

    Transform root;
    SpriteRenderer bubble, bubbleGlow, bubbleRing, shadow;
    float shadowAlpha = 1f;
    static Material shadowMat;
    readonly SpriteRenderer[] stars = new SpriteRenderer[StarCount];

    int lastShield;
    float popTime = -1f;
    bool stunned;
    Color stunColor = new Color(1f, 0.85f, 0.2f);

    void Awake()
    {
        hero = GetComponent<HeroCombatant>();
        health = GetComponent<HeroHealth>();
        effects = GetComponent<HeroStatusEffects>();
    }

    void Start()
    {
        heroSprite = hero.Visual != null ? hero.Visual.GetComponent<SpriteRenderer>() : null;
        SkillVfxPlayer.BuildAssets();
        root = new GameObject(name + "_StatusVFX").transform;   // unparented: hero scale / flips don't distort it
        bubbleGlow = SkillVfxPlayer.MakeSprite(root, SkillVfxPlayer.GlowSprite, SkillVfxPlayer.GlowMat, SkillVfxPlayer.ShieldColor, SkillVfxPlayer.Order - 2);
        bubble = SkillVfxPlayer.MakeSprite(root, SkillVfxPlayer.RingSprite, SkillVfxPlayer.RingMat, SkillVfxPlayer.ShieldColor, SkillVfxPlayer.Order - 1);
        bubbleRing = SkillVfxPlayer.MakeSprite(root, SkillVfxPlayer.RingSprite, SkillVfxPlayer.RingMat, Color.white, SkillVfxPlayer.Order);
        for (int i = 0; i < StarCount; i++)
            stars[i] = SkillVfxPlayer.MakeSprite(root, SkillVfxPlayer.StarSprite, SkillVfxPlayer.StarMat, stunColor, SkillVfxPlayer.Order);
        shadow = SkillVfxPlayer.MakeSprite(root, SkillVfxPlayer.GlowSprite, ShadowMaterial(), Color.black, ShadowOrder);

        if (health != null)
        {
            health.HealthChanged += OnHealthChanged;
            health.Damaged += OnDamaged;
            health.Healed += OnHealed;
            health.Died += OnDied;
            lastShield = health.Shield;
        }
        if (effects != null) effects.Changed += OnEffectsChanged;
        OnEffectsChanged();
    }

    void OnDestroy()
    {
        if (health != null)
        {
            health.HealthChanged -= OnHealthChanged;
            health.Damaged -= OnDamaged;
            health.Healed -= OnHealed;
            health.Died -= OnDied;
        }
        if (effects != null) effects.Changed -= OnEffectsChanged;
        if (root != null) Destroy(root.gameObject);
    }

    void OnDisable() { if (root != null) root.gameObject.SetActive(false); }
    void OnEnable() { if (root != null) root.gameObject.SetActive(true); }

    // ---------------- events ----------------

    void OnHealthChanged(int current, int max)
    {
        int s = health.Shield;
        if (s > lastShield) popTime = 0f;   // gained shield: pop the bubble in
        lastShield = s;
    }

    void OnDamaged(DamageResult r)
    {
        BattleFx.Hit(hero, r);
        if (r.absorbed > 0 && health.Shield == 0) SkillVfxPlayer.ShieldBreak(hero);
    }

    void OnHealed(int amount) => SkillVfxPlayer.Heal(hero);

    void OnDied() => BattleFx.Death(hero);

    void OnEffectsChanged()
    {
        stunned = false;
        if (effects == null) return;
        foreach (var e in effects.Active)
        {
            if (!e.BlocksTurn) continue;
            stunned = true;
            stunColor = e.Definition.color;
            break;
        }
    }

    // ---------------- drawing ----------------

    /// <summary>Behind every hero (they use small positive orders), in front of the backdrop.</summary>
    const int ShadowOrder = -50;

    /// <summary>Alpha-blended (not additive) material for the soft glow texture, so it can darken.</summary>
    static Material ShadowMaterial()
    {
        if (shadowMat != null) return shadowMat;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        shadowMat = new Material(shader) { name = "HeroShadow" };
        return shadowMat;
    }

    void LateUpdate()
    {
        if (root == null) return;
        bool alive = health != null && !health.IsDead;
        SkillVfxPlayer.Body(hero, out var feet, out var center, out float h);
        int heroOrder = heroSprite != null ? heroSprite.sortingOrder : 0;

        // ground shadow: a flat dark ellipse under the feet, fading out with the body on death
        shadowAlpha = Mathf.MoveTowards(shadowAlpha, alive ? 1f : 0f, Time.deltaTime * 1.5f);
        shadow.enabled = shadowAlpha > 0.01f;
        shadow.transform.position = feet + Vector3.up * h * 0.01f;
        shadow.transform.localScale = new Vector3(h * 0.62f, h * 0.13f, 1f);
        SkillVfxPlayer.SetColor(shadow, Color.black, 0.5f * shadowAlpha);

        // shield bubble
        bool shielded = alive && health.Shield > 0;
        bubble.enabled = bubbleGlow.enabled = shielded;
        bubbleRing.enabled = shielded && popTime >= 0f;
        if (shielded)
        {
            float pop = 1f;
            if (popTime >= 0f)
            {
                popTime += Time.deltaTime;
                float k = Mathf.Clamp01(popTime / 0.35f);
                pop = 1f + 0.25f * Mathf.Sin(k * Mathf.PI) * (1f - k) - 0.6f * (1f - Mathf.Clamp01(popTime / 0.12f));
                SkillVfxPlayer.Place(bubbleRing, center, h * (1.0f + 0.6f * k), Color.white, 1f - k);
                if (k >= 1f) popTime = -1f;
            }
            float breathe = 1f + 0.025f * Mathf.Sin(Time.time * 3f);
            SkillVfxPlayer.Place(bubble, center, h * 1.05f * pop * breathe, SkillVfxPlayer.ShieldColor, 0.8f);
            SkillVfxPlayer.Place(bubbleGlow, center, h * 1.15f * pop * breathe, SkillVfxPlayer.ShieldColor, 0.22f);
        }

        // stun stars: orbit on a flat ellipse over the head, drawn behind the hero on the far side
        bool showStars = alive && stunned;
        Vector3 head = feet + Vector3.up * h * 1.02f;
        for (int i = 0; i < StarCount; i++)
        {
            var s = stars[i];
            s.enabled = showStars;
            if (!showStars) continue;
            float ang = Time.time * 3.2f + i * Mathf.PI * 2f / StarCount;
            float depth = Mathf.Sin(ang);
            s.transform.position = head + new Vector3(Mathf.Cos(ang) * h * 0.22f, depth * h * 0.06f, 0f);
            s.transform.rotation = Quaternion.Euler(0f, 0f, Time.time * 140f + i * 40f);
            s.transform.localScale = Vector3.one * h * (0.24f + 0.04f * Mathf.Sin(Time.time * 9f + i)) * (0.8f + 0.2f * -depth);
            SkillVfxPlayer.SetColor(s, Color.Lerp(stunColor, Color.white, 0.35f), depth > 0f ? 0.6f : 1f);
            s.sortingOrder = depth > 0f ? heroOrder - 1 : SkillVfxPlayer.Order;
        }
    }
}
