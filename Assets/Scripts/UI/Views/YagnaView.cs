using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Yagna Altar (prefab built by Tools > UI > Parchment > Rebuild Yagna Altar; approved board "Yagna Altar:
/// blessings"): the Altar card and one card per blessing. Driven by YagnaScreen.
/// </summary>
public class YagnaView : MonoBehaviour
{
    public Button back;
    public TMP_Text food, wood, stone;
    public TMP_Text levelPill, length, strength, next;
    public Image picture;
    public YagnaCardView[] cards;
    [Header("Look")]
    public Color cardColor = Color.white, activeColor = Color.white, edgeColor = Color.white, activeEdge = Color.white;
    public Color discColor = Color.white, activeDisc = Color.white, rimColor = Color.white, activeRim = Color.white;
    public Color inkColor = Color.black, badInk = Color.red;
    public Sprite goldSprite, disabledSprite;
    public CalloutView callout;
}
