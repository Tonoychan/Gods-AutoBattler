using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The overhead HUD of a hero: name above a health bar, plus floating damage numbers.
/// Bar color: green 60-100%, yellow 30-59%, red below 30%.
/// </summary>
public class HeroHUD : MonoBehaviour
{
    [Header("Source")]
    [SerializeField] Hero hero;
    [SerializeField] HeroHealth health;

    [Header("Widgets")]
    [SerializeField] TMP_Text nameText;
    [Tooltip("Fill of the bar. Its width follows health (anchorMax.x).")]
    [SerializeField] RectTransform fill;
    [SerializeField] Image fillImage;
    [Tooltip("Pale bar behind the fill that catches up after a hit, showing the chunk just lost.")]
    [SerializeField] RectTransform trail;
    [Tooltip("Optional '80 / 100' label on the bar.")]
    [SerializeField] TMP_Text valueText;
    [Tooltip("Optional strip on the bar showing shield points (width = shield / max health).")]
    [SerializeField] RectTransform shieldFill;
    [SerializeField] Color shieldColor = new Color(0.62f, 0.85f, 1f);

    [Header("Colors")]
    [SerializeField] Color highColor = new Color(0.30f, 0.85f, 0.32f);   // 60-100%
    [SerializeField] Color midColor  = new Color(0.98f, 0.82f, 0.18f);   // 30-59%
    [SerializeField] Color lowColor  = new Color(0.92f, 0.22f, 0.20f);   // below 30%
    [Range(0, 100)] [SerializeField] int highThreshold = 60;
    [Range(0, 100)] [SerializeField] int midThreshold = 30;

    [Header("Placement")]
    [Tooltip("Sprite whose flipX tells which way the hero faces. The HUD's X position mirrors with it, " +
             "so it stays centered over art that isn't centered on its pivot.")]
    [SerializeField] SpriteRenderer facingSource;
    [Tooltip("HUD local X when facing right (mirrored when facing left).")]
    [SerializeField] float offsetX = -0.53f;

    [Header("Bar motion")]
    [SerializeField] float fillSpeed = 4f;
    [SerializeField] float trailDelay = 0.35f;
    [SerializeField] float trailSpeed = 1.2f;
    [SerializeField] bool hideOnDeath = true;

    [Header("Damage numbers")]
    [SerializeField] DamageNumber damageNumberPrefab;
    [Tooltip("Where numbers spawn, relative to the hero (world units).")]
    [SerializeField] Vector3 numberOffset = new Vector3(0f, 2.2f, 0f);
    [SerializeField] Color physicalColor = Color.white;
    [SerializeField] Color magicalColor  = new Color(0.55f, 0.85f, 1f);
    [SerializeField] Color critColor     = new Color(1f, 0.62f, 0.12f);
    [SerializeField] Color dodgeColor    = new Color(0.75f, 0.75f, 0.75f);
    [SerializeField] Color healColor     = new Color(0.4f, 1f, 0.45f);
    [SerializeField] float critSize = 1.5f;
    [Tooltip("Skill name popups: height above the HUD (world units) and size.")]
    [SerializeField] float calloutHeight = 0.45f;
    [SerializeField] float calloutSize = 0.7f;

    float shown = 1f, trailValue = 1f, trailWait;
    readonly Stack<DamageNumber> pool = new Stack<DamageNumber>();

    void Reset()
    {
        hero = GetComponentInParent<Hero>();
        health = GetComponentInParent<HeroHealth>();
    }

    // Edit-mode preview: show the hero's name and keep the HUD over the body while you work.
    void OnValidate()
    {
        if (Application.isPlaying) return;
        if (hero == null) hero = GetComponentInParent<Hero>();
        if (nameText != null && hero != null && nameText.text != hero.DisplayName) nameText.text = hero.DisplayName;
        var p = transform.localPosition;
        if (!Mathf.Approximately(p.x, OffsetX * Facing)) { p.x = OffsetX * Facing; transform.localPosition = p; }
    }

    /// <summary>The hero definition's HUD offset, or this component's when there is no definition.</summary>
    float OffsetX => hero != null && hero.Definition != null ? hero.Definition.hudOffsetX : offsetX;

