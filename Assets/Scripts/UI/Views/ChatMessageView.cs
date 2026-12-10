using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One chat message: a face and a bubble (mirrored for your own messages), or a centred system line.</summary>
public class ChatMessageView : MonoBehaviour
{
    public HorizontalLayoutGroup layout;
    public AvatarIconView avatar;
    public Image bubble;
    public TMP_Text who, text, system;
}
