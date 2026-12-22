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
    [Tooltip("The hero's job, top right.")] public RoleBadgeView role;
    [Tooltip("The teams it fights in, one pill under the other.")] public Image[] teamTags;
    public TMP_Text[] teamTexts;
    public GameObject lockedTag;
    public TMP_Text lockedText;
    [Tooltip("Shown on the selected card.")] public GameObject selection;

    /// <summary>The teams the hero is in (HeroDuties: "CAMPAIGN", "ARENA"...), one pill each, top down; null = none.</summary>
    public void ShowTeams(System.Collections.Generic.List<string> teams)
    {
        for (int i = 0; i < teamTags.Length; i++)
        {
            bool on = teams != null && i < teams.Count;
            teamTags[i].gameObject.SetActive(on);
            if (!on) continue;
            teamTexts[i].text = teams[i];
            teamTags[i].color = teams[i] switch
            {
                HeroDuties.Campaign => new Color32(0x2F, 0x4F, 0x7A, 0xFF),
                HeroDuties.ArenaTeam => new Color32(0xB5, 0x6A, 0x14, 0xFF),
                HeroDuties.Unranked or HeroDuties.Ranked => new Color32(0x7A, 0x3F, 0xA8, 0xFF),
                _ => new Color32(0x2E, 0x7D, 0x5B, 0xFF),   // World Map squads and defences
            };
        }
    }
}
