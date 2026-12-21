using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A fight in the Profile's Battles list: the opponent's face with the mode's icon, name, mode, result and age.</summary>
public class BattleRowView : MonoBehaviour
{
    public Button button;
    public Image background, rim, modeIcon, chip;
    public AvatarIconView face;
    public TMP_Text title, sub, chipText, age;
}
