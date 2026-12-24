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
        public Action town, myCastle, profile, mail, quests, events, deals, chat, squads, honorShop, heal, find;
        /// <summary>The player closed the card with its X.</summary>
        public Action cardClosed;
    }

    [SerializeField] Button town, myCastle, profile, mail, quests, events, deals, chat, squadsButton, find;
    [Tooltip("Find beasts, High Beasts and resource points by level.")] public FindPanelView findPanel;
    [SerializeField] GameObject mailDot, questsDot, eventsDot, dealsDot;
    [SerializeField] TMP_Text mailCount, questsCount;
    [SerializeField] AvatarIconView avatarIcon;
    [SerializeField] TMP_Text playerName, power, coins, gems, food, wood, stone, coords, honor;

    [Header("Info card")]
    [SerializeField] GameObject card;
    [SerializeField] TMP_Text cardTitle, cardSub, cardBody;
    [SerializeField] Button cardAction, cardClose;
    [SerializeField] TMP_Text cardActionLabel;
    [SerializeField] Image cardIcon;
    [SerializeField] AvatarIconView cardAvatar;

    [Header("Castle card")]
    [SerializeField] GameObject castleCard, castleYou, castleTagChip, sharePanel;
    [SerializeField] AvatarIconView castleAvatar;
    [SerializeField] TMP_Text castleName, castleTag, castleCoords, castlePower, castleHonor, castleDefence, castleStatus, castleActionLabel, shareTitle;
    [SerializeField] RectTransform castlePowerPill, castleHonorPill, castleDefencePill;
    [SerializeField] Image castleStatusDot;
    [SerializeField] Button castleScout, castleDefenceLineup, castleAction, castleShare, castleClose, shareGlobal, shareAlliance, castleProfile;
    [SerializeField] TMP_Text castleLevel;
    [Tooltip("Your burning castle: puts the fire out for gems.")]
    [SerializeField] Button castleDouse;
    [SerializeField] TMP_Text castleDouseLabel;

    /// <summary>What the castle card shows. defencePoints &lt; 0 hides that pill; a null action hides its button.</summary>
    public struct CastleCard
    {
        public HeroDefinition avatar;
        public bool mine;
        public string name, tag, coords, status;
        public Color statusColor;
        public int power, honor, defencePoints, level, douseGems;
        public string actionLabel;
        /// <summary>profile: tapping the avatar (another player's Player card, or your Profile).</summary>
        public Action action, scout, defenceLineup, douse, shareGlobal, shareAlliance, profile;
    }

    [Header("Beast / rally boss card")]
    [SerializeField] SiteCardView siteCard;
    public SiteCardView SiteCard => siteCard;

    [Header("Empty ground card")]
    [SerializeField] TileCardView tileCard;
    public bool TileCardOpen => tileCard != null && tileCard.Open;
    public void HideTileCard() { if (tileCard != null) tileCard.gameObject.SetActive(false); }

    /// <summary>The tile card's share line: its place and the note typed on it.</summary>
    public string TileShareText(string place) => tileCard.ShareText(place);
    /// <summary>A camping squad's orders: Attack, Guard, March (each then asks for a target on the map) and Return.</summary>
    public void ShowCampCard(string title, Action attack, Action guard, Action march, Action back)
    {
        ShowTileCard(title, null, null, null, null);
        tileCard.ShowOrders(title, attack, guard, march, back);
    }
    /// <summary>A tapped empty spot: share its coordinates, send a squad to camp there, or move the castle there.</summary>
    public void ShowTileCard(string place, Action shareWorld, Action shareAlliance, Action troops, Action teleport)
    {
        HideCard(); HideSquads(); HideBuilding(); HideShop(); HideFind();
        tileCard.Show(place, shareWorld, shareAlliance, troops, teleport);
    }

    [Header("Squads panel")]
    [SerializeField] GameObject squads;
    [SerializeField] TMP_Text squadsHint;
    [SerializeField] Button squadsClose;
    [SerializeField] SquadRowView[] squadRows;
    [SerializeField] Button healButton, honorButton;
    [SerializeField] TMP_Text healLabel;

    [Header("Honor shop")]
    [SerializeField] GameObject shop;
    [SerializeField] TMP_Text shopHonor;
    [SerializeField] ShopCardView[] shopCards;
    [Tooltip("All, Castle (shield, teleport), Heroes & coins.")] [SerializeField] Button[] shopTabs;
    [SerializeField] Image[] shopTabImages;
    [SerializeField] Button shopClose;

    [Header("Neutral-Building panel")]
    [SerializeField] GameObject building;
    [SerializeField] TMP_Text buildingTitle, buildingSub, buildingInfo, defendLabel;
    [SerializeField] BuildingRowView[] buildingRows;
    [SerializeField] Button attack, defend, buildingClose, buildingScout;

    [Header("Builders, Research, Marches")]
    [SerializeField] JobTrackersView trackers;
    public JobTrackersView Trackers => trackers;

    [Header("Toast")]
    [SerializeField] TMP_Text toast;
    float toastUntil;
    RectTransform ToastPill => (RectTransform)toast.transform.parent;

    Action onCardAction;

    public SquadRowView[] SquadRows => squadRows;
    public ShopCardView[] ShopCards => shopCards;
    public bool ShopOpen => shop != null && shop.activeSelf;
    public void HideShop() { if (shop != null) shop.SetActive(false); }
    public void ShowShop(string honorText) { HideCard(); HideSquads(); HideBuilding(); HideFind(); shop.SetActive(true); shopHonor.text = honorText; ShopFilter(shopFilter); }

    int shopFilter;
    /// <summary>Shows the cards of one tab: 0 all, 1 the castle's (shield, teleport), 2 heroes and coins.</summary>
    void ShopFilter(int tab)
    {
        shopFilter = tab;
        for (int i = 0; i < shopTabImages.Length; i++)
            shopTabImages[i].color = i == tab ? new Color32(0xF2, 0xD2, 0x7A, 255) : new Color32(0xFF, 0xF8, 0xEA, 255);
        for (int i = 0; i < shopCards.Length && i < HonorShop.Items.Length; i++)
        {
            bool castle = HonorShop.Items[i].kind is HonorShop.Kind.Shield or HonorShop.Kind.Teleport;
            shopCards[i].gameObject.SetActive(tab == 0 || (tab == 1) == castle);
        }
    }

    /// <summary>One panel at a time: anything that opens closes Find (WorldMapController drops its ring then).</summary>
    public void HideFind() { if (findPanel != null) findPanel.gameObject.SetActive(false); }
    public bool FindOpen => findPanel != null && findPanel.gameObject.activeSelf;

    /// <summary>The Squads panel's heal button: its label, greyed when nobody is down.</summary>
    public void SetHeal(string label, bool canHeal) { healLabel.text = label; healButton.interactable = canHeal; }
    public BuildingRowView[] BuildingRows => buildingRows;
    public bool BuildingOpen => building != null && building.activeSelf;
    static void SetX(Component c, float x) { var rt = (RectTransform)c.transform; rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y); }
    public void HideBuilding() { if (building != null) building.SetActive(false); }

    /// <summary>Opens (or refreshes) the Neutral-Building panel. A null action hides its button.</summary>
    public void ShowBuilding(string title, string sub, string info, Action onAttack, string defendText, Action onDefend, Action onScout = null)
    {
        if (!BuildingOpen) { HideCard(); HideSquads(); HideShop(); HideFind(); building.SetActive(true); }
        buildingTitle.text = title;
        buildingSub.text = sub;
        buildingInfo.text = info;
        attack.gameObject.SetActive(onAttack != null);
        attack.onClick.RemoveAllListeners();
        if (onAttack != null) attack.onClick.AddListener(() => onAttack());
        defend.gameObject.SetActive(onDefend != null);
        defend.onClick.RemoveAllListeners();
        if (onDefend != null) { defend.onClick.AddListener(() => onDefend()); defendLabel.text = defendText; }
        Wire(buildingScout, onScout);
        if (buildingScout != null) buildingScout.gameObject.SetActive(onScout != null);
        // the shown buttons sit side by side, centred: Scout, Attack, Place my lineup
        var shown = new System.Collections.Generic.List<Component>();
        if (onScout != null && buildingScout != null) shown.Add(buildingScout);
        if (onAttack != null) shown.Add(attack);
        if (onDefend != null) shown.Add(defend);
        float w = 0f, gap = 30f;
        foreach (var c in shown) w += ((RectTransform)c.transform).sizeDelta.x;
        w += gap * Mathf.Max(0, shown.Count - 1);
        float x = -w / 2f;
        foreach (var c in shown)
        {
            float cw = ((RectTransform)c.transform).sizeDelta.x;
            SetX(c, x + cw / 2f);
            x += cw + gap;
        }
    }
    public bool SquadsOpen => squads != null && squads.activeSelf;
    public void ShowSquads(string hint) { HideCard(); HideBuilding(); HideShop(); HideFind(); squads.SetActive(true); squadsHint.text = hint; }
    public void HideSquads() { if (squads != null) squads.SetActive(false); }

    /// <summary>A short message over the map for a few seconds.</summary>
    public void Toast(string msg)
    {
        toast.text = msg;
        ToastPill.sizeDelta = toast.GetPreferredValues(msg, 1300f, 0f) + new Vector2(60f, 22f);
        ToastPill.gameObject.SetActive(true);
        toastUntil = Time.unscaledTime + 2.5f;
    }

    void Update()
    {
        if (toast != null && ToastPill.gameObject.activeSelf && Time.unscaledTime > toastUntil) ToastPill.gameObject.SetActive(false);
        // the chat strip sits where the panels and cards reach (bottom left): hidden while one is open
        if (chat != null)
        {
            bool covered = CardOpen || ShopOpen || BuildingOpen || FindOpen || (squads != null && squads.activeSelf);
            if (chat.gameObject.activeSelf == covered) chat.gameObject.SetActive(!covered);
        }
        // the event banners stick out above the large panels: scaled away (each banner's own tick decides if it is active)
        var size = ShopOpen || BuildingOpen || SquadsOpen ? Vector3.zero : Vector3.one;
        foreach (var b in new Component[] { invasion, siege, dragon, hunt })
            if (b != null) b.transform.localScale = size;
    }

    public void Bind(Actions a)
    {
        Wire(town, a.town);
        Wire(myCastle, a.myCastle);
        Wire(profile, a.profile);
        Wire(mail, a.mail);
        Wire(chat, a.chat);
        Wire(quests, a.quests);
        Wire(events, a.events);
        Wire(deals, a.deals);
        Wire(find, a.find);
        Wire(squadsButton, a.squads);
        Wire(squadsClose, HideSquads);
        Wire(buildingClose, HideBuilding);
        Wire(cardClose, () => { HideCard(); a.cardClosed?.Invoke(); });
        Wire(castleClose, () => { HideCard(); a.cardClosed?.Invoke(); });
        Wire(castleShare, () => sharePanel.SetActive(!sharePanel.activeSelf));
        if (siteCard != null) { siteCard.closed = a.cardClosed; siteCard.say = Toast; }
        Wire(healButton, a.heal);
        Wire(honorButton, a.honorShop);
        Wire(shopClose, HideShop);
        for (int i = 0; i < shopTabs.Length; i++) { int tab = i; Wire(shopTabs[i], () => ShopFilter(tab)); }
        Wire(cardAction, () => onCardAction?.Invoke());
        if (tileCard != null) Wire(tileCard.close, HideCard);
        HideCard();
        HideSquads();
        HideBuilding();
        HideShop();
        ToastPill.gameObject.SetActive(false);
        if (!bound)
        {
            PlayerMail.Changed += Refresh;   // a mail that was read leaves the badge at once
            PlayerInventory.Changed += Refresh;
            PlayerQuests.Changed += Refresh;
            LiveEvents.Changed += Refresh;
            bound = true;
        }
        Refresh();
    }

    bool bound;

    void OnDestroy()
    {
        if (!bound) return;
        PlayerMail.Changed -= Refresh;
        PlayerInventory.Changed -= Refresh;
        PlayerQuests.Changed -= Refresh;
        LiveEvents.Changed -= Refresh;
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
        if (coins != null) coins.text = RewardItem.Short(inv.coins);
        if (gems != null) gems.text = RewardItem.Short(inv.gems);
        if (food != null) food.text = RewardItem.Short(inv.food);
        if (wood != null) wood.text = RewardItem.Short(inv.wood);
        if (stone != null)
        {
            stone.text = RewardItem.Short(inv.stone);
            stone.transform.parent.gameObject.SetActive(TownFeatures.IsUnlocked(TownFeatures.Quarry));
        }
        if (honor != null) honor.text = World.Service.Honor.ToString("N0");
        if (mailDot != null)
        {
            int waiting = PlayerMail.Current.WaitingAll();
            mailDot.SetActive(waiting > 0);
            mailCount.text = waiting > 99 ? "99" : waiting.ToString();
        }
        bool questsOpen = TownFeatures.IsUnlocked(TownFeatures.DailyQuests);
        if (quests != null) quests.gameObject.SetActive(questsOpen);
        if (questsDot != null)
        {
            int ready = questsOpen ? PlayerQuests.Current.ReadyCount() : 0;
            questsDot.SetActive(ready > 0);
            if (questsCount != null) questsCount.text = ready.ToString();
        }
        if (eventsDot != null) eventsDot.SetActive(PlayerSignIn.Current.CanClaimToday || LiveEvents.Claimable > 0);
        bool shopOpen = LiveGameData.AllowShop;
        if (deals != null) deals.gameObject.SetActive(shopOpen);
        if (dealsDot != null) dealsDot.SetActive(shopOpen && PlayerDeals.Current.AnythingReady);
    }

    [SerializeField] GameObject rallyPill;
    [SerializeField] TMP_Text rallyText;
    [SerializeField] Button rallyTap;
    [SerializeField] InvasionBannerView invasion;
    public InvasionBannerView Invasion => invasion;
    [SerializeField] SiegeBannerView siege;
    public SiegeBannerView Siege => siege;
    [SerializeField] DragonBannerView dragon;
    public DragonBannerView Dragon => dragon;
    [SerializeField] HuntBannerView hunt;
    public HuntBannerView Hunt => hunt;
    /// <summary>The player's rally, or an ally's to join, under the coords; null hides it. tap: goes to it.</summary>
    public void SetRally(string text, UnityEngine.Events.UnityAction tap)
    {
        if (rallyPill == null) return;
        rallyTap.onClick.RemoveAllListeners();
        if (tap != null) rallyTap.onClick.AddListener(tap);
        rallyPill.SetActive(text != null);
        if (text != null) rallyText.text = text;
        // one under the other: the invasion's banner, the siege's, the dragon's, the treasure hunt's, the rally, a message
        // on a 16:9 screen the middle is too narrow: a little to the right, clear of the trackers (they end at 564)
        float x = Mathf.Max(0f, 576f + 490f - ((RectTransform)transform).rect.width / 2f);
        if (invasion != null) ((RectTransform)invasion.transform.Find("Banner")).anchoredPosition = new Vector2(x, -88f);
        float y = invasion != null && invasion.gameObject.activeSelf ? -198f : -88f;
        if (siege != null)
        {
            ((RectTransform)siege.transform).anchoredPosition = new Vector2(x, y);
            if (siege.gameObject.activeSelf) y -= 146f;
        }
        if (dragon != null)
        {
            ((RectTransform)dragon.transform).anchoredPosition = new Vector2(x, y);
            if (dragon.gameObject.activeSelf) y -= 110f;
        }
        if (hunt != null)
        {
            ((RectTransform)hunt.transform).anchoredPosition = new Vector2(x, y);
            if (hunt.gameObject.activeSelf) y -= 110f;
        }
        ((RectTransform)rallyPill.transform).anchoredPosition = new Vector2(x, y);
        if (rallyPill.activeSelf) y -= 94f;
        ToastPill.anchoredPosition = new Vector2(x, y - 22f);
    }

    public void SetCoords(string kingdom, Vector2Int tile) { if (coords != null) coords.text = $"{(string.IsNullOrEmpty(kingdom) ? "Kingdom" : kingdom)} · X {tile.x} · Y {tile.y}"; }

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
        HideFind();
        if (castleCard != null) castleCard.SetActive(false);
        if (siteCard != null) siteCard.Hide();
        HideTileCard();
        card.SetActive(true);
        SetCardPortrait(icon, heroAvatar);
        cardTitle.text = title;
        cardSub.text = sub;
        cardBody.text = body;
        onCardAction = action;
        cardAction.gameObject.SetActive(actionLabel != null);
        if (actionLabel != null) cardActionLabel.text = actionLabel;
    }

    public void HideCard()
    {
        if (card != null) card.SetActive(false);
        if (castleCard != null) castleCard.SetActive(false);
        if (siteCard != null) siteCard.Hide();
        HideTileCard();
    }
    public bool CastleCardOpen => castleCard != null && castleCard.activeSelf;

    /// <summary>Only the status line, so an open card's timer can tick without redrawing the card.</summary>
    public void SetCastleStatus(string status, Color color)
    {
        castleStatus.text = $"Status  <color=#{ColorUtility.ToHtmlStringRGB(color)}>{status}</color>";
        castleStatusDot.color = color;
    }

    /// <summary>The "put the fire out" button's price; 0 hides it.</summary>
    public void SetDouse(int gems)
    {
        castleDouse.gameObject.SetActive(gems > 0);
        castleDouseLabel.text = $"Put out · {gems}";
    }

    public bool CardOpen => (card != null && card.activeSelf) || (castleCard != null && castleCard.activeSelf) || (siteCard != null && siteCard.Open) || TileCardOpen;

    /// <summary>A beast's or rally boss's card.</summary>
    public void ShowSiteCard(SiteCardView.Data d)
    {
        HideSquads();
        HideBuilding();
        HideShop();
        HideFind();
        card.SetActive(false);
        castleCard.SetActive(false);
        HideTileCard();
        siteCard.Show(d);
    }

    /// <summary>A Player-Castle's card: face, X/Y, name and alliance, power and Honor, status, Scout/Attack, Share.</summary>
    public void ShowCastleCard(CastleCard c)
    {
        HideSquads();
        HideBuilding();
        HideShop();
        HideFind();
        card.SetActive(false);
        if (siteCard != null) siteCard.Hide();
        HideTileCard();
        castleCard.SetActive(true);
        sharePanel.SetActive(false);
        castleAvatar.Show(c.avatar, true, string.IsNullOrEmpty(c.name) ? "?" : c.name.Substring(0, 1));
        castleYou.SetActive(c.mine);
        if (castleLevel != null) castleLevel.text = Mathf.Max(1, c.level).ToString();
        Wire(castleProfile, c.profile);
        castleCoords.text = c.coords;
        castleName.text = c.name;
        bool hasTag = !string.IsNullOrEmpty(c.tag);
        castleTagChip.SetActive(hasTag);
        if (hasTag)
        {
            castleTag.text = $"[{c.tag}]";
            // the chip sits right after the name
            var n = castleName.rectTransform;
            float w = Mathf.Min(castleName.GetPreferredValues(c.name).x, n.sizeDelta.x);
            var chip = (RectTransform)castleTagChip.transform;
            chip.anchoredPosition = new Vector2(n.anchoredPosition.x + w + 14f, chip.anchoredPosition.y);
        }
        castlePower.text = c.power.ToString("N0");
        castleHonor.text = c.honor.ToString("N0");
        bool three = c.defencePoints >= 0;
        castleDefencePill.gameObject.SetActive(three);
        if (three) castleDefence.text = c.defencePoints.ToString("N0");
        // two pills share the row, or three
        float x0 = castlePowerPill.anchoredPosition.x, gap = 10f, width = three ? 166f : 255f;
        RectTransform[] pills = { castlePowerPill, castleHonorPill, castleDefencePill };
        for (int i = 0; i < pills.Length; i++)
        {
            pills[i].anchoredPosition = new Vector2(x0 + i * (width + gap), pills[i].anchoredPosition.y);
            pills[i].sizeDelta = new Vector2(width, pills[i].sizeDelta.y);
        }
        SetCastleStatus(c.status, c.statusColor);
        Wire(castleDouse, c.douse);
        SetDouse(c.douseGems);
        castleScout.gameObject.SetActive(c.scout != null);
        Wire(castleScout, c.scout);
        castleDefenceLineup.gameObject.SetActive(c.defenceLineup != null);
        Wire(castleDefenceLineup, c.defenceLineup);
        castleAction.gameObject.SetActive(c.action != null);
        if (c.action != null) castleActionLabel.text = c.actionLabel;
        Wire(castleAction, c.action);
        shareTitle.text = $"Share {c.coords} to";
        Wire(shareGlobal, () => { sharePanel.SetActive(false); c.shareGlobal?.Invoke(); });
        shareAlliance.interactable = c.shareAlliance != null;
        Wire(shareAlliance, () => { sharePanel.SetActive(false); c.shareAlliance?.Invoke(); });
    }
}
