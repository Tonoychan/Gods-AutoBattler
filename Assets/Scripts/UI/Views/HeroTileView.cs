using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One hero card in the Heroes roster (Assets/UI/Prefabs/Items/HeroTile.prefab).</summary>
public class HeroTileView : MonoBehaviour
{
    public Button button;
    [Tooltip("The rarity-coloured card behind the hero.")] public Image frame;
    [Tooltip("The hero, standing; the card crops their legs.")] public Image face;
    [Tooltip("Optional backdrop behind the hero (unused on rarity cards).")] public Image backdrop;
    public TMP_Text heroName;
    public TMP_Text level;
    [Tooltip("One per rarity step, Common to Mythic.")] public Image[] stars;
    [Tooltip("Green arrow: can star up now.")] public GameObject upBadge;
    [Tooltip("Red dot: enough shards to unlock in the Backpack.")] public GameObject dot;
    public GameObject inTeam;
    public GameObject lockedTag;
    public TMP_Text lockedText;
    [Tooltip("Shown on the selected card.")] public GameObject selection;
}
