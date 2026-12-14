using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The skill details popup (from the Heroes screen), parchment look. Built by HyperCasualKit.MakeSkillPopup.</summary>
public class SkillPopupView : MonoBehaviour
{
    [Tooltip("Null in the parchment popup: only the X closes it.")] public Button dim;
    public Button close;
    public TMP_Text title;
    public Image icon;
    public Image typeChip;
    public TMP_Text typeText, trigger, slotText;
    [Tooltip("Level text, bonus and bar (hidden for a signature skill, which levels with its hero).")] public GameObject levelRoot;
    public TMP_Text levelText, bonusText, signatureNote;
    public UiProgressBar levelBar;
    public TMP_Text effect;
    public Button change, unequip, upgrade;
    public TMP_Text upgradeLabel, upgradeCost;
    public GameObject upgradeCoin;
    public Image upgradeImage;
    public Sprite upgradeOn, upgradeOff;
    public CalloutView callout;
}
