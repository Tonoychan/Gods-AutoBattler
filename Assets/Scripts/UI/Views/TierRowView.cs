using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One rank tier in the rewards panel: rank, chest, reward tiles.</summary>
public class TierRowView : MonoBehaviour
{
    public Image background, chest;
    public TMP_Text rank, you;
    public RectTransform items;
}
