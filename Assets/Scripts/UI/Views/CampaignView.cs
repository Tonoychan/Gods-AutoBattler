using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The campaign: area select and area map. CampaignScreen fills it in.</summary>
public class CampaignView : MonoBehaviour
{
    [Header("Area select")]
    public GameObject areaView;
    public Button areaBack;
    public TMP_Text coins;
    public ScrollRect areaScroll;
    public RectTransform areaRow;

    [Header("Area map")]
    public GameObject mapView;
    public Button mapBack;
    public TMP_Text mapTitle, mapProgress;
    [Tooltip("Arrows either side of the area name: step to the previous / next area.")]
    public Button prevArea, nextArea;
    [Tooltip("The area's stars, top right (\"21 / 30\").")]
    public TMP_Text starTotal;
    public GameObject mapArtClip, mapVignette;
    public Image mapArt;
    public AspectRatioFitter mapArtFit;
    [Tooltip("Level nodes, the road and the marker go here, placed by their 0-1 map positions.")]
    public RectTransform mapContent;

    [Header("Area chest (bottom left of the map)")]
    public Button chest;
    public Image chestIcon;
    public UiProgressBar chestBar;
    public TMP_Text chestText;
    public Sprite chestClosed, chestOpen;
    public GameObject chestReady;

    [Header("Level panel")]
    public TMP_Text levelId, levelTag, levelName, enemyCount, coinValue, coinNote, gemValue, gemNote, xpValue, lockedText;
    public TMP_Text rewardLabel;
    public Image tagBg;
    public RectTransform enemyGrid;
    public Button fight, editLineup;
    public TMP_Text fightLabel;
    [Tooltip("The three star goals under the rewards: a star (lit when earned) and its text.")]
    public Image[] goalStars;
    public TMP_Text[] goalTexts;
    public Sprite starOn, starOff;
    [Tooltip("Messages point at the button that caused them.")] public CalloutView callout;
    [Tooltip("The level tag's back: next, cleared, locked (optional; plain text if empty).")] public Sprite tagNext, tagCleared, tagLocked;
}
