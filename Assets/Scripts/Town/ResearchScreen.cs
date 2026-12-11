using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Academy's research screen (parchment): left, the research tree scrolling down from Academy I to XI (one row
/// per Academy level, lines from each research to the ones it opens); right, the selected research's level pips,
/// bonus now → next, requirements, time, and the gold Research button with its coin cost (a progress bar while the one
/// research runs). Messages (why it can't start) show in the speech bubble over the button.
/// Layout: the Research and ResearchNode prefabs (Assets/UI/Prefabs); the tree is placed here from the research data.
/// </summary>
public class ResearchScreen
{
    static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
    static readonly Color Ink = Hex("3B2A1E"), InkSoft = Hex("6B5240"), Line = Hex("D8C4A4");
    static readonly Color Green = Hex("3E9B4F"), Bad = Hex("D24539"), Gold = Hex("F5A623"), Teal = Hex("2FB5BE");
    static readonly Color NodeFill = Hex("1F7F86"), LockedFill = Hex("C9B9A0"), LockedIcon = Hex("F4EBDD");
    static readonly Color MaxRing = Hex("F8D58A"), MaxIcon = Hex("4A2A10"), OpenIcon = Hex("FFE9A8");

    const float RowH = 240f, TopPad = 20f, NodeD = 112f, LabelW = 300f;

    readonly Action<string> toast;
    readonly ResearchView v;
    readonly float[] colX = new float[3];
    readonly List<(Research.Node node, ResearchNodeView view)> nodes = new List<(Research.Node, ResearchNodeView)>();
    readonly List<(Image line, Research.Node parent)> lines = new List<(Image, Research.Node)>();
    readonly List<(Image band, TMP_Text label, TMP_Text sub, int tier)> rows = new List<(Image, TMP_Text, TMP_Text, int)>();
    readonly List<Image> pips = new List<Image>();
    readonly List<ReqRowView> reqs = new List<ReqRowView>();

    string selected = "might1", shownBusy;
    float nextRefresh;

    public bool IsOpen => v.gameObject.activeSelf;

    public ResearchScreen(UiKit ui, RectTransform canvasRoot, Action<string> toast)
    {
        this.toast = toast;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.research, canvasRoot, false);
        v.name = "ResearchScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        v.research.onClick.AddListener(StartSelected);
        v.pipTemplate.gameObject.SetActive(false);
        v.reqTemplate.gameObject.SetActive(false);

        // the three columns share the width right of the row labels
        Canvas.ForceUpdateCanvases();
        float treeW = ((RectTransform)v.treeScroll.transform).rect.width;
        if (treeW < 600f) treeW = 1400f;
        for (int c = 0; c < 3; c++) colX[c] = LabelW + (treeW - LabelW - 40f) * (c + 0.5f) / 3f;

        var content = v.treeContent;
        content.sizeDelta = new Vector2(0f, TopPad * 2f + RowH * Buildings.MaxLevel);
        for (int t = 1; t <= Buildings.MaxLevel; t++)
        {
            var band = UiKit.Make("Row" + t, content);
            band.anchorMin = new Vector2(0f, 1f);
            band.anchorMax = Vector2.one;
            band.pivot = new Vector2(0.5f, 1f);
            band.offsetMin = new Vector2(0f, -(TopPad + t * RowH));
            band.offsetMax = new Vector2(0f, -(TopPad + (t - 1) * RowH));
            var bandImg = band.gameObject.AddComponent<Image>();
            bandImg.raycastTarget = false;
            var label = UnityEngine.Object.Instantiate(v.rowLabelTemplate, band, false);
            label.gameObject.SetActive(true);
            label.text = $"Academy {Buildings.Roman(t)}";
            Place(label.rectTransform, new Vector2(34f, -70f), new Vector2(LabelW - 40f, 48f));
            var sub = UnityEngine.Object.Instantiate(v.rowSubTemplate, band, false);
            sub.gameObject.SetActive(true);
            Place(sub.rectTransform, new Vector2(36f, -118f), new Vector2(LabelW - 40f, 34f));
            rows.Add((bandImg, label, sub, t));
        }

