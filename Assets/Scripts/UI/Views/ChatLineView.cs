using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One line in the Chat screen. Exactly one part shows: a time stamp, a message (face with rank tag, name, bubble;
/// mirrored for your own), a centred system line, or a rally card (an alliance event with a Go button).
/// </summary>
public class ChatLineView : MonoBehaviour
{
    [Header("Time stamp")]
    public GameObject stamp;
    public TMP_Text stampText;

    [Header("Message")]
    public GameObject message;
    public HorizontalLayoutGroup messageLayout;
    public AvatarIconView avatar;
    public Button avatarButton;
    public GameObject rankTag;
    public Image rankTagImage;
    public TMP_Text rankTagText;
    public VerticalLayoutGroup column;
    public TMP_Text who;
    public Image bubble;
    public LayoutElement bubbleSize;
    public TMP_Text text;
    [Tooltip("Widest a bubble grows before the text wraps.")]
    public float maxBubble = 900f;
    public float bubblePadding = 40f;

    [Header("System line")]
    public GameObject system;
    public TMP_Text systemText;

    [Header("Rally card")]
    public GameObject rally;
    public Image rallyIcon;
    public TMP_Text rallyTitle, rallyText;
    public Button rallyGo;

    public void ShowOnly(GameObject part)
    {
        stamp.SetActive(part == stamp);
        message.SetActive(part == message);
        system.SetActive(part == system);
        rally.SetActive(part == rally);
    }

    /// <summary>Bubble hugs short text, wraps long text at maxBubble.</summary>
    public void FitBubble()
    {
        float inner = maxBubble - bubblePadding;
        var size = text.GetPreferredValues(text.text, inner, 0f);
        float whoW = who.gameObject.activeSelf ? who.GetPreferredValues(who.text).x : 0f;
        bubbleSize.preferredWidth = Mathf.Min(maxBubble, Mathf.Max(size.x, 60f) + bubblePadding);
        // the name sits above the bubble: keep the column wide enough for it
        var cle = column.GetComponent<LayoutElement>();
        if (cle != null) cle.preferredWidth = Mathf.Max(bubbleSize.preferredWidth, Mathf.Min(maxBubble, whoW + 8f));
    }
}
