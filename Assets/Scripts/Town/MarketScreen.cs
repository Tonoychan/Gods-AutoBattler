using UnityEngine;

/// <summary>
/// Kubera's Market screen (MarketView prefab): the Trade tab (give one resource, get another at the Market's rate,
/// up to the daily limit) and the Buy-with-gems tab. The rules are in <see cref="KuberaMarket"/>.
/// </summary>
public class MarketScreen
{
    readonly MarketView v;
    readonly RectTransform canvasRoot;
    int tab;
    int from, to = 1, give;   // indices into KuberaMarket.Resources
    float nextRefresh;

    public bool IsOpen => v.gameObject.activeSelf;

    public MarketScreen(RectTransform canvasRoot)
    {
        this.canvasRoot = canvasRoot;
        v = Object.Instantiate(UiScreens.Instance.market, canvasRoot, false);
        v.name = "MarketScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        for (int i = 0; i < v.tabs.Length; i++) { int k = i; v.tabs[i].onClick.AddListener(() => { tab = k; v.callout.Hide(); Refresh(); }); }
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            v.gives[i].button.onClick.AddListener(() => Pick(k, true));
            v.gets[i].button.onClick.AddListener(() => Pick(k, false));
            for (int p = 0; p < 3; p++) { int pk = p; v.columns[i].buys[p].onClick.AddListener(() => Buy(k, pk)); }
        }
        v.amount.onValueChanged.AddListener(x => { give = Mathf.RoundToInt(x / 100f) * 100; Refresh(); });
        v.less.onClick.AddListener(() => SetGive(give - 1000));
        v.more.onClick.AddListener(() => SetGive(give + 1000));
        v.max.onClick.AddListener(() => SetGive(int.MaxValue));
        v.trade.onClick.AddListener(Trade);
        PlayerInventory.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    public void Dispose() => PlayerInventory.Changed -= OnChanged;

