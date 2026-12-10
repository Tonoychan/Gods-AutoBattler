using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One skill line: icon, name, trigger (Assets/UI/Prefabs/Items/SkillRow.prefab).</summary>
public class SkillRowView : MonoBehaviour
{
    public Button button;
    public Image background;
    [Tooltip("Holds the skill icon; a coloured gem is drawn here for skills without one.")] public RectTransform iconHolder;
    public Image icon;
    public TMP_Text title;
    public TMP_Text sub;
    [Tooltip("Gold frame shown on the signature skill.")] public GameObject signatureFrame;
}
