using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One fight-log line: a coloured WIN / LOSS / DRAW / DEF chip, the text, and the points or ELO change.</summary>
public class LogRowView : MonoBehaviour
{
    public Image chip;
    public new TMP_Text tag;   // hides Component.tag on purpose: the prefab wires it by this name
    public TMP_Text text, delta;
}
