using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The World Map HUD, laid out in Assets/UI/Prefabs/Screens/WorldMapHud.prefab (Tools > UI > Parchment > Rebuild World Map).
///   Top left: avatar, name, power. Top middle: server and the tile in the middle of the view. Top right: coins, gems.
///   Bottom right: My Castle (jump to it) and Town. Bottom middle: the card of whatever was tapped on the map.
/// This script only wires the buttons and fills in the values.
/// </summary>
public class WorldMapHudView : MonoBehaviour
{
    public struct Actions
    {
        public Action town, myCastle, profile, squads, castleDefence, buildingDefence, honorShop, heal;
        /// <summary>The player closed the card with its X.</summary>
        public Action cardClosed;
    }

    [SerializeField] Button town, myCastle, profile, squadsButton;
    [SerializeField] AvatarIconView avatarIcon;
    [SerializeField] TMP_Text playerName, power, coins, gems, coords, honor;

    [Header("Info card")]
    [SerializeField] GameObject card;
    [SerializeField] TMP_Text cardTitle, cardSub, cardBody;
    [SerializeField] Button cardAction, cardClose;
    [SerializeField] TMP_Text cardActionLabel;
    [SerializeField] Image cardIcon;
    [SerializeField] AvatarIconView cardAvatar;

    [Header("Squads panel")]
    [SerializeField] GameObject squads;
    [SerializeField] TMP_Text squadsHint;
    [SerializeField] Button squadsClose;
    [SerializeField] SquadRowView[] squadRows;
    [SerializeField] Button castleDefenceButton, buildingDefenceButton, healButton, honorButton;
    [SerializeField] TMP_Text healLabel;

    [Header("Honor shop")]
    [SerializeField] GameObject shop;
    [SerializeField] TMP_Text shopHonor;
    [SerializeField] ShopCardView[] shopCards;
    [SerializeField] Button shopClose;

    [Header("Neutral-Building panel")]
    [SerializeField] GameObject building;
    [SerializeField] TMP_Text buildingTitle, buildingSub, buildingInfo, defendLabel;
    [SerializeField] BuildingRowView[] buildingRows;
    [SerializeField] Button attack, defend, buildingClose;

    [Header("Toast")]
    [SerializeField] TMP_Text toast;
    float toastUntil;

    Action onCardAction;

    public SquadRowView[] SquadRows => squadRows;
    public ShopCardView[] ShopCards => shopCards;
    public bool ShopOpen => shop != null && shop.activeSelf;
    public void HideShop() { if (shop != null) shop.SetActive(false); }
    public void ShowShop(string honorText) { HideCard(); HideSquads(); HideBuilding(); shop.SetActive(true); shopHonor.text = honorText; }

