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
    StunMarks marks;

    int lastShield;
    float popTime = -1f;
    bool stunned;
    Color stunColor = new Color(1f, 0.85f, 0.2f);
    StunMarks.Style headMark;
    Color headMarkColor = Color.white;
    VineBind vines;
    VineBind.Style bindMark;
    WoundMark wound;
    bool wounded;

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
        // the shield is a capsule around the whole hero
        bubble.sprite = bubbleRing.sprite = CapsuleSprite(false);
        bubbleGlow.sprite = CapsuleSprite(true);
        for (int i = 0; i < StarCount; i++)
            stars[i] = SkillVfxPlayer.MakeSprite(root, SkillVfxPlayer.StarSprite, SkillVfxPlayer.StarMat, stunColor, SkillVfxPlayer.Order);
        shadow = SkillVfxPlayer.MakeSprite(root, SkillVfxPlayer.GlowSprite, ShadowMaterial(), Color.black, ShadowOrder);
        marks = new StunMarks(root);
        vines = new VineBind(root);
        wound = new WoundMark(root);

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

    /// <summary>A bleed dealt damage: blood runs from the cut.</summary>
    public void Bleed() => wound?.Bleed();

    void OnEffectsChanged()
    {
        BattleFx.ClearRemovedEffectVfx(hero, effects);   // a removed effect takes its visual with it
        BattleFx.SyncIdleVfx(hero, effects);         // and an active one keeps its looping visual (e.g. fire at the feet)
        stunned = false;
        headMark = StunMarks.Style.None;
        bindMark = VineBind.Style.None;
        wounded = false;
        if (effects == null) { if (hero != null) hero.SetStunned(false); return; }
        foreach (var e in effects.Active)
        {
            if (bindMark == VineBind.Style.None) bindMark = e.Definition.bindMark;   // e.g. vines while bound
            if (e.Definition.woundMark) wounded = true;                               // e.g. a cut while bleeding
            if (e.BlocksTurn && !stunned)
            {
                stunned = true;
                stunColor = e.Definition.color;
            }
            else if (headMark == StunMarks.Style.None && e.Definition.headMark != StunMarks.Style.None)
            {
                headMark = e.Definition.headMark;    // e.g. '#' while charmed
                headMarkColor = e.Definition.color;
            }
        }
        if (hero != null) hero.SetStunned(stunned);   // dazed pose (heroes with the art)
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

    // ---------------------------------------------------------------- shield capsule

    /// <summary>Capsule width as a share of its height (the body plus a little room, weapons mostly inside).</summary>
    const float CapsuleAspect = 0.72f;
    static Sprite capsuleEdge, capsuleGlow;

    /// <summary>
    /// A capsule 1 world unit tall (white, tinted by the renderer). Edge: a bright rim with a faint glassy fill
    /// that grows toward the rim. Glow: a soft halo just outside the rim (the sprite is padded for it).
    /// </summary>
    static Sprite CapsuleSprite(bool glow)
    {
        if (!glow && capsuleEdge != null) return capsuleEdge;
        if (glow && capsuleGlow != null) return capsuleGlow;

        const int H = 256;
        const float pad = 0.08f;                                     // room around the capsule, in units of its height
        int texH = Mathf.RoundToInt(H * (1f + 2f * pad));
        int texW = Mathf.RoundToInt(H * (CapsuleAspect + 2f * pad));
        float r = CapsuleAspect * 0.5f;                              // radius of the round ends
        float half = 0.5f - r;                                       // half length of the straight middle
        var px = new Color[texW * texH];
        for (int y = 0; y < texH; y++)
            for (int x = 0; x < texW; x++)
            {
                // position in units of the capsule height, centered
                float u = (x + 0.5f) / H - (CapsuleAspect * 0.5f + pad);
                float v = (y + 0.5f) / H - (0.5f + pad);
                float dy = Mathf.Max(0f, Mathf.Abs(v) - half);
                float d = Mathf.Sqrt(u * u + dy * dy) - r;           // < 0 inside, 0 on the rim
                float a;
                if (glow) a = (d > 0f ? Mathf.Exp(-d / 0.025f) * 0.8f : Mathf.Exp(d / 0.05f) * 0.5f) * Mathf.Pow(Mathf.Clamp01(1f - d / (pad * 0.9f)), 2f);   // fades to nothing before the sprite edge
                else
                {
                    float band = (d + 0.012f) / 0.009f;              // the rim, just inside the edge
                    a = Mathf.Exp(-band * band) + (d < 0f ? 0.22f * Mathf.Exp(d / 0.07f) : 0f);
                }
                px[y * texW + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }
        var tex = new Texture2D(texW, texH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = glow ? "ShieldCapsuleGlow" : "ShieldCapsule" };
        tex.SetPixels(px);
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, texW, texH), new Vector2(0.5f, 0.5f), H);
        if (glow) capsuleGlow = s; else capsuleEdge = s;
        return s;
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
            // just over this hero and under any hero standing in front (heroes are 2 orders apart by depth;
            // the bubble is additive, so its three layers can share one order)
            foreach (var r in new[] { bubble, bubbleGlow, bubbleRing })
            {
                if (heroSprite != null) r.sortingLayerID = heroSprite.sortingLayerID;
                r.sortingOrder = heroOrder + 1;
            }
            float pop = 1f, popK = 0f;
            if (popTime >= 0f)
            {
                popTime += Time.deltaTime;
                float k = Mathf.Clamp01(popTime / 0.35f);
                popK = k;
                pop = 1f + 0.25f * Mathf.Sin(k * Mathf.PI) * (1f - k) - 0.6f * (1f - Mathf.Clamp01(popTime / 0.12f));
                if (k >= 1f) popTime = -1f;
            }
            float breathe = 1f + 0.025f * Mathf.Sin(Time.time * 3f);
            // a capsule (1 unit tall) a little taller than the body, so the hero sits fully inside
            float tall = h * 1.18f;
            SkillVfxPlayer.Place(bubble, center, tall * pop * breathe, SkillVfxPlayer.ShieldColor, 0.85f);
            SkillVfxPlayer.Place(bubbleGlow, center, tall * pop * breathe, SkillVfxPlayer.ShieldColor, 0.35f);
            if (popTime >= 0f) SkillVfxPlayer.Place(bubbleRing, center, tall * (1f + 0.3f * popK), Color.white, 1f - popK);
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

        // dazed marks (#, swirl or shock lines) with the stars
        // (a stun's look wins; otherwise an effect's own head mark, e.g. '#' while charmed)
        int layer = heroSprite != null ? heroSprite.sortingLayerID : 0;
        if (showStars) marks?.Update(true, StunMarks.Current, head, h, stunColor, layer, heroOrder + 1);
        else marks?.Update(alive && headMark != StunMarks.Style.None, headMark, head, h, headMarkColor, layer, heroOrder + 1);

        // vines / coils holding the legs while bound
        vines?.Update(alive ? bindMark : VineBind.Style.None, feet, h, layer, heroOrder);

        // a cut on the body while bleeding
        var cam = Camera.main;
        wound?.Update(alive && wounded, center, h, layer, heroOrder, cam != null && center.x > cam.transform.position.x ? -1f : 1f);
    }
}
