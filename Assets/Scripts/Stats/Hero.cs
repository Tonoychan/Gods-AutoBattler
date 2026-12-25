using System;
using UnityEngine;

/// <summary>
/// A hero (or enemy) in the scene. Everything comes from the HeroDefinition; an instance can
/// override its name, stats and max health (e.g. a tougher enemy using the same hero),
/// either in the Inspector or from code with Initialize().
/// </summary>
public class Hero : MonoBehaviour
{
    [SerializeField] HeroDefinition definition;

    [Header("Per-instance overrides (e.g. enemies)")]
    [Tooltip("Shown instead of the definition's name when not empty.")]
    [SerializeField] string nameOverride;
    [Tooltip("Use the Max Health and Stats below instead of the definition's.")]
    [SerializeField] bool useCustomStats;
    [SerializeField, Min(1)] int customMaxHealth = 100;
    [Tooltip("Runtime stats. Mirrors the definition unless Use Custom Stats is on.")]
    [SerializeField] HeroStats stats = new HeroStats(10, 5, 10, 5, 10, 5);

    [Header("Parts")]
    [SerializeField] Transform visual;
    [SerializeField] Transform firePoint;

    /// <summary>Raised after Initialize() changes the hero (HUD refreshes its name/bar).</summary>
    public event Action Initialized;

    public HeroDefinition Definition => definition;
    public string DisplayName =>
        !string.IsNullOrEmpty(nameOverride) ? nameOverride : definition != null ? definition.displayName : name;
    /// <summary>Max health before buffs (definition or custom value).</summary>
    public int BaseMaxHealth => useCustomStats || definition == null ? customMaxHealth : Mathf.Max(1, definition.maxHealth);
    /// <summary>Max health including max-HP buffs (e.g. Royal Blessing).</summary>
    public int MaxHealth
    {
        get
        {
            float bonus = modifier is HeroStatusEffects fx ? fx.MaxHealthPercent : 0f;
            return bonus == 0f ? BaseMaxHealth : Mathf.Max(1, CombatFormulas.Round(BaseMaxHealth * (1f + bonus / 100f)));
        }
    }
    public bool UsesCustomStats => useCustomStats;
    public Transform Visual => visual;

    /// <summary>The hero's level in this fight, for the battle log and its record; 0 = not known (test fighters).</summary>
    public int Level { get; set; }

    /// <summary>Stats before buffs/debuffs (definition or custom stats).</summary>
    public HeroStats BaseStats => stats;
    /// <summary>The hero's current stats, including active buffs and debuffs.</summary>
    public HeroStats Stats => modifier != null ? modifier.ModifyStats(stats) : stats;
    public int GetStat(HeroStatType type) => Stats.Get(type);
    /// <summary>Changes a base stat.</summary>
    public void SetStat(HeroStatType type, int value) => stats.Set(type, value);

    IHeroStatModifier modifier;

    void Awake()
    {
        modifier = GetComponent<IHeroStatModifier>();
        ApplyDefinition();
    }

    /// <summary>
    /// Sets up this hero at runtime, e.g. right after Instantiate in a spawner.
    /// Leave customStats / maxHealth null to use the definition's values.
    /// </summary>
    public void Initialize(HeroDefinition def, HeroStats? customStats = null, int? maxHealth = null, string displayName = null)
    {
        definition = def;
        nameOverride = displayName;
        useCustomStats = customStats.HasValue || maxHealth.HasValue;
        stats = customStats ?? (def != null ? def.baseStats : stats);
        customMaxHealth = Mathf.Max(1, maxHealth ?? (def != null ? def.maxHealth : customMaxHealth));
        ApplyDefinition();

        var health = GetComponent<HeroHealth>();
        if (health != null) health.ResetHealth();
        Initialized?.Invoke();
    }

    /// <summary>Copies stats (unless overridden) and the look (scale, fire point, sprite) from the definition.</summary>
    public void ApplyDefinition()
    {
        if (definition == null) return;
        if (!useCustomStats) stats = definition.baseStats;

        if (visual != null)
        {
            visual.localScale = Vector3.one * definition.visualScale;
            var animator = visual.GetComponent<HeroSpriteAnimator>();
            if (animator != null) animator.Refresh();
            var sr = visual.GetComponent<SpriteRenderer>();
            if (sr != null && !Application.isPlaying && definition.PreviewSprite != null) sr.sprite = definition.PreviewSprite;
        }
        if (firePoint != null) firePoint.localPosition = definition.firePoint;
    }

    void OnValidate()
    {
        // Mirror the definition in the Inspector so what you see is what you get.
        if (definition != null && !useCustomStats) stats = definition.baseStats;
    }
}

/// <summary>Something that changes a hero's stats on top of its base stats (status effects, later equipment...).</summary>
public interface IHeroStatModifier
{
    HeroStats ModifyStats(HeroStats baseStats);
}