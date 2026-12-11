using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One hero or skill pack card on the Deals > Hero Packs / Skill Packs pages (hero: avatar, skill: icon).</summary>
public class DealPackView : MonoBehaviour
{
    public Image background, icon, typeChip;
    public AvatarIconView avatar;
    public TMP_Text title, type, items, value;
    public Button buy;
    public TMP_Text buyLabel;
}
