using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One mail in the Mail list: icon (or the opponent's face on reports), title, sender and age, reward chest, NEW tag while unread.</summary>
public class MailRowView : MonoBehaviour
{
    public Button button;
    public Image background;
    public Image iconBack, icon;
    public TMP_Text iconTag;
    public AvatarIconView face;
    public TMP_Text title, sub, delta;
    [Tooltip("In place of the delta when a raid took several resources.")] public LootView loot;
    public GameObject reward, unread;
    public CanvasGroup group;
}