    void Awake()
    {
        if (hero == null) hero = GetComponentInParent<Hero>();
        if (health == null) health = GetComponentInParent<HeroHealth>();
    }

    void OnEnable()
    {
        if (hero != null) hero.Initialized += Refresh;
        if (health == null) return;
        health.HealthChanged += OnHealthChanged;
        health.Damaged += OnDamaged;
        health.Healed += OnHealed;
    }

    void OnDisable()
    {
        if (hero != null) hero.Initialized -= Refresh;
        if (health == null) return;
        health.HealthChanged -= OnHealthChanged;
        health.Damaged -= OnDamaged;
        health.Healed -= OnHealed;
    }

    void Start()
    {
        Refresh();
        Prewarm(3);
    }

    /// <summary>Damage numbers and skill names made ready before the fight, while the scene loads: the first one was made mid-fight
    /// (its text object, font and mesh: a ~5 ms stall at the first skill; profiler 2026-12-27).</summary>
    void Prewarm(int count)
    {
        if (damageNumberPrefab == null) return;
        for (int i = pool.Count; i < count; i++)
        {
            var n = Instantiate(damageNumberPrefab);
            n.Text.text = "Skill 1,234";   // its glyphs and mesh, once
            n.Text.ForceMeshUpdate();
            n.gameObject.SetActive(false);
            pool.Push(n);
        }
    }

    /// <summary>Shows the HUD again (it hides on death) and snaps it to the hero's current state.</summary>
    public void ResetView()
    {
        CancelInvoke(nameof(Hide));
        gameObject.SetActive(true);
        Refresh();
    }

    /// <summary>Snaps name, bar and label to the hero's current state (no animation).</summary>
    public void Refresh()
    {
        if (nameText != null && hero != null) nameText.text = hero.DisplayName;
        shown = trailValue = health != null ? health.Normalized : 1f;
        Apply(shown);
        UpdateValueText();
    }

    void Update()
    {
        if (health == null) return;
        float target = health.Normalized;
        // at rest (bars caught up, nothing changed): touch nothing, so this hero's HUD canvas doesn't rebuild every frame
        if (!dirty && shown == target && trailValue == target) return;
        dirty = false;

        shown = Mathf.MoveTowards(shown, target, fillSpeed * Time.deltaTime);

        if (trailValue < target) trailValue = target;          // healing: trail jumps up
        else if (trailValue > target)
        {
            if (trailWait > 0f) trailWait -= Time.deltaTime;
            else trailValue = Mathf.MoveTowards(trailValue, target, trailSpeed * Time.deltaTime);
        }

        Apply(shown);
    }

    bool dirty = true;   // health or shield changed since the bars were last drawn

    void LateUpdate()
    {
        var p = transform.localPosition;
        float x = OffsetX * Facing;
        if (p.x == x) return;
        p.x = x;
        transform.localPosition = p;
    }

    float Facing => facingSource != null && facingSource.flipX ? -1f : 1f;

    // ---------------- Events ----------------

    void OnHealthChanged(int current, int max)
    {
        trailWait = trailDelay;
        dirty = true;
        UpdateValueText();
        if (current <= 0 && hideOnDeath) Invoke(nameof(Hide), trailDelay + 1f / Mathf.Max(0.01f, trailSpeed));
    }

    void OnDamaged(DamageResult result)
    {
        if (result.dodged) { SpawnNumber("MISS", dodgeColor, 0.85f); return; }
        if (result.immune) { SpawnNumber("IMMUNE", ImmuneColor, 0.85f); return; }
        if (result.absorbed > 0 && result.absorbed >= result.amount) { SpawnNumber(result.amount.ToString(), shieldColor, 0.9f); return; }
        if (result.sourceEffect != null) { SpawnNumber(result.amount.ToString(), result.sourceEffect.color, 0.85f); return; }
        if (result.critical) { SpawnNumber(result.amount + "!", critColor, critSize); return; }
        SpawnNumber(result.amount.ToString(), result.type == DamageType.Magical ? magicalColor : physicalColor, 1f);
    }

    public static readonly Color ImmuneColor = new Color(1f, 0.85f, 0.4f);   // gold

    void OnHealed(int amount) => SpawnNumber("+" + amount, healColor, 1f);

    // ---------------- Visuals ----------------

