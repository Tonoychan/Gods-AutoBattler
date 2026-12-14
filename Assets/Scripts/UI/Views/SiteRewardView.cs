using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One reward on a World Map beast/boss card: icon, amount, and an optional corner tag ("each", "20%").</summary>
public class SiteRewardView : MonoBehaviour
{
    public Image icon;
    public TMP_Text amount;
    public GameObject tagChip;
    public TMP_Text tagText;
}
