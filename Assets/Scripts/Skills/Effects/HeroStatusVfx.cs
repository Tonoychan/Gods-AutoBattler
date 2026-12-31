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
    SpriteRenderer bubble, bubbleGlow, bubbleRing, bubbleHex, shadow;
    float shadowAlpha = 1f;
    static Material shadowMat;
    readonly SpriteRenderer[] stars = new SpriteRenderer[StarCount];
    StunMarks marks;

    int lastShield;
    float popTime = -1f;
    bool stunned;
    Color stunColor = new Color(1f, 0.85f, 0.2f);
    StunMarks.Style headMark;
    StatusEffectDefinition statueOf;   // the effect whose statue stands in for the hero, if any
    SpriteRenderer statue;
    bool hiddenByStatue;
    Color headMarkColor = Color.white;
    VineBind vines;
    VineBind.Style bindMark;
    WoundMark wound;
    bool wounded;
    Color? heldGlow;      // an effect that keeps the hero outlined while it lasts (e.g. Untouchable)
    SpriteGlow glow;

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
        // look G (user, 2026-12-30): a cartoon bubble, white rim + shine in front, hex cells inside drawn BEHIND the hero
        bubbleHex = SkillVfxPlayer.MakeSprite(root, HexSprite(), SkillVfxPlayer.RingMat, SkillVfxPlayer.ShieldColor, SkillVfxPlayer.Order - 1);
        bubble.sprite = RimSprite();
        bubbleRing.sprite = CapsuleSprite(false);
        bubbleGlow.sprite = CapsuleSprite(true);
        for (int i = 0; i < StarCount; i++)
            stars[i] = SkillVfxPlayer.MakeSprite(root, SkillVfxPlayer.StarSprite, SkillVfxPlayer.StarMat, stunColor, SkillVfxPlayer.Order);
        shadow = SkillVfxPlayer.MakeSprite(root, SkillVfxPlayer.GlowSprite, ShadowMaterial(), Color.black, ShadowOrder);
        marks = new StunMarks(root);
        MeasureBubble();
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
        heldGlow = null;
        statueOf = null;
        if (effects == null) { if (hero != null) hero.SetStunned(false); return; }
        foreach (var e in effects.Active)
        {
            if (statueOf == null && e.Definition.statueSprite != null) statueOf = e.Definition;   // e.g. a stone statue while petrified
            if (bindMark == VineBind.Style.None) bindMark = e.Definition.bindMark;   // e.g. vines while bound
            if (e.Definition.glowWhileActive && heldGlow == null) heldGlow = e.Definition.color;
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

    static Sprite rimSprite, hexSprite;

    // the hero's size and body centre (from its feet), measured once standing: the shield keeps this size, so it
    // never grows or shrinks with the animation frames
    Vector2 bubbleSize;
    Vector3 bubbleOffset;
    bool bubbleMeasured;

    void MeasureBubble()
    {
        if (heroSprite == null || heroSprite.sprite == null) return;
        var b = heroSprite.bounds;
        var foot = heroSprite.transform.position;
        bubbleOffset = new Vector3((b.center.x - foot.x) * (heroSprite.flipX ? -1f : 1f), b.center.y - foot.y, 0f);
        // close around the body (user, 2026-12-31: tighter, so a formation's bubbles barely overlap): the frame is cropped
        // to the drawing, weapons included, so a bit narrower than it; never thinner than a capsule
        bubbleSize = new Vector2(Mathf.Max(b.size.x * 0.85f, b.size.y * 0.58f), b.size.y * 1.02f);
        bubbleMeasured = true;
    }

    /// <summary>A capsule-shaped texture 1 unit tall: alpha(u, v, d, dyTop) with u,v from the centre in units of the
    /// height and d the signed distance to the rim (&lt; 0 inside).</summary>
    static Sprite CapsuleTexture(string name, int H, System.Func<float, float, float, float> alpha)
    {
        const float pad = 0.04f;
        int texH = Mathf.RoundToInt(H * (1f + 2f * pad)), texW = Mathf.RoundToInt(H * (CapsuleAspect + 2f * pad));
        float r = CapsuleAspect * 0.5f, half = 0.5f - r;
        var px = new Color[texW * texH];
        for (int y = 0; y < texH; y++)
            for (int x = 0; x < texW; x++)
            {
                float u = (x + 0.5f) / H - (CapsuleAspect * 0.5f + pad);
                float v = (y + 0.5f) / H - (0.5f + pad);
                float dy = Mathf.Max(0f, Mathf.Abs(v) - half);
                float d = Mathf.Sqrt(u * u + dy * dy) - r;
                px[y * texW + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(u, v, d)));
            }
        var tex = new Texture2D(texW, texH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, texW, texH), new Vector2(0.5f, 0.5f), H);
    }

    /// <summary>Front layer: a thick bright rim with cartoon shine marks (an arc upper left, a dot, a faint arc lower right).</summary>
    static Sprite RimSprite() => rimSprite != null ? rimSprite : rimSprite = CapsuleTexture("ShieldRim", 256, (u, v, d) =>
    {
        float rim = (d + 0.012f) / 0.011f;
        float a = Mathf.Exp(-rim * rim);
        // shine arcs follow the rim a little inside it, only on part of the round ends
        float r = CapsuleAspect * 0.5f, half = 0.5f - r;
        float ang = Mathf.Atan2(Mathf.Abs(v) > half ? (v - Mathf.Sign(v) * half) : 0f, u) * Mathf.Rad2Deg;
        float inner = (d + 0.055f) / 0.014f;
        float band = Mathf.Exp(-inner * inner);
        if (v > half && ang > 110f && ang < 165f) a = Mathf.Max(a, band * Mathf.Sin((ang - 110f) / 55f * Mathf.PI));
        if (v < -half && ang < -15f && ang > -70f) a = Mathf.Max(a, 0.6f * band * Mathf.Sin((-ang - 15f) / 55f * Mathf.PI));
        float dot = Mathf.Sqrt((u + r * 0.74f) * (u + r * 0.74f) + (v - half - r * 0.05f) * (v - half - r * 0.05f));
        a = Mathf.Max(a, Mathf.Clamp01((0.022f - dot) / 0.006f));
        return a;
    });

    /// <summary>Back layer: hexagon cells inside the capsule, faint in the middle and bright near the rim, plus a glassy tint.</summary>
    static Sprite HexSprite() => hexSprite != null ? hexSprite : hexSprite = CapsuleTexture("ShieldHex", 512, (u, v, d) =>
    {
        if (d > 0f) return 0f;
        // hex tiling (cells about 1/11 of the bubble's width): distance to the nearest cell edge
        const float cells = 15f;
        float px = u * cells, py = v * cells;
        const float rx = 1f, ry = 1.7320508f;
        float ax = Mod(px, rx) - rx * 0.5f, ay = Mod(py, ry) - ry * 0.5f;
        float bx = Mod(px - rx * 0.5f, rx) - rx * 0.5f, by = Mod(py - ry * 0.5f, ry) - ry * 0.5f;
        bool useA = ax * ax + ay * ay < bx * bx + by * by;
        float gx = Mathf.Abs(useA ? ax : bx), gy = Mathf.Abs(useA ? ay : by);
        float hexV = Mathf.Max(gx * 0.5f + gy * 0.8660254f, gx);   // 0.5 on a cell's edge
        float line = Mathf.Exp(-Mathf.Pow((0.5f - hexV) / 0.035f, 2f));
        float toRim = Mathf.Exp(d / 0.09f);                          // 1 at the rim, fading inward
        float edgeFade = Mathf.Clamp01(-d / 0.006f);                 // soft against the rim itself
        return edgeFade * (0.1f + 0.15f * toRim + line * (0.18f + 0.7f * toRim));
    });

    static float Mod(float a, float m) => a - m * Mathf.Floor(a / m);


    void LateUpdate()
    {
        if (root == null) return;
        bool alive = health != null && !health.IsDead;
        if (alive && heldGlow.HasValue && !BattleVisuals.Quiet)
        {
            if (glow == null) { glow = SpriteGlow.Play(hero, heldGlow.Value, 1.1f, 0.016f); if (glow != null) glow.Held = true; }
        }
        else if (glow != null) { glow.Held = false; glow = null; }   // fades out on its own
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
        bubble.enabled = bubbleGlow.enabled = bubbleHex.enabled = shielded;
        bubbleRing.enabled = shielded && popTime >= 0f;
        if (shielded)
        {
            // just over this hero and under any hero standing in front (heroes are 2 orders apart by depth;
            // the bubble is additive, so its three layers can share one order)
            foreach (var r in new[] { bubble, bubbleGlow, bubbleRing, bubbleHex })
            {
                if (heroSprite != null) r.sortingLayerID = heroSprite.sortingLayerID;
                r.sortingOrder = heroOrder + 1;
            }
            // the cells and the glow sit just under this hero (over any hero behind), so they never cover it
            // (glow one step below the cells: at the same order Unity may draw the glow last and wash the cells out)
            bubbleHex.sortingOrder = heroOrder - 1;
            bubbleGlow.sortingOrder = heroOrder - 2;
            float pop = 1f, popK = 0f;
            if (popTime >= 0f)
            {
                popTime += Time.deltaTime;
                float k = Mathf.Clamp01(popTime / 0.35f);
                popK = k;
                pop = 1f + 0.25f * Mathf.Sin(k * Mathf.PI) * (1f - k) - 0.6f * (1f - Mathf.Clamp01(popTime / 0.12f));
                if (k >= 1f) popTime = -1f;
            }
            // sized to the hero's body (measured once), held still: it only follows the hero's feet
            if (!bubbleMeasured) MeasureBubble();
            Vector3 at = center;
            Vector3 scale = Vector3.one * h * 1.18f;
            if (bubbleMeasured && heroSprite != null)
            {
                var foot = heroSprite.transform.position;
                at = foot + new Vector3(bubbleOffset.x * (heroSprite.flipX ? -1f : 1f), bubbleOffset.y, 0f);
                scale = new Vector3(bubbleSize.x / CapsuleAspect, bubbleSize.y, 1f);   // the capsule sprites are 1 unit tall
            }
            foreach (var (r, c, a) in new[] { (bubble, Color.white, 0.9f), (bubbleHex, SkillVfxPlayer.ShieldColor, 0.45f), (bubbleGlow, SkillVfxPlayer.ShieldColor, 0.12f) })
            {
                r.transform.position = at;
                r.transform.localScale = scale * pop;
                SkillVfxPlayer.SetColor(r, c, a);
            }
            if (popTime >= 0f)
            {
                bubbleRing.transform.position = at;
                bubbleRing.transform.localScale = scale * (1f + 0.3f * popK);
                SkillVfxPlayer.SetColor(bubbleRing, Color.white, 1f - popK);
            }
        }

        // stun stars: orbit on a flat ellipse over the head, drawn behind the hero on the far side
        // a statue stands in for the hero (e.g. petrified): the hero's own sprite is hidden while it does
        bool stone = alive && statueOf != null;
        if (stone && statue == null)
        {
            statue = new GameObject("Statue").AddComponent<SpriteRenderer>();
            statue.transform.SetParent(root, false);
        }
        if (statue != null)
        {
            statue.enabled = stone;
            if (stone)
            {
                statue.sprite = statueOf.statueSprite;
                statue.color = statueOf.statueTint;
                statue.flipX = heroSprite != null && heroSprite.flipX;
                statue.sortingLayerID = heroSprite != null ? heroSprite.sortingLayerID : 0;
                statue.sortingOrder = heroOrder;
                statue.transform.localScale = Vector3.one * h / Mathf.Max(0.01f, statue.sprite.bounds.size.y);
                statue.transform.position = feet;
                statue.transform.position += Vector3.up * (feet.y - statue.bounds.min.y);   // stands on the hero's feet whatever its pivot
            }
        }
        if (heroSprite != null && stone != hiddenByStatue) { heroSprite.enabled = !stone; hiddenByStatue = stone; }

        bool showStars = alive && stunned && statueOf == null;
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
