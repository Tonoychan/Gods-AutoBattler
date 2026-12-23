using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One match in a list of the Kingdom Knockout: the bets still open beside the bracket, and "My bets" (with round, face, laurels and Watch).</summary>
public class KnockoutRowView : MonoBehaviour
{
    public Image back;
    public Button tap, watch;
    public TMP_Text title, text, round, state, amount;
    public AvatarIconView face;
}
