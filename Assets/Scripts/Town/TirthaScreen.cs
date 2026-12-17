using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tirtha Hall screen (TirthaView prefab): the day's pilgrimages, and the choose-heroes page opened from one.
/// The rules are in <see cref="PlayerTirtha"/>.
/// </summary>
public class TirthaScreen
{
    readonly TirthaView v;
    readonly RectTransform canvasRoot;
    readonly HeroPickTiles tiles;
    int offer = -1;                     // the pilgrimage being sent (-1 = list page)
    readonly string[] team = new string[3];
    int at;                             // the slot the next picked hero fills
    float nextRefresh;

    public bool IsOpen => v.gameObject.activeSelf;

    public TirthaScreen(RectTransform canvasRoot)
    {
        this.canvasRoot = canvasRoot;
        v = Object.Instantiate(UiScreens.Instance.tirtha, canvasRoot, false);
        v.name = "TirthaScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Back);
        for (int i = 0; i < v.offers.Length; i++)
        {
            int k = i;
            v.offers[i].choose.onClick.AddListener(() => OpenSend(k));
            v.offers[i].claim.onClick.AddListener(() => Claim(k));
        }
        for (int i = 0; i < v.slotButtons.Length; i++) { int k = i; v.slotButtons[i].onClick.AddListener(() => { team[k] = null; at = k; RefreshSend(); }); }
        v.send.onClick.AddListener(Send);
        tiles = new HeroPickTiles(v.grid, Pick);
        PlayerInventory.Changed += OnChanged;
        PlayerTirtha.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    public void Dispose()
    {
        PlayerInventory.Changed -= OnChanged;
        PlayerTirtha.Changed -= OnChanged;
    }

    void OnChanged() { if (v != null && IsOpen) Refresh(); }

    public void Open()
    {
        offer = -1;
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Refresh();
    }

    public void Close()
    {
        v.callout.Hide();
        v.gameObject.SetActive(false);
    }

    public void Back()
    {
        v.callout.Hide();
        if (offer >= 0) { offer = -1; Refresh(); }
        else Close();
    }

    public void Tick()
    {
        if (!IsOpen || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.5f;
        if (offer < 0) RefreshList();
    }

    void Refresh()
    {
        var inv = PlayerInventory.Current;
        v.food.text = inv.food.ToString("N0");
        v.wood.text = inv.wood.ToString("N0");
        v.stone.text = inv.stone.ToString("N0");
        var t = PlayerTirtha.Current;
        if (offer >= t.offers.Count || (offer >= 0 && t.offers[offer].Sent)) offer = -1;
        v.listPage.SetActive(offer < 0);
        v.sendPage.SetActive(offer >= 0);
        v.title.text = offer < 0 ? "Tirtha Hall" : $"Pilgrimage to {t.offers[offer].place}";
        if (offer < 0) RefreshList(); else RefreshSend();
    }

    // ================================================================ list page

    void RefreshList()
    {
        int level = PlayerTirtha.Level;
        v.levelPill.text = $"Level {Buildings.Roman(level)}";
        var art = TownBuildingArt.Instance?.For(Buildings.TirthaHall, level);
        if (art != null && art.sprite != null) v.picture.sprite = art.sprite;
        v.picture.enabled = v.picture.sprite != null;
        v.perDay.text = Buildings.TirthaOffers(level).ToString();
        v.newList.text = Buildings.Duration((PlayerTirtha.NewListAt - System.DateTime.Now).TotalSeconds);
        int nextAt = PlayerTirtha.NextOfferAt(level);
        v.next.text = level >= Buildings.MaxLevel ? "Max level"
                    : nextAt > 0 && nextAt <= Buildings.MaxLevel ? $"Level {Buildings.Roman(nextAt)}: pilgrimage {Buildings.TirthaOffers(nextAt)}"
                    : $"Level {Buildings.Roman(level + 1)}: better rewards";

        // two columns; the rows share the height (at least 430 each, then the list scrolls)
        var t = PlayerTirtha.Current;
        var area = (RectTransform)v.offerGrid.transform.parent;
        int rows = Mathf.Max(1, (t.offers.Count + 1) / 2);
        float w = (area.rect.width - v.offerGrid.spacing.x) / 2f;
        float h = Mathf.Max(430f, (area.rect.height - v.offerGrid.spacing.y * (rows - 1)) / rows);
        v.offerGrid.cellSize = new Vector2(Mathf.Max(200f, w), h);

        for (int i = 0; i < v.offers.Length; i++)
        {
            var ov = v.offers[i];
            bool has = i < t.offers.Count;
            if (ov.gameObject.activeSelf != has) ov.gameObject.SetActive(has);
            if (!has) continue;
            var o = t.offers[i];
            bool road = t.OnRoad(i), back = t.Returned(i);
            ov.title.text = o.place;
            ov.hours.text = $"{o.hours}h";
            ov.background.color = back ? v.readyBack : v.cardColor;
            ov.edge.color = back ? v.readyEdge : v.edgeColor;
            ov.chip.SetActive(!o.Sent);
            ov.chipText.text = o.heroes == 1 ? "Any hero" : $"Any {o.heroes} heroes";
            for (int f = 0; f < ov.faces.Length; f++)
            {
                bool on = o.Sent && f < o.sent.Count;
                ov.faces[f].SetActive(on);
                if (on) HeroPickTiles.ShowHero(ov.faceFrames[f], ov.faceImages[f], o.sent[f]);
            }
            ov.status.gameObject.SetActive(o.Sent);
            ov.status.text = back ? "Returned" : "On the road";
            ov.status.color = back ? v.greenInk : v.mutedInk;
            ov.status.rectTransform.anchoredPosition = new Vector2(o.sent.Count * 104f + 12f, 0f);
            ShowRewards(o, ov.rewards, ov.rewardIcons, ov.rewardAmounts);
            ov.choose.gameObject.SetActive(!o.Sent);
            ov.claim.gameObject.SetActive(back);
            ov.barRow.SetActive(road);
            if (road)
            {
                ov.bar.Value = Mathf.Max(0.04f, t.Progress(i));
                ov.left.text = Buildings.Duration(t.SecondsLeft(i));
            }
        }
    }

    void ShowRewards(PlayerTirtha.Offer o, GameObject[] chips, Image[] icons, TMPro.TMP_Text[] amounts)
    {
        for (int r = 0; r < chips.Length; r++)
        {
            bool on = r < o.rewards.Count;
            chips[r].SetActive(on);
            if (!on) continue;
            var rw = o.rewards[r];
            icons[r].sprite = Icon(rw);
            amounts[r].text = rw.amount.ToString("N0");
        }
    }

    Sprite Icon(PlayerTirtha.Reward r) => r.kind switch
    {
        RewardKind.Food => UiTheme.Instance.foodIcon,
        RewardKind.Wood => UiTheme.Instance.woodIcon,
        RewardKind.Stone => UiTheme.Instance.stoneIcon,
        RewardKind.HeroShards => GameCatalog.Instance.Hero(r.id) is HeroDefinition h && HeroMenuArt.Face(h) != null ? HeroMenuArt.Face(h) : v.shardIcon,
        _ => v.coinIcon,
    };

    void Claim(int i)
    {
        var got = PlayerTirtha.Current.Claim(i);
        if (got.Count > 0) RewardsPopup.Show(canvasRoot, got, "Pilgrims returned");
    }

    // ================================================================ send page

    void OpenSend(int i)
    {
        offer = i;
        for (int k = 0; k < team.Length; k++) team[k] = null;
        at = 0;
        Refresh();
    }

    int Need => PlayerTirtha.Current.offers[offer].heroes;
    bool Full => team.Take(Need).All(x => x != null);

    void RefreshSend()
    {
        var o = PlayerTirtha.Current.offers[offer];
        v.travel.text = $"{o.hours}h";
        for (int i = 0; i < v.slots.Length; i++)
        {
            bool used = i < o.heroes;
            v.slots[i].SetActive(used);
            if (!used) continue;
            bool has = team[i] != null, on = i == at && !Full;
            v.slotPlus[i].SetActive(!has);
            v.slotHeroes[i].SetActive(has);
            if (has) HeroPickTiles.ShowHero(v.slotFrames[i], v.slotFaces[i], team[i]);
            v.slotEdges[i].color = on ? v.slotOnEdge : has ? v.slotFullEdge : v.slotEmptyEdge;
            v.slotBacks[i].color = on ? v.slotOn : v.slotEmpty;
            var def = has ? GameCatalog.Instance.Hero(team[i]) : null;
            v.slotWho[i].text = has ? (def != null ? LiveGameData.DisplayName(def) : team[i]) : on ? "Choosing" : "Empty";
            v.slotWho[i].color = has ? v.greenInk : v.mutedInk;
        }
        ShowRewards(o, v.sendRewards, v.sendRewardIcons, v.sendRewardAmounts);
        v.hint.text = Full ? $"All slots filled. Back in {o.hours}h." : $"Choose any hero for slot {at + 1}";
        v.sendImage.sprite = Full ? v.goldSprite : v.disabledSprite;
        tiles.Show(HeroPickTiles.Owned(), id => PlayerTirtha.Current.IsAway(id) ? "AWAY" : PlayerGurukul.Current.IsTraining(id) ? "TRAINING" : team.Contains(id) ? "CHOSEN" : null, id => team.Contains(id));
    }

    void Pick(string id, HeroTileView t)
    {
        if (HeroDuties.Busy(id) is string busy) { v.callout.Say(busy, (RectTransform)t.transform); return; }
        int mine = System.Array.IndexOf(team, id);
        if (mine >= 0) { team[mine] = null; at = mine; RefreshSend(); return; }   // tap a chosen hero again: take it out
        if (Full) { v.callout.Say("All slots are filled: tap a slot to change it", (RectTransform)t.transform); return; }
        team[at] = id;
        int free = System.Array.FindIndex(team, 0, Need, x => x == null);
        at = free < 0 ? at : free;
        RefreshSend();
    }

    void Send()
    {
        var err = PlayerTirtha.Current.Send(offer, team.Take(Need).ToList());
        if (err != null) { v.callout.Say(err, (RectTransform)v.send.transform); return; }
        offer = -1;
        Refresh();
    }
}
