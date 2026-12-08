using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>Shared look for the buildings' own screens: a framed popup with a title, a level line and a close button.</summary>
public abstract class BuildingScreen
{
    protected static readonly Color Panel = new Color(0.1f, 0.05f, 0.22f, 0.99f);
    protected static readonly Color Green = new Color(0.49f, 0.88f, 0.56f);
    protected static readonly Color GreenDark = new Color(0.18f, 0.54f, 0.26f);
    protected static readonly Color Soft = new Color(0.89f, 0.85f, 1f);
    protected static readonly Color Muted = new Color(0.8f, 0.72f, 0.94f);

    protected readonly UiKit ui;
    protected readonly GameObject overlay;
    protected readonly RectTransform win;
    protected readonly TMP_Text title, subtitle;
    protected readonly float w, h;

    public bool IsOpen => overlay.activeSelf;

    protected BuildingScreen(UiKit ui, RectTransform canvasRoot, string name, Vector2 size)
    {
        this.ui = ui;
        w = size.x;
        h = size.y;
        win = ui.Popup(canvasRoot, name, size, Close, out overlay);
        var bg = win.GetComponent<Image>();
        bg.sprite = SummonArt.SoftPill;
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = 24f / 34f;
        bg.color = Panel;
        Frame(win, new Color(1f, 0.82f, 0.48f, 0.65f), 34f);

        title = ui.Text(win, "", 52, TitleGold, TextAlignmentOptions.Left, true);
        At(title.rectTransform, TopLeft, new Vector2(44f, -36f), new Vector2(w - 180f, 62f));
        subtitle = ui.Text(win, "", 22, Muted, TextAlignmentOptions.Left);
        At(subtitle.rectTransform, TopLeft, new Vector2(46f, -100f), new Vector2(w - 180f, 32f));

        var close = GachaScreen.RoundButton(win, "Close", new Color(0.05f, 0.02f, 0.13f, 0.85f), 68f, Close);
        At(close, TopRight, new Vector2(-36f, -36f), new Vector2(68f, 68f));
        GachaScreen.AddRing(close, new Color(1f, 0.82f, 0.48f, 0.6f));
        var x = ui.Text(close, "X", 30, Gold, TextAlignmentOptions.Center, true);
        UiKit.Stretch(x.rectTransform, 0, 0, 0, 2);

        overlay.SetActive(false);
    }

    public void Open()
    {
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        Refresh();
    }

    public void Close() => overlay.SetActive(false);

    float nextRefresh;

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
public class TownHallScreen : BuildingScreen
{
    const float RowH = 96f;
    readonly Row[] rows;

    class Row
    {
        public TownFeatures.Feature feature;
        public Image bg, badgeBg, icon;
        public TMP_Text badge, status;
    }

    public TownHallScreen(UiKit ui, RectTransform canvasRoot) : base(ui, canvasRoot, "TownHallScreen", new Vector2(1160f, 860f))
    {
        title.text = "Town Hall";
        var list = UiKit.Make("Features", win);
        At(list, TopLeft, new Vector2(44f, -152f), new Vector2(w - 88f, h - 196f));

        rows = new Row[TownFeatures.All.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            var f = TownFeatures.All[i];
            var r = new Row { feature = f };
            var rt = UiKit.Make(f.id, list);
            At(rt, TopLeft, new Vector2(0f, -i * (RowH + 12f)), new Vector2(w - 88f, RowH));
            r.bg = Rounded(rt, new Color(1f, 1f, 1f, 0.05f), 22f);

            var badge = UiKit.Make("Level", rt);
            At(badge, new Vector2(0f, 0.5f), new Vector2(64f, 0f), new Vector2(96f, 60f));
            badge.pivot = new Vector2(0.5f, 0.5f);
            r.badgeBg = Rounded(badge, GreenDark, 16f);
            r.badge = ui.Text(badge, $"TH {Buildings.Roman(f.townHall)}", 22, Color.white, TextAlignmentOptions.Center, true);
            UiKit.Stretch(r.badge.rectTransform, 0, 0, 0, 2);

            var name = ui.Text(rt, f.name, 30, Color.white, TextAlignmentOptions.Left, true);
            At(name.rectTransform, TopLeft, new Vector2(140f, -12f), new Vector2(560f, 40f));
            var desc = ui.Text(rt, f.description, 20, Soft, TextAlignmentOptions.Left);
            At(desc.rectTransform, TopLeft, new Vector2(140f, -52f), new Vector2(620f, 30f));

            r.icon = SummonArt.Deco(rt, "Icon", HudIcons.Check, Green, new Vector2(30f, 30f), Vector2.zero);
            At(r.icon.rectTransform, new Vector2(1f, 0.5f), new Vector2(-262f, 0f), new Vector2(30f, 30f));
            r.status = ui.Text(rt, "", 22, Green, TextAlignmentOptions.Left, true);
            At(r.status.rectTransform, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(220f, 60f));
            rows[i] = r;
        }
    }

