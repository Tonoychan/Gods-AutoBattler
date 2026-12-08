using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// The Academy's research screen (design "A · Temple tree"): left, the research tree scrolling down from Academy I to
/// XI (one row per Academy level, lines from each research to the ones it opens); right, the selected research's
/// bonus now → next, its requirements, cost and time, and RESEARCH (or the one research in progress).
/// </summary>
public class ResearchScreen
{
    static readonly Color Panel = new Color(0.1f, 0.05f, 0.22f, 0.99f);
    static readonly Color Green = new Color(0.49f, 0.88f, 0.56f);
    static readonly Color GreenDark = new Color(0.18f, 0.54f, 0.26f);
    static readonly Color Muted = new Color(0.8f, 0.72f, 0.94f);
    static readonly Color Bad = new Color(1f, 0.71f, 0.63f);
    static readonly Color GoldFill = new Color(0.88f, 0.64f, 0.23f);
    static readonly Color NodeFill = new Color(0.23f, 0.14f, 0.47f);
    static readonly Color LockedFill = new Color(0.11f, 0.07f, 0.22f);
    static readonly Color LockedInk = new Color(0.6f, 0.53f, 0.76f);

    const float TreeW = 1230f, TreeH = 894f, RowH = 240f, TopPad = 20f, NodeD = 112f;
    static readonly float[] ColX = { 480f, 750f, 1020f };
    const float DetailW = 594f;

    readonly UiKit ui;
    readonly Action<string> toast;
    readonly GameObject root;
    readonly TMP_Text subtitle, slotText, coins;
    readonly RectTransform content;
    readonly List<NodeView> views = new List<NodeView>();
    readonly List<(Image line, Research.Node parent)> lines = new List<(Image, Research.Node)>();
    readonly List<(Image band, TMP_Text label, TMP_Text sub, int tier)> rows = new List<(Image, TMP_Text, TMP_Text, int)>();

    // details
    readonly Image dIcon, dIconBg, dTagBg;
    readonly TMP_Text dName, dWhat, dTag, dStat, dNow, dNext, dNextHead, dCost, dTime, dBusyLabel, dBusyLeft;
    readonly RectTransform dPips, dReqs, dBusy, dBusyFill;
    readonly Button dButton;
    readonly TMP_Text dButtonLabel;

    string selected = "might1";
    float nextRefresh;

    class NodeView
    {
        public Research.Node node;
        public Image fill, ring, icon, lockBadge, selection, lvlBg;
        public TMP_Text name, lvl;
    }

    public bool IsOpen => root.activeSelf;

