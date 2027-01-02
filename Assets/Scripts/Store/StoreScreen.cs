using UnityEngine;

/// <summary>
/// The Store screen in the Town (StoreView prefab): Gems and Coins tabs of six real-money packs each (paid through
/// <see cref="Billing"/>, test mode) and a Free tab of rewarded ads (<see cref="RewardedAds"/>), all showing the Rewards popup.
/// </summary>
public class StoreScreen
{
    readonly StoreView v;
    readonly RectTransform canvasRoot;
    int tab;   // 0 gems, 1 coins, 2 free (ads)
    const int FreeTab = 2;
    bool busy;   // an ad or a purchase is running

    public bool IsOpen => v.gameObject.activeSelf;

    /// <summary>The scene's Store (the last one made), for the "+" buttons (<see cref="StoreLink"/>).</summary>
    static StoreScreen shared;

    /// <summary>Opens the scene's Store; makes one on the button's canvas if the scene has none yet.</summary>
    public static void OpenShared(Transform from, bool coins)
    {
        if (shared == null || shared.v == null)
            shared = new StoreScreen((RectTransform)from.GetComponentInParent<Canvas>().rootCanvas.transform);
        shared.Open(coins);
    }

    public StoreScreen(RectTransform canvasRoot)
    {
        shared = this;
        this.canvasRoot = canvasRoot;
        v = Object.Instantiate(UiScreens.Instance.store, canvasRoot, false);
        v.name = "StoreScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        for (int i = 0; i < v.tabs.Length; i++)
        {
            int k = i;
            v.tabs[i].onClick.AddListener(() => PickTab(k));
        }
        for (int i = 0; i < v.packs.Length; i++)
        {
            int k = i;
            v.packs[i].buy.onClick.AddListener(() => Buy(k));
        }
        v.restore.onClick.AddListener(() =>
            v.callout.Say("Packs are used up when bought, so there is nothing to restore.", (RectTransform)v.restore.transform));
        PlayerStore.Changed += OnChanged;
        PlayerDeals.Changed += OnChanged;
        PlayerInventory.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    public void Dispose()
    {
        PlayerStore.Changed -= OnChanged;
        PlayerDeals.Changed -= OnChanged;
        PlayerInventory.Changed -= OnChanged;
        if (shared == this) shared = null;
    }

    void OnChanged()
    {
        if (v == null) { Dispose(); return; }   // its scene is gone (a Store made by a "+" is never disposed)
        if (IsOpen) Refresh();
    }

    /// <summary>Opens on the coin tab (the coin "+" on the HUD) or the gem tab.</summary>
    public void Open(bool coins = false)
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        tab = coins ? 1 : 0;
        RewardedAds.Warm();
        Refresh();
    }

    public void Close()
    {
        v.callout.Hide();
        v.gameObject.SetActive(false);
    }

    void PickTab(int k)
    {
        if (k == tab) return;
        tab = k;
        v.callout.Hide();
        Refresh();
    }

    StorePack[] Packs => tab == 0 ? PlayerStore.GemPacks : PlayerStore.CoinPacks;

    void Refresh()
    {
        var inv = PlayerInventory.Current;
        var store = PlayerStore.Current;
        v.coins.text = RewardItem.Short(inv.coins);
        v.gems.text = RewardItem.Short(inv.gems);
        for (int i = 0; i < v.tabs.Length; i++)
        {
            bool on = i == tab;
            v.tabImages[i].sprite = on ? v.tabOn : v.tabOff;
            v.tabLabels[i].color = on ? v.tabOnText : v.tabOffText;
        }
        if (tab == FreeTab) { RefreshFree(); return; }
        string unit = tab == 0 ? "gems" : "coins";
        v.heading.text = tab == 0 ? "Gem packs" : "Coin packs";
        v.subtitle.text = $"Your first buy of each red-ribbon pack gives double {unit}";

        var packs = Packs;
        for (int i = 0; i < v.packs.Length; i++)
        {
            var pv = v.packs[i];
            bool has = i < packs.Length;
            pv.gameObject.SetActive(has);
            if (!has) continue;
            var p = packs[i];
            bool first = store.FirstBuyOpen(p);
            pv.edge.color = p.best ? v.bestEdgeColor : v.edgeColor;
            pv.background.color = p.best ? v.bestColor : v.cardColor;
            pv.icon.sprite = p.gems ? v.gemIcon : v.coinIcon;
            pv.icon.rectTransform.localScale = Vector3.one * p.iconScale;
            pv.ribbon.SetActive(first);
            pv.tag.SetActive(!string.IsNullOrEmpty(p.tag));
            pv.tagText.text = p.tag;
            pv.amount.text = RewardItem.Short(p.amount);
            pv.bonus.text = first ? $"+{RewardItem.Short(p.amount)} on first buy" : p.extraPercent > 0 ? $"+{p.extraPercent}% extra" : "";
            pv.bonus.color = first ? v.firstInk : v.extraInk;
            pv.buyLabel.text = p.price;
            pv.buy.interactable = true;
        }
    }

