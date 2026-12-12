using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Unranked and Ranked tabs (Design boards "Unranked" / "Ranked"). Fields one tab does not have stay empty:
/// Unranked has the season roster, Ranked has the ELO card and the ladder.
/// </summary>
public class PvpPageView : MonoBehaviour
{
    [Header("Unranked: season roster")]
    public AvatarIconView[] roster;
    public TMP_Text[] rosterNames;
    public TMP_Text rosterNote, rosterTimer;
    public Button seasonSkills;
    public TMP_Text seasonSkillsLabel, rosterTitle;
    [Tooltip("The season button swaps these: hero faces or skill icons.")] public GameObject heroesGroup, skillsGroup;
    public Image[] skillIcons;
    public TMP_Text[] skillNames;
    [Tooltip("Lock badge on a season skill you don't own.")] public GameObject[] skillLocks;
    [Header("Ranked: season roster popup")]
    public Button openSeason, closeSeason, rewards;
    public GameObject seasonPopup;
    [Header("Locked until the Town Hall level")]
    public GameObject lockedCover;
    public TMP_Text lockedText;
    [Header("Lineup")]
    public AvatarIconView[] lineup;
    public TMP_Text lineupPower, lineupNote;
    public Button setLineup;
    [Header("Play")]
    public Button findMatch;
    public Button tournament;
    public TMP_Text tournamentLabel;
    public GameObject tournamentStatus;
    public TMP_Text tournamentStatusText;
    [Header("Log")]
    public RectTransform logList;
    public LogRowView logTemplate;
    [Header("Ranked: ELO and ladder")]
    public TMP_Text elo, eloRank;
    public ScrollRect ladderScroll;
    public RectTransform ladderContent;
    public PvpRowView rowTemplate;
    [Tooltip("Ranked: ranks 1-3 on the podium, index 0 = 1st. The ladder below starts at 4th.")] public PvpRowView[] podium;
}
