using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Arena tab (Design board "Arena"): you, your defence, hero of the week | challengers, log | ranking.</summary>
public class ArenaPageView : MonoBehaviour
{
    [Header("You")]
    public AvatarIconView you;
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
    [Header("Log")]
    public RectTransform logList;
    public LogRowView logTemplate;
    [Header("Ranking")]
    public ScrollRect boardScroll;
    public RectTransform boardContent;
    public PvpRowView rowTemplate;
    public Button rewards;
}
