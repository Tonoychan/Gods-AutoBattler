using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Academy's research screen (design "A · Temple tree"): left, the research tree scrolling down from Academy I to
/// XI (one row per Academy level, lines from each research to the ones it opens); right, the selected research's
/// bonus now → next, its requirements, cost and time, and RESEARCH (or the one research in progress).
/// Layout: the Research and ResearchNode prefabs (Assets/UI/Prefabs); the tree is placed here from the research data.
/// </summary>
public class ResearchScreen
{
    static readonly Color Green = new Color(0.49f, 0.95f, 0.56f);
    static readonly Color Bad = new Color(1f, 0.71f, 0.63f);
    static readonly Color Gold = new Color(1f, 0.8f, 0.25f);
    static readonly Color GoldFill = new Color(0.95f, 0.66f, 0.2f);
    static readonly Color NodeFill = new Color(0.14f, 0.4f, 0.45f);
    static readonly Color LockedFill = new Color(0.06f, 0.2f, 0.23f);
    static readonly Color LockedInk = new Color(0.68f, 0.82f, 0.84f);

    const float RowH = 240f, TopPad = 20f, NodeD = 112f;
    static readonly float[] ColX = { 480f, 750f, 1020f };

    readonly UiKit ui;
    readonly Action<string> toast;
    readonly ResearchView v;
    readonly List<(Research.Node node, ResearchNodeView view)> nodes = new List<(Research.Node, ResearchNodeView)>();
    readonly List<(Image line, Research.Node parent)> lines = new List<(Image, Research.Node)>();
    readonly List<(Image band, TMP_Text label, TMP_Text sub, int tier)> rows = new List<(Image, TMP_Text, TMP_Text, int)>();

    string selected = "might1";
    float nextRefresh;

    public bool IsOpen => v.gameObject.activeSelf;

    public ResearchScreen(UiKit ui, RectTransform canvasRoot, Action<string> toast)
    {
        this.ui = ui;
        this.toast = toast;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.research, canvasRoot, false);
        v.name = "ResearchScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        v.research.onClick.AddListener(StartSelected);

        var content = v.treeContent;
        content.sizeDelta = new Vector2(0f, TopPad * 2f + RowH * Buildings.MaxLevel);
        float treeW = ((RectTransform)v.treeScroll.transform).rect.width;
        for (int t = 1; t <= Buildings.MaxLevel; t++)
        {
            var band = UiKit.Make("Row" + t, content);
            band.anchorMin = new Vector2(0f, 1f);
            band.anchorMax = Vector2.one;
            band.pivot = new Vector2(0.5f, 1f);
            band.offsetMin = new Vector2(0f, -(TopPad + t * RowH));
            band.offsetMax = new Vector2(0f, -(TopPad + (t - 1) * RowH));
            var bandImg = UiKit.Img(band, null, Color.clear);
            bandImg.raycastTarget = false;
            var label = ui.Text(band, $"Academy {Buildings.Roman(t)}", 30, Gold, TextAlignmentOptions.Left, true);
            Place(label.rectTransform, new Vector2(34f, -78f), new Vector2(260f, 40f));
            var sub = ui.Text(band, "", 19, HyperColors.Muted, TextAlignmentOptions.Left);
            Place(sub.rectTransform, new Vector2(36f, -118f), new Vector2(260f, 28f));
            rows.Add((bandImg, label, sub, t));
        }

