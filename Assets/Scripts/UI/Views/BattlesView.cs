using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Battles tab of the Profile popup: filters and the fights on the left, the open one on the right, and the
/// battle log window. Built by HyperCasualKit.MakeBattles; BattlesPage fills it in.</summary>
public class BattlesView : MonoBehaviour
{
    [Header("Filters: All, Campaign, Arena, PvP, World")]
    public Button[] filters;
    public Image[] filterImages;
    public TMP_Text[] filterLabels;

    [Header("List")]
    public ScrollRect scroll;
    public BattleRowView rowTemplate;
    public GameObject empty;
    [Tooltip("As BattleEntry.Mode: Campaign, Arena, PvP, World, Alliance.")] public Sprite[] modeIcons;

    [Header("Open fight")]
    public GameObject detail;
    public Image chip;
    public TMP_Text chipText, meta, title, delta;
    [Tooltip("A rally: one button per squad.")] public GameObject squadRow;
    public Button[] squads;
    public Image[] squadImages;
    public TMP_Text[] squadLabels;
    [Tooltip("Yours, then theirs.")] public TMP_Text[] sideNames, sidePowers;
    [Tooltip("5 of yours, then 5 of theirs.")] public BattleHeroView[] heroes;
    public GameObject buttons, note;
    public Button log, watch;
    public TMP_Text noteText;

    [Header("Battle log window")]
    public GameObject logPopup;
    public Button logClose;
    public Image logChip;
    public TMP_Text logChipText, logTitle;
    public ScrollRect logScroll;
    public BattleRoundView roundTemplate;
}
