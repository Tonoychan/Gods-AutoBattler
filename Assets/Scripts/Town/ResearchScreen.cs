using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Academy's research screen (parchment, design: claude.ai artifact "Academy research redesign"): tabs Combat /
/// Development / Technical; left, the tab's lines as columns (name and total in the header strip) running down Academy
/// rows 1-25, tiers I-V joined by a line that turns gold as they max; right, the selected research's level pips,
/// line bonus now → next, requirements, time, and the gold Research button with its cost (a progress bar and a gem
/// Speed up while the one research runs). Messages (why it can't start) show in the speech bubble over the button.
/// Layout: the Research and ResearchNode prefabs (Assets/UI/Prefabs); the tree is placed here from the research data.
/// </summary>
public class ResearchScreen
{
    static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
    static readonly Color Ink = Hex("3B2A1E"), InkSoft = Hex("6B5240"), Line = Hex("D8C4A4");
    static readonly Color Green = Hex("3E9B4F"), Bad = Hex("D24539"), Gold = Hex("F5A623"), Teal = Hex("2FB5BE");
    static readonly Color NodeFill = Hex("1F7F86"), LockedFill = Hex("C9B9A0"), MaxFill = Hex("B8761E"), MaxRing = Hex("F8D58A");
    static readonly Color TabOn = Hex("F1E4CF"), TabOff = Hex("8C6E52"), TabOffInk = Hex("F4EBDD");

    const float RowH = 150f, TopPad = 12f, LabelW = 230f;

    readonly Action<string> toast;
    readonly ResearchView v;
    readonly RectTransform[] tabRoots = new RectTransform[3];
    readonly List<(Research.Node node, ResearchNodeView view)> nodes = new List<(Research.Node, ResearchNodeView)>();
    readonly List<(Image line, Research.Node parent)> lines = new List<(Image, Research.Node)>();
    readonly List<(Image band, TMP_Text label, TMP_Text sub, int tier)> rows = new List<(Image, TMP_Text, TMP_Text, int)>();
    readonly List<(TMP_Text name, TMP_Text total)> heads = new List<(TMP_Text, TMP_Text)>();
    readonly List<Image> pips = new List<Image>();
    readonly List<ReqRowView> reqs = new List<ReqRowView>();

    ResearchTab tab;
    string selected = "might.1", shownBusy;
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
        if (v.speedUp != null) v.speedUp.onClick.AddListener(SpeedUp);
        v.pipTemplate.gameObject.SetActive(false);
        v.reqTemplate.gameObject.SetActive(false);
        for (int i = 0; i < 3; i++)
        {
            var t = (ResearchTab)i;
            v.tabs[i].onClick.AddListener(() => SwitchTab(t, null));
            v.tabIcons[i].sprite = Icon(t == ResearchTab.Combat ? "Might" : t == ResearchTab.Development ? "TabDevelopment" : "TabTechnical");
            v.tabIcons[i].preserveAspect = true;
        }

        Canvas.ForceUpdateCanvases();

