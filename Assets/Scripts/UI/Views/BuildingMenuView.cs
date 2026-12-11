using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Open / Upgrade buttons over a tapped Town building. BuildingMenu fills it in and moves it.</summary>
public class BuildingMenuView : MonoBehaviour
{
    [Tooltip("Invisible full-screen catcher: a tap anywhere else closes the buttons.")]
    public Button catcher;
    public RectTransform group;
    public Button open, upgrade;
    public Image openIcon, upgradeIcon;
    public TMP_Text openLabel, upgradeLabel;
    public GameObject readyDot;
    [Tooltip("Button faces: Open (teal), Upgrade (gold), locked / max level (grey).")]
    public Sprite openSprite, upgradeSprite, offSprite;
}
