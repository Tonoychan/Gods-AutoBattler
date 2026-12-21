using TMPro;
using UnityEngine;

/// <summary>One squad of a rally: in the march tracker's dropdown (name, power or when it joins, its heroes) and in the
/// rally's report (the player's avatar, name and damage).</summary>
public class RallySquadView : MonoBehaviour
{
    public TMP_Text title, info;
    public AvatarIconView[] faces;
    public CanvasGroup group;
}
