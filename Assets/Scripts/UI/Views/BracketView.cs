using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The tournament bracket (Design board "Bracket"): 8 quarterfinal seats, 4 semifinal, 2 final, then the champion.
/// Seats are numbered as Pvp.Picture().cards (0-7 quarters, 8-11 semis, 12-13 final, 14 champion).
/// </summary>
public class BracketView : MonoBehaviour
{
    public Button back;
    public TMP_Text title, subtitle, status;
    public BracketSeatView[] seats;
    [Tooltip("Connector pieces; wireMatch says which match (0-6) each piece leads out of.")]
    public Image[] wires;
    public int[] wireMatch;
    [Header("Champion")]
    public AvatarIconView championFace;
    public TMP_Text championName, championNote;
    public GameObject championTrophy;
    [Header("Buttons")]
    public GameObject actions;
    public Button giveUp, fight;
    public TMP_Text fightLabel;
    public CalloutView callout;
}
