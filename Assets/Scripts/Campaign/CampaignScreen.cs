using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// FIGHT in the Town opens this. Two views:
///  - Area select: one sideways-scrolling row of tall area cards (art from <see cref="CampaignAreas"/>),
///    open, locked ("Clear Area N-1 first") or not built yet ("Coming soon").
///  - Area map: the area's 10 levels on a winding dashed path. The hero marker stands only on the furthest
///    level reached (the next one to play, or the last level when nothing is left), plus a panel for the
///    selected level (enemy heroes, coin / XP rewards, FIGHT or REPLAY, Edit lineup).
/// Starting a battle remembers the area, so coming back to the Town reopens its map (<see cref="ReopenArea"/>).
/// Layout: the Campaign, AreaCard, LevelNode, EnemyTile and MapMarker prefabs (Assets/UI/Prefabs).
/// </summary>
public class CampaignScreen : IDisposable
{
    /// <summary>Set when leaving for a battle or the Lineup from a map; the Town reopens that map on return.</summary>
    public static int ReopenArea = -1;
    /// <summary>Set by a battle that cleared a level for the first time: the map walks the hero on from it.</summary>
    public static int JustCleared = -1;

    static readonly Color MapInk = new Color(0.42f, 0.27f, 0.13f);
    static readonly Color PinRed = new Color(0.88f, 0.27f, 0.16f);
    static readonly Color Cleared = new Color(0.95f, 0.66f, 0.2f);

    readonly Action<string> toast;
    readonly CampaignView v;
    readonly List<(int k, LevelNodeView node)> nodes = new List<(int, LevelNodeView)>();
    int area = -1, selected;

    public bool IsOpen => v.gameObject.activeSelf;
    public bool MapOpen => IsOpen && v.mapView.activeSelf;