        var content = v.treeContent;
        content.sizeDelta = new Vector2(0f, TopPad * 2f + RowH * Research.Rows);
        for (int t = 1; t <= Research.Rows; t++)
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
            label.text = $"Academy {t}";
            Place(label.rectTransform, new Vector2(24f, -36f), new Vector2(LabelW - 30f, 44f));
            var sub = UnityEngine.Object.Instantiate(v.rowSubTemplate, band, false);
            sub.gameObject.SetActive(true);
            Place(sub.rectTransform, new Vector2(26f, -80f), new Vector2(LabelW - 30f, 32f));
            rows.Add((bandImg, label, sub, t));
        }

        // one layer per tab: its lines first, so the nodes draw over them
        for (int i = 0; i < 3; i++)
        {
            var t = (ResearchTab)i;
            var layer = UiKit.Make(t + "Layer", content);
            UiKit.Stretch(layer);
            tabRoots[i] = layer;
            int count = Research.LinesOf(t).Length;
            foreach (var n in Research.All.Where(x => x.tab == t && x.step > 1))
            {
                var p = Research.Get($"{n.line}.{n.step - 1}");
                var lineRt = UiKit.Make("Line", layer);
                lineRt.pivot = new Vector2(0.5f, 1f);
                AtColumn(lineRt, n.column, count, -NodeY(p.tier));
                lineRt.sizeDelta = new Vector2(8f, NodeY(n.tier) - NodeY(p.tier));
                var img = lineRt.gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                lines.Add((img, p));
            }
            foreach (var n in Research.All.Where(x => x.tab == t))
            {
                var node = n;
                var nv = UnityEngine.Object.Instantiate(UiScreens.Instance.researchNode, layer, false);
                nv.name = n.id;
                var rt = (RectTransform)nv.transform;
                rt.pivot = new Vector2(0.5f, 0.5f);
                AtColumn(rt, n.column, count, -NodeY(n.tier));
                nv.researchName.text = n.name;
                nv.icon.sprite = Icon(n.icon);
                nv.icon.preserveAspect = true;
                nv.button.onClick.AddListener(() => { selected = node.id; v.callout.Hide(); Refresh(); });
                nodes.Add((n, nv));
            }
        }

        PlayerResearch.Changed += OnChanged;
        PlayerInventory.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    /// <summary>Centres a column in the width right of the row labels, by anchor, so it follows the panel's width
    /// (the safe area narrows it behind a notch).</summary>
    static void AtColumn(RectTransform rt, int column, int count, float y)
    {
        float f = (column + 0.5f) / count;
        rt.anchorMin = rt.anchorMax = new Vector2(f, 1f);
        rt.anchoredPosition = new Vector2(LabelW * (1f - f) - 10f * f, y);
    }
    static float NodeY(int tier) => TopPad + (tier - 1) * RowH + 58f;   // node centre, down from the top

    Sprite Icon(string name) => v.icons?.FirstOrDefault(s => s != null && s.name == "Research_" + name);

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
        var start = (pr.IsBusy ? Research.Get(pr.busy) : null) ?? Research.All.FirstOrDefault(n => StateOf(n) == State.Open) ?? Research.All[0];
        SwitchTab(start.tab, start.id);
    }

    void SwitchTab(ResearchTab t, string select)
    {
        tab = t;
        var first = Research.All.Where(n => n.tab == t).ToArray();
        selected = select ?? (first.FirstOrDefault(n => PlayerResearch.Current.busy == n.id) ?? first.FirstOrDefault(n => StateOf(n) == State.Open) ?? first[0]).id;
        for (int i = 0; i < 3; i++) tabRoots[i].gameObject.SetActive(i == (int)t);
        LayoutHeads();
        shownBusy = null;
        v.callout.Hide();
        Refresh();
        float viewH = ((RectTransform)v.treeScroll.transform).rect.height;
        v.treeContent.anchoredPosition = new Vector2(0f, Mathf.Max(0f, NodeY(Research.Get(selected).tier) - viewH * 0.4f));
    }

    void LayoutHeads()
    {
        var ls = Research.LinesOf(tab);
        while (heads.Count < ls.Length)
        {
            var nm = UnityEngine.Object.Instantiate(v.laneNameTemplate, v.laneHeader, false);
            var tt = UnityEngine.Object.Instantiate(v.laneTotalTemplate, v.laneHeader, false);
            heads.Add((nm, tt));
        }
        float slot = (Mathf.Max(600f, v.laneHeader.rect.width) - LabelW - 10f) / ls.Length;
        for (int i = 0; i < heads.Count; i++)
        {
            bool on = i < ls.Length;
            heads[i].name.gameObject.SetActive(on);
            heads[i].total.gameObject.SetActive(on);
            if (!on) continue;
            var l = ls[i];
            heads[i].name.text = l.name;
            heads[i].name.rectTransform.pivot = new Vector2(0.5f, 1f);
            heads[i].name.rectTransform.sizeDelta = new Vector2(slot, 36f);
            AtColumn(heads[i].name.rectTransform, i, ls.Length, -8f);
            heads[i].total.text = (l.tab == ResearchTab.Combat || l.effect >= ResearchEffect.Food && l.effect <= ResearchEffect.PointLoot ? "+" : "−") + l.Total + "%";
            heads[i].total.rectTransform.pivot = new Vector2(0.5f, 1f);
            heads[i].total.rectTransform.sizeDelta = new Vector2(slot, 32f);
            AtColumn(heads[i].total.rectTransform, i, ls.Length, -44f);
        }
    }

    public void Close() => v.gameObject.SetActive(false);

    void OnChanged() { if (IsOpen) Refresh(); }

    public void Tick()
    {
        if (!IsOpen || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.5f;
        Refresh();
    }

    static Color Fill(State s) => s == State.Max ? MaxFill : s == State.Locked ? LockedFill : NodeFill;
    static Color IconTint(State s) => s == State.Locked ? new Color(1f, 1f, 1f, 0.45f) : Color.white;

    void Refresh()
    {
        var pr = PlayerResearch.Current;
        int academy = PlayerBuildings.Current.Level(Buildings.Academy);
        var inv = PlayerInventory.Current;
        v.subtitle.text = pr.IsBusy
            ? $"Academy {academy} · researching {Research.Get(pr.busy)?.name} · {Buildings.Duration(pr.SecondsLeft)} left"
            : $"Academy {academy} · research slot free";
        v.coins.text = RewardItem.Short(inv.coins);   // 23K, 2.3M (as the Town HUD)
        if (v.food != null) { v.food.text = RewardItem.Short(inv.food); v.wood.text = RewardItem.Short(inv.wood); v.stone.text = RewardItem.Short(inv.stone); }

        for (int i = 0; i < 3; i++)
        {
            var t = (ResearchTab)i;
            bool on = t == tab;
            int done = Research.All.Where(n => n.tab == t).Sum(n => pr.Level(n.id));
            int all = Research.All.Where(n => n.tab == t).Sum(n => n.maxLevel);
            v.tabBgs[i].color = on ? TabOn : TabOff;
            v.tabLabels[i].color = on ? Ink : TabOffInk;
            v.tabCounts[i].color = on ? InkSoft : TabOffInk;
            v.tabCounts[i].text = $"{done}/{all}";
        }

        int pickedTier = Research.Get(selected).tier;
        foreach (var (band, label, sub, t) in rows)
        {
            bool open = t <= academy;
            band.color = t == pickedTier ? new Color(Teal.r, Teal.g, Teal.b, 0.16f)   // the picked research's row (canvas)
                : open ? new Color(1f, 1f, 1f, t % 2 == 0 ? 0.3f : 0f) : new Color(0.36f, 0.27f, 0.21f, 0.1f);
            label.color = open ? Ink : InkSoft;
            sub.color = open ? InkSoft : Bad;
            sub.text = !open ? "Upgrade the Academy" : t == academy ? "Your level" : "Open";
        }
        if (v.selectedPointer != null)
        {
            v.selectedPointer.anchoredPosition = new Vector2(v.selectedPointer.anchoredPosition.x, -(TopPad + (pickedTier - 0.5f) * RowH));
            v.selectedPointer.SetAsLastSibling();
        }
        foreach (var (line, parent) in lines)
            if (parent.tab == tab) line.color = pr.IsMaxed(parent) ? Gold : Line;

        foreach (var (n, nv) in nodes)
        {
            if (n.tab != tab) continue;
            var s = StateOf(n);
            int lv = pr.Level(n.id);
            nv.selection.SetActive(n.id == selected);
            nv.ring.color = s == State.Max ? MaxRing : s == State.Busy ? Green : s == State.Open ? Gold : Line;
            nv.fill.color = Fill(s);
            nv.icon.color = IconTint(s);
            nv.lockBadge.SetActive(s == State.Locked);
            nv.level.text = s == State.Max ? $"{Research.TierName(n.step)} · Max" : $"{Research.TierName(n.step)} · {lv}/{n.maxLevel}";
            nv.levelBg.color = s == State.Max ? Gold : s == State.Busy ? Green : s == State.Open ? Teal : new Color(0.71f, 0.64f, 0.54f);
        }
        RefreshDetails(academy);
    }

    void RefreshDetails(int academy)
    {
        var pr = PlayerResearch.Current;
        var n = Research.Get(selected);
        var line = Research.LineOf(n);
        var s = StateOf(n);
        int lv = pr.Level(n.id);
        bool max = s == State.Max;

        v.iconBg.color = Fill(s);
        v.icon.sprite = Icon(n.icon);
        v.icon.preserveAspect = true;
        v.icon.color = IconTint(s);
        v.researchName.text = n.name;
        v.what.text = n.what;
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

        // the line's bonus so far (lower tiers included), now → after the next level
        int before = Research.All.Where(x => x.line == n.line && x.step < n.step).Sum(x => pr.Level(x.id) * x.percentPerLevel);
        int now = before + lv * n.percentPerLevel;
        v.stat.text = line.bonus;
        v.now.text = Research.Pct(n, now);
        v.next.text = max ? "Max" : Research.Pct(n, now + n.percentPerLevel);
        v.nextHead.text = max ? "Max" : $"Level {lv + 1}";

        // requirements: the Academy row, then each parent at max (rows pooled)
        var list = new List<(bool ok, string text)> { (n.tier <= academy, $"Academy {n.tier}" + (n.tier <= academy ? "" : $" (now {academy})")) };
        var parents = n.parents.Select(Research.Get).ToList();
        if (n.line == "bless" && parents.Count > 1)
        {
            var prev = parents.FirstOrDefault(p => p.line == "bless");
            if (prev != null) list.Add((pr.IsMaxed(prev), $"{prev.name} at max ({pr.Level(prev.id)}/{prev.maxLevel})"));
            var stats = parents.Where(p => p.line != "bless").ToList();
            list.Add((stats.All(pr.IsMaxed), $"Every tier {Research.TierName(n.step)} stat at max ({stats.Count(pr.IsMaxed)}/{stats.Count})"));
        }
        else
            foreach (var p in parents) list.Add((pr.IsMaxed(p), $"{p.name} at max ({pr.Level(p.id)}/{p.maxLevel})"));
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
            v.busyLabel.text = $"Level {lv + 1}";
            v.busyLeft.text = $"{Buildings.Duration(pr.SecondsLeft)} left";
            if (v.speedUpText != null) v.speedUpText.text = $"Speed up\n{Research.SpeedUpGems(pr.SecondsLeft)} gems";
            float p = Mathf.Max(0.04f, pr.Progress);
            if (shownBusy != n.id) { v.busyBar.SetInstant(p); shownBusy = n.id; }
            else v.busyBar.Value = p;
        }
        else
        {
            shownBusy = null;
            v.costRow.SetActive(!max);
            if (!max) v.costChips.Show(Research.Cost(n, lv + 1, academy));   // the Academy discount is already in it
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

    void SpeedUp()
    {
        var pr = PlayerResearch.Current;
        var n = Research.Get(pr.busy);
        var err = pr.SpeedUpWithGems();
        Refresh();
        if (err != null) v.callout.Say(err, (RectTransform)v.speedUp.transform);
        else if (n != null) toast?.Invoke($"{n.name} reached level {pr.Level(n.id)}!");
    }
}
