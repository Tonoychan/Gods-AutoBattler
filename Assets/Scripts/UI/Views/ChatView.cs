using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Chat (Design board "Chat"): World / Alliance / Private tabs on the header, the messages with a text box under
/// them, and a side column (who is online, or the private conversations). ChatScreen fills it in.
/// Built by Tools > UI > Parchment > Rebuild Chat Screen.
/// </summary>
public class ChatView : MonoBehaviour
{
    public Button back;

    [Header("Tabs (World, Alliance, Private)")]
    public Button[] tabs;
    public Image[] tabImages;
    public TMP_Text[] tabLabels;
    public GameObject[] tabBadges;
    public TMP_Text[] tabBadgeTexts;
    public Sprite tabOn, tabOff;
    public Color tabOnText = new Color(0.29f, 0.21f, 0.15f), tabOffText = Color.white;

    [Header("Messages")]
    public TMP_Text channelTitle;
    public Button channelBack;          // Private: back to the conversation list
    public ScrollRect scroll;
    public RectTransform list;
    public ChatLineView linePrefab;
    public GameObject empty;
    public TMP_Text emptyText;
    public GameObject inputBar;
    public TMP_InputField field;
    public TMP_Text placeholder;
    public Button send;

    [Header("Alliance notice (Chat | Notice switch)")]
    public GameObject noticeSwitch;
    public Button chatToggle, noticeToggle;
    public Image chatToggleImage, noticeToggleImage;
    public TMP_Text chatToggleLabel, noticeToggleLabel;
    public GameObject noticePage;
    public TMP_Text noticeText;

    [Header("Side column")]
    public TMP_Text sideTitle;
    public ScrollRect sideScroll;
    public RectTransform sideList;
    public ChatPersonView personPrefab;
    public TMP_Text sideEmpty;

    [Header("Look")]
    public Color theirBubble = Color.white, myBubble = new Color(0.84f, 0.94f, 0.78f);
    public Color nameColor = new Color(0.42f, 0.32f, 0.25f), myNameColor = new Color(0.42f, 0.32f, 0.25f), tagColor = new Color(0.75f, 0.48f, 0.1f);
    public Color online = new Color(0.25f, 0.75f, 0.42f), offline = new Color(0.7f, 0.63f, 0.55f);
    [Tooltip("Rank tags on avatars: R5 leader, R4 officer, R3..R1 members by power.")]
    public Color[] rankColors;
    [Tooltip("Rally card icons by action: boss, wars, temples, expedition.")]
    public string[] rallyActions;
    public Sprite[] rallyIcons;
}