        // lines first, so the nodes draw over them
        foreach (var n in Research.All)
            foreach (var pid in n.parents)
            {
                var p = Research.Get(pid);
                Vector2 a = new Vector2(colX[p.column], -NodeY(p.tier) - 142f), b = new Vector2(colX[n.column], -NodeY(n.tier) + NodeD * 0.5f);
                var lineRt = UiKit.Make("Line", content);
                lineRt.anchorMin = lineRt.anchorMax = new Vector2(0f, 1f);
                lineRt.pivot = new Vector2(0f, 0.5f);
                lineRt.anchoredPosition = a;
                var d = b - a;
                lineRt.sizeDelta = new Vector2(d.magnitude, 8f);
                lineRt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                var img = lineRt.gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                lines.Add((img, p));
            }

        foreach (var n in Research.All)
        {
            var node = n;
            var nv = UnityEngine.Object.Instantiate(UiScreens.Instance.researchNode, content, false);
            nv.name = n.id;
            var rt = (RectTransform)nv.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(colX[n.column], -NodeY(n.tier));
            nv.researchName.text = n.name;
            nv.icon.sprite = StatIcon(n.stat);
            nv.button.onClick.AddListener(() => { selected = node.id; v.callout.Hide(); Refresh(); });
            nodes.Add((n, nv));
        }

        PlayerResearch.Changed += OnChanged;
        PlayerInventory.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    public void Dispose()
    {
        PlayerResearch.Changed -= OnChanged;
        PlayerInventory.Changed -= OnChanged;
    }

