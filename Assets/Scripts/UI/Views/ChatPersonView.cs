using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A row in the Chat screen's side column: face, name, a second line, rank or tag, online dot, unread count.</summary>
public class ChatPersonView : MonoBehaviour
{
    public Button button;
    public Image background;
    public AvatarIconView avatar;
    public TMP_Text title, sub, rank;
    public Image onlineDot;
    public GameObject unread;
    public TMP_Text unreadText;
}
