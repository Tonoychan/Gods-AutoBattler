using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One bracket seat: face, name, a line under it, and a WON / OUT / NEXT / WAIT tag.</summary>
public class BracketSeatView : MonoBehaviour
{
    public Image background;
    public CanvasGroup group;
    public AvatarIconView face;
    public TMP_Text title, sub;
    public Image tagChip;
    public new TMP_Text tag;   // hides Component.tag on purpose: the prefab wires it by this name
}
