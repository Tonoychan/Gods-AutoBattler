using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Lineup scene screen (parchment): formation grid, hero details, roster strip. LineupController fills it in.</summary>
public class LineupView : MonoBehaviour
{
    public Button back;
    public TMP_Text count;
    [Tooltip("Arena / PvP only: copies the campaign team.")] public Button copyCampaign;
    [Tooltip("Which team is edited: Campaign, Unranked, Ranked, Arena (hidden for World Map squads).")] public Button[] modes;
    public Sprite chipOn, chipOff;
    [Tooltip("Speech-bubble messages, placed next to what was tapped.")] public CalloutView callout;
    [Tooltip("The 4x4 formation cells are placed here.")] public RectTransform grid;
    public Sprite cellNormal, cellSelected;

    [Header("Details")]
    [Tooltip("Shown while a hero is picked (from the roster or the grid).")] public GameObject heroPart;
    [Tooltip("Shown when nothing is picked: how to build a team.")] public GameObject emptyPart;
    public AvatarIconView avatar;
    public TMP_Text heroName, heroInfo;
    public RectTransform statsGrid, skillsList;
    public Button remove;

    [Header("Roster")]
    public RectTransform rosterContent;
    public GameObject rosterEmpty;
    [Tooltip("The team's power (Pvp.LineupPower), right end of the roster strip.")] public TMP_Text power;
    [Tooltip("Places the strongest free heroes: tanks in front, ranged at the back; fills empty skill slots.")] public Button auto;
}