    void RefreshFree()
    {
        var deals = PlayerDeals.Current;
        v.heading.text = "Free rewards";
        bool on = BlueprintLiveOps.RewardedAds;
        v.subtitle.text = on ? "Watch a short video for a free reward, a few times every day" : "Free videos are paused right now, check back later";
        for (int i = 0; i < v.packs.Length; i++)
        {
            var pv = v.packs[i];
            bool has = i < PlayerDeals.AdOffers.Length;
            pv.gameObject.SetActive(has);
            if (!has) continue;
            var (id, amount, perDay) = PlayerDeals.AdOffers[i];
            int left = on ? deals.AdsLeft(i) : 0;
            pv.edge.color = v.edgeColor;
            pv.background.color = v.cardColor;
            pv.icon.sprite = id == "coins" ? v.coinIcon : id == "gems" ? v.gemIcon : v.shardIcon;
            pv.icon.rectTransform.localScale = Vector3.one * 0.7f;
            pv.ribbon.SetActive(false);
            pv.tag.SetActive(true);
            pv.tagText.text = "FREE";
            pv.amount.text = id == "shards" ? $"{amount} hero shards" : RewardItem.Short(amount);
            pv.bonus.text = !on ? "Paused" : left > 0 ? $"{left} of {perDay} left today" : "Back tomorrow";
            pv.bonus.color = left > 0 ? v.extraInk : v.firstInk;
            pv.buyLabel.text = left > 0 ? "Watch" : "Done";
            pv.buy.interactable = left > 0;
        }
    }

    async void Buy(int i)
    {
        if (busy) return;
        if (tab == FreeTab) { WatchAd(i); return; }
        var p = Packs[i];
        if (!GameEnvironment.MockPurchases) { v.callout.Say(GameEnvironment.NoPurchases, (RectTransform)v.packs[i].buy.transform); return; }
        busy = true;
        var got = await Billing.PayAsync(p.price, () => PlayerStore.Current.BuyAsync(p));
        busy = false;
        if (v == null) return;
        if (got == null) { v.callout.Say("The purchase didn't go through", (RectTransform)v.packs[i].buy.transform); return; }
        RewardsPopup.Show(canvasRoot, got, p.gems ? "Gems" : "Coins");
    }

    async void WatchAd(int i)
    {
        var at = (RectTransform)v.packs[i].buy.transform;
        if (PlayerDeals.Current.AdsLeft(i) <= 0) return;
        if (!RewardedAds.Ready) { v.callout.Say("No video right now, try again in a minute", at); return; }
        busy = true;
        v.packs[i].buyLabel.text = "...";
        bool watched = await RewardedAds.ShowAsync("store_" + PlayerDeals.AdOffers[i].id);
        var got = watched ? await PlayerDeals.Current.ClaimAdAsync(i) : null;
        busy = false;
        if (v == null) return;
        Refresh();
        if (!watched) { v.callout.Say("Watch the whole video to get the reward", at); return; }
        if (got == null) { v.callout.Say("The reward didn't go through", at); return; }
        RewardsPopup.Show(canvasRoot, got, "Free reward");
    }
}
