using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One skill card in the Skills grid.</summary>
public class SkillCardView : MonoBehaviour
{
    public Button button;
    public Image background, icon, ownerPill;
    public TMP_Text skillName, type, ownerText;
    public GameObject selection;
}
