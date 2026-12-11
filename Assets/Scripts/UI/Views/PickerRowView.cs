using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One skill card in the skill picker's list (reused, never rebuilt).</summary>
public class PickerRowView : MonoBehaviour
{
    public Button button;
    public Image background, icon;
    public TMP_Text label, note;
    public Sprite normal, selected;
}