        // lines first, so the nodes draw over them
        foreach (var n in Research.All)
            foreach (var pid in n.parents)
            {
                var p = Research.Get(pid);
                Vector2 a = new Vector2(ColX[p.column], -NodeY(p.tier) - 142f), b = new Vector2(ColX[n.column], -NodeY(n.tier) + NodeD * 0.5f);
                var lineRt = UiKit.Make("Line", content);
                lineRt.anchorMin = lineRt.anchorMax = new Vector2(0f, 1f);
                lineRt.pivot = new Vector2(0f, 0.5f);
                lineRt.anchoredPosition = a;
                var d = b - a;
                lineRt.sizeDelta = new Vector2(d.magnitude, 6f);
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
            rt.anchoredPosition = new Vector2(ColX[n.column], -NodeY(n.tier));
            nv.researchName.text = n.name;
            nv.icon.sprite = StatIcon(n.stat);
            nv.button.onClick.AddListener(() => { selected = node.id; Refresh(); });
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
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        // start on the research in progress, else the first one that can be researched
        var pr = PlayerResearch.Current;
        selected = pr.IsBusy ? pr.busy : (Research.All.FirstOrDefault(n => StateOf(n) == State.Open) ?? Research.All[0]).id;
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

    void Refresh()
    {
        var pr = PlayerResearch.Current;
        int academy = PlayerBuildings.Current.Level(Buildings.Academy);
        v.subtitle.text = $"Academy {Buildings.Roman(academy)}  ·  one research at a time  ·  bonuses apply to every hero";
        v.coins.text = PlayerInventory.Current.coins.ToString("N0");
        v.slotText.text = pr.IsBusy
            ? $"Researching {Research.Get(pr.busy)?.name}  ·  {Buildings.Duration(pr.SecondsLeft)}"
            : "Research slot free";

        foreach (var (band, label, sub, t) in rows)
        {
            bool open = t <= academy;
            band.color = open ? new Color(1f, 1f, 1f, t % 2 == 0 ? 0.04f : 0f) : new Color(0f, 0f, 0f, 0.3f);
            label.color = open ? Gold : LockedInk;
            sub.color = open ? HyperColors.Muted : LockedInk;
            sub.text = !open ? "Upgrade the Academy" : t == 1 ? "Basic stats" : t == 4 || t == 8 || t == 11 ? "Blessing row" : "Open";
        }
        foreach (var (line, parent) in lines) line.color = pr.IsMaxed(parent) ? GoldFill : new Color(0.6f, 0.85f, 0.88f, 0.3f);

        foreach (var (n, nv) in nodes)
        {
            var s = StateOf(n);
            int lv = pr.Level(n.id);
            nv.selection.SetActive(n.id == selected);
            nv.ring.color = s == State.Max ? new Color(1f, 0.95f, 0.78f) : s == State.Busy ? Green : s == State.Open ? Gold : new Color(0.3f, 0.45f, 0.48f);
            nv.fill.color = s == State.Max ? GoldFill : s == State.Locked ? LockedFill : NodeFill;
            nv.icon.color = s == State.Max ? new Color(0.29f, 0.16f, 0.06f) : s == State.Locked ? LockedInk : new Color(1f, 0.91f, 0.66f);
            nv.lockBadge.SetActive(s == State.Locked);
            nv.researchName.color = s == State.Max ? HyperColors.Title : s == State.Locked ? LockedInk : Color.white;
            nv.level.text = s == State.Max ? "MAX" : $"{lv}/{n.maxLevel}";
            nv.levelBg.color = s == State.Max ? GoldFill : s == State.Busy ? new Color(0.18f, 0.6f, 0.3f) : s == State.Open ? new Color(0.1f, 0.3f, 0.34f) : new Color(0f, 0f, 0f, 0.3f);
            nv.level.color = s == State.Locked ? LockedInk : s == State.Open ? Gold : Color.white;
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

        v.iconBg.color = s == State.Max ? GoldFill : s == State.Locked ? LockedFill : NodeFill;
        v.icon.sprite = StatIcon(n.stat);
        v.icon.color = s == State.Max ? new Color(0.29f, 0.16f, 0.06f) : s == State.Locked ? LockedInk : new Color(1f, 0.91f, 0.66f);
        v.researchName.text = n.name;
        v.what.text = $"{Research.StatName(n.stat)} for every hero";
        var theme = UiTheme.Instance;
        v.tagText.text = s == State.Max ? "MAXED" : s == State.Busy ? "RESEARCHING" : s == State.Open ? "READY" : "LOCKED";
        v.tagBg.sprite = s == State.Max ? theme.yellowSprite : s == State.Busy || s == State.Open ? theme.greenSprite : theme.redSprite;

        // one pip per level
        foreach (Transform c in v.pips) UnityEngine.Object.Destroy(c.gameObject);
        for (int i = 0; i < n.maxLevel; i++)
        {
            var pip = UiKit.Make("Pip", v.pips);
            CollectionUi.Rounded(pip, i < lv ? Gold : i == lv && s == State.Busy ? Green : new Color(0f, 0f, 0f, 0.3f), 8f);
        }

        string Pct(int l) => l == 0 ? "0%" : $"+{l * n.percentPerLevel}%";
        v.stat.text = Research.StatName(n.stat);
        v.now.text = Pct(lv);
        v.next.text = max ? "MAX" : Pct(lv + 1);
        v.nextHead.text = max ? "MAX" : $"LEVEL {lv + 1}";

        // requirements: the Academy row, then each parent at max
        foreach (Transform c in v.requirements) UnityEngine.Object.Destroy(c.gameObject);
        var reqs = new List<(bool ok, string text)> { (n.tier <= academy, $"Academy {Buildings.Roman(n.tier)}" + (n.tier <= academy ? "" : $"  (now {Buildings.Roman(academy)})")) };
        foreach (var pid in n.parents)
        {
            var p = Research.Get(pid);
            reqs.Add((pr.IsMaxed(p), $"{p.name} at max  ({pr.Level(p.id)}/{p.maxLevel})"));
        }
        float w = v.requirements.rect.width;
        for (int i = 0; i < reqs.Count; i++)
        {
            var (ok, text) = reqs[i];
            var row = UiKit.Make("Req", v.requirements);
            Place(row, new Vector2(0f, -i * 40f), new Vector2(w, 34f));
            var ic = SummonArt.Deco(row, "Icon", ok ? HudIcons.Check : HudIcons.Lock, ok ? Green : Bad, new Vector2(26f, 26f), Vector2.zero);
            ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = ic.rectTransform.pivot = new Vector2(0f, 0.5f);
            ic.rectTransform.anchoredPosition = Vector2.zero;
            var tx = ui.Text(row, text, 22, ok ? Green : Bad, TextAlignmentOptions.Left, true);
            tx.rectTransform.anchorMin = tx.rectTransform.anchorMax = tx.rectTransform.pivot = new Vector2(0f, 0.5f);
            tx.rectTransform.anchoredPosition = new Vector2(40f, 0f);
            tx.rectTransform.sizeDelta = new Vector2(w - 42f, 32f);
        }

        int cost = max ? 0 : Research.Cost(n, lv + 1, academy);
        int disc = Buildings.ResearchDiscount(academy);
        v.cost.text = max ? "-" : disc > 0 ? $"{cost:N0}  <size=70%><color=#{UiKit.Hex(HyperColors.Muted)}>(-{disc}%)</color></size>" : $"{cost:N0}";
        v.cost.color = !max && PlayerInventory.Current.coins < cost ? Bad : Color.white;
        v.time.text = max ? "-" : Buildings.Duration(Research.Seconds(n, lv + 1));

        bool busy = s == State.Busy;
        v.busy.SetActive(busy);
        v.research.gameObject.SetActive(!busy);
        if (busy)
        {
            v.busyLabel.text = $"Researching level {lv + 1}";
            v.busyLeft.text = $"{Buildings.Duration(pr.SecondsLeft)} left";
            v.busyBar.Value = Mathf.Max(0.04f, pr.Progress);
        }
        else
        {
            v.researchLabel.text = max ? "MAXED" : s == State.Locked ? "LOCKED" : pr.IsBusy ? "SLOT BUSY" : "RESEARCH";
            v.research.interactable = pr.Blocker(n) == null;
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
