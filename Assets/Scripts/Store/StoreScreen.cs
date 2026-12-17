using UnityEngine;

/// <summary>
/// The Store screen in the Town (StoreView prefab): Gems, Coins and Resources tabs of six real-money packs each
/// (Resources: Food, Wood, Stone, two bundles and the builder pack).
/// Purchases are mocked (PlayerStore gives the amount at once) and show the Rewards popup.
/// </summary>
public class StoreScreen
{
    readonly StoreView v;
    readonly RectTransform canvasRoot;
    int tab;   // 0 gems, 1 coins, 2 resources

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
            v.callout.Say("Packs are used up when bought, and a builder is yours for good, so there is nothing to restore.", (RectTransform)v.restore.transform));
        PlayerStore.Changed += OnChanged;
        PlayerInventory.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    public void Dispose()
    {
        PlayerStore.Changed -= OnChanged;
        PlayerInventory.Changed -= OnChanged;
        if (shared == this) shared = null;
    }

    void OnChanged()
    {
        if (v == null) { Dispose(); return; }   // its scene is gone (a Store made by a "+" is never disposed)
        if (IsOpen) Refresh();
    }

    /// <summary>Opens on the coin tab (the coin "+" on the HUD) or the gem tab.</summary>
    public void Open(bool coins = false) => OpenTab(coins ? 1 : 0);

    /// <summary>Opens on the Resources tab (resource packs and the builder pack).</summary>
    public void OpenResources() => OpenTab(2);

    void OpenTab(int k)
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        tab = Mathf.Clamp(k, 0, v.tabs.Length - 1);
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

    StorePack[] Packs => tab == 0 ? PlayerStore.GemPacks : tab == 1 ? PlayerStore.CoinPacks : PlayerStore.ResourcePacks;

    void Refresh()
    {
        var inv = PlayerInventory.Current;
        var store = PlayerStore.Current;
        v.coins.text = inv.coins.ToString("N0");
        v.gems.text = inv.gems.ToString("N0");
        for (int i = 0; i < v.tabs.Length; i++)
        {
            bool on = i == tab;
            v.tabImages[i].sprite = on ? v.tabOn : v.tabOff;
            v.tabLabels[i].color = on ? v.tabOnText : v.tabOffText;
        }
        string unit = tab == 0 ? "gems" : tab == 1 ? "coins" : "resources";
        v.heading.text = tab == 0 ? "Gem packs" : tab == 1 ? "Coin packs" : "Resources";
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
            pv.icon.sprite = tab == 2 && v.resourceIcons != null && p.icon < v.resourceIcons.Length ? v.resourceIcons[p.icon] : p.gems ? v.gemIcon : v.coinIcon;
            pv.icon.rectTransform.localScale = Vector3.one * p.iconScale;
            pv.ribbon.SetActive(first);
            pv.tag.SetActive(!string.IsNullOrEmpty(p.tag));
            pv.tagText.text = p.tag;
            pv.amount.text = p.label ?? p.amount.ToString("N0");
            pv.bonus.text = p.builder ? (PlayerStore.BuilderOwned ? "Two builds at once" : "Build two at once, for good")
                          : first ? $"+{p.amount:N0} on first buy" : p.extraPercent > 0 ? $"+{p.extraPercent}% extra" : "";
            pv.bonus.color = first ? v.firstInk : v.extraInk;
            pv.buyLabel.text = p.builder && PlayerStore.BuilderOwned ? "Owned" : p.price;
        }
    }

    void Buy(int i)
    {
        var p = Packs[i];
        if (!GameEnvironment.MockPurchases) { v.callout.Say(GameEnvironment.NoPurchases, (RectTransform)v.packs[i].buy.transform); return; }
        if (p.builder && PlayerStore.BuilderOwned) { v.callout.Say("You already have both builders", (RectTransform)v.packs[i].buy.transform); return; }
        var got = PlayerStore.Current.Buy(p);   // MOCK: real billing goes here
        if (p.builder) { v.callout.Say("A second builder joins your town: two builds at once!", (RectTransform)v.packs[i].buy.transform); Refresh(); return; }
        RewardsPopup.Show(canvasRoot, got, p.gems ? "Gems" : p.IsResources ? "Resources" : "Coins");
    }
}
