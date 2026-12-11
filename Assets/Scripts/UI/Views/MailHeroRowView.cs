using TMPro;
using UnityEngine;

/// <summary>One hero in the battle report popup: face, name and level, damage bar and number, MVP and fallen tags.</summary>
public class MailHeroRowView : MonoBehaviour
{
    public AvatarIconView face;
    public TMP_Text heroName, damage, tags;
    public UiProgressBar bar;
    public CanvasGroup group;
}