    static float NodeY(int tier) => TopPad + (tier - 1) * RowH + 84f;   // node centre, down from the top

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
        v.callout.Hide();
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        // start on the research in progress, else the first one that can be researched
        var pr = PlayerResearch.Current;
        selected = pr.IsBusy ? pr.busy : (Research.All.FirstOrDefault(n => StateOf(n) == State.Open) ?? Research.All[0]).id;
        shownBusy = null;
        Refresh();
        float viewH = ((RectTransform)v.treeScroll.transform).rect.height;
        v.treeContent.anchoredPosition = new Vector2(0f, Mathf.Max(0f, NodeY(Research.Get(selected).tier) - viewH * 0.4f));
    }

    public void Close() => v.gameObject.SetActive(false);

    void OnChanged() { if (IsOpen) Refresh(); }

    public void Tick()
    {
        if (!IsOpen || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.5f;
        Refresh();
    }

    static Color Fill(State s) => s == State.Max ? Gold : s == State.Locked ? LockedFill : NodeFill;
    static Color IconInk(State s) => s == State.Max ? MaxIcon : s == State.Locked ? LockedIcon : OpenIcon;

    void Refresh()
    {
        var pr = PlayerResearch.Current;
        int academy = PlayerBuildings.Current.Level(Buildings.Academy);
        v.subtitle.text = $"Academy {Buildings.Roman(academy)} · one research at a time";
        v.coins.text = PlayerInventory.Current.coins.ToString("N0");
        v.slotText.text = pr.IsBusy
            ? $"Researching {Research.Get(pr.busy)?.name} · {Buildings.Duration(pr.SecondsLeft)}"
            : "Research slot free";

        foreach (var (band, label, sub, t) in rows)
        {
            bool open = t <= academy;
            band.color = open ? new Color(1f, 1f, 1f, t % 2 == 0 ? 0.3f : 0f) : new Color(0.36f, 0.27f, 0.21f, 0.1f);
            label.color = open ? Ink : InkSoft;
            sub.color = open ? InkSoft : Bad;
            sub.text = !open ? "Upgrade the Academy" : t == 1 ? "Basic stats" : t == 4 || t == 8 || t == 11 ? "Blessing row" : "Open";
        }
        foreach (var (line, parent) in lines) line.color = pr.IsMaxed(parent) ? Gold : Line;

        foreach (var (n, nv) in nodes)
        {
            var s = StateOf(n);
            int lv = pr.Level(n.id);
            nv.selection.SetActive(n.id == selected);
            nv.ring.color = s == State.Max ? MaxRing : s == State.Busy ? Green : s == State.Open ? Gold : Line;
            nv.fill.color = Fill(s);
            nv.icon.color = IconInk(s);
            nv.lockBadge.SetActive(s == State.Locked);
            nv.researchName.color = s == State.Locked ? InkSoft : Ink;
            nv.level.text = s == State.Max ? "Max" : $"{lv}/{n.maxLevel}";
            nv.levelBg.color = s == State.Max ? Gold : s == State.Busy ? Green : s == State.Open ? Teal : new Color(0.71f, 0.64f, 0.54f);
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

        v.iconBg.color = Fill(s);
        v.icon.sprite = StatIcon(n.stat);
        v.icon.color = IconInk(s);
        v.researchName.text = n.name;
        v.what.text = $"{Research.StatName(n.stat)} for every hero";
        v.tagText.text = s == State.Max ? "Maxed" : s == State.Busy ? "Researching" : s == State.Open ? "Ready" : "Locked";
        v.tagBg.color = s == State.Max ? Gold : s == State.Busy ? Green : s == State.Open ? Teal : Bad;

        // one pip per level (pooled)
        while (pips.Count < n.maxLevel)
        {
            var pip = UnityEngine.Object.Instantiate(v.pipTemplate, v.pips, false);
            pip.name = "Pip";
            pips.Add(pip);
        }
        for (int i = 0; i < pips.Count; i++)
        {
            bool on = i < n.maxLevel;
            if (pips[i].gameObject.activeSelf != on) pips[i].gameObject.SetActive(on);
            if (on) pips[i].color = i < lv ? Gold : i == lv && s == State.Busy ? Green : Line;
        }

        string Pct(int l) => l == 0 ? "0%" : $"+{l * n.percentPerLevel}%";
        v.stat.text = Research.StatName(n.stat);
        v.now.text = Pct(lv);
        v.next.text = max ? "Max" : Pct(lv + 1);
        v.nextHead.text = max ? "Max" : $"Level {lv + 1}";

        // requirements: the Academy row, then each parent at max (rows pooled)
        var list = new List<(bool ok, string text)> { (n.tier <= academy, $"Academy {Buildings.Roman(n.tier)}" + (n.tier <= academy ? "" : $" (now {Buildings.Roman(academy)})")) };
        foreach (var pid in n.parents)
        {
            var p = Research.Get(pid);
            list.Add((pr.IsMaxed(p), $"{p.name} at max ({pr.Level(p.id)}/{p.maxLevel})"));
        }
        while (reqs.Count < list.Count)
        {
            var r = UnityEngine.Object.Instantiate(v.reqTemplate, v.requirements, false);
            r.name = "Req";
            reqs.Add(r);
        }
        for (int i = 0; i < reqs.Count; i++)
        {
            bool on = i < list.Count;
            if (reqs[i].gameObject.activeSelf != on) reqs[i].gameObject.SetActive(on);
            if (!on) continue;
            var (ok, text) = list[i];
            reqs[i].icon.sprite = ok ? HudIcons.Check : HudIcons.Lock;
            reqs[i].icon.color = ok ? Green : Bad;
            reqs[i].text.text = text;
            reqs[i].text.color = ok ? Green : Bad;
        }

        v.time.text = max ? "—" : Buildings.Duration(Research.Seconds(n, lv + 1));

        bool busy = s == State.Busy;
        v.busy.SetActive(busy);
        v.research.gameObject.SetActive(!busy);
        if (busy)
        {
            v.busyLabel.text = $"Researching level {lv + 1}";
            v.busyLeft.text = $"{Buildings.Duration(pr.SecondsLeft)} left";
            float p = Mathf.Max(0.04f, pr.Progress);
            if (shownBusy != n.id) { v.busyBar.SetInstant(p); shownBusy = n.id; }
            else v.busyBar.Value = p;
        }
        else
        {
            shownBusy = null;
            int cost = max ? 0 : Research.Cost(n, lv + 1, academy);
            int disc = Buildings.ResearchDiscount(academy);
            v.costRow.SetActive(!max);
            v.cost.text = disc > 0 ? $"{cost:N0} <size=75%>(-{disc}%)</size>" : cost.ToString("N0");
            v.cost.color = PlayerInventory.Current.coins >= cost ? Color.white : new Color(1f, 0.62f, 0.55f);
            v.researchLabel.text = max ? "Maxed" : s == State.Locked ? "Locked" : pr.IsBusy ? "Slot busy" : "Research";
            v.researchImage.sprite = pr.Blocker(n) == null ? v.researchSprite : v.disabledSprite;
        }
    }

    void StartSelected()
    {
        var n = Research.Get(selected);
        var err = PlayerResearch.Current.Start(n);
        Refresh();
        if (err != null) v.callout.Say(err, (RectTransform)v.research.transform);
    }
}
