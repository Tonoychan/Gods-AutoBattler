using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Deals screen (prefab built by Tools > UI > Parchment > Rebuild Deals): Bundles / Daily gift / Growth / Monthly
/// card / Hero Packs / Skill Packs / Resources tabs, each its own page. Driven by DealsScreen.
/// </summary>
public class DealsView : MonoBehaviour
{
    public Button back;
    public TMP_Text coins, gems;

    [Header("Tabs")]
    public Button[] tabs;
    public Image[] tabImages;
    public TMP_Text[] tabLabels;
    public GameObject[] tabDots;
    public GameObject[] pages;
    public Sprite tabOn, tabOff;
    public Color tabOnText = new Color(0.29f, 0.21f, 0.15f), tabOffText = Color.white;

    [Header("Buttons")]
    public Sprite goldButton, tealButton, greyButton;

    [Header("Bundles (scrolls sideways; cards pooled from the hidden template)")]
    public DealBundleView bundleTemplate;

    [Header("Daily gift")]
    public Button giftClaim;
    public TMP_Text giftLabel, giftNext, streakText;
    public Image giftImage;
    public DealDayView[] days;
    public Button giftHeroChange;
    public AvatarIconView giftHeroFace;
    public TMP_Text giftHeroName;

    [Header("Gift hero chooser")]
    public GameObject chooser;
    public Button chooserClose, chooserRandom;
    public DealHeroPickView pickTemplate;

    [Header("Growth (scrolls; rows pooled)")]
    public DealGrowthRowView growthTemplate;

    [Header("Hero / skill packs (scroll; cards pooled)")]
    public DealPackView heroPackTemplate, skillPackTemplate;

    [Header("Resources: Food / Wood / Stone packs, the bundle and the builder pack (scroll; cards pooled)")]
    public DealPackView resourcePackTemplate;
    [Tooltip("Food, Wood, Stone, bundle, builder (StorePack.icon).")] public Sprite[] resourceIcons;

    [Header("Monthly cards")]
    public DealCardView[] cards;

    [Header("Icons")]
    public Sprite coinIcon, gemIcon;

    public CalloutView callout;

    public Action tick;
    void Update() => tick?.Invoke();
}
