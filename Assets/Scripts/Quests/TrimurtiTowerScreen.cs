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
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (s == null) return;
        var reset = new DateTime(WorldMarchMapper.Ticks(s.resetUtc), DateTimeKind.Utc);
        v.reset.text = LiveEvents.Left(reset);
        if (reset <= LiveEvents.Now && Time.unscaledTime - asked > 2f) Load();
    }

    // ---- the floors: a list that scrolls (user), rows added as the tower needs them, opened at the player's floor
    ScrollRect floorScroll;
    RectTransform floorList;
    float rowHeight;
    RectTransform pointer;
    int scrolledTo = -1;
    const int PointerRoom = 78;
    static readonly Color PointerInk = new Color32(0x4A, 0x37, 0x28, 0xFF);

    /// <summary>"YOU" on a dark arrow sign left of the player's floor, pointing at it (the design canvas's option C).</summary>
    RectTransform MakePointer(TrimurtiTowerView.Floor like)
    {
        var rt = UiKit.Make("YouPointer", floorList);
        rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.sizeDelta = new Vector2(PointerRoom - 14f, 42f);
        Image Plate(RectTransform at)
        {
            var img = at.gameObject.AddComponent<Image>();
            img.sprite = like.back.sprite; img.type = like.back.type; img.pixelsPerUnitMultiplier = like.back.pixelsPerUnitMultiplier;
            img.color = PointerInk;
            img.raycastTarget = false;
            return img;
        }
        var tip = UiKit.Make("Tip", rt);   // a turned square: the arrow's point, on the plate's right edge
        tip.anchorMin = tip.anchorMax = new Vector2(1f, 0.5f);
        tip.sizeDelta = new Vector2(28f, 28f);
        tip.localEulerAngles = new Vector3(0f, 0f, 45f);
        tip.gameObject.AddComponent<Image>().color = PointerInk;
        tip.GetComponent<Image>().raycastTarget = false;
        var body = UiKit.Make("Body", rt);
        UiKit.Stretch(body);
        Plate(body);
        var t = UiKit.Make("Text", rt).gameObject.AddComponent<TextMeshProUGUI>();
        UiKit.Stretch((RectTransform)t.transform, 0, 0, 6, 0);
        t.font = like.number.font; t.fontSharedMaterial = like.number.font.material;
        t.text = "YOU"; t.fontSize = 20; t.color = Color.white; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        return rt;
    }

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
    }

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
        if (root.transform.Find("YouPointer") is Transform copied) UnityEngine.Object.Destroy(copied.gameObject);   // a copied marker
        Into(f);
        return f;
    }

    // ---- the floor's enemy level and stars, once a row: every enemy of a floor has the same (server TrimurtiTower.Fight)
    readonly System.Collections.Generic.Dictionary<GameObject, (TMP_Text level, Image[] stars)> ranks = new();

    void ShowRank(TrimurtiTowerView.Floor row, int floorLevel, bool won)
    {
        if (!ranks.TryGetValue(row.root, out var r))
        {
            var box = UiKit.Make("EnemyRank", row.back.transform);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0f, 0.5f);
            box.anchoredPosition = new Vector2(128f, 0f);
            box.sizeDelta = new Vector2(110f, 54f);
            var t = UiKit.Make("Level", box).gameObject.AddComponent<TextMeshProUGUI>();
            var tr = t.rectTransform;
            tr.anchorMin = new Vector2(0f, 0.5f); tr.anchorMax = new Vector2(1f, 1f); tr.offsetMin = tr.offsetMax = Vector2.zero;
            t.font = row.number.font; t.fontSharedMaterial = row.number.font.material;
            t.fontSize = 22; t.color = row.number.color; t.alignment = TextAlignmentOptions.BottomLeft; t.raycastTarget = false;
            var starRow = UiKit.Make("Stars", box);
            starRow.anchorMin = new Vector2(0f, 0f); starRow.anchorMax = new Vector2(1f, 0.5f); starRow.offsetMin = starRow.offsetMax = Vector2.zero;
            var h = starRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = -2f; h.childAlignment = TextAnchor.UpperLeft; h.childControlWidth = h.childControlHeight = false; h.childForceExpandWidth = false;
            var star = row.boss.GetComponent<Image>();
            var stars = new Image[6];
            for (int k = 0; k < stars.Length; k++)
            {
                var s = UiKit.Make("Star" + (k + 1), starRow);
                s.sizeDelta = new Vector2(18f, 18f);
                stars[k] = s.gameObject.AddComponent<Image>();
                stars[k].sprite = star.sprite; stars[k].preserveAspect = true; stars[k].raycastTarget = false;
            }
            ranks[row.root] = r = (t, stars);
        }
        int level = Mathf.Min(Progression.MaxLevel, floorLevel), rarity = Mathf.Min(5, (level - 1) / Progression.LevelsPerRarity);
        r.level.transform.parent.gameObject.SetActive(!won);   // a won floor says Won instead
        r.level.text = $"Lv {level}";
        for (int k = 0; k < r.stars.Length; k++) r.stars[k].gameObject.SetActive(k <= rarity);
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
                if (pointer == null) pointer = MakePointer(row);
                pointer.SetParent(row.root.transform, false);   // moves with the row as the list scrolls
                pointer.anchoredPosition = new Vector2(-8f, 0f);
                pointer.gameObject.SetActive(true);
            }
            row.boss.SetActive(f.boss);
            ShowRank(row, f.level, won);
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
