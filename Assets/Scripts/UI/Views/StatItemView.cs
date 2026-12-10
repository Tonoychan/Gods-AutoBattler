using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One stat: coloured badge, name and value (Assets/UI/Prefabs/Items/StatItem.prefab).</summary>
public class StatItemView : MonoBehaviour
{
    public Image badge;
    public TMP_Text shortName;
    public TMP_Text label;
    public TMP_Text value;

    public void Set(string shortText, string labelText, int v, Color color)
    {
        badge.color = color;
        shortName.text = shortText;
        label.text = labelText;
        value.text = v.ToString();
    }
}
