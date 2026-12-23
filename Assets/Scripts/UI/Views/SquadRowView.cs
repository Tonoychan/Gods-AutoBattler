using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One World Map squad in the HUD's Squads panel: name, power, heroes (down ones with a heal button), Edit, Auto and March.</summary>
public class SquadRowView : MonoBehaviour
{
    public TMP_Text title, power, status;
    public AvatarIconView[] faces;
    [Tooltip("Per face: the DOWN ribbon, the time left, and the gold button that heals that hero.")]
    public GameObject[] downMarks;
    public TMP_Text[] downTimers, healCosts;
    public Button[] heals;
    [Tooltip("Per face: the hero is training or on a pilgrimage.")]
    public GameObject[] dutyTags;
    public TMP_Text[] dutyTexts;
    public Button edit, auto, march;
    public TMP_Text marchLabel;
    [Tooltip("Shown a few seconds when March is tapped on a squad with a down hero.")]
    public GameObject marchCallout;
    [Tooltip("Everything but the title: hidden while the march slot is locked.")]
    public GameObject content;
    [Tooltip("Lock icon and text, shown while the march slot is locked.")]
    public GameObject locked;
    public TMP_Text lockedText;
}
