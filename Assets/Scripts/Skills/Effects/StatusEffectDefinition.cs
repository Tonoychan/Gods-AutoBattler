using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// A buff or debuff (Burn, Poison, Regeneration, Attack Up, Stun, ...), built from components:
/// stat modifiers, damage / heal over time, skip turn... Lasts a number of rounds and ticks at the end
/// of every round. Re-applying it refreshes the duration. Shown as a badge next to the hero's name
/// with the rounds left. Create and edit with Tools > Heroes > Skill Creator (Status Effects tab).
/// </summary>
[CreateAssetMenu(fileName = "NewStatusEffect", menuName = "Heroes/Status Effect")]
public class StatusEffectDefinition : ScriptableObject
{
    [Header("Identity")]
    public string displayName = "New Effect";
    [TextArea(2, 4)] public string description;
    public EffectKind kind = EffectKind.Debuff;

    [Header("Badge")]
    [Tooltip("Optional. Without an icon the badge shows the short label on the color.")]
    public Sprite icon;
    [Tooltip("2-3 letters shown on the badge when there is no icon (e.g. BRN).")]
    public string shortLabel = "EFF";
    public Color color = new Color(0.9f, 0.4f, 0.2f);

    [Header("Behaviour")]
    [Min(1)] public int defaultDuration = 2;
    [Tooltip("Never counts down: stays until the fight ends, it is removed, or it is used up.")]
    public bool lastsWholeFight;
    [Tooltip("1 = re-applying only refreshes the duration. Higher = each application adds a stack (up to this), " +
             "multiplying the effect's numbers; the duration refreshes too.")]
    [Min(1)] public int maxStacks = 1;
    [Tooltip("Stun, silence, disarm, confuse...: can be resisted (e.g. Unshakable).")]
    public bool isControl;
    [Tooltip("The round counter only goes down on rounds where the hero had a turn while affected, so a 1-round " +
             "silence / disarm / blind always costs one turn even when applied after the hero acted.")]
    public bool countsTurns;
    [Tooltip("Off = cleanse, dispel and purge can't remove it (passive skills).")]
    public bool removable = true;
    [Tooltip("Auras: the effect ends on everyone when the hero who applied it is defeated.")]
    public bool endsWhenCasterFalls;

    [Header("Look")]
    [Tooltip("Optional particle prefab that bursts on the hero when the effect is applied.")]
    public GameObject applyVfx;
    [Min(0.05f)] public float applyVfxSize = 0.35f;
    [SerializeReference] public List<StatusEffectComponent> components = new List<StatusEffectComponent>();

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public string ColoredName => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{DisplayName}</color>";

    public string Summary()
    {
        var sb = new StringBuilder();
        sb.Append(kind).Append(lastsWholeFight ? ", lasts the whole fight" : $", {defaultDuration} round{(defaultDuration == 1 ? "" : "s")} by default");
        sb.Append(maxStacks > 1 ? $", stacks up to {maxStacks}." : ", refreshes when re-applied.");
        foreach (var c in components)
            if (c != null) sb.Append("\n• ").Append(c.Describe());
        return sb.ToString();
    }
}
