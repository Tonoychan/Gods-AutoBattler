using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A hero's role as a coloured round badge with its icon (Tank, Healer, Support, Attacker), and optionally its name
/// with the attack style.</summary>
public class RoleBadgeView : MonoBehaviour
{
    public Image back, icon;
    [Tooltip("Optional: \"Tank · Melee · Physical\".")] public TMP_Text label;

    public static Color ColorOf(HeroRole role) => role switch
    {
        HeroRole.Tank => new Color32(0x2F, 0x6F, 0xB8, 0xFF),
        HeroRole.Healer => new Color32(0x2F, 0x8F, 0x52, 0xFF),
        HeroRole.Support => new Color32(0x8A, 0x4F, 0xC0, 0xFF),
        _ => new Color32(0xC8, 0x41, 0x34, 0xFF),
    };

    public void Show(HeroDefinition hero)
    {
        gameObject.SetActive(hero != null);
        if (hero == null) return;
        back.color = ColorOf(hero.role);
        icon.sprite = UiTheme.Instance.roleIcons[(int)hero.role];
        if (label != null)
            label.text = $"{hero.role} · {(hero.attackStyle == HeroAttackStyle.RangedOnly ? "Ranged" : "Melee")} · {(hero.Magical ? "Magical" : "Physical")}";
    }
}