    void OnChanged() { if (v != null && IsOpen) Refresh(); }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        tab = 0;
        give = 0;
        Refresh();
    }

    public void Close()
    {
        v.callout.Hide();
        v.gameObject.SetActive(false);
    }

    /// <summary>Call every frame: the reset countdown (and a new day) while open.</summary>
    public void Tick()
    {
        if (!IsOpen || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 1f;
        Refresh();
    }

    static SaveSync.Currency R(int i) => KuberaMarket.Resources[i];

    void Pick(int i, bool giveSide)
    {
        if (!KuberaMarket.Open(R(i))) { Say(KuberaMarket.StoneLocked, (giveSide ? v.gives : v.gets)[i].transform); return; }
        if (giveSide) { if (i == to) to = from; from = i; }
        else { if (i == from) from = to; to = i; }
        give = 0;
        Refresh();
    }

    void SetGive(int n)
    {
        give = Mathf.Clamp(n, 0, KuberaMarket.MaxGive(R(from), KuberaMarket.Level));
        Refresh();
    }

    void Refresh()
    {
        var inv = PlayerInventory.Current;
        v.food.text = RewardItem.Short(inv.food);
        v.wood.text = RewardItem.Short(inv.wood);
        v.stone.text = RewardItem.Short(inv.stone);
        v.gems.text = RewardItem.Short(inv.gems);
        v.gemPill.SetActive(tab == 1);
        for (int i = 0; i < v.tabs.Length; i++)
        {
            v.tabImages[i].sprite = i == tab ? v.tabOn : v.tabOff;
            v.tabLabels[i].color = i == tab ? v.tabOnText : v.tabOffText;
        }
        v.tradePage.SetActive(tab == 0);
        v.gemsPage.SetActive(tab == 1);
        if (tab == 0) RefreshTrade(inv); else RefreshGems(inv);
    }

    void RefreshTrade(PlayerInventory inv)
    {
        int level = KuberaMarket.Level;
        bool maxLevel = level >= Buildings.MaxLevel;
        v.levelPill.text = $"Level {level}";
        var art = TownBuildingArt.Instance?.For(Buildings.KuberaMarket, level);
        if (art != null && art.sprite != null) v.picture.sprite = art.sprite;
        v.picture.enabled = v.picture.sprite != null;
        int limit = KuberaMarket.Limit(level);
        v.rate.text = $"{Buildings.MarketBack(level)}%";
        v.limit.text = RewardItem.Short(limit);
        v.next.text = maxLevel ? "Max level" : $"Level {level + 1}: {Buildings.MarketBack(level + 1)}% rate, {RewardItem.Short(KuberaMarket.Limit(level + 1))} a day";

        int max = KuberaMarket.MaxGive(R(from), level);
        give = Mathf.Clamp(give, 0, max);
        int got = KuberaMarket.Get(give, level), used = KuberaMarket.ReceivedToday;
        for (int i = 0; i < 3; i++)
        {
            Paint(v.gives[i], i == from, KuberaMarket.Open(R(i)));
            Paint(v.gets[i], i == to, KuberaMarket.Open(R(i)));
        }
        v.haveGive.text = $"You have {RewardItem.Short(inv.Amount(R(from)))}";
        v.haveGet.text = $"You have {RewardItem.Short(inv.Amount(R(to)))}";
        v.giveIcon.sprite = v.resourceIcons[from];
        v.getIcon.sprite = v.resourceIcons[to];
        v.give.text = RewardItem.Short(give);
        v.get.text = $"+{RewardItem.Short(got)}";
        v.rateArrow.text = $"{Buildings.MarketBack(level)}%";
        v.amount.SetValueWithoutNotify(0);   // max first, so the value isn't clamped by an older max
        v.amount.maxValue = Mathf.Max(1, max);
        v.amount.SetValueWithoutNotify(give);
        v.amount.interactable = max > 0;

        v.received.text = $"{RewardItem.Short(used + got)} / {RewardItem.Short(limit)}";
        float u = Mathf.Clamp01(used / (float)limit), a = Mathf.Clamp01(got / (float)limit);
        v.usedFill.anchorMax = new Vector2(u, 1f);
        v.addFill.anchorMin = new Vector2(u, 0f);
        v.addFill.anchorMax = new Vector2(Mathf.Min(1f, u + a), 1f);
        v.usedFill.gameObject.SetActive(u > 0f);
        v.addFill.gameObject.SetActive(a > 0f);
        var left = KuberaMarket.ResetsAt - GameClock.Now;
        v.resets.text = $"Limit resets in {Buildings.Duration(left.TotalSeconds)}";
        v.tradeImage.sprite = got > 0 ? v.goldSprite : v.disabledSprite;
    }

    void Paint(MarketPickView p, bool on, bool open)
    {
        p.edge.color = on ? v.pickEdgeOn : v.pickEdgeOff;
        p.background.color = on ? v.pickOn : v.pickOff;
        var c = open ? Color.white : new Color(1f, 1f, 1f, 0.4f);
        p.icon.color = c;
        p.label.alpha = open ? 1f : 0.5f;
    }

    void RefreshGems(PlayerInventory inv)
    {
        for (int c = 0; c < 3; c++)
        {
            var col = v.columns[c];
            bool open = KuberaMarket.Open(R(c));
            col.own.text = open ? $"You have {RewardItem.Short(inv.Amount(R(c)))}" : $"Opens at Town Hall {TownFeatures.RequiredTownHall(TownFeatures.Quarry)}";
            for (int p = 0; p < 3; p++)
            {
                col.amounts[p].text = RewardItem.Short(KuberaMarket.PackAmount(R(c), p));
                col.prices[p].text = RewardItem.Short(KuberaMarket.PackPrice(p));
                col.buys[p].GetComponent<UnityEngine.UI.Image>().sprite = open ? v.goldSprite : v.disabledSprite;
            }
        }
    }

    void Trade()
    {
        int got = KuberaMarket.Get(give, KuberaMarket.Level);
        var err = KuberaMarket.Trade(R(from), R(to), give);
        if (err != null) { Say(err, v.trade.transform); return; }
        give = 0;
        RewardsPopup.Show(canvasRoot, RewardItem.Of(R(to), got), "Trade complete");
        Refresh();
    }

    void Buy(int c, int p)
    {
        var err = KuberaMarket.Buy(R(c), p);
        if (err != null) { Say(err, v.columns[c].buys[p].transform); return; }
        RewardsPopup.Show(canvasRoot, RewardItem.Of(R(c), KuberaMarket.PackAmount(R(c), p)), "Kubera's Market");
    }

    void Say(string msg, Transform at) => v.callout.Say(msg, (RectTransform)at);
}
