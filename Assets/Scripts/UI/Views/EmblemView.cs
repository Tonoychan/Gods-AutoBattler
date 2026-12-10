using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>An alliance emblem: its icon on a shield in the alliance colour.</summary>
public class EmblemView : MonoBehaviour
{
    public Image shield, icon;

    public void Set(int emblem, int color)
    {
        shield.color = AllianceArt.ColorOf(color);
        icon.sprite = AllianceArt.EmblemIcon(emblem);
    }
}
