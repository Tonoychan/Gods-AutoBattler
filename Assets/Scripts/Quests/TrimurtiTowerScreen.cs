using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Trial of the Trimurti (event 1), always open from Town Hall III: its card is on the Live tab. The server fights with the
/// campaign lineup and the Battle scene plays it; coming back opens this screen again.</summary>
public class TrimurtiTowerScreen
{
    public const string Type = "tower";

    readonly TrimurtiTowerView v;
    readonly RewardTiles firstWin, bossWin;
    WorldServer.TowerState s;
    bool busy;
    float asked;
    static string lastResult;
    static bool lastWon;
    static WorldServer.EventRewardWire[] lastRewards;

    public Action OpenShop;
    public bool IsOpen => v.gameObject.activeSelf;

    public TrimurtiTowerScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.trimurtiTower, canvasRoot, false);
        v.name = "TrimurtiTower";
        UiKit.Stretch((RectTransform)v.transform);
        firstWin = new RewardTiles(v.firstWin, v.tilePrefab, 90f);
        bossWin = new RewardTiles(v.bossWin, v.tilePrefab, 80f);
        v.back.onClick.AddListener(Close);
        v.tokens.onClick.AddListener(() => OpenShop?.Invoke());
        v.fight.onClick.AddListener(Fight);
        v.team.change.onClick.AddListener(() => { EventFightScreen.Reopen = Type; SceneTransition.Load(GameScenes.Lineup); });
        for (int i = 0; i < v.chests.Length; i++)
        {
            int n = i;
            v.chests[i].claim.onClick.AddListener(() => Claim(n));
            v.chests[i].tap.onClick.AddListener(() =>
            {
                if (s != null && n < s.chests.Length) v.callout.Say($"{s.chests[n].label} in a week", (RectTransform)v.chests[n].art.transform, WorldServer.EventRewardWire.Items(s.chests[n].rewards));
            });
        }
        foreach (var c in v.sections) c.lockIcon.sprite = HudIcons.Lock;
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        v.team.Show();
        v.last.text = lastResult ?? "";
        v.last.color = lastWon ? v.wonText : v.lostText;
        lastResult = null;
        if (lastRewards != null && lastRewards.Length > 0) { RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(lastRewards), "First win"); LiveEvents.TakeRewards(); }
        lastRewards = null;
        if (s != null) Fill(); else { v.fight.interactable = false; v.floorTitle.text = "Asking the server..."; }
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);
    }

    async void Load()
    {
        if (busy) return;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            var (reply, error) = await WorldServer.TowerAsync();
            if (v == null || !IsOpen) return;
            if (reply?.state == null) { if (s == null) v.floorTitle.text = error; return; }
            s = reply.state;
            Fill();
        }
        finally { busy = false; }
    }

    async void Fight()
    {
        if (busy || s == null) return;
        busy = true;
        v.fight.interactable = false;
        try
        {
            var (reply, error) = await WorldServer.FightTowerAsync(SquadLoadoutWrap.Json(TeamStripView.Lineup().entries));
            if (v == null) return;
            v.fight.interactable = true;
            if (reply?.fight?.record == null) { v.callout.Say(error ?? "The fight didn't start", (RectTransform)v.fight.transform); return; }
            s = reply.state;
            (lastResult, lastRewards, lastWon) = (reply.fight.text, reply.fight.rewards, reply.fight.won);
            Quests.Report(Quests.Battle);
            if (reply.fight.won) Quests.Report(Quests.Win);
            if (Replays.Watch(reply.fight.record, false, reply.fight.head, reply.fight.text) == null) { EventFightScreen.Reopen = Type; return; }
            busy = false;
            Open();   // it counted, only the show is missing
            v.callout.Say("This fight can't be shown, but it counted.", (RectTransform)v.fight.transform);
        }
        finally { busy = false; }
    }

    async void Claim(int i)
    {
        if (busy || s == null || i >= s.chests.Length) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.ClaimTowerAsync(s.chests[i].points);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.chests[i].claim.transform); return; }
            string label = s.chests[i].label;
            s = reply.state;
            Fill();
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), $"{label} this week");
            LiveEvents.TakeRewards();
        }
        finally { busy = false; }
    }

    // ---------------------------------------------------------------- drawing

    static HeroDefinition Hero(string id) => GameCatalog.Instance != null ? GameCatalog.Instance.Hero(id) : null;

    void Tick()
    {
        if (cullSoon) { cullSoon = false; CullFloors(); }
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (s == null || SceneTransition.Busy) return;   // not while a fight loads: a reload would show its result
        var reset = new DateTime(WorldMarchMapper.Ticks(s.resetUtc), DateTimeKind.Utc);
        v.reset.text = LiveEvents.Left(reset);
        if (reset <= LiveEvents.Now && Time.unscaledTime - asked > 2f) Load();
    }

    // ---- the floors: a list that scrolls (user), rows added as the tower needs them, opened at the player's floor
    ScrollRect floorScroll;
    RectTransform floorList;
    float rowHeight;
    MapMarkerView pointer;   // the campaign's marker beside the floor to fight (user)
    int scrolledTo = -1;
    const int PointerRoom = 98;   // the YOU tag (74 wide) plus its gap and bob


    void MakeFloorList()
    {
        if (floorList != null) return;
        var first = (RectTransform)v.floors[0].root.transform;
        var column = (RectTransform)first.parent;
        rowHeight = Mathf.Max(80f, first.rect.height);
        var area = UiKit.Make("FloorScroll", column);
        UiKit.Stretch(area, 16, 16, 16, 16);
        floorList = UiKit.ScrollArea(area, false, out floorScroll);
        var col = floorList.gameObject.AddComponent<VerticalLayoutGroup>();
        col.spacing = 8f; col.childControlWidth = col.childControlHeight = true; col.childForceExpandHeight = false;
        col.padding = new RectOffset(PointerRoom, 0, 0, 0);   // room on the left for the YOU pointer (design option C)
        floorList.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        foreach (var f in v.floors) Into(f);
        floorScroll.onValueChanged.AddListener(_ => CullFloors());
    }

    /// <summary>Only the floors in and near the view keep their parts on: with all ninety on, the list's mask clipped ~2,800 graphics a frame
    /// (2.3 ms; profiler 2026-12-27). A floor keeps its place in the list (its root and height), its contents go off.</summary>
    void CullFloors()
    {
        if (floorScroll == null) return;
        var c = cullCorners;
        ((RectTransform)floorScroll.viewport).GetWorldCorners(c);
        float top = c[1].y, bottom = c[0].y, margin = (top - bottom) * 0.5f;
        foreach (var row in v.floors)
        {
            if (!row.root.activeSelf) continue;
            ((RectTransform)row.root.transform).GetWorldCorners(c);
            bool near = c[0].y < top + margin && c[1].y > bottom - margin;
            if (row.back.gameObject.activeSelf != near) row.back.gameObject.SetActive(near);
            row.line.enabled = near;
            if (near) FitRow(row);
        }
    }
    readonly Vector3[] cullCorners = new Vector3[4];

    // the enemy icons as built (MakeTrimurtiTower) and the boss star's place, kept the first time, to fit rows from
    Vector2[] foeAt, foeSize;
    float starX = float.NaN;

    /// <summary>A row in the list is narrower than as built (the pointer's room on the left): with five enemies the first one covered the
    /// floor's second digit (user). The star goes right after the number; the enemies shrink together when they don't fit beside it.</summary>
    void FitRow(TrimurtiTowerView.Floor row)
    {
        var icons = row.foes;
        if (foeAt == null)
        {
            foeAt = icons.Select(x => ((RectTransform)x.transform).anchoredPosition).ToArray();
            foeSize = icons.Select(x => ((RectTransform)x.transform).sizeDelta).ToArray();
            starX = ((RectTransform)row.boss.transform).anchoredPosition.x;
        }
        var back = (RectTransform)row.back.transform;
        if (back.rect.width <= 0f) return;
        // every edge measured in the row's own space (from its left side), whatever the pieces' anchors and pivots
        float LeftOf(RectTransform r) => r.localPosition.x + r.rect.xMin - back.rect.xMin;
        var num = row.number.rectTransform;
        float numberEnd = LeftOf(num) + row.number.GetPreferredValues(row.number.text).x;
        var star = (RectTransform)row.boss.transform;
        star.anchoredPosition = new Vector2(starX, star.anchoredPosition.y);
        float starShift = Mathf.Max(0f, numberEnd + 6f - LeftOf(star));   // right after the number when it is wider than planned
        star.anchoredPosition += new Vector2(starShift, 0f);
        float left = row.boss.activeSelf ? LeftOf(star) + star.rect.width + 6f : numberEnd + 10f;
        for (int i = 0; i < icons.Length; i++)
        {
            var rt = (RectTransform)icons[i].transform;
            rt.anchoredPosition = foeAt[i];
            rt.sizeDelta = foeSize[i];
        }
        // the enemies stand at the right end: the leftmost shown one sets how far they reach from the row's right side
        int shown = icons.Count(x => x.gameObject.activeSelf);
        var firstIcon = (RectTransform)icons[icons.Length - Mathf.Max(1, shown)].transform;
        float reach = back.rect.width - LeftOf(firstIcon), room = back.rect.width - left;
        if (reach <= room) return;
        float k = Mathf.Max(0.6f, room / reach);   // offsets from the right anchor and sizes shrink together
        for (int i = 0; i < icons.Length; i++)
        {
            var rt = (RectTransform)icons[i].transform;
            rt.anchoredPosition = new Vector2(foeAt[i].x * k, foeAt[i].y);
            rt.sizeDelta = foeSize[i] * k;
        }
    }

    bool cullSoon;   // after a fill: once the list's layout has settled (next frame)

    void Into(TrimurtiTowerView.Floor f)
    {
        f.root.transform.SetParent(floorList, false);
        var le = f.root.GetComponent<LayoutElement>() ?? f.root.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = rowHeight;
    }

    /// <summary>One more row like the first (its parts found by name: HyperCasualKit.MakeTrimurtiTower).</summary>
    TrimurtiTowerView.Floor NewRow()
    {
        var root = UnityEngine.Object.Instantiate(v.floors[0].root, floorList, false);
        var back = root.transform.Find("Fill");
        var f = new TrimurtiTowerView.Floor
        {
            root = root, line = root.GetComponent<Image>(), back = back.GetComponent<Image>(),
            number = back.Find("Number").GetComponent<TMP_Text>(), boss = back.Find("Boss").gameObject,
            you = back.Find("You").GetComponent<TMP_Text>(), won = back.Find("Won").gameObject,
            foes = Enumerable.Range(1, v.floors[0].foes.Length).Select(k => back.Find("Foe" + k).GetComponent<AvatarIconView>()).ToArray(),
        };
        if (root.GetComponentInChildren<MapMarkerView>(true) is MapMarkerView copied) UnityEngine.Object.Destroy(copied.gameObject);   // a copied marker
        if (back.Find("Milestone") is Transform chest) UnityEngine.Object.Destroy(chest.gameObject);   // the first row's own extras:
        for (int k = 1; k <= v.floors[0].foes.Length; k++)                                              // each row makes its own
            if (back.Find("Foe" + k + "/Level") is Transform lv) UnityEngine.Object.Destroy(lv.gameObject);
        Into(f);
        return f;
    }

    // ---- each enemy's level on its portrait (user: the level, no stars; every enemy of a floor has the same, server
    // TrimurtiTower.Fight), and on floors 30, 60, 90 a milestone chest in the boss star's place
    sealed class RowExtras { public TMP_Text[] levels; public Button chest; public Image chestArt; public int milestone; }
    readonly System.Collections.Generic.Dictionary<GameObject, RowExtras> extras = new();

    RowExtras Extras(TrimurtiTowerView.Floor row)
    {
        if (extras.TryGetValue(row.root, out var x)) return x;
        x = new RowExtras { levels = new TMP_Text[row.foes.Length] };
        for (int k = 0; k < row.foes.Length; k++)
        {
            var strip = UiKit.Make("Level", row.foes[k].transform);   // a dark strip along the portrait's foot
            strip.anchorMin = new Vector2(0f, 0f); strip.anchorMax = new Vector2(1f, 0f); strip.pivot = new Vector2(0.5f, 0f);
            strip.offsetMin = new Vector2(3f, 3f); strip.offsetMax = new Vector2(-3f, 21f);
            var fade = strip.gameObject.AddComponent<Image>();
            fade.color = new Color(0f, 0f, 0f, 0.55f);
            fade.raycastTarget = false;
            var t = UiKit.Make("Text", strip).gameObject.AddComponent<TextMeshProUGUI>();
            UiKit.Stretch((RectTransform)t.transform);
            t.font = row.number.font; t.fontSharedMaterial = row.number.font.material;
            t.fontSize = 15; t.color = Color.white; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
            x.levels[k] = t;
        }
        var cRt = UiKit.Make("Milestone", row.back.transform);   // floors 30, 60, 90: a chest to claim once
        cRt.anchorMin = cRt.anchorMax = cRt.pivot = new Vector2(0f, 0.5f);
        cRt.anchoredPosition = new Vector2(76f, 0f);   // where the boss star is: those floors are boss floors, and right of it the enemies start
        cRt.sizeDelta = new Vector2(46f, 46f);
        x.chestArt = cRt.gameObject.AddComponent<Image>();
        x.chestArt.preserveAspect = true;
        x.chest = cRt.gameObject.AddComponent<Button>();
        x.chest.targetGraphic = x.chestArt;
        var ex = x;
        x.chest.onClick.AddListener(() => TapMilestone(ex));
        extras[row.root] = x;
        return x;
    }

    void ShowExtras(TrimurtiTowerView.Floor row, WorldServer.TowerFloor f, bool won)
    {
        var x = Extras(row);
        string level = $"Lv {Mathf.Min(Progression.MaxLevel, f.level)}";
        foreach (var t in x.levels) t.text = level;
        var m = s.milestones?.FirstOrDefault(t => t.points == f.floor);
        x.milestone = m != null ? m.points : 0;
        x.chest.gameObject.SetActive(m != null);
        if (m == null) return;
        row.boss.SetActive(false);   // the chest stands in the boss star's place
        int art = Mathf.Min(Array.FindIndex(s.milestones, t => t.points == f.floor) + 1, v.chests.Length - 1);   // the higher the floor, the finer the chest
        bool ready = !m.claimed && s.top >= m.points;
        x.chestArt.sprite = m.claimed ? v.chests[art].open : v.chests[art].closed;
        x.chestArt.color = m.claimed || ready ? Color.white : new Color(1f, 1f, 1f, 0.7f);
        x.chest.transform.localScale = Vector3.one * (ready ? 1.15f : 1f);   // ready to claim: a little bigger
    }

    /// <summary>A milestone chest: claims it once the floor is reached, else says what is in it.</summary>
    async void TapMilestone(RowExtras x)
    {
        var m = s?.milestones?.FirstOrDefault(t => t.points == x.milestone);
        if (m == null || busy) return;
        var at = (RectTransform)x.chest.transform;
        if (m.claimed) { v.callout.Say($"Floor {m.points}: claimed", at); return; }
        if (s.top < m.points) { v.callout.Say($"Reach floor {m.points} for this, once", at, WorldServer.EventRewardWire.Items(m.rewards)); return; }
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.ClaimTowerAsync(m.points);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, at); return; }
            s = reply.state;
            Fill();
            RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), $"Floor {m.points} reached!");
            LiveEvents.TakeRewards();
        }
        finally { busy = false; }
    }

    void Fill()
    {
        MakeFloorList();
        // the tower grows upwards: the highest floor is the top row
        var floors = s.floors.OrderByDescending(f => f.floor).ToArray();
        if (v.floors.Length < floors.Length)
        {
            var more = v.floors.ToList();
            while (more.Count < floors.Length) more.Add(NewRow());
            v.floors = more.ToArray();
        }
        int nowRow = -1;
        for (int i = 0; i < v.floors.Length; i++)
        {
            var row = v.floors[i];
            row.root.SetActive(i < floors.Length);
            if (i >= floors.Length) continue;
            var f = floors[i];
            bool now = f.floor == s.next && !s.done, won = f.floor <= s.top;
            row.number.text = f.floor.ToString();
            row.you.text = "";
            if (now)
            {
                nowRow = i;
                // the campaign's marker (their hero, idling, "Me" overhead) left of the row, standing on its bottom: moves with the row as the list scrolls
                if (pointer == null && UiScreens.Instance.mapMarker != null)
                {
                    pointer = UnityEngine.Object.Instantiate(UiScreens.Instance.mapMarker, row.root.transform, false);
                    pointer.name = "Marker";
                    pointer.height = rowHeight * 0.95f;
                    var hero = PlayerAvatar.Current();
                    if (hero == null && PlayerLineup.Load().entries.FirstOrDefault() is { } first && GameCatalog.Instance != null) hero = GameCatalog.Instance.Hero(first.hero);
                    pointer.Show(hero);
                    foreach (var g in pointer.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
                }
                if (pointer != null)
                {
                    pointer.transform.SetParent(row.root.transform, false);
                    var rt = (RectTransform)pointer.transform;
                    rt.anchorMin = rt.anchorMax = Vector2.zero;
                    rt.anchoredPosition = new Vector2(-44f, 6f);
                    pointer.gameObject.SetActive(true);
                }
            }
            row.boss.SetActive(f.boss);
            ShowExtras(row, f, won);
            row.won.SetActive(won);
            row.back.color = now ? v.nowBack : won ? v.wonBack : v.otherBack;
            row.line.color = now ? v.nowLine : f.boss ? v.bossLine : v.otherLine;
            int empty = row.foes.Length - f.enemies.Length;   // they stand at the right end
            for (int k = 0; k < row.foes.Length; k++)
            {
                bool on = !won && k >= empty;
                row.foes[k].gameObject.SetActive(on);
                if (on) row.foes[k].Show(Hero(f.enemies[k - empty]));
            }
        }

        if (nowRow < 0 && pointer != null) pointer.gameObject.SetActive(false);   // the top is reached: no floor to point at
        cullSoon = true;
        if (nowRow >= 0 && nowRow != scrolledTo)   // open at the player's floor (once per floor: the player may scroll away)
        {
            scrolledTo = nowRow;
            Canvas.ForceUpdateCanvases();
            float content = floorList.rect.height, view = ((RectTransform)floorScroll.viewport).rect.height;
            float y = nowRow * (rowHeight + 8f) - (view - rowHeight) / 2f;
            floorScroll.verticalNormalizedPosition = content > view ? 1f - Mathf.Clamp01(y / (content - view)) : 1f;
        }
        var next = s.floors.First(f => f.floor == s.next);
        v.floorTitle.text = s.done ? "The top!" : $"Floor {next.floor}";
        v.level.text = $"Level {next.level}";
        v.twist.text = s.twist;
        for (int i = 0; i < v.foes.Length; i++)
        {
            var art = i < next.enemies.Length ? HeroMenuArt.Portrait(Hero(next.enemies[i])) : null;
            v.foes[i].gameObject.SetActive(art != null);
            v.foes[i].sprite = art;
        }
        firstWin.Show(WorldServer.EventRewardWire.Items(s.firstWin));
        v.bossBox.SetActive(s.bossFloor > 0);
        v.bossText.text = s.bossFloor == s.next ? "This is a boss floor!" : $"Boss on floor {s.bossFloor}";
        bossWin.Show(WorldServer.EventRewardWire.Items(s.bossWin));
        v.fight.interactable = !s.done;
        v.fightLabel.text = s.done ? "You reached the top" : $"Fight floor {s.next}";

        for (int i = 0; i < v.sections.Length; i++)
        {
            var c = v.sections[i];
            c.root.SetActive(i < s.sections.Length);
            if (i >= s.sections.Length) continue;
            var sec = s.sections[i];
            bool locked = s.next < sec.from;
            c.face.Show(Hero(sec.hero));
            if (locked) c.face.Dim();
            c.title.text = sec.name;
            c.range.text = $"{sec.from}-{sec.to}";
            c.text.text = sec.text;
            c.locked.SetActive(locked);
            c.bar.Value = sec.done / (float)(sec.to - sec.from + 1);
            c.count.text = locked ? "" : $"{sec.done} / {sec.to - sec.from + 1}";
        }

        int most = s.chests.Length > 0 ? s.chests[s.chests.Length - 1].points : 1;
        v.climbed.text = $"{s.climbed} floor{(s.climbed == 1 ? "" : "s")} climbed. Resets on Monday; your floor stays.";
        v.bar.Value = s.climbed / (float)most;
        v.barText.text = $"{Math.Min(s.climbed, most)} / {most}";
        for (int i = 0; i < v.chests.Length; i++)
        {
            var c = v.chests[i];
            c.root.SetActive(i < s.chests.Length);
            if (i >= s.chests.Length) continue;
            var t = s.chests[i];
            bool reached = s.climbed >= t.points;
            c.art.sprite = t.claimed ? c.open : c.closed;
            c.art.color = reached ? Color.white : new Color(1f, 1f, 1f, 0.6f);
            c.label.text = t.label;
            c.claim.gameObject.SetActive(reached && !t.claimed);
            c.state.text = t.claimed ? "Claimed" : "";
        }
        Tick();
    }
}