    /// <summary>The Squads panel's heal button: its label, greyed when nobody is down.</summary>
    public void SetHeal(string label, bool canHeal) { healLabel.text = label; healButton.interactable = canHeal; }
    public BuildingRowView[] BuildingRows => buildingRows;
    public bool BuildingOpen => building != null && building.activeSelf;
    static void SetX(Component c, float x) { var rt = (RectTransform)c.transform; rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y); }
    public void HideBuilding() { if (building != null) building.SetActive(false); }

    /// <summary>Opens (or refreshes) the Neutral-Building panel. A null action hides its button.</summary>
    public void ShowBuilding(string title, string sub, string info, Action onAttack, string defendText, Action onDefend)
    {
        if (!BuildingOpen) { HideCard(); HideSquads(); HideShop(); building.SetActive(true); }
        buildingTitle.text = title;
        buildingSub.text = sub;
        buildingInfo.text = info;
        attack.gameObject.SetActive(onAttack != null);
        attack.onClick.RemoveAllListeners();
        if (onAttack != null) attack.onClick.AddListener(() => onAttack());
        defend.gameObject.SetActive(onDefend != null);
        defend.onClick.RemoveAllListeners();
        if (onDefend != null) { defend.onClick.AddListener(() => onDefend()); defendLabel.text = defendText; }
        // one button alone sits in the middle; two sit side by side
        bool both = onAttack != null && onDefend != null;
        SetX(attack, both ? -220f : 0f);
        SetX(defend, both ? 220f : 0f);
    }
    public bool SquadsOpen => squads != null && squads.activeSelf;
    public void ShowSquads(string hint) { HideCard(); HideBuilding(); HideShop(); squads.SetActive(true); squadsHint.text = hint; }
    public void HideSquads() { if (squads != null) squads.SetActive(false); }

    /// <summary>A short message over the map for a few seconds.</summary>
    public void Toast(string msg)
    {
        toast.text = msg;
        toast.gameObject.SetActive(true);
        toastUntil = Time.unscaledTime + 2.5f;
    }

    void Update()
    {
        if (toast != null && toast.gameObject.activeSelf && Time.unscaledTime > toastUntil) toast.gameObject.SetActive(false);
    }

    public void Bind(Actions a)
    {
        Wire(town, a.town);
        Wire(myCastle, a.myCastle);
        Wire(profile, a.profile);
        Wire(squadsButton, a.squads);
        Wire(squadsClose, HideSquads);
        Wire(castleDefenceButton, a.castleDefence);
        Wire(buildingDefenceButton, a.buildingDefence);
        Wire(buildingClose, HideBuilding);
        Wire(cardClose, () => { HideCard(); a.cardClosed?.Invoke(); });
        Wire(healButton, a.heal);
        Wire(honorButton, a.honorShop);
        Wire(shopClose, HideShop);
        Wire(cardAction, () => onCardAction?.Invoke());
        HideCard();
        HideSquads();
        HideBuilding();
        HideShop();
        toast.gameObject.SetActive(false);
        Refresh();
    }

    static void Wire(Button b, Action a)
    {
        if (b == null) return;
        b.onClick.RemoveAllListeners();
        if (a != null) b.onClick.AddListener(() => a());
    }

    public void Refresh()
    {
        var hero = PlayerAvatar.Current();
        string n = PlayerProfile.Name;
        if (avatarIcon != null) avatarIcon.Show(hero, true, string.IsNullOrEmpty(n) ? "?" : n.Substring(0, 1));
        if (playerName != null) playerName.text = n;
        if (power != null) power.text = PlayerPower.Total().ToString("N0");
        var inv = PlayerInventory.Current;
        if (coins != null) coins.text = inv.coins.ToString("N0");
        if (gems != null) gems.text = inv.gems.ToString("N0");
        if (honor != null) honor.text = World.Service.Honor.ToString("N0");
    }

    public void SetCoords(int server, Vector2Int tile) { if (coords != null) coords.text = $"Server #{server} · X {tile.x} · Y {tile.y}"; }

    void SetCardPortrait(Sprite sprite, HeroDefinition heroAvatar)
    {
        bool useAvatar = heroAvatar != null;
        if (cardAvatar != null)
        {
            cardAvatar.gameObject.SetActive(useAvatar);
            if (useAvatar)
            {
                var n = PlayerProfile.Name;
                cardAvatar.Show(heroAvatar, true, string.IsNullOrEmpty(n) ? "?" : n.Substring(0, 1));
            }
        }
        if (cardIcon != null)
        {
            cardIcon.gameObject.SetActive(!useAvatar);
            cardIcon.sprite = sprite;
            cardIcon.enabled = !useAvatar && sprite != null;
            cardIcon.preserveAspect = true;
        }
    }

    /// <summary>Shows the tapped thing's card. actionLabel null = no action button.</summary>
    public void ShowCard(Sprite icon, string title, string sub, string body, string actionLabel = null, Action action = null)
    {
        ShowCard(icon, null, title, sub, body, actionLabel, action);
    }

    /// <summary>Pass <paramref name="heroAvatar"/> for the player's face on the card (null = <paramref name="icon"/>).</summary>
    public void ShowCard(Sprite icon, HeroDefinition heroAvatar, string title, string sub, string body, string actionLabel = null, Action action = null)
    {
        HideSquads();
        HideBuilding();
        HideShop();
        card.SetActive(true);
        SetCardPortrait(icon, heroAvatar);
        cardTitle.text = title;
        cardSub.text = sub;
        cardBody.text = body;
        onCardAction = action;
        cardAction.gameObject.SetActive(actionLabel != null);
        if (actionLabel != null) cardActionLabel.text = actionLabel;
    }

    public void HideCard() { if (card != null) card.SetActive(false); }
    public bool CardOpen => card != null && card.activeSelf;
}
