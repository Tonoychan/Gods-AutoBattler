using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One hero on the end-of-battle screen: portrait, name (MVP tag), damage dealt and XP gained.</summary>
public class BattleResultRowView : MonoBehaviour
{
    public Image background, frame, face;
    public TMP_Text heroName, damage, xp;
    public UiProgressBar damageBar, levelBar;
    [Tooltip("Card frames by rarity: Common, Uncommon, Rare, Epic, Legendary, Mythic.")]
    public Sprite[] rarityFrames;
    public Color normalRow = new Color(0.984f, 0.965f, 0.925f), mvpRow = new Color(1f, 0.957f, 0.839f);
}
