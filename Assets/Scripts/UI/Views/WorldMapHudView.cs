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
        public Action town, myCastle, profile, squads;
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

    [Header("Squads panel")]
    [SerializeField] GameObject squads;
    [SerializeField] TMP_Text squadsHint;
    [SerializeField] Button squadsClose;
    [SerializeField] SquadRowView[] squadRows;

    [Header("Toast")]
    [SerializeField] TMP_Text toast;
    float toastUntil;

    Action onCardAction;

    public SquadRowView[] SquadRows => squadRows;
    public bool SquadsOpen => squads != null && squads.activeSelf;
    public void ShowSquads(string hint) { HideCard(); squads.SetActive(true); squadsHint.text = hint; }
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
        Wire(cardClose, HideCard);
        Wire(cardAction, () => onCardAction?.Invoke());
        HideCard();
        HideSquads();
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

    /// <summary>Shows the tapped thing's card. actionLabel null = no action button.</summary>
    public void ShowCard(Sprite icon, string title, string sub, string body, string actionLabel = null, Action action = null)
    {
        HideSquads();
        card.SetActive(true);
        cardIcon.sprite = icon;
        cardIcon.enabled = icon != null;
        cardIcon.preserveAspect = true;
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
