using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Arena tab (Design board "Arena"): you, your defence, hero of the week | challengers, log | ranking.</summary>
public class ArenaPageView : MonoBehaviour
{
    [Header("You")]
    public AvatarIconView you;
    [Tooltip("Shown until the Town Hall unlocks the Arena.")] public GameObject lockedCover;
    public TMP_Text lockedText;
    public TMP_Text youName, youRank;
    public Image[] attackPips;
    [Header("Defence")]
    public AvatarIconView[] defence;
    public TMP_Text defencePower, defenceWarning;
    public Button setLineup;
    [Header("Hero of the week")]
    public Image heroArt;
    public TMP_Text heroName, heroNote;
    [Header("Challengers")]
    public RivalCardView[] rivals;
    public TMP_Text rivalsEmpty;
    [Tooltip("Three other challengers.")] public Button reroll;
    [Header("Log")]
    public RectTransform logList;
    public LogRowView logTemplate;
    [Header("Ranking")]
    public ScrollRect boardScroll;
    public RectTransform boardContent;
    public PvpRowView rowTemplate;
    [Tooltip("Ranks 1-3 on the podium, index 0 = 1st. The list below starts at 4th.")] public PvpRowView[] podium;
    public Button rewards;
}
