using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Profile popup (from the Town HUD's avatar), parchment look, three tabs: Profile (face, name, power, stats,
/// avatar grid), Battles (BattlesView) and Settings (sound, music, button sounds, version + id). Built by HyperCasualKit.MakeProfile;
/// ProfileScreen fills it in.
/// </summary>
public class ProfileView : MonoBehaviour
{
    [Tooltip("Null in the parchment popup: only the X closes it.")] public Button dim;
    public Button close;

    [Header("Tabs: Profile, Battles, Settings")]
    public Button[] tabs;
    public Image[] tabImages;
    public TMP_Text[] tabLabels;
    public Sprite chipOn, chipOff;
    public GameObject profilePage, settingsPage;
    public BattlesView battles;

    [Header("Profile")]
    public AvatarIconView avatar;
    public TMP_Text playerName, power;
    [Tooltip("Player level: the star number, the XP bar and \"120 / 340 XP\".")]
    public TMP_Text level, xpText;
    public UiProgressBar xpBar;
    public TMP_Text statHeroes, statCampaign, statAlliance;
    [Tooltip("The civilization's name; Change opens the choice while a change is allowed.")] public TMP_Text statCiv;
    public Button civChange;
    public TMP_Text civChangeLabel;
    public Button rename;
    public TMP_Text renameLabel, renameCost;
    public GameObject renameCostRow;
    public TMP_Text count;
    public ScrollRect scroll;
    public RectTransform grid;

    [Header("Settings")]
    public Slider sfxSlider, musicSlider;
    public TMP_Text sfxValue, musicValue;
    public UiToggle buttonSounds;
    public UiToggle shareUsage;   // analytics + crash reports (Tracking.Consent)
    public UiToggle notifications;   // phone reminders (PhoneNotifications.On)
    [Header("Language (Loc)")]
    public Button language;
    public TMP_Text languageLabel;
    public GameObject languagePicker;
    public Button[] languageOptions;   // Loc.Languages order
    public Button languageClose;
    public TMP_Text info;
}
