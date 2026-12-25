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
    CalloutView you;
    int scrolledTo = -1;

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
        foreach (var c in root.GetComponentsInChildren<CalloutView>(true)) UnityEngine.Object.Destroy(c.gameObject);   // a copied marker
        Into(f);
        return f;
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
                if (you == null) you = UnityEngine.Object.Instantiate(v.callout);
                you.transform.SetParent(row.number.transform, false);
                you.Pin("YOU", 0.55f, right: true);
            }
            // the boss star after the YOU marker on the player's floor, else right of the number
            var star = (RectTransform)row.boss.transform;
            star.anchoredPosition = new Vector2(now ? 190f : 80f, star.anchoredPosition.y);
            row.boss.SetActive(f.boss);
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
