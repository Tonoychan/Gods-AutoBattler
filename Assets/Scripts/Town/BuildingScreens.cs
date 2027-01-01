using System;
using UnityEngine;

/// <summary>
/// Shared behaviour for the buildings' own screens (a framed popup with a title, a level line and a close button).
/// Layout: a prefab whose view derives from <see cref="BuildingWindowView"/> (Assets/UI/Prefabs/Screens).
/// </summary>
public abstract class BuildingScreen<TView> where TView : BuildingWindowView
{
    protected static readonly Color Green = new Color(0.24f, 0.61f, 0.31f);
    protected static readonly Color Teal = new Color(0.18f, 0.71f, 0.75f);
    protected static readonly Color Soft = new Color(0.42f, 0.32f, 0.25f);
    protected readonly TView v;
    float nextRefresh;

    public bool IsOpen => v.gameObject.activeSelf;

    protected BuildingScreen(RectTransform canvasRoot, TView prefab, string name)
    {
        v = UnityEngine.Object.Instantiate(prefab, canvasRoot, false);
        v.name = name;
        UiKit.Stretch((RectTransform)v.transform);
        if (v.dim != null) v.dim.onClick.AddListener(Close);
        v.close.onClick.AddListener(Close);
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        if (v.callout != null) v.callout.Hide();
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Refresh();
    }

    public void Close() => v.gameObject.SetActive(false);

    /// <summary>Refreshes 5 times a second while open (timers show whole seconds; every frame only made garbage).</summary>
    public void Tick()
    {
        if (!IsOpen || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.2f;
        Refresh();
    }

    protected abstract void Refresh();
}

/// <summary>The Town Hall's screen: every feature the Town Hall unlocks, with the level it needs.</summary>
public class TownHallScreen : BuildingScreen<TownHallView>
{
    readonly (TownFeatures.Feature feature, FeatureRowView row)[] rows;

    public TownHallScreen(UiKit ui, RectTransform canvasRoot) : base(canvasRoot, UiScreens.Instance.townHall, "TownHallScreen")
    {
        v.title.text = "Town Hall";
        rows = new (TownFeatures.Feature, FeatureRowView)[TownFeatures.All.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            var f = TownFeatures.All[i];
            var r = UnityEngine.Object.Instantiate(UiScreens.Instance.featureRow, v.list, false);
            r.name = f.id;
            r.featureName.text = f.name;
            r.description.text = f.description;
            r.reward.text = $"+{TownFeatures.UnlockGems}";
            r.claim.onClick.AddListener(() => Claim(f));
            rows[i] = (f, r);
        }
    }

    protected override void Refresh()
    {
        int th = PlayerBuildings.Current.Level(Buildings.TownHall);
        int open = TownFeatures.UnlockedAt(th), all = TownFeatures.All.Length;
        v.subtitle.text = open >= all
            ? $"Level {th} · all {all} features unlocked"
            : $"Level {th} · {open} of {all} features unlocked · clear stages and upgrade the Town Hall for more";
        foreach (var (f, r) in rows)
        {
            bool on = TownFeatures.IsUnlocked(f.id);
            int stage = TownFeatures.RequiredStage(f.id);
            r.badgeText.text = stage > 0 ? TownFeatures.StageName(stage) : $"TH {TownFeatures.RequiredTownHall(f.id)}";
            bool claimable = on && f.built && !TownFeatures.Claimed(f.id);   // a coming-soon feature pays when it's built
            r.background.color = on ? Color.white : new Color(0.93f, 0.89f, 0.83f);
            r.badge.color = on ? Teal : new Color(0.6f, 0.53f, 0.47f);
            r.claim.gameObject.SetActive(claimable);
            r.icon.gameObject.SetActive(!claimable);
            r.status.gameObject.SetActive(!claimable);
            r.icon.sprite = on ? HudIcons.Check : HudIcons.Lock;
            r.icon.color = on ? Green : Soft;
            r.status.color = on ? Green : Soft;
            r.status.text = !on ? (stage > 0 ? "Stage " + TownFeatures.StageName(stage) : $"Town Hall {TownFeatures.RequiredTownHall(f.id)}") : f.built ? "Claimed" : "Coming soon";
        }
    }

    async void Claim(TownFeatures.Feature f)
    {
        if (!await TownFeatures.ClaimAsync(f.id)) { Refresh(); return; }
        Refresh();
        RewardsPopup.Show(v.transform, RewardItem.Gems(TownFeatures.UnlockGems), f.name);
    }
}

/// <summary>A producer's screen (Coin Mine, Farm, Lumber Mill, Quarry): rate, how full it is and when it fills,
/// and COLLECT. One prefab (UiScreens.coinMine) for all four; <see cref="Open(string)"/> picks the building.</summary>
public class ProducerScreen : BuildingScreen<CoinMineView>
{
    readonly Action<string> toast;
    string id = Buildings.CoinMine;

    public ProducerScreen(UiKit ui, RectTransform canvasRoot, Action<string> toast) : base(canvasRoot, UiScreens.Instance.coinMine, "ProducerScreen")
    {
        this.toast = toast;
        v.collect.onClick.AddListener(Collect);
    }

    public void Open(string building)
    {
        id = building;
        v.title.text = Buildings.Name(id);
        var kind = Buildings.Produces(id);
        if (v.icon != null) v.icon.sprite = kind == SaveSync.Currency.Coins ? UiTheme.Instance.coinIcon : UiTheme.Instance.ResourceIcon(kind);
        Open();
    }

    protected override void Refresh()
    {
        var pb = PlayerBuildings.Current;
        int lv = pb.Level(id);
        int cap = Buildings.Capacity(id, lv), n = pb.Stored(id), perHour = Buildings.ProduceRate(id, lv);
        string what = Buildings.Product(id);
        v.subtitle.text = $"Level {lv} · keeps working while you're away";
        v.rate.text = $"{RewardItem.Short(perHour)} {what} / hour";
        v.stored.text = $"{RewardItem.Short(n)} / {RewardItem.Short(cap)}";
        v.bar.Value = Mathf.Max(0.02f, cap > 0 ? (float)n / cap : 0f);
        v.fullIn.text = n >= cap ? "Full: collect to keep going" : $"Full in {Buildings.Duration((cap - n) * 3600.0 / perHour)}";
        v.collect.interactable = n > 0;
        v.collectLabel.text = n > 0 ? $"Collect {RewardItem.Short(n)}" : "Nothing to collect";
    }

    void Collect()
    {
        int got = PlayerBuildings.Current.Collect(id);
        if (got > 0) v.callout.Say("Collected", (RectTransform)v.collect.transform, new[] { RewardItem.Of(Buildings.Produces(id), got) });
        Refresh();
    }
}