    [Header("Team colour")]
    [Tooltip("On: the bar is the team's colour (yours green, enemies red) instead of following the health left.")]
    [SerializeField] bool teamColours = true;
    [SerializeField] Color playerColor = new Color(0.37f, 0.83f, 0.57f);
    [SerializeField] Color enemyColor = new Color(0.88f, 0.27f, 0.23f);
    bool? playerSide;

    /// <summary>Which team this hero is on (sets the bar colour).</summary>
    public void SetSide(bool player)
    {
        playerSide = player;
        dirty = true;
        Apply(shown);
    }

    /// <summary>Color for a health fraction (0..1), using the whole-percent thresholds.</summary>
    public Color ColorFor(float normalized)
    {
        int percent = Mathf.CeilToInt(normalized * 100f - 0.0001f);   // 59.5% -> 60, never shows 0 while alive
        if (percent >= highThreshold) return highColor;
        if (percent >= midThreshold) return midColor;
        return lowColor;
    }

    void Apply(float value)
    {
        if (fill != null) SetWidth(fill, value);
        if (trail != null) SetWidth(trail, trailValue);
        if (shieldFill != null)
        {
            float s = health != null && health.Max > 0 ? (float)health.Shield / health.Max : 0f;
            SetWidth(shieldFill, s);
            shieldFill.gameObject.SetActive(s > 0f);
        }
        if (fillImage != null)
        {
            // color follows the real health, not the animated width, so it flips the moment you cross a threshold
            float real = health != null ? health.Normalized : value;
            // summons are never told their side: they face the enemy, so their facing says which team they're on
            bool? side = playerSide ?? (facingSource != null ? !facingSource.flipX : (bool?)null);
            fillImage.color = teamColours && side.HasValue ? (side.Value ? playerColor : enemyColor) : ColorFor(real);
            fillImage.enabled = value > 0.0001f;
        }
    }

    static void SetWidth(RectTransform rt, float value)
    {
        var max = rt.anchorMax;
        max.x = Mathf.Clamp01(value);
        rt.anchorMax = max;
    }

    void UpdateValueText()
    {
        if (valueText != null && health != null)
            valueText.text = health.Max >= HeroHealth.Endless ? $"-{health.Max - health.Current:N0}" : $"{health.Current} / {health.Max}" +
                             (health.Shield > 0 ? $" <color=#{ColorUtility.ToHtmlStringRGB(shieldColor)}>+{health.Shield}</color>" : "");
    }

    void Hide() => gameObject.SetActive(false);

    // ---------------- Damage numbers ----------------

    /// <summary>Floating text above the name, e.g. the name of a skill being used.</summary>
    public void ShowCallout(string text, Color color)
    {
        if (!isActiveAndEnabled || BattleVisuals.Quiet) return;
        var pos = transform.position + Vector3.up * calloutHeight;
        var cam = Camera.main;
        if (cam != null && cam.orthographic)
        {
            // keep the whole popup on screen (rough width: ~0.3 world units per bold character at size 1)
            float halfText = text.Length * 0.3f * calloutSize * 0.5f + 0.3f;
            float halfView = cam.orthographicSize * cam.aspect;
            float cx = cam.transform.position.x;
            pos.x = Mathf.Clamp(pos.x, cx - halfView + halfText, cx + halfView - halfText);
        }
        Spawn(pos, text, color, calloutSize);
    }

    void SpawnNumber(string label, Color color, float size)
    {
        if (BattleVisuals.Quiet) return;
        var offset = numberOffset;
        offset.x = (OffsetX + numberOffset.x) * Facing;   // numberOffset.x is relative to the HUD's offset
        Spawn((hero != null ? hero.transform.position : transform.position) + offset, label, color, size);
    }

    void Spawn(Vector3 origin, string label, Color color, float size)
    {
        if (damageNumberPrefab == null) return;
        var n = pool.Count > 0 ? pool.Pop() : Instantiate(damageNumberPrefab);
        if (n == null) n = Instantiate(damageNumberPrefab);   // pooled one was destroyed (scene change)
        n.Play(origin, label, color, size, pool.Push);
    }

    void OnDestroy()
    {
        while (pool.Count > 0)
        {
            var n = pool.Pop();
            if (n != null) Destroy(n.gameObject);
        }
    }
}