    public CampaignScreen(UiKit ui, RectTransform canvasRoot, Action<string> toast)
    {
        this.toast = toast;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.campaign, canvasRoot, false);
        v.name = "CampaignScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.areaBack.onClick.AddListener(Back);
        v.mapBack.onClick.AddListener(Back);
        v.fight.onClick.AddListener(() => Fight(CampaignAreas.FirstLevel(area) + selected));
        v.editLineup.onClick.AddListener(EditLineup);
        if (v.prevArea != null) v.prevArea.onClick.AddListener(() => StepArea(-1));
        if (v.nextArea != null) v.nextArea.onClick.AddListener(() => StepArea(1));
        if (v.chest != null) v.chest.onClick.AddListener(OpenChest);
        PlayerInventory.Changed += Refresh;
        v.gameObject.SetActive(false);
    }

    public void Dispose() => PlayerInventory.Changed -= Refresh;

    // ================================================================ open / close

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        ShowAreas();
    }

    public void OpenArea(int index)
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        ShowMap(index);
    }

    public void Close() => v.gameObject.SetActive(false);

    /// <summary>Map → area select → closed.</summary>
    public void Back()
    {
        if (v.mapView.activeSelf) ShowAreas();
        else Close();
    }

    void Refresh()
    {
        if (!IsOpen) return;
        v.coins.text = RewardItem.Short(PlayerInventory.Current.coins);
    }

    // ================================================================ area select

    void ShowAreas()
    {
        v.areaView.SetActive(true);
        v.mapView.SetActive(false);
        v.coins.text = RewardItem.Short(PlayerInventory.Current.coins);
        foreach (Transform c in v.areaRow) UnityEngine.Object.Destroy(c.gameObject);
        var cfg = CampaignAreas.Instance;
        int count = Mathf.Max(10, cfg != null ? cfg.areas.Count : 0);
        int focus = 0;
        for (int i = 0; i < count; i++)
        {
            AreaCard(i, cfg?.Get(i));
            if (CampaignAreas.IsOpen(i)) focus = i;
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(v.areaRow);
        // start scrolled so the furthest open area is in view
        v.areaScroll.horizontalNormalizedPosition = count <= 1 ? 0f : Mathf.Clamp01((focus - 1f) / (count - 3f));
    }

    void AreaCard(int index, CampaignAreas.Area a)
    {
        bool built = CampaignAreas.LevelCount(index) > 0;
        bool open = CampaignAreas.IsOpen(index);
        int cleared = CampaignAreas.Cleared(index);
        var c = UnityEngine.Object.Instantiate(UiScreens.Instance.areaCard, v.areaRow, false);
        c.name = "Area" + (index + 1);

        // the art (or a placeholder: the area colour with a soft light)
        bool hasArt = a != null && a.cardArt != null;
        c.art.sprite = hasArt ? a.cardArt : null;
        c.artFit.enabled = hasArt;
        if (hasArt) c.artFit.aspectRatio = a.cardArt.rect.width / a.cardArt.rect.height;
        else UiKit.Stretch(c.art.rectTransform);
        var tint = a != null ? a.tint : new Color(0.2f, 0.45f, 0.5f);
        c.art.color = hasArt ? Color.white : tint;
        c.light.gameObject.SetActive(!hasArt);
        c.light.color = Color.Lerp(tint, Color.white, 0.55f);
        if (!open) c.art.color = Color.Lerp(c.art.color, new Color(0.22f, 0.24f, 0.26f), 0.75f) * 0.75f;

        var theme = UiTheme.Instance;
        c.badge.sprite = open ? (c.badgeOpen != null ? c.badgeOpen : theme.yellowSprite) : (c.badgeLocked != null ? c.badgeLocked : theme.greySprite);
        c.badgeText.text = "Area " + (index + 1);
        c.title.text = a != null ? a.name : "Area " + (index + 1);
        c.title.color = open ? Color.white : new Color(0.8f, 0.72f, 0.62f);   // a dimmed parchment tone
        c.range.text = $"Levels {index + 1}-1 – {index + 1}-10";
        c.openFrame.SetActive(open);
        c.progressRoot.SetActive(open);
        c.lockRoot.SetActive(!open);
        if (open)
        {
            c.progress.Value = cleared / (float)CampaignAreas.LevelsPerArea;
            var st = CampaignStars.Current;
            c.done.text = cleared >= CampaignAreas.LevelsPerArea ? "All 10 cleared" : $"{cleared} / 10 cleared";
            if (c.stars != null) c.stars.text = $"{st.AreaStars(index)} / {st.AreaMaxStars(index)}";
            c.button.onClick.AddListener(() => ShowMap(index));
        }
        else
        {
            string why = !built ? "Coming soon" : $"Clear Area {index} to unlock";
            c.why.text = why;
            c.button.onClick.AddListener(() => Say(why, (RectTransform)c.badge.transform));
        }
    }

    // ================================================================ area map

    void ShowMap(int index)
    {
        if (!CampaignAreas.IsOpen(index)) { ShowAreas(); return; }
        area = index;
        v.areaView.SetActive(false);
        v.mapView.SetActive(true);
        var cfg = CampaignAreas.Instance;
        var a = cfg?.Get(index);
        v.mapTitle.text = $"Area {index + 1}" + (a != null ? $" · {a.name}" : "");
        int total = CampaignAreas.LevelCount(index);
        if (v.mapProgress != null)   // the chapter's reward while its boss waits, else the next feature a stage opens
        {
            var next = TownFeatures.NextByStage();
            var reward = CampaignAreas.Cleared(index) < total ? GameCatalog.Instance.Hero(BlueprintLiveOps.ChapterHero(index)) : null;
            string text = reward != null ? (PlayerInventory.Current.OwnsHero(reward.name) ? $"Clear {index + 1}-{total}: +10 {reward.displayName} shards" : $"Clear {index + 1}-{total}: {reward.displayName} joins you")
                        : next != null ? $"Next unlock: {next.name} at {TownFeatures.StageName(TownFeatures.RequiredStage(next.id))}" : null;
            v.mapProgress.transform.parent.gameObject.SetActive(text != null);
            if (text != null) v.mapProgress.text = text;
        }
        ArrowState(v.prevArea, index > 0);
        ArrowState(v.nextArea, CampaignAreas.IsOpen(index + 1));
        ShowStars();

        bool hasArt = a != null && a.mapArt != null;
        v.mapArtClip.SetActive(hasArt);
        v.mapVignette.SetActive(!hasArt);
        if (hasArt)
        {
            v.mapArt.sprite = a.mapArt;
            var r = a.mapArt.rect;
            v.mapArtFit.aspectRatio = r.width / Mathf.Max(1f, r.height);
        }

        // drop every node and every hero on this map before rebuilding (Destroy waits until end of frame,
        // so a hero from the chapter you just left would still be standing while this one is built)
        for (int i = v.mapContent.childCount - 1; i >= 0; i--)
            UnityEngine.Object.DestroyImmediate(v.mapContent.GetChild(i).gameObject);
        nodes.Clear();
        int first = CampaignAreas.FirstLevel(index);
        // one global level for the whole campaign. Chapters behind it get no hero and no "you are here" node.
        int hero = HeroLevel();
        int stand = hero >= first && hero < first + total ? hero - first : -1;

        // the road first (its edge, then its sand), so the level discs sit on top
        for (int k = 0; k + 1 < total; k++) Road(Node(cfg, index, k), Node(cfg, index, k + 1), true);
        for (int k = 0; k + 1 < total; k++) Road(Node(cfg, index, k), Node(cfg, index, k + 1), false);
        for (int k = 0; k < total; k++) LevelNode(first, k, stand);
        MapMarkerView marker = null;
        if (stand >= 0) marker = Marker(Node(cfg, index, stand));
        // a level was just cleared for the first time: walk from it to the next one (same area only)
        int from = JustCleared - first;
        JustCleared = -1;
        if (marker != null && from >= 0 && from + 1 == stand && stand < total)
            marker.WalkFrom(Node(cfg, index, from), Node(cfg, index, stand), v.mapContent);

        // the side panel can still open on this chapter's last level; the gold ring is only the hero's node
        selected = stand >= 0 ? stand : Mathf.Clamp(total - 1, 0, total - 1);
        ShowLevel(stand >= 0);
    }

    /// <summary>
    /// The single level the hero stands on, as an index in the level database.
    /// The next unplayed level, or the last cleared level when nothing is left after it. -1 if there are no levels.
    /// </summary>
    static int HeroLevel()
    {
        var db = LevelDatabase.Instance;
        int count = db != null ? db.Count : 0;
        if (count <= 0) return -1;
        int next = PlayerProgress.HighestUnlocked;
        if (next >= 0 && next < count) return next;
        int cleared = PlayerProgress.HighestCleared;
        if (cleared >= 0 && cleared < count) return cleared;
        return count - 1;
    }

    static Vector2 Node(CampaignAreas cfg, int area, int k) => cfg != null ? cfg.Node(area, k) : CampaignAreas.DefaultNodes[k];

    static Sprite DotSprite => SummonArt.Circle;

    static readonly Color RoadEdge = new Color(0.45f, 0.3f, 0.16f, 0.55f), RoadSand = new Color(0.93f, 0.84f, 0.66f);

    /// <summary>A sandy road between two levels, built from overlapping discs (edge pass, then sand pass).</summary>
    void Road(Vector2 from, Vector2 to, bool edge)
    {
        var size = v.mapContent.rect.size;
        if (size.x < 10f) size = new Vector2(1300f, 940f);   // before the first layout pass
        float len = Vector2.Scale(to - from, size).magnitude;
        int n = Mathf.Max(1, Mathf.RoundToInt(len / 12f));
        float d = edge ? 42f : 32f;
        for (int i = 0; i <= n; i++)
        {
            var p = Vector2.Lerp(from, to, i / (float)n);
            var dot = UiKit.Make(edge ? "Edge" : "Road", v.mapContent);
            dot.anchorMin = dot.anchorMax = p;
            dot.sizeDelta = new Vector2(d, d);
            var img = dot.gameObject.AddComponent<Image>();
            img.sprite = DotSprite;
            img.color = edge ? RoadEdge : RoadSand;
            img.raycastTarget = false;
        }
    }

    void LevelNode(int first, int k, int next)
    {
        int index = first + k;
        bool done = index <= PlayerProgress.HighestCleared;
        bool cur = next >= 0 && k == next && !done;
        var n = UnityEngine.Object.Instantiate(UiScreens.Instance.levelNode, v.mapContent, false);
        n.name = "Level" + (k + 1);
        if (n.selection != null) n.selection.SetActive(false);   // the prefab ships with the ring on
        var rt = (RectTransform)n.transform;
        rt.anchorMin = rt.anchorMax = Node(CampaignAreas.Instance, area, k);
        rt.anchoredPosition = Vector2.zero;
        // cleared: orange; the next level: teal; locked: grey. White number, a dark rim, stars underneath
        n.disc.color = done ? new Color(0.55f, 0.3f, 0.08f) : cur ? new Color(0.06f, 0.4f, 0.44f) : new Color(0.36f, 0.33f, 0.3f);
        n.face.color = done ? new Color(0.96f, 0.62f, 0.2f) : cur ? new Color(0.2f, 0.74f, 0.78f) : new Color(0.62f, 0.58f, 0.54f);
        n.label.text = (k + 1).ToString();
        n.label.color = Color.white;
        if (n.check != null) n.check.SetActive(false);
        n.ShowStars(CampaignStars.Current.Stars(index), done);
        n.button.onClick.AddListener(() => { selected = k; ShowLevel(); });
        nodes.Add((k, n));
    }

    MapMarkerView Marker(Vector2 pos)
    {
        var m = UnityEngine.Object.Instantiate(UiScreens.Instance.mapMarker, v.mapContent, false);
        m.name = "Marker";
        var rt = (RectTransform)m.transform;
        rt.anchorMin = rt.anchorMax = pos;
        rt.anchoredPosition = Vector2.zero;
        // the hero the player picked in their profile, else their lineup's first hero, standing on the level
        var hero = PlayerAvatar.Current();
        if (hero == null)
        {
            var cat = GameCatalog.Instance;
            var first = PlayerLineup.Load().entries.FirstOrDefault();
            hero = first != null && cat != null ? cat.Hero(first.hero) : null;
        }
        m.Show(hero);
        return m;
    }

    // ================================================================ the level panel

    /// <param name="ring">Gold ring on the selected node. Off when this chapter is behind the hero,
    /// so a finished chapter's last level is not marked as where you are. A tap still turns it on.</param>
    void ShowLevel(bool ring = true)
    {
        foreach (var (k, n) in nodes)
            if (n.selection != null) n.selection.SetActive(ring && k == selected);

        var db = LevelDatabase.Instance;
        int index = CampaignAreas.FirstLevel(area) + selected;
        var level = db != null ? db.Get(index) : null;
        if (level == null) return;
        bool done = index <= PlayerProgress.HighestCleared, open = PlayerProgress.IsUnlocked(index);

        v.levelId.text = "Stage " + level.Id;
        v.levelName.text = string.IsNullOrEmpty(level.title) ? "Level " + level.Id : level.title;
        bool boss = selected == CampaignAreas.LevelCount(area) - 1;
        v.levelTag.text = boss ? "Boss" : done ? "Cleared" : open ? "Next" : "Locked";
        v.levelTag.color = boss ? new Color(0.75f, 0.2f, 0.14f) : done ? new Color(0.16f, 0.45f, 0.47f) : open ? new Color(0.75f, 0.2f, 0.14f) : ParchmentKitInkSoft;
        if (v.tagBg != null)
        {
            var sp = done ? v.tagCleared : open ? v.tagNext : v.tagLocked;
            v.tagBg.enabled = sp != null;
            if (sp != null) v.tagBg.sprite = sp;
        }

        foreach (Transform c in v.enemyGrid) UnityEngine.Object.Destroy(c.gameObject);
        var enemies = level.enemies.Where(u => u != null && u.hero != null).Take(FormationGrid.MaxUnits).ToList();
        v.enemyCount.text = $"power {enemies.Sum(PlayerPower.EnemyPower):N0}";
        foreach (var u in enemies)
        {
            var t = UnityEngine.Object.Instantiate(UiScreens.Instance.enemyTile, v.enemyGrid, false);
            t.name = u.hero.name;
            t.face.sprite = HeroMenuArt.Portrait(u.hero);
            t.heroName.text = u.hero.displayName;
        }

        int coins = Progression.FirstClearCoins(index);
        v.coinValue.text = RewardItem.Short((done ? Mathf.RoundToInt(coins * Progression.ReplayCoinFactor) : coins));
        v.coinNote.text = done ? "coins (50%)" : "coins";
        int chapterGems = !done ? Gems.ChapterFirstClearGems(index) : 0;
        if (v.gemValue != null)
        {
            bool showGem = chapterGems > 0;
            v.gemValue.transform.parent.gameObject.SetActive(showGem);
            if (showGem)
            {
                v.gemValue.text = RewardItem.Short(chapterGems);
                if (v.gemNote != null) v.gemNote.text = Gems.IsChapterBossLevel(index) ? "gems · boss" : "gems";
            }
        }
        v.xpValue.text = Progression.LevelXp(index).ToString();
        if (v.rewardLabel != null) v.rewardLabel.text = done ? "REPLAY REWARDS" : "FIRST CLEAR REWARDS";

        var stars = CampaignStars.Current;
        for (int g = 0; g < CampaignStars.StarsPerLevel; g++)
        {
            bool got = stars.Has(index, g);
            if (v.goalStars != null && g < v.goalStars.Length && v.goalStars[g] != null) v.goalStars[g].sprite = got ? v.starOn : v.starOff;
            if (v.goalTexts != null && g < v.goalTexts.Length && v.goalTexts[g] != null)
            {
                v.goalTexts[g].text = CampaignStars.GoalNames[g];
                v.goalTexts[g].color = got ? new Color(0.29f, 0.19f, 0.11f) : ParchmentKitInkSoft;
            }
        }

        v.fight.gameObject.SetActive(open);
        v.editLineup.gameObject.SetActive(open);
        v.lockedText.gameObject.SetActive(!open);
        v.fightLabel.text = done ? "Replay" : "Battle";
        if (!open) v.lockedText.text = $"Locked  ·  clear {db.Get(PlayerProgress.HighestUnlocked)?.Id ?? "the previous level"} first";
    }

    static readonly Color ParchmentKitInkSoft = new Color(0.48f, 0.38f, 0.28f);

    void Say(string msg, RectTransform at)
    {
        if (v.callout != null) v.callout.Say(msg, at);
        else toast(msg);
    }

    /// <summary>An area arrow: usable, or faded when there is no open area that way.</summary>
    static void ArrowState(Button b, bool on)
    {
        if (b == null) return;
        b.interactable = on;
        var g = b.GetComponent<CanvasGroup>();
        if (g == null) g = b.gameObject.AddComponent<CanvasGroup>();
        g.alpha = on ? 1f : 0.35f;
    }

    void StepArea(int dir)
    {
        int to = area + dir;
        if (to < 0 || !CampaignAreas.IsOpen(to)) return;
        ShowMap(to);
    }

    /// <summary>The area's star count (top right) and its chest bar (bottom left).</summary>
    void ShowStars()
    {
        var st = CampaignStars.Current;
        int have = st.AreaStars(area), max = st.AreaMaxStars(area);
        if (v.starTotal != null) v.starTotal.text = $"{have} / {max}";
        if (v.chestBar != null) v.chestBar.Value = max > 0 ? have / (float)max : 0f;
        bool opened = st.ChestOpened(area), ready = st.ChestReady(area);
        if (v.chestText != null) v.chestText.text = opened ? "Opened" : ready ? "Open!" : $"{have} / {max}";
        if (v.chestIcon != null && v.chestOpen != null) v.chestIcon.sprite = opened ? v.chestOpen : v.chestClosed;
        if (v.chestReady != null) v.chestReady.SetActive(ready);
    }

    void OpenChest()
    {
        var st = CampaignStars.Current;
        var at = (RectTransform)v.chest.transform;
        if (st.ChestOpened(area)) { Say("This area's chest is already open", at); return; }
        if (!st.ChestReady(area))
        {
            v.callout.Say($"Earn all {st.AreaMaxStars(area)} stars here to open it", at, new[] { RewardItem.Coins(CampaignStars.ChestCoins(area)) });
            return;
        }
        int coins = st.OpenChest(area);
        RewardsPopup.Show(v.transform, RewardItem.Coins(coins), "Area Chest");
        ShowStars();
    }

    void Fight(int index)
    {
        var at = (RectTransform)v.fight.transform;
        if (!PlayerInventory.Current.OwnedHeroes(GameCatalog.Instance).Any()) { Say("Summon some heroes at the Summon Shrine first", at); return; }
        var team = PlayerLineup.Load().entries;
        if (team.Count == 0) { Say("Set up your team in the Lineup first", at); return; }
        // heroes training at the Gurukul or on a pilgrimage sit this battle out
        if (team.All(e => HeroDuties.IsBusy(e.hero))) { Say("Your whole team is away (Gurukul or Tirtha Hall)", at); return; }
        PlayerProgress.SelectedLevel = index;
        ReopenArea = area;
        SceneTransition.Load(GameScenes.Battle);
    }

    void EditLineup()
    {
        ReopenArea = area;
        SceneTransition.Load(GameScenes.Lineup);
    }
}
