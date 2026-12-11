using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One cell of the Lineup formation grid: its name (A1..D4), and the placed hero's face and name.</summary>
public class LineupCellView : MonoBehaviour
{
    public Button button;
    public Image background;
    public AvatarIconView avatar;
    public TMP_Text heroName, cellLabel;
}
