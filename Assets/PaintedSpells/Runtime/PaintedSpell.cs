using UnityEngine;

namespace PaintedSpells
{
    public enum Anchor { Center, Bottom, Left }

    /// <summary>
    /// Sits on every spell prefab. The Animator plays the clip on enable; one-shot spells remove themselves when it ends.
    /// Cast one from code with <c>PaintedSpell.Cast(prefab, position)</c>.
    /// The Look settings recolour the spell live (in the editor too): hue shift, saturation, brightness, tint, blending.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer), typeof(Animator))]
    public class PaintedSpell : MonoBehaviour
    {
        [Tooltip("Length of the animation in seconds (filled in by the importer).")]
        public float duration = 1f;
        [Tooltip("Where the pivot sits: Center = impact point, Bottom = ground point, Left = caster's hand (beams, breaths).")]
        public Anchor anchor;
        [Tooltip("Loops forever (auras, walls). One-shot spells ignore this.")]
        public bool loop;
        [Tooltip("Destroy the object when a one-shot spell has finished.")]
        public bool destroyWhenDone = true;
        [Tooltip("Playback speed, 1 = 30 fps.")]
        public float speed = 1f;

        [Header("Look")]
        [Tooltip("Rotate the hue in degrees: a fire spell at 180 turns icy blue, at 90 poison green, at -60 violet.")]
        [Range(-180, 180)] public float hueShift = 0;
        [Tooltip("0 = grey, 1 = as painted, 2 = more vivid.")]
        [Range(0, 2)] public float saturation = 1;
        [Tooltip("Glow strength: below 1 dims, above 1 brightens.")]
        [Range(0, 3)] public float brightness = 1;
        [Tooltip("Colour to tint towards (used with Tint Amount).")]
        public Color tint = Color.white;
        [Tooltip("0 = no tint, 1 = fully tinted to the colour above (keeps the light and shade).")]
        [Range(0, 1)] public float tintAmount = 0;
        [Tooltip("Additive blending glows over dark scenes; off = normal alpha, better over bright backgrounds.")]
        public bool additive = false;
        [Tooltip("Mirror the spell to cast the other way.")]
        public bool flipX = false;

        MaterialPropertyBlock block;
        float age;

        public static PaintedSpell Cast(PaintedSpell prefab, Vector3 position, float scale = 1f)
        {
            var s = Instantiate(prefab, position, Quaternion.identity);
            s.transform.localScale = Vector3.one * scale;
            return s;
        }

        /// <summary>Cast with a different colour: hue shift in degrees (e.g. 180 for the opposite colour).</summary>
        public static PaintedSpell Cast(PaintedSpell prefab, Vector3 position, float scale, float hueShift)
        {
            var s = Cast(prefab, position, scale);
            s.hueShift = hueShift;
            s.ApplyLook();
            return s;
        }

        void OnEnable()
        {
            age = 0;
            GetComponent<Animator>().speed = speed;
            ApplyLook();
        }

        void OnValidate() => ApplyLook();

        /// <summary>Pushes the Look settings to the renderer. Call after changing them from code.</summary>
        public void ApplyLook()
        {
            var sr = GetComponent<SpriteRenderer>();
            if (!sr) return;
            var m = Resources.Load<Material>(additive ? "PaintedSpellAdditive" : "PaintedSpellNormal");   // Unity caches loaded resources
            if (m && sr.sharedMaterial != m) sr.sharedMaterial = m;
            sr.flipX = flipX;
            if (block == null) block = new MaterialPropertyBlock();
            sr.GetPropertyBlock(block);
            block.SetFloat("_Hue", hueShift);
            block.SetFloat("_Saturation", saturation);
            block.SetFloat("_Brightness", brightness);
            block.SetColor("_Tint", tint);
            block.SetFloat("_TintAmount", tintAmount);
            sr.SetPropertyBlock(block);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (loop || !destroyWhenDone) return;
            age += Time.deltaTime * speed;
            if (age >= duration) Destroy(gameObject);
        }
    }
}
