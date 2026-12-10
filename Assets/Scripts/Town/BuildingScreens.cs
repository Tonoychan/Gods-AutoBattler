using System;
using UnityEngine;

/// <summary>
/// Shared behaviour for the buildings' own screens (a framed popup with a title, a level line and a close button).
/// Layout: a prefab whose view derives from <see cref="BuildingWindowView"/> (Assets/UI/Prefabs/Screens).
/// </summary>
public abstract class BuildingScreen<TView> where TView : BuildingWindowView
{
    protected static readonly Color Green = new Color(0.49f, 0.95f, 0.56f);
    protected readonly TView v;
    float nextRefresh;

    public bool IsOpen => v.gameObject.activeSelf;

    protected BuildingScreen(RectTransform canvasRoot, TView prefab, string name)
    {
        v = UnityEngine.Object.Instantiate(prefab, canvasRoot, false);
        v.name = name;
        UiKit.Stretch((RectTransform)v.transform);
        v.dim.onClick.AddListener(Close);
        v.close.onClick.AddListener(Close);
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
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
            r.badgeText.text = $"TH {Buildings.Roman(f.townHall)}";
            r.featureName.text = f.name;
            r.description.text = f.description;
            rows[i] = (f, r);
        }
    }

    protected override void Refresh()
    {
        int th = PlayerBuildings.Current.Level(Buildings.TownHall);
        v.subtitle.text = $"LEVEL {Buildings.Roman(th)}  ·  {TownFeatures.UnlockedAt(th)} of {TownFeatures.All.Length} features unlocked  ·  upgrade the Town Hall to unlock more";
        var theme = UiTheme.Instance;
        foreach (var (f, r) in rows)
        {
            bool open = th >= f.townHall;
            bool live = f.built;   // built features say UNLOCKED; the rest add "coming soon"
            r.background.color = open ? new Color(0.75f, 1f, 0.8f) : Color.white;
            r.badge.sprite = open ? theme.greenSprite : theme.greySprite;
            r.icon.sprite = open ? HudIcons.Check : HudIcons.Lock;
            r.icon.color = open ? Green : HyperColors.Muted;
            r.status.color = open ? Green : HyperColors.Muted;
            r.status.text = open ? (live ? "UNLOCKED" : "UNLOCKED\n<size=75%>coming soon</size>") : $"TOWN HALL {Buildings.Roman(f.townHall)}";
        }
    }
}

/// <summary>The Coin Mine's screen: rate, how full it is and when it fills, and COLLECT.</summary>
public class CoinMineScreen : BuildingScreen<CoinMineView>
{
    readonly Action<string> toast;

    public CoinMineScreen(UiKit ui, RectTransform canvasRoot, Action<string> toast) : base(canvasRoot, UiScreens.Instance.coinMine, "CoinMineScreen")
    {
        this.toast = toast;
        v.title.text = "Coin Mine";
        v.collect.onClick.AddListener(Collect);
    }

    protected override void Refresh()
    {
        var pb = PlayerBuildings.Current;
        int lv = pb.Level(Buildings.CoinMine);
        int cap = Buildings.MineCapacity(lv), n = pb.MineStored, perHour = Buildings.MineRate(lv);
        v.subtitle.text = $"LEVEL {Buildings.Roman(lv)}  ·  keeps digging while you're away";
        v.rate.text = $"{perHour:N0} coins / hour";
        v.stored.text = $"{n:N0} / {cap:N0}";
        v.bar.Value = Mathf.Max(0.02f, cap > 0 ? (float)n / cap : 0f);
        v.fullIn.text = n >= cap ? "Full: collect to keep mining" : $"Full in {Buildings.Duration((cap - n) * 3600.0 / perHour)}";
        v.collect.interactable = n > 0;
        v.collectLabel.text = n > 0 ? $"COLLECT {n:N0}" : "NOTHING TO COLLECT";
    }

    void Collect()
    {
        int got = PlayerBuildings.Current.CollectMine();
        if (got > 0) toast?.Invoke($"+{got:N0} coins");
        Refresh();
    }
}