    protected override void Refresh()
    {
        int th = PlayerBuildings.Current.Level(Buildings.TownHall);
        subtitle.text = $"LEVEL {Buildings.Roman(th)}  ·  {TownFeatures.UnlockedAt(th)} of {TownFeatures.All.Length} features unlocked  ·  upgrade the Town Hall to unlock more";
        foreach (var r in rows)
        {
            bool open = th >= r.feature.townHall;
            bool live = r.feature.built;   // built features say UNLOCKED; the rest add "coming soon"
            r.bg.color = open ? new Color(0.29f, 0.88f, 0.42f, 0.10f) : new Color(1f, 1f, 1f, 0.05f);
            r.badgeBg.color = open ? GreenDark : new Color(0.25f, 0.18f, 0.4f);
            r.icon.sprite = open ? HudIcons.Check : HudIcons.Lock;
            r.icon.color = open ? Green : Muted;
            r.status.color = open ? Green : Muted;
            r.status.text = open ? (live ? "UNLOCKED" : "UNLOCKED\n<size=75%>coming soon</size>") : $"TOWN HALL {Buildings.Roman(r.feature.townHall)}";
        }
    }
}

/// <summary>The Coin Mine's screen: rate, how full it is and when it fills, and COLLECT.</summary>
public class CoinMineScreen : BuildingScreen
{
    readonly Action<string> toast;
    readonly TMP_Text rate, stored, fullIn;
    readonly RectTransform fill;
    readonly Button collect;

    public CoinMineScreen(UiKit ui, RectTransform canvasRoot, Action<string> toast) : base(ui, canvasRoot, "CoinMineScreen", new Vector2(980f, 600f))
    {
        this.toast = toast;
        title.text = "Coin Mine";

        var coin = SummonArt.Deco(win, "Coin", HudIcons.Coin, Color.white, new Vector2(56f, 56f), Vector2.zero);
        At(coin.rectTransform, TopLeft, new Vector2(46f, -166f), new Vector2(56f, 56f));
        rate = ui.Text(win, "", 34, Color.white, TextAlignmentOptions.Left, true);
        At(rate.rectTransform, TopLeft, new Vector2(118f, -170f), new Vector2(600f, 48f));

        var label = ui.Text(win, "STORED", 20, Muted, TextAlignmentOptions.Left, true);
        At(label.rectTransform, TopLeft, new Vector2(46f, -258f), new Vector2(300f, 28f));
        label.characterSpacing = 6f;
        stored = ui.Text(win, "", 26, Color.white, TextAlignmentOptions.Right, true);
        At(stored.rectTransform, TopRight, new Vector2(-46f, -254f), new Vector2(500f, 34f));
        var bar = UiKit.Make("Bar", win);
        At(bar, TopLeft, new Vector2(46f, -298f), new Vector2(w - 92f, 40f));
        Rounded(bar, new Color(0f, 0f, 0f, 0.45f), 20f);
        fill = UiKit.Make("Fill", bar);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0.5f, 1f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        Rounded(fill, new Color(1f, 0.76f, 0.25f), 20f);
        fullIn = ui.Text(win, "", 22, Soft, TextAlignmentOptions.Left);
        At(fullIn.rectTransform, TopLeft, new Vector2(46f, -352f), new Vector2(w - 92f, 30f));

        collect = ActionButton(ui, win, "COLLECT", true, Collect, 36f);
        At((RectTransform)collect.transform, Bottom, new Vector2(0f, 44f), new Vector2(w - 92f, 100f));
    }

    protected override void Refresh()
    {
        var pb = PlayerBuildings.Current;
        int lv = pb.Level(Buildings.CoinMine);
        int cap = Buildings.MineCapacity(lv), n = pb.MineStored, perHour = Buildings.MineRate(lv);
        subtitle.text = $"LEVEL {Buildings.Roman(lv)}  ·  keeps digging while you're away";
        rate.text = $"{perHour:N0} coins / hour";
        stored.text = $"{n:N0} / {cap:N0}";
        fill.anchorMax = new Vector2(Mathf.Max(0.02f, cap > 0 ? (float)n / cap : 0f), 1f);
        fullIn.text = n >= cap ? "Full: collect to keep mining" : $"Full in {Buildings.Duration((cap - n) * 3600.0 / perHour)}";
        collect.interactable = n > 0;
        collect.GetComponentInChildren<TMP_Text>().text = n > 0 ? $"COLLECT {n:N0}" : "NOTHING TO COLLECT";
    }

    void Collect()
    {
        int got = PlayerBuildings.Current.CollectMine();
        if (got > 0) toast?.Invoke($"+{got:N0} coins");
        Refresh();
    }
}
