using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Mail screen (prefab built by Tools > UI > Parchment > Rebuild Mail): System / Alliance / Reports tabs, the list
/// on the left, the open mail on the right, and the battle report popup. Driven by MailScreen.
/// </summary>
public class MailView : MonoBehaviour
{
    public Button back;

    [Header("Tabs")]
    public Button[] tabs;
    public Image[] tabImages;
    public TMP_Text[] tabLabels;
    public GameObject[] tabBadges;
    public TMP_Text[] tabBadgeTexts;
    public Sprite tabOn, tabOff;
    public Color tabOnText = new Color(0.29f, 0.21f, 0.15f), tabOffText = Color.white;

    [Header("List")]
    public ScrollRect scroll;
    public RectTransform list;
    public MailRowView rowTemplate;
    public TMP_Text empty;
    public Button deleteRead, claimAll;
    public TMP_Text claimAllLabel;
    public Image claimAllImage;
    public Sprite goldButton, greyButton;

    [Header("Open mail")]
    public GameObject letter;
    public Image letterIcon;
    public TMP_Text letterTag, letterTitle, letterSub, letterBody;
    public GameObject attachments;
    public TMP_Text attachmentsLabel;
    public RectTransform attachmentRow;
    public RewardTileView tilePrefab;
    public Button delete, claim;
    public TMP_Text claimLabel;
    public Image claimImage;

    [Header("Open report")]
    public GameObject reportCard;
    [Tooltip("A Hamsa's scout report (Reports tab).")] public ScoutReportView scoutCard;
    public Image reportChip;
    public TMP_Text reportChipText, reportTitle, reportSub, reportDelta, reportNote;
    [Tooltip("In place of the delta when a raid took several resources.")] public LootView reportLoot;
    [Tooltip("What the fight gave, as tiles.")] public GameObject reportRewards;
    public RectTransform reportRewardRow;
    [Tooltip("A rally's squads: avatar, name, damage.")] public RectTransform rallySquads;
    public RallySquadView rallySquadTemplate;
    public TMP_Text mineName, minePower, theirName, theirPower;
    public AvatarIconView[] mineFaces, theirFaces;
    public Button details, reportDelete, watch;

    [Header("Report popup")]
    public GameObject popup;
    public Image popupHeader;
    public TMP_Text popupTitle, popupSub, popupDelta, popupNote;
    public Button popupClose;
    public TMP_Text popupMineName, popupMinePower, popupTheirName, popupTheirPower;
    public MailHeroRowView[] popupMine, popupTheirs;

    [Header("Icons")]
    [Tooltip("System mail without rewards, with rewards, and from the Arena.")]
    public Sprite iconMail, iconChest, iconArena;

    public CalloutView callout;
    public RectTransform popupRoot;

    public Action tick;
    void Update() => tick?.Invoke();
}
