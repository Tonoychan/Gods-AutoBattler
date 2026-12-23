using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The World Map's Find panel (bottom middle): tabs (Beasts, High Beasts, Resource Points), the tab's types, a level
/// stepper and Find; after a search, the result with Prev / Next and the action. Built by HyperCasualKit.MakeFindPanel;
/// WorldMapController.Find fills it.
/// </summary>
public class FindPanelView : MonoBehaviour
{
    public Button[] tabs;
    public Image[] tabImages;
    public TMP_Text[] tabLabels;
    public Sprite tabOn, tabOff;
    public Color tabOnText, tabOffText;
    public Button close;

    [Header("Types of the open tab")]
    public TMP_Text typeWord;
    public RectTransform typeList;
    [Tooltip("Inactive template, cloned per type.")] public FindTypeRowView typeTemplate;
    [Tooltip("Beast, High Beast, Coin Depot.")] public Sprite[] typeIcons;

    [Header("The chosen type, over the level")]
    public Image chosenIcon;
    public TMP_Text chosenName;

    [Header("Level")]
    public TMP_Text levelWord, onMap, level, min, max;
    public UiProgressBar bar;
    public Button minus, plus;

    [Header("Search, then the result")]
    public GameObject searchGroup, resultGroup;
    public Button find, prev, next, action;
    public TMP_Text hint, result, actionLabel;
}
