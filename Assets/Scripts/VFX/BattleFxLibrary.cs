using UnityEngine;

/// <summary>
/// The particle prefabs and sounds the battle plays on its own (hits, crits, deaths, victory...).
/// One asset at Resources/BattleFxLibrary, edited in the Inspector: swap any prefab or clip, or clear a slot
/// to turn that effect off. Sizes are multiples of the hero's height.
/// </summary>
[CreateAssetMenu(fileName = "BattleFxLibrary", menuName = "Heroes/Battle FX Library")]
public class BattleFxLibrary : ScriptableObject
{
    [Header("Hits (on the hero that is hit)")]
    public GameObject physicalHit;
    public GameObject magicalHit;
    [Tooltip("Extra burst on a critical hit (plays with the physical / magical hit).")]
    public GameObject criticalHit;
    [Tooltip("Comic-book words for critical hits; one is picked at random.")]
    public GameObject[] criticalWords;
    [Range(0f, 1f)] public float criticalWordChance = 0.6f;
    public GameObject dodge;
    [Tooltip("Hit fully soaked by a shield.")]
    public GameObject shieldHit;
    [Tooltip("Damage from a status effect (burn, poison...).")]
    public GameObject effectTick;
    [Min(0.05f)] public float hitSize = 0.3f;
    [Tooltip("Magical hit size relative to Hit Size (its glow is bigger than the physical burst).")]
    [Min(0.05f)] public float magicalScale = 0.75f;
    [Min(0.05f)] public float criticalSize = 0.45f;
    [Min(0.05f)] public float wordSize = 0.35f;

    [Header("Skills")]
    [Tooltip("Slam at the caster's feet when a shockwave skill goes off.")]
    public GameObject shockwaveSlam;
    [Min(0.05f)] public float slamSize = 0.5f;
    [Tooltip("Rising sparkles on a heal (plays with the built-in heal glow).")]
    public GameObject heal;
    [Min(0.05f)] public float healSize = 0.3f;
    [Tooltip("Soft sparkles on a hero when a debuff is removed from it (user pick D, 2026-12-30).")]
    public GameObject cleanse;
    [Min(0.01f)] public float cleanseSize = 0.11f;
    [Tooltip("Rain over the whole battlefield (SkillVfxStyle.FieldRain, e.g. Tidal Wave).")]
    public GameObject fieldRain;
    [Tooltip("Size of each rain patch, as a share of a hero's height (patches are laid side by side across the field).")]
    [Min(0.01f)] public float fieldRainSize = 0.3f;

    [Header("Death & summons")]
    public GameObject death;
    [Min(0.05f)] public float deathSize = 0.4f;
    [Tooltip("Knock-down options (BattleFx.DeathStyle): a quick dust puff, a magic poof and a star flash.")]
    public GameObject koDust;
    public GameObject koMagicPoof;
    public GameObject koStarFlash;
    [Min(0.05f)] public float koSize = 0.35f;
    public GameObject summonVanish;
    [Min(0.05f)] public float vanishSize = 0.35f;

    [Header("Victory (over the winning team)")]
    public GameObject victoryConfetti;
    [Min(0.05f)] public float confettiSize = 0.35f;
    public GameObject victoryFirework;
    [Min(0.05f)] public float fireworkSize = 0.5f;
    [Min(0)] public int fireworkCount = 3;

    [Header("Sounds")]
    [Range(0f, 1f)] public float volume = 0.6f;
    public AudioClip meleeSwing;
    public AudioClip beamCharge;
    public AudioClip beamFire;
    public AudioClip[] physicalHits;
    public AudioClip magicalHitSound;
    public AudioClip criticalHitSound;
    public AudioClip dodgeSound;
    public AudioClip shieldBreakSound;
    public AudioClip healSound;
    public AudioClip buffSound;
    public AudioClip debuffSound;
    public AudioClip skillCastSound;
    public AudioClip shockwaveSound;
    public AudioClip deathSound;
    public AudioClip victorySound;

    [Header("UI sounds")]
    [Range(0f, 1f)] public float uiVolume = 0.5f;
    public AudioClip uiClick;
    public AudioClip uiHover;

    static BattleFxLibrary instance;
    static bool looked;

    /// <summary>The library in Resources (null if there is none: then no effects or sounds play).</summary>
    public static BattleFxLibrary Instance
    {
        get
        {
            if (instance == null && !looked)
            {
                instance = Resources.Load<BattleFxLibrary>("BattleFxLibrary");
                looked = true;
            }
            return instance;
        }
    }

    void OnEnable() { if (instance == null) instance = this; }

#if UNITY_EDITOR
    [UnityEditor.InitializeOnEnterPlayMode]
    static void ResetStatics() { instance = null; looked = false; }
#endif
}
