using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Quests screen in the Town (QuestsView prefab). Daily and Weekly: claim quests for activity points (stars fly
/// to the activity number and the bar fills), open the five activity chests (Rewards popup), tap a chest to preview
/// what it holds. Story: one quest per campaign level, paid in coins.
/// </summary>
public class QuestsScreen
{
    readonly QuestsView v;
    readonly Action<QuestGo> go;
    readonly List<QuestRowView> rows = new List<QuestRowView>();
    QuestTab tab = QuestTab.Daily;

    // while stars fly, the activity number and bar show this instead of the saved points
    bool animating;
    float shownPoints;
    // claim animation: every claim's stars fly on their own (a quick second claim no longer freezes the first's);
    // one loop moves the number and bar towards barTarget as stars land
    float barTarget, punch;
    int flights;
    bool counting;
    // opening the screen or switching tab: bars jump to the numbers. A later change on the same bar may slide.
    bool snapBars;

    public bool IsOpen => v.gameObject.activeSelf;

    public QuestsScreen(RectTransform canvasRoot, Action<QuestGo> go)
    {
        this.go = go;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.quests, canvasRoot, false);
        v.name = "QuestsScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        for (int i = 0; i < v.tabs.Length; i++)
        {
            var k = (QuestTab)i;
            v.tabs[i].onClick.AddListener(() => PickTab(k));
        }
        for (int i = 0; i < v.chests.Length; i++)
        {
            int k = i;
            v.chests[i].onClick.AddListener(() => TapChest(k));
        }
        v.chestTip.onClick.AddListener(() => v.chestTip.gameObject.SetActive(false));
        v.chestTip.gameObject.SetActive(false);
        v.tick = UpdateTimer;
        PlayerQuests.Changed += Refresh;
        LiveEvents.Changed += RefreshPass;
        v.gameObject.SetActive(false);
    }

    public void Dispose()
    {
        PlayerQuests.Changed -= Refresh;
        LiveEvents.Changed -= RefreshPass;
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        // start on a tab with something to claim
        var pq = PlayerQuests.Current;
        tab = pq.ReadyCount(QuestTab.Daily) > 0 ? QuestTab.Daily
            : pq.ReadyCount(QuestTab.Weekly) > 0 ? QuestTab.Weekly
            : pq.ReadyCount(QuestTab.Story) > 0 ? QuestTab.Story : QuestTab.Daily;
        snapBars = true;
        passTotal = -1;
        RefreshPass();
        Refresh();
        v.scroll.verticalNormalizedPosition = 1f;
        PlayerQuests.RefreshFromServer();
    }

    public void Close()
    {
        StopAnimation();
        v.chestTip.gameObject.SetActive(false);
        v.gameObject.SetActive(false);
    }

    /// <summary>For the Quests tutorial: a tab button, and switching to a tab as if it was tapped.</summary>
    public RectTransform TabRect(QuestTab t) => (RectTransform)v.tabs[(int)t].transform;
    public void ShowTab(QuestTab t) => PickTab(t);

    void PickTab(QuestTab t)
    {
        if (t == tab) return;
        StopAnimation();
        tab = t;
        v.chestTip.gameObject.SetActive(false);
        snapBars = true;
        RefreshPass();   // none on Story
        Refresh();
        v.scroll.verticalNormalizedPosition = 1f;
    }

    // ================================================================ fill in

    bool Story => tab == QuestTab.Story;

    void Refresh()
    {
        if (!IsOpen) { snapBars = false; return; }
        // Open and a tab switch ask once; a later refresh of the same tab may slide
        bool snap = snapBars;
        snapBars = false;
        var pq = PlayerQuests.Current;
        for (int i = 0; i < v.tabs.Length; i++)
        {
            bool on = i == (int)tab;
            v.tabImages[i].sprite = on ? v.tabOn : v.tabOff;
            v.tabLabels[i].color = on ? v.tabOnText : v.tabOffText;
            int ready = pq.ReadyCount((QuestTab)i);
            v.tabBadges[i].SetActive(ready > 0);
            v.tabBadgeTexts[i].text = ready.ToString();
        }
        v.activityPanel.SetActive(!Story);
        Layout();
        UpdateTimer();

        if (!Story)
        {
            if (!animating) ShowPoints(pq.Points(tab), instant: snap);
            RefreshChests();
        }

        var list = Story ? pq.StoryShown() : new List<QuestDef>(Quests.List(tab));
        while (rows.Count < list.Count) rows.Add(UnityEngine.Object.Instantiate(v.rowPrefab, v.list, false));
        for (int i = 0; i < list.Count; i++)
        {
            // already-active rows stay active: turning them off and on would replay the bar from its old fill
            bool wasActive = rows[i].gameObject.activeSelf;
            if (!wasActive) rows[i].gameObject.SetActive(true);
            FillRow(rows[i], list[i], snap || !wasActive);
        }
        for (int i = list.Count; i < rows.Count; i++)
            if (rows[i].gameObject.activeSelf) rows[i].gameObject.SetActive(false);
        // claimable first, then in progress, finished last (stable within each group)
        int order = 0;
        foreach (var want in new[] { QuestRowView.State.Claim, QuestRowView.State.Go, QuestRowView.State.Done })
            for (int i = 0; i < list.Count; i++)
                if (StateOf(list[i]) == want) rows[i].transform.SetSiblingIndex(order++);
    }

    void RefreshChests()
    {
        var pq = PlayerQuests.Current;
        int chestN = Story ? 0 : Quests.ChestCount(tab);
        for (int i = 0; i < v.chests.Length; i++)
        {
            bool show = i < chestN;
            if (v.chests[i].gameObject.activeSelf != show)
                v.chests[i].gameObject.SetActive(show);
            if (!show) continue;
            bool opened = pq.ChestOpened(tab, i);
            int need = Quests.ChestThreshold(tab, i);
            bool ready = !opened && Mathf.RoundToInt(shownPoints) >= need;
            var closedSpr = ResolveChestSprite(v, Quests.ChestSpriteName(tab, i), i, opened: false);
            var openSpr = ResolveChestSprite(v, Quests.ChestSpriteName(tab, i), i, opened: true);
            v.chestIcons[i].sprite = opened ? openSpr : closedSpr;
            bool flip = v.mirroredChests != null && System.Array.IndexOf(v.mirroredChests, v.chestIcons[i].sprite) >= 0;
            v.chestIcons[i].rectTransform.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
            v.chestIcons[i].color = opened ? new Color(1f, 1f, 1f, 0.55f) : ready ? Color.white : new Color(0.7f, 0.66f, 0.6f, 1f);
            v.SetChestReady(i, ready);
            v.chestPoints[i].text = need.ToString();
        }
    }

    /// <summary>The activity number and bar. instant: show that value at once (the screen just opened, the tab
    /// changed, or the claim animation is driving the bar). Otherwise the bar slides when the points change
    /// while this tab stays open.</summary>
    void ShowPoints(float p, bool instant = true)
    {
        shownPoints = p;
        v.activity.text = Mathf.RoundToInt(p).ToString();
        float max = Quests.MaxPoints(tab);
        if (instant) v.activityBar.SetInstant(p / max);
        else v.activityBar.Value = p / max;
    }

    QuestRowView.State StateOf(QuestDef q)
    {
        var pq = PlayerQuests.Current;
        return pq.Claimed(tab, q) ? QuestRowView.State.Done : pq.CanClaim(tab, q) ? QuestRowView.State.Claim : QuestRowView.State.Go;
    }

    void FillRow(QuestRowView r, QuestDef q, bool snap)
    {
        int have = PlayerQuests.Current.Progress(tab, q);
        r.title.text = q.text;
        r.progress.text = q.goal >= 1000 ? $"{K(have)}/{K(q.goal)}" : $"{have}/{q.goal}";
        // a new row, a tab change, or a different quest: show the fill now. The same quest can still slide.
        float fill = have / (float)q.goal;
        if (snap || r.questId != q.id) r.bar.SetInstant(fill);
        else r.bar.Value = fill;
        r.questId = q.id;
        r.points.text = Story ? $"+{q.points:N0}" : $"+{q.points}";
        if (r.coin != null) r.coin.SetActive(Story);
        r.iconBack.color = q.color;
        r.icon.sprite = QuestIcon(v, q);
        r.icon.enabled = r.icon.sprite != null;
        r.SetState(StateOf(q));
        r.button.onClick.RemoveAllListeners();
        r.button.onClick.AddListener(() => Press(q, r));
    }

    /// <summary>1200 -> "1.2K", 20000 -> "20K", 500 -> "500".</summary>
    static string K(int n) => n < 1000 ? n.ToString() : (n / 1000f).ToString(n % 1000 == 0 ? "0" : "0.#") + "K";

    static Sprite ResolveChestSprite(QuestsView view, string spriteName, int fallbackIndex, bool opened)
    {
        var arr = opened ? view.chestOpen : view.chestClosed;
        if (arr == null || arr.Length == 0) return null;
        if (!string.IsNullOrWhiteSpace(spriteName))
        {
            var want = spriteName.Trim();
            for (int j = 0; j < arr.Length; j++)
            {
                if (arr[j] == null) continue;
                if (arr[j].name == want || arr[j].name.StartsWith(want))
                    return arr[j];
            }
            if (opened && !want.EndsWith("_Open"))
            {
                var openName = want + "_Open";
                for (int j = 0; j < arr.Length; j++)
                    if (arr[j] != null && arr[j].name == openName)
                        return arr[j];
            }
            var res = Resources.Load<Sprite>(want);
            if (res != null) return res;
        }
        int pic = Mathf.Min(fallbackIndex * arr.Length / Mathf.Max(1, view.chests.Length), arr.Length - 1);
        return arr[pic];
    }

    static Sprite QuestIcon(QuestsView view, QuestDef q)
    {
        if (q != null && !string.IsNullOrWhiteSpace(q.iconImage))
        {
            var path = q.iconImage.Trim().Replace('\\', '/');
            var spr = Resources.Load<Sprite>(path);
            if (spr != null) return spr;
        }
        return view != null ? view.KindIcon(q?.kind) : null;
    }

    void Press(QuestDef q, QuestRowView r)
    {
        switch (StateOf(q))
        {
            case QuestRowView.State.Claim:
                if (Story)
                {
                    if (PlayerQuests.Current.Claim(tab, q)) RewardsPopup.Show(v.transform, RewardItem.Coins(q.points), "Story Reward");
                    return;
                }
                float before = PlayerQuests.Current.Points(tab);
                var start = (RectTransform)r.points.transform;
                if (!animating) { shownPoints = barTarget = before; punch = 0f; }
                animating = true;
                PlayerQuests.Current.Claim(tab, q);   // raises Changed: the list refreshes, the number waits for the stars
                v.StartCoroutine(FlyPoints(start, PlayerQuests.Current.Points(tab) - before));
                if (!counting) v.StartCoroutine(CountUp());
                if (v.passPill.activeSelf) v.StartCoroutine(FlyToPass(start));
                break;
            case QuestRowView.State.Go:
                Close();
                go?.Invoke(q.go);
                break;
        }
    }

    // ================================================================ claim animation

    const int Pieces = 7;

    /// <summary>Stars fly in an arc from the claimed quest's points to the activity number; each one that lands
    /// adds its share, the number pops and the bar climbs after it.</summary>
    IEnumerator FlyPoints(RectTransform from, float gain)
    {
        flights++;
        yield return Fly(from, (RectTransform)v.activity.transform, Pieces, () => { barTarget += gain / Pieces; punch = 1f; });
        flights--;
    }

    // ---------------------------------------------------------------- the Divine Path pill

    int passTotal = -1;   // points of the whole season as shown; -1: nothing shown yet

    /// <summary>The season's level and points, from its card's data; hidden while no season runs.</summary>
    /// <summary>Daily and Weekly: the Divine Path bar (while a season runs), the activity strip under it, then the list;
    /// Story: the list alone (canvas: the pass doesn't help the story along).</summary>
    void Layout()
    {
        bool pass = v.passPill.activeSelf;
        float room = pass ? v.passRoom : 0f;
        var act = (RectTransform)v.activityPanel.transform;
        act.anchoredPosition = new Vector2(act.anchoredPosition.x, -(24f + room));
        v.listArea.offsetMax = new Vector2(v.listArea.offsetMax.x, -(Story ? v.listTopAlone : v.listTopWithActivity + room));
    }

    void RefreshPass()
    {
        if (!IsOpen) return;
        var e = LiveEvents.List.FirstOrDefault(x => x.type == "divinePath" && x.Active);
        v.passPill.SetActive(e != null && !Story);
        Layout();
        if (e == null || e.goal <= 0) return;
        string level = e.note.Split(new[] { " of " }, StringSplitOptions.None)[0];   // "Level 14 of 40"
        int.TryParse(level.Replace("Level ", ""), out int n);
        int total = (int)(n * e.goal + e.score);
        if (passTotal >= 0 && total > passTotal) v.StartCoroutine(ShowGain(total - passTotal));
        passTotal = total;
        v.passLevel.text = level;
        v.passBar.Value = e.score / (float)e.goal;
        if (v.passProgress != null) v.passProgress.text = $"{e.score:N0} / {e.goal:N0} to level {n + 1}";
    }

    /// <summary>A few stars for the pass too; the server has the points by the time they land.</summary>
    IEnumerator FlyToPass(RectTransform from)
    {
        yield return new WaitForSecondsRealtime(0.25f);
        yield return Fly(from, (RectTransform)v.passPill.transform, 4, null);
        LiveEvents.Refresh(true);
    }

    IEnumerator ShowGain(int points)
    {
        v.passGain.text = $"+{points}";
        var pill = v.passPill.transform;
        for (float t = 0f; t < 1.6f; t += Time.unscaledDeltaTime)
        {
            v.passGain.alpha = Mathf.Clamp01((1.6f - t) / 0.5f);
            v.passName.alpha = 1f - v.passGain.alpha;
            pill.localScale = Vector3.one * (1f + 0.12f * Mathf.Max(0f, 1f - t * 4f));
            yield return null;
        }
        v.passGain.alpha = 0f;
        v.passName.alpha = 1f;
        pill.localScale = Vector3.one;
    }

    /// <summary>Stars from one place to another, each on its own arc.</summary>
    IEnumerator Fly(RectTransform from, RectTransform target, int pieces, Action landing)
    {
        var layer = v.flyLayer;
        layer.SetAsLastSibling();
        Vector2 a = layer.InverseTransformPoint(from.TransformPoint(from.rect.center));
        Vector2 b = layer.InverseTransformPoint(target.TransformPoint(target.rect.center));
        var stars = new List<(RectTransform rt, float delay, Vector2 ctrl)>();
        for (int i = 0; i < pieces; i++)
        {
            var go = new GameObject("Star", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(layer, false);
            rt.sizeDelta = new Vector2(64f, 64f);
            rt.anchoredPosition = a;
            rt.localScale = Vector3.zero;
            var img = go.GetComponent<Image>();
            img.sprite = v.flySprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            // each star takes its own arc: up and out, then down onto the number
            var mid = (a + b) * 0.5f + new Vector2(UnityEngine.Random.Range(-260f, 260f), UnityEngine.Random.Range(180f, 360f));
            stars.Add((rt, i * 0.07f, mid));
        }

        const float flight = 0.6f;
        float t0 = Time.unscaledTime;
        int landed = 0;
        while (landed < pieces)
        {
            float now = Time.unscaledTime - t0;
            for (int i = 0; i < stars.Count; i++)
            {
                var (rt, delay, ctrl) = stars[i];
                if (rt == null) continue;
                float k = Mathf.Clamp01((now - delay) / flight);
                if (k <= 0f) continue;
                float e = k * k * (3f - 2f * k);   // smooth in and out
                rt.anchoredPosition = (1 - e) * (1 - e) * a + 2 * (1 - e) * e * ctrl + e * e * b;
                rt.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.25f, Mathf.Sin(k * Mathf.PI)) * (k < 0.15f ? k / 0.15f : 1f);
                rt.localRotation = Quaternion.Euler(0f, 0f, k * 360f);
                if (k >= 1f)
                {
                    UnityEngine.Object.Destroy(rt.gameObject);
                    landed++;
                    landing?.Invoke();
                }
            }
            yield return null;
        }
    }

    /// <summary>The number and bar chase the stars that have landed, from every claim in flight; ends when all are in.</summary>
    IEnumerator CountUp()
    {
        counting = true;
        var target = (RectTransform)v.activity.transform;
        while (flights > 0 || Mathf.Abs(shownPoints - barTarget) > 0.05f)
        {
            float shown = Mathf.MoveTowards(shownPoints, barTarget, Mathf.Max(8f, Mathf.Abs(barTarget - shownPoints) * 4f) * Time.unscaledDeltaTime);
            ShowPoints(shown);
            punch = Mathf.MoveTowards(punch, 0f, Time.unscaledDeltaTime * 5f);
            target.localScale = Vector3.one * (1f + 0.35f * punch);
            RefreshChests();   // chests light up as the bar passes them
            yield return null;
        }
        target.localScale = Vector3.one;
        counting = false;
        animating = false;
        Refresh();
    }

    void StopAnimation()
    {
        if (!animating) return;
        v.StopAllCoroutines();
        flights = 0;
        counting = false;
        foreach (Transform c in v.flyLayer) UnityEngine.Object.Destroy(c.gameObject);
        ((RectTransform)v.activity.transform).localScale = v.passPill.transform.localScale = Vector3.one;
        v.passGain.alpha = 0f;
        v.passName.alpha = 1f;
        animating = false;
    }

    // ================================================================ chests

    async void TapChest(int i)
    {
        var pq = PlayerQuests.Current;
        if (!animating && pq.ChestReady(tab, i))
        {
            v.chestTip.gameObject.SetActive(false);
            var got = await pq.OpenChestAsync(tab, i);
            if (v == null) return;
            if (got != null) RewardsPopup.Show(v.transform, got, $"{tab} Chest");
            return;
        }
        ShowChestTip(i);
    }

    /// <summary>A little box under the chest with what it holds: just the reward icons.</summary>
    void ShowChestTip(int i)
    {
        foreach (Transform c in v.chestTipItems) UnityEngine.Object.Destroy(c.gameObject);
        var ids = Quests.ChestRewardIds(tab, i);
        List<RewardItem> items;
        if (ids != null && BlueprintRewards.HasCatalog)
            items = BlueprintRewards.Preview(ids);
        else
        {
            var (coins, hero, skill) = Quests.LegacyChestContents(tab, i);
            items = new List<RewardItem> { RewardItem.Coins(coins) };
            if (hero > 0) items.Add(RewardItem.HeroShards(null, hero));
            if (skill > 0) items.Add(RewardItem.SkillShards(null, skill));
        }
        // the tiles' squares side by side (their name labels hidden), the bubble sized around them
        const float scale = 0.75f, pad = 26f, gap = 12f;
        float tileW = 0f, tileH = 0f;
        for (int k = 0; k < items.Count; k++)
        {
            var t = UnityEngine.Object.Instantiate(v.tipTilePrefab, v.chestTipItems, false);
            t.Show(items[k]);
            if (t.label != null) t.label.gameObject.SetActive(false);
            var trt = (RectTransform)t.transform;
            var square = (RectTransform)t.background.transform;
            tileW = trt.rect.width * scale;
            tileH = square.rect.height * scale;
            trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0f, 1f);
            trt.localScale = Vector3.one * scale;
            trt.anchoredPosition = new Vector2(pad + k * (tileW + gap), -pad);
        }
        v.chestTipBox.sizeDelta = new Vector2(pad * 2f + items.Count * tileW + (items.Count - 1) * gap, pad * 2f + tileH);

        var tip = (RectTransform)v.chestTip.transform;
        v.chestTip.gameObject.SetActive(true);
        tip.SetAsLastSibling();
        // the box hangs under the chest (kept on screen)
        var chest = (RectTransform)v.chests[i].transform.parent;
        var corners = new Vector3[4];
        chest.GetWorldCorners(corners);
        Vector2 under = tip.InverseTransformPoint((corners[0] + corners[3]) * 0.5f);
        float half = v.chestTipBox.rect.width * 0.5f, edge = tip.rect.width * 0.5f - 20f;
        float x = Mathf.Clamp(under.x, -edge + half, edge - half);
        v.chestTipBox.anchoredPosition = new Vector2(x, under.y - 26f);
        // the pointer stays over the chest even when the box is pushed in from the edge
        var pointer = v.chestTipBox.Find("Pointer") as RectTransform;
        if (pointer != null) pointer.anchoredPosition = new Vector2(under.x - x, pointer.anchoredPosition.y);
    }

    // ================================================================ timer

    void UpdateTimer()
    {
        if (!IsOpen || v.resetTimer == null) return;
        if (Story) { v.resetTimer.text = "Never resets"; return; }
        var left = PlayerQuests.Current.ResetsAt(tab) - GameClock.Now;
        if (left.TotalSeconds <= 0) { Refresh(); return; }
        v.resetTimer.text = left.TotalDays >= 1
            ? $"Resets in {(int)left.TotalDays}d {left.Hours:00}h"
            : $"Resets in {left.Hours:00}:{left.Minutes:00}:{left.Seconds:00}";
    }
}