    public ResearchScreen(UiKit ui, RectTransform canvasRoot, Action<string> toast)
    {
        this.ui = ui;
        this.toast = toast;
        var r = UiKit.Make("ResearchScreen", canvasRoot);
        UiKit.Stretch(r);
        root = r.gameObject;
        UiKit.Img(r, null, ScreenBg);
        SummonArt.Deco(r, "Glow", SummonArt.Glow, new Color(0.45f, 0.26f, 0.85f, 0.6f), new Vector2(1700f, 1300f), new Vector2(-260f, 80f));

        BackButton(r, Close);
        ScreenTitle(ui, r, "RESEARCH");
        subtitle = ui.Text(r, "", 22, Muted, TextAlignmentOptions.Left, true);
        At(subtitle.rectTransform, TopLeft, new Vector2(140f, -98f), new Vector2(900f, 32f));

        // top right: the research slot and coins
        var coinPill = At(UiKit.Make("Coins", r), TopRight, new Vector2(-36f, -36f), new Vector2(250f, 64f));
        Rounded(coinPill, new Color(0.05f, 0.02f, 0.13f, 0.85f), 32f);
        Frame(coinPill, new Color(1f, 0.82f, 0.48f, 0.5f), 32f);
        var coin = SummonArt.Deco(coinPill, "Coin", HudIcons.Coin, Color.white, new Vector2(44f, 44f), Vector2.zero);
        At(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(44f, 44f));
        coins = ui.Text(coinPill, "", 28, Color.white, TextAlignmentOptions.Right, true);
        At(coins.rectTransform, new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(170f, 40f));

        var slot = At(UiKit.Make("Slot", r), TopRight, new Vector2(-306f, -36f), new Vector2(520f, 64f));
        Rounded(slot, new Color(0.18f, 0.54f, 0.26f, 0.3f), 32f);
        Frame(slot, new Color(0.49f, 0.88f, 0.56f, 0.5f), 32f);
        var clock = SummonArt.Deco(slot, "Clock", HudIcons.Clock, Green, new Vector2(30f, 30f), Vector2.zero);
        At(clock.rectTransform, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(30f, 30f));
        slotText = ui.Text(slot, "", 22, new Color(0.72f, 0.96f, 0.76f), TextAlignmentOptions.Left, true);
        At(slotText.rectTransform, new Vector2(0f, 0.5f), new Vector2(64f, 0f), new Vector2(440f, 40f));
        slotText.enableAutoSizing = true;
        slotText.fontSizeMin = 14;
        slotText.fontSizeMax = 22;

        // ---------------------------------------------------------------- the tree
        // tree + details sit centred as one group, so wide phones get even margins instead of an empty strip
        var body = At(UiKit.Make("Body", r), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(TreeW + 24f + DetailW, TreeH));
        var tree = At(UiKit.Make("Tree", body), TopLeft, Vector2.zero, new Vector2(TreeW, TreeH));
        Rounded(tree, new Color(0f, 0f, 0f, 0.22f), 30f);
        Frame(tree, new Color(1f, 0.82f, 0.48f, 0.25f), 30f);
        var area = UiKit.Make("Area", tree);
        UiKit.Stretch(area, 6, 6, 6, 6);
        content = UiKit.ScrollArea(area, false, out _);
        content.sizeDelta = new Vector2(0f, TopPad * 2f + RowH * 11f);

        for (int t = 1; t <= Buildings.MaxLevel; t++)
        {
            var band = At(UiKit.Make("Row" + t, content), TopLeft, new Vector2(0f, -(TopPad + (t - 1) * RowH)), new Vector2(TreeW - 12f, RowH));
            var bandImg = UiKit.Img(band, null, new Color(1f, 1f, 1f, t % 2 == 0 ? 0.025f : 0f));
            bandImg.raycastTarget = false;
            var label = ui.Text(band, $"Academy {Buildings.Roman(t)}", 30, Gold, TextAlignmentOptions.Left, true);
            At(label.rectTransform, TopLeft, new Vector2(34f, -78f), new Vector2(240f, 40f));
            var sub = ui.Text(band, "", 19, Muted, TextAlignmentOptions.Left);
            At(sub.rectTransform, TopLeft, new Vector2(36f, -118f), new Vector2(240f, 28f));
            rows.Add((bandImg, label, sub, t));
        }

        // lines first, so the nodes draw over them
        foreach (var n in Research.All)
            foreach (var pid in n.parents)
            {
                var p = Research.Get(pid);
                Vector2 a = new Vector2(ColX[p.column], -NodeY(p.tier) - 142f), b = new Vector2(ColX[n.column], -NodeY(n.tier) + NodeD * 0.5f);
                var lineRt = UiKit.Make("Line", content);
                lineRt.anchorMin = lineRt.anchorMax = TopLeft;
                lineRt.pivot = new Vector2(0f, 0.5f);
                lineRt.anchoredPosition = a;
                var d = b - a;
                lineRt.sizeDelta = new Vector2(d.magnitude, 6f);
                lineRt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                var img = lineRt.gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                lines.Add((img, p));
            }

        foreach (var n in Research.All) views.Add(MakeNode(n));

        // ---------------------------------------------------------------- details
        var det = At(UiKit.Make("Details", body), TopRight, Vector2.zero, new Vector2(DetailW, TreeH));
        Rounded(det, Panel, 30f);
        Frame(det, new Color(1f, 0.82f, 0.48f, 0.55f), 30f);
        const float P = 34f, IW = DetailW - P * 2f;

        var iconRt = At(UiKit.Make("Icon", det), TopLeft, new Vector2(P, -P), new Vector2(110f, 110f));
        dIconBg = iconRt.gameObject.AddComponent<Image>();
        dIconBg.sprite = SummonArt.Circle;
        dIcon = SummonArt.Deco(iconRt, "Glyph", HudIcons.Swords, Color.white, new Vector2(56f, 56f), Vector2.zero);
        dName = ui.Text(det, "", 40, TitleGold, TextAlignmentOptions.Left, true);
        At(dName.rectTransform, TopLeft, new Vector2(P + 132f, -P), new Vector2(IW - 132f, 50f));
        dName.enableAutoSizing = true;
        dName.fontSizeMin = 24;
        dName.fontSizeMax = 40;
        dWhat = ui.Text(det, "", 21, Muted, TextAlignmentOptions.Left, true);
        At(dWhat.rectTransform, TopLeft, new Vector2(P + 132f, -P - 54f), new Vector2(IW - 132f, 30f));
        var tag = At(UiKit.Make("Tag", det), TopLeft, new Vector2(P + 132f, -P - 92f), new Vector2(190f, 34f));
        dTagBg = Rounded(tag, GreenDark, 17f);
        dTag = ui.Text(tag, "", 17, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(dTag.rectTransform, 0, 0, 0, 1);
        dTag.characterSpacing = 4f;

        dPips = At(UiKit.Make("Pips", det), TopLeft, new Vector2(P, -176f), new Vector2(IW, 16f));
        var ph = dPips.gameObject.AddComponent<HorizontalLayoutGroup>();
        ph.spacing = 10f;
        ph.childControlWidth = ph.childControlHeight = true;
        ph.childForceExpandWidth = ph.childForceExpandHeight = true;

        var box = At(UiKit.Make("Bonus", det), TopLeft, new Vector2(P, -214f), new Vector2(IW, 116f));
        Rounded(box, new Color(1f, 1f, 1f, 0.05f), 22f);
        HeadCell(box, "BONUS", 22f, 200f, TextAlignmentOptions.Left, Muted);
        HeadCell(box, "NOW", IW - 300f, 110f, TextAlignmentOptions.Right, Muted);
        dNextHead = HeadCell(box, "", IW - 150f, 128f, TextAlignmentOptions.Right, Green);
        dStat = ui.Text(box, "", 26, Color.white, TextAlignmentOptions.Left, true);
        At(dStat.rectTransform, TopLeft, new Vector2(22f, -58f), new Vector2(IW - 330f, 40f));
        dNow = ui.Text(box, "", 26, Color.white, TextAlignmentOptions.Right, true);
        At(dNow.rectTransform, TopLeft, new Vector2(IW - 300f, -58f), new Vector2(110f, 40f));
        var arrow = SummonArt.Deco(box, "Arrow", HudIcons.Arrow, Green, new Vector2(26f, 26f), Vector2.zero);
        At(arrow.rectTransform, TopLeft, new Vector2(IW - 176f, -64f), new Vector2(26f, 26f));
        dNext = ui.Text(box, "", 26, Green, TextAlignmentOptions.Right, true);
        At(dNext.rectTransform, TopLeft, new Vector2(IW - 150f, -58f), new Vector2(128f, 40f));

        var reqHead = ui.Text(det, "REQUIRES", 18, Muted, TextAlignmentOptions.Left, true);
        At(reqHead.rectTransform, TopLeft, new Vector2(P, -356f), new Vector2(IW, 28f));
        reqHead.characterSpacing = 6f;
        dReqs = At(UiKit.Make("Reqs", det), TopLeft, new Vector2(P, -392f), new Vector2(IW, 200f));

        // cost + time, then RESEARCH (or the research in progress)
        float cw = (IW - 16f) / 2f;
        var cost = At(UiKit.Make("Cost", det), BottomLeft, new Vector2(P, 150f), new Vector2(cw, 72f));
        Rounded(cost, new Color(1f, 1f, 1f, 0.06f), 20f);
        var cc = SummonArt.Deco(cost, "Coin", HudIcons.Coin, Color.white, new Vector2(36f, 36f), Vector2.zero);
        At(cc.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(36f, 36f));
        dCost = ui.Text(cost, "", 24, Color.white, TextAlignmentOptions.Left, true);
        At(dCost.rectTransform, new Vector2(0f, 0.5f), new Vector2(62f, 0f), new Vector2(cw - 72f, 40f));
        dCost.enableAutoSizing = true;
        dCost.fontSizeMin = 14;
        dCost.fontSizeMax = 24;
        var time = At(UiKit.Make("Time", det), BottomLeft, new Vector2(P + cw + 16f, 150f), new Vector2(cw, 72f));
        Rounded(time, new Color(1f, 1f, 1f, 0.06f), 20f);
        var tc = SummonArt.Deco(time, "Clock", HudIcons.Clock, Gold, new Vector2(34f, 34f), Vector2.zero);
        At(tc.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(34f, 34f));
        dTime = ui.Text(time, "", 24, Color.white, TextAlignmentOptions.Left, true);
        At(dTime.rectTransform, new Vector2(0f, 0.5f), new Vector2(64f, 0f), new Vector2(cw - 74f, 40f));

        dButton = ActionButton(ui, det, "RESEARCH", true, StartSelected, 34f);
        At((RectTransform)dButton.transform, BottomLeft, new Vector2(P, 34f), new Vector2(IW, 96f));
        dButtonLabel = dButton.GetComponentInChildren<TMP_Text>();
        dButtonLabel.characterSpacing = 8f;

        dBusy = At(UiKit.Make("Busy", det), BottomLeft, new Vector2(P, 34f), new Vector2(IW, 96f));
        dBusyLabel = ui.Text(dBusy, "", 22, Green, TextAlignmentOptions.Left, true);
        At(dBusyLabel.rectTransform, TopLeft, Vector2.zero, new Vector2(IW * 0.6f, 34f));
        dBusyLeft = ui.Text(dBusy, "", 22, Color.white, TextAlignmentOptions.Right, true);
        At(dBusyLeft.rectTransform, TopRight, Vector2.zero, new Vector2(IW * 0.4f, 34f));
        var bar = At(UiKit.Make("Bar", dBusy), BottomLeft, new Vector2(0f, 14f), new Vector2(IW, 30f));
        Rounded(bar, new Color(0f, 0f, 0f, 0.45f), 15f);
        dBusyFill = UiKit.Make("Fill", bar);
        dBusyFill.anchorMin = Vector2.zero;
        dBusyFill.anchorMax = new Vector2(0.4f, 1f);
        dBusyFill.offsetMin = dBusyFill.offsetMax = Vector2.zero;
        Rounded(dBusyFill, Green, 15f);

        PlayerResearch.Changed += OnChanged;
        PlayerInventory.Changed += OnChanged;
        root.SetActive(false);
    }

    public void Dispose()
    {
        PlayerResearch.Changed -= OnChanged;
        PlayerInventory.Changed -= OnChanged;
    }

    static float NodeY(int tier) => TopPad + (tier - 1) * RowH + 84f;   // node centre, down from the top

    TMP_Text HeadCell(RectTransform box, string text, float x, float w, TextAlignmentOptions align, Color c)
    {
        var t = ui.Text(box, text, 17, c, align, true);
        At(t.rectTransform, TopLeft, new Vector2(x, -16f), new Vector2(w, 26f));
        t.characterSpacing = 5f;
        return t;
    }

    NodeView MakeNode(Research.Node n)
    {
        var v = new NodeView { node = n };
        float x = ColX[n.column], y = NodeY(n.tier);
        var sel = At(UiKit.Make("Selected", content), TopLeft, new Vector2(x - NodeD * 0.5f - 10f, -y + NodeD * 0.5f + 10f), new Vector2(NodeD + 20f, NodeD + 20f));
        v.selection = sel.gameObject.AddComponent<Image>();
        v.selection.sprite = SummonArt.Circle;
        v.selection.color = new Color(1f, 1f, 1f, 0.9f);
        v.selection.raycastTarget = false;

        var rt = At(UiKit.Make(n.id, content), TopLeft, new Vector2(x - NodeD * 0.5f, -y + NodeD * 0.5f), new Vector2(NodeD, NodeD));
        v.ring = rt.gameObject.AddComponent<Image>();
        v.ring.sprite = SummonArt.Circle;
        var inner = At(UiKit.Make("Fill", rt), Center, Vector2.zero, new Vector2(NodeD - 10f, NodeD - 10f));
        v.fill = inner.gameObject.AddComponent<Image>();
        v.fill.sprite = SummonArt.Circle;
        v.fill.raycastTarget = false;
        v.icon = SummonArt.Deco(rt, "Icon", StatIcon(n.stat), Color.white, new Vector2(54f, 54f), Vector2.zero);
        v.icon.raycastTarget = false;
        var lb = At(UiKit.Make("Lock", rt), BottomRight, new Vector2(6f, -6f), new Vector2(40f, 40f));
        v.lockBadge = lb.gameObject.AddComponent<Image>();
        v.lockBadge.sprite = SummonArt.Circle;
        v.lockBadge.color = new Color(0.16f, 0.11f, 0.28f);
        v.lockBadge.raycastTarget = false;
        SummonArt.Deco(lb, "Icon", HudIcons.Lock, Muted, new Vector2(22f, 22f), Vector2.zero).raycastTarget = false;
        Clickable(rt, () => { selected = n.id; Refresh(); }, 1.05f);

        v.name = ui.Text(content, n.name, 21, Color.white, TextAlignmentOptions.Center, true);
        At(v.name.rectTransform, TopLeft, new Vector2(x - 120f, -y - NodeD * 0.5f - 14f), new Vector2(240f, 30f));
        v.name.raycastTarget = false;
        var lvl = At(UiKit.Make("Level", content), TopLeft, new Vector2(x - 40f, -y - NodeD * 0.5f - 48f), new Vector2(80f, 28f));
        v.lvlBg = Rounded(lvl, GoldFill, 14f);
        v.lvlBg.raycastTarget = false;
        v.lvl = ui.Text(lvl, "", 19, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(v.lvl.rectTransform, 0, 0, 0, 1);
        v.lvl.raycastTarget = false;
        return v;
    }

    static Sprite StatIcon(ResearchStat s) => s switch
    {
        ResearchStat.HP => HudIcons.Heart,
        ResearchStat.Attack => HudIcons.Swords,
        ResearchStat.Defense => HudIcons.Shield,
        ResearchStat.Speed => HudIcons.Bolt,
        ResearchStat.Armour => HudIcons.Helmet,
        ResearchStat.Intelligence => HudIcons.Eye,
        ResearchStat.Luck => HudIcons.Clover,
        _ => HudIcons.Sun,
    };

    enum State { Max, Busy, Open, Locked }

    static State StateOf(Research.Node n)
    {
        var pr = PlayerResearch.Current;
        if (pr.IsMaxed(n)) return State.Max;
        if (pr.busy == n.id) return State.Busy;
        return pr.IsUnlocked(n) ? State.Open : State.Locked;
    }

    public void Open()
    {
        root.SetActive(true);
        root.transform.SetAsLastSibling();
        // start on the research in progress, else the first one that can be researched
        var pr = PlayerResearch.Current;
        selected = pr.IsBusy ? pr.busy : (Research.All.FirstOrDefault(n => StateOf(n) == State.Open) ?? Research.All[0]).id;
        Refresh();
        content.anchoredPosition = new Vector2(0f, Mathf.Max(0f, NodeY(Research.Get(selected).tier) - TreeH * 0.4f));
    }

    public void Close() => root.SetActive(false);

    void OnChanged() { if (IsOpen) Refresh(); }

    public void Tick()
    {
        if (!IsOpen || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.5f;
        Refresh();
    }

    void Refresh()
    {
        var pr = PlayerResearch.Current;
        int academy = PlayerBuildings.Current.Level(Buildings.Academy);
        subtitle.text = $"Academy {Buildings.Roman(academy)}  ·  one research at a time  ·  bonuses apply to every hero";
        coins.text = PlayerInventory.Current.coins.ToString("N0");
        slotText.text = pr.IsBusy
            ? $"Researching {Research.Get(pr.busy)?.name}  ·  {Buildings.Duration(pr.SecondsLeft)}"
            : "Research slot free";

        foreach (var (band, label, sub, t) in rows)
        {
            bool open = t <= academy;
            band.color = open ? new Color(1f, 1f, 1f, t % 2 == 0 ? 0.025f : 0f) : new Color(0f, 0f, 0f, 0.28f);
            label.color = open ? Gold : LockedInk;
            sub.color = open ? Muted : LockedInk;
            sub.text = !open ? "Upgrade the Academy" : t == 1 ? "Basic stats" : t == 4 || t == 8 || t == 11 ? "Blessing row" : "Open";
        }
        foreach (var (line, parent) in lines) line.color = pr.IsMaxed(parent) ? GoldFill : new Color(0.55f, 0.47f, 0.75f, 0.35f);

        foreach (var v in views)
        {
            var s = StateOf(v.node);
            int lv = pr.Level(v.node.id);
            v.selection.gameObject.SetActive(v.node.id == selected);
            v.ring.color = s == State.Max ? new Color(1f, 0.95f, 0.78f) : s == State.Busy ? Green : s == State.Open ? Gold : new Color(0.37f, 0.3f, 0.53f);
            v.fill.color = s == State.Max ? GoldFill : s == State.Locked ? LockedFill : NodeFill;
            v.icon.color = s == State.Max ? new Color(0.29f, 0.16f, 0.06f) : s == State.Locked ? LockedInk : new Color(1f, 0.91f, 0.66f);
            v.lockBadge.gameObject.SetActive(s == State.Locked);
            v.name.color = s == State.Max ? TitleGold : s == State.Locked ? LockedInk : Color.white;
            v.lvl.text = s == State.Max ? "MAX" : $"{lv}/{v.node.maxLevel}";
            v.lvlBg.color = s == State.Max ? GoldFill : s == State.Busy ? GreenDark : s == State.Open ? new Color(1f, 0.82f, 0.48f, 0.22f) : new Color(1f, 1f, 1f, 0.06f);
            v.lvl.color = s == State.Max ? new Color(0.23f, 0.1f, 0f) : s == State.Locked ? LockedInk : s == State.Busy ? Color.white : Gold;
        }
        RefreshDetails(academy);
    }

    void RefreshDetails(int academy)
    {
        var pr = PlayerResearch.Current;
        var n = Research.Get(selected);
        var s = StateOf(n);
        int lv = pr.Level(n.id);
        bool max = s == State.Max;

        dIconBg.color = s == State.Max ? GoldFill : s == State.Locked ? LockedFill : NodeFill;
        dIcon.sprite = StatIcon(n.stat);
        dIcon.color = s == State.Max ? new Color(0.29f, 0.16f, 0.06f) : s == State.Locked ? LockedInk : new Color(1f, 0.91f, 0.66f);
        dName.text = n.name;
        dWhat.text = $"{Research.StatName(n.stat)} for every hero";
        dTag.text = s == State.Max ? "MAXED" : s == State.Busy ? "RESEARCHING" : s == State.Open ? "READY" : "LOCKED";
        dTagBg.color = s == State.Max ? GoldFill : s == State.Busy ? GreenDark : s == State.Open ? new Color(1f, 0.82f, 0.48f, 0.25f) : new Color(1f, 0.6f, 0.52f, 0.2f);
        dTag.color = s == State.Max ? new Color(0.23f, 0.1f, 0f) : s == State.Open ? Gold : s == State.Locked ? Bad : Color.white;

        // one pip per level
        foreach (Transform c in dPips) UnityEngine.Object.Destroy(c.gameObject);
        for (int i = 0; i < n.maxLevel; i++)
        {
            var pip = UiKit.Make("Pip", dPips);
            Rounded(pip, i < lv ? Gold : i == lv && s == State.Busy ? Green : new Color(1f, 1f, 1f, 0.12f), 8f);
        }

        string Pct(int l) => l == 0 ? "0%" : $"+{l * n.percentPerLevel}%";
        dStat.text = Research.StatName(n.stat);
        dNow.text = Pct(lv);
        dNext.text = max ? "MAX" : Pct(lv + 1);
        dNextHead.text = max ? "MAX" : $"LEVEL {lv + 1}";

        // requirements: the Academy row, then each parent at max
        foreach (Transform c in dReqs) UnityEngine.Object.Destroy(c.gameObject);
        var reqs = new List<(bool ok, string text)> { (n.tier <= academy, $"Academy {Buildings.Roman(n.tier)}" + (n.tier <= academy ? "" : $"  (now {Buildings.Roman(academy)})")) };
        foreach (var pid in n.parents)
        {
            var p = Research.Get(pid);
            reqs.Add((pr.IsMaxed(p), $"{p.name} at max  ({pr.Level(p.id)}/{p.maxLevel})"));
        }
        for (int i = 0; i < reqs.Count; i++)
        {
            var (ok, text) = reqs[i];
            var row = At(UiKit.Make("Req", dReqs), TopLeft, new Vector2(0f, -i * 40f), new Vector2(DetailW - 68f, 34f));
            var ic = SummonArt.Deco(row, "Icon", ok ? HudIcons.Check : HudIcons.Lock, ok ? Green : Bad, new Vector2(26f, 26f), Vector2.zero);
            At(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(26f, 26f));
            var tx = ui.Text(row, text, 22, ok ? Green : Bad, TextAlignmentOptions.Left, true);
            At(tx.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(DetailW - 110f, 32f));
        }

        int cost = max ? 0 : Research.Cost(n, lv + 1, academy);
        int disc = Buildings.ResearchDiscount(academy);
        dCost.text = max ? "-" : disc > 0 ? $"{cost:N0}  <size=70%><color=#cbb8f0>(-{disc}%)</color></size>" : $"{cost:N0}";
        dCost.color = !max && PlayerInventory.Current.coins < cost ? Bad : Color.white;
        dTime.text = max ? "-" : Buildings.Duration(Research.Seconds(n, lv + 1));

        bool busy = s == State.Busy;
        dBusy.gameObject.SetActive(busy);
        dButton.gameObject.SetActive(!busy);
        if (busy)
        {
            dBusyLabel.text = $"Researching level {lv + 1}";
            dBusyLeft.text = $"{Buildings.Duration(pr.SecondsLeft)} left";
            dBusyFill.anchorMax = new Vector2(Mathf.Max(0.04f, pr.Progress), 1f);
        }
        else
        {
            dButtonLabel.text = max ? "MAXED" : s == State.Locked ? "LOCKED" : pr.IsBusy ? "SLOT BUSY" : "RESEARCH";
            dButton.interactable = pr.Blocker(n) == null;
        }
    }

    void StartSelected()
    {
        var n = Research.Get(selected);
        var err = PlayerResearch.Current.Start(n);
        toast?.Invoke(err ?? $"Researching {n.name} level {PlayerResearch.Current.Level(n.id) + 1}");
        Refresh();
    }
}
