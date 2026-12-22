using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// One skill, built from parts so any hero can use it:
///   Trigger   - when it fires (chance on the hero's turn, a health condition, ...)
///   Targeting - who it hits (enemies / allies / self, one / all, how they are picked)
///   Delivery  - how it looks (melee dash, beam, instant)
///   Actions   - what it does to each target, in order (damage, heal, apply an effect, cleanse, ...)
/// Create and edit skills with Tools > Heroes > Skill Creator. New trigger / action types are plain
/// C# classes deriving from SkillTrigger / SkillAction; the tool lists them automatically.
/// </summary>
[CreateAssetMenu(fileName = "NewSkill", menuName = "Heroes/Skill")]
public class SkillDefinition : ScriptableObject
{
    [Header("Identity")]
    public string displayName = "New Skill";
    [TextArea(2, 5)] public string description;
    public Sprite icon;
    [Tooltip("Color of the skill name popup and log entries.")]
    public Color color = new Color(1f, 0.85f, 0.3f);
    [Tooltip("Unique = the hero's signature slot. Equipable = either of the two equip slots.")]
    public SkillCategory category = SkillCategory.Equipable;
    [Tooltip("Assault / Active / Passive / Command (equipable skills). Used to group them in pickers.")]
    public SkillType type = SkillType.None;

    [Header("When")]
    [SerializeReference] public SkillTrigger trigger = new ChanceTrigger();
    [Tooltip("Rounds the skill stays unavailable after use (0 = can fire again next round).")]
    [Min(0)] public int cooldownRounds;
    [Tooltip("Times it can be used per battle (0 = unlimited).")]
    [Min(0)] public int maxUsesPerBattle;
    [Tooltip("On = uses and 'once' conditions reset at every new 10-round cycle (once per cycle). Off = once per match.")]
    public bool resetsEachCycle = true;

    [Header("Who")]
    public SkillTargeting targeting = new SkillTargeting();

    [Header("How")]
    public SkillDelivery delivery = SkillDelivery.Ranged;
    [Tooltip("Optional extra visual effect (e.g. a shockwave for an Instant area skill).")]
    public SkillVfx vfx = new SkillVfx();

    [Header("What")]
    [SerializeReference] public List<SkillAction> actions = new List<SkillAction>();
    [Tooltip("Optional: an extra always-on effect the hero gets on itself at the start of the battle and of every cycle, " +
             "besides what the trigger does (e.g. Sita's passive reflect).")]
    public StatusEffectDefinition passiveEffect;
    [Tooltip("The passive effect goes to the whole team (while the hero stands), not only to the hero.")]
    public bool passiveForTeam;

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;

    /// <summary>Readable summary generated from the data (shown in the tools).</summary>
    public string Summary()
    {
        var sb = new StringBuilder();
        sb.Append(trigger != null ? trigger.Describe() : "Never triggers");
        if (cooldownRounds > 0) sb.Append($", cooldown {cooldownRounds} round{(cooldownRounds == 1 ? "" : "s")}");
        if (maxUsesPerBattle > 0) sb.Append($", max {maxUsesPerBattle}× per battle");
        sb.Append(".\nTargets ").Append(targeting != null ? targeting.Describe() : "nobody").Append($" ({delivery}).");
        foreach (var a in actions)
            if (a != null) sb.Append("\n• ").Append(a.Describe());
        if (passiveEffect != null) sb.Append("\nPassive: ").Append(passiveEffect.DisplayName).Append(passiveForTeam ? " on all allies, always on" : " on self, always on");
        return sb.ToString();
    }
}
