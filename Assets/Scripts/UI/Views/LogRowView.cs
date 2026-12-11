using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One fight-log line: a coloured WIN / LOSS / DRAW / DEF chip, the text, and the points or ELO change.</summary>
public class LogRowView : MonoBehaviour
{
    public Image chip;
    public TMP_Text tag, text, delta;
}
