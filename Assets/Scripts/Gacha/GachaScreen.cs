using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// The full-screen summon screen (opened from the Town's Summon Shrine):
/// - top: a back button (to the Town), the Log button and the coin count;
/// - middle: the summon portal over the banner's background;
/// - bottom: the banner's name with an info button (odds of every hero and skill), SUMMON x1 / x10.
/// Summoning switches to the results view, which reveals the cards one at a time (tap to skip), then offers
/// DONE or SUMMON AGAIN. Every summon is recorded in the <see cref="SummonLog"/>.
/// Layout: the Summon, SummonInfo, SummonLog prefabs and their items (Assets/UI/Prefabs); this class fills them in.
/// </summary>
public class GachaScreen
{
    // where the portal sits on the background (fraction of the picture from its bottom-left) and its size
    // (fraction of the picture's height): just above the lotus altar of SummonBackGround_Art
    static readonly Vector2 PortalAnchor = new Vector2(0.5f, 0.535f);
    const float PortalHeight = 0.36f;

    readonly UiKit ui;
    readonly MonoBehaviour host;
    readonly GachaBanner banner;
    readonly SummonView v;
    readonly PortalFx portal;
    readonly SummonFestivalPage festival;
    SummonInfoView info;
    SummonLogView log;
    Coroutine reveal;
    bool skipReveal;
    int lastPulls = 10;
    float messageUntil;

    public bool IsOpen => v.gameObject.activeSelf;
    /// <summary>The Summon x1 button (the tutorial points at it) and a pull through it.</summary>
    public RectTransform PullOneButton => (RectTransform)v.pullOne.transform;
    public RectTransform PullTenButton => (RectTransform)v.pullTen.transform;
    public RectTransform AgainButton => (RectTransform)v.again.transform;
    public RectTransform BackButton => (RectTransform)v.back.transform;
    public RectTransform DoneButton => (RectTransform)v.done.transform;
    public bool ShowingResults => v.resultsView.activeSelf;
    public void PullOne() => Summon(1);
    public void PullTen() => Summon(10);
    public void ToMain() => ShowMain();
    /// <summary>A summon's cards have all landed.</summary>
    public event System.Action RevealDone;

    public GachaScreen(UiKit ui, RectTransform canvasRoot, MonoBehaviour host, GachaBanner banner, bool debug = false)
    {
        this.ui = ui;
        this.host = host;
        this.banner = banner;

        v = Object.Instantiate(UiScreens.Instance.summon, canvasRoot, false);
        v.name = "SummonScreen";
        UiKit.Stretch((RectTransform)v.transform);

        v.background.sprite = banner.background != null ? banner.background : SummonArt.Background;
        var fit = v.background.GetComponent<AspectRatioFitter>();
        fit.aspectRatio = v.background.sprite.rect.width / Mathf.Max(1f, v.background.sprite.rect.height);

        // the portal hangs over the altar: placed on the background, so it stays on the altar when the picture is cropped
        portal = PortalFx.Create(banner.portal, (RectTransform)v.background.transform);
        portal.heightOfParent = PortalHeight;
        var prt = (RectTransform)portal.transform;
        prt.anchorMin = prt.anchorMax = PortalAnchor;
        prt.anchoredPosition = Vector2.zero;

        v.back.onClick.AddListener(Close);
        v.log.onClick.AddListener(OpenLog);
        v.info.onClick.AddListener(OpenInfo);
        v.bannerTitle.text = banner.displayName;
        v.pullOne.onClick.AddListener(() => Summon(1));
        v.pullTen.onClick.AddListener(() => Summon(10));
        if (v.pullHundred != null) v.pullHundred.onClick.AddListener(() => Summon(100));
        SetPullLabels();

        v.skip.onClick.AddListener(() => skipReveal = true);
        v.done.onClick.AddListener(ShowMain);
        v.again.onClick.AddListener(() => Summon(lastPulls));
        v.resultsView.SetActive(false);
        festival = new SummonFestivalPage(v.festival, Summon, ShowMain, () => Summon(lastPulls));

        PlayerInventory.Changed += Refresh;
        v.gameObject.SetActive(false);
    }

    // ================================================================ open / close

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        SetPullLabels();     // the price follows the Summon Shrine's level
        if (v.shrineLevel != null) v.shrineLevel.text = $"Shrine {PlayerBuildings.Current.Level(Buildings.SummonShrine)}";
        ShowMain();
        Refresh();
        festival.Open();
    }

    public void Close()
    {
        StopReveal();
        festival.Close();
        if (info != null) info.gameObject.SetActive(false);
        if (log != null) log.gameObject.SetActive(false);
        v.gameObject.SetActive(false);
    }

    public void Tick()
    {
        if (v.message.text.Length > 0 && Time.unscaledTime > messageUntil) v.message.text = "";
        if (IsOpen && reveal == null && !ShowingResults) festival.Tick();
    }

    public void Dispose() => PlayerInventory.Changed -= Refresh;

    void ShowMain()
    {
        StopReveal();
        portal.Close();
        v.resultsView.SetActive(false);
        v.mainView.SetActive(true);
        festival.Fill();
        Refresh();
    }

    void StopReveal()
    {
        if (reveal != null) { host.StopCoroutine(reveal); reveal = null; }
    }

    void Say(string msg)
    {
        v.message.text = msg;
        messageUntil = Time.unscaledTime + 3f;
    }

    void Refresh()
    {
        if (v == null) return;
        int t = PlayerInventory.Current.coins;
        v.coins.text = RewardItem.Short(t);
        if (v.resultsCoins != null) v.resultsCoins.text = RewardItem.Short(t);
        int ten = banner.Cost(10), one = banner.Cost(1);
        v.hint.text = t < one ? $"Not enough coins  ·  a summon costs {RewardItem.Short(one)}"
                    : t >= ten && ten > 0 ? $"You have {RewardItem.Short(t)} coins  ·  enough for {t / ten} x10 summon{(t / ten == 1 ? "" : "s")}"
                    : $"You have {RewardItem.Short(t)} coins  ·  enough for {(one > 0 ? t / one : t)} x1 summon{(one > 0 && t / one == 1 ? "" : "s")}";
        bool busy = reveal != null;
        v.done.interactable = v.again.interactable = !busy;
        festival?.SetButtons(!busy);
        v.againLabel.text = $"Summon x{lastPulls}\n<size=58%>{RewardItem.Short(banner.Cost(lastPulls))} coins</size>";
    }

    void SetPullLabels()
    {
        v.pullOneLabel.text = $"Summon x1\n<size=58%>{RewardItem.Short(banner.Cost(1))} coins</size>";
        v.pullTenLabel.text = $"Summon x10\n<size=58%>{RewardItem.Short(banner.Cost(10))} coins</size>";
        if (v.pullHundredLabel != null) v.pullHundredLabel.text = $"Summon x100\n<size=58%>{RewardItem.Short(banner.Cost(100))} coins</size>";
    }

    // ================================================================ summoning

    void Summon(int pulls)
    {
        if (reveal != null) return;
        Tracking.Event("summon", ("count", pulls));
        var inv = PlayerInventory.Current;
        int cost = banner.Cost(pulls);
        if (inv.coins < cost)
        {
            if (!Gems.EnsureCoins(cost, (RectTransform)v.transform, () => Summon(pulls)))
            {
                Say($"Not enough coins: x{pulls} needs {RewardItem.Short(cost)}, you have {RewardItem.Short(inv.coins)}.");
                if (v.resultsView.activeSelf) ShowMain();
            }
            return;
        }
        // the server's answer comes while the portal opens: the game never waits on it
        var summon = festival.Showing ? festival.SummonAsync(pulls, cost) : banner.SummonAsync(pulls, inv, GameCatalog.Instance);
        lastPulls = pulls;
        portal.Burst();
        reveal = host.StartCoroutine(Reveal(summon, pulls, cost));
    }

    IEnumerator Reveal(System.Threading.Tasks.Task<List<GachaReward>> summon, int pulls, int cost)
    {
        bool atFestival = festival.Showing;   // a refusal may take the festival away meanwhile
        // the portal opens over the altar and flares; then the results fly out of it
        v.mainView.SetActive(false);
        v.resultsSummary.text = "";
        foreach (Transform child in v.grid) Object.Destroy(child.gameObject);
        foreach (Transform child in festival.Also) Object.Destroy(child.gameObject);
        bool wasOpen = portal.IsOpen;
        portal.Open();
        portal.Burst();
        yield return new WaitForSecondsRealtime(wasOpen ? 0.35f : 0.75f);
        while (!summon.IsCompleted) yield return null;
        var results = summon.IsFaulted ? null : summon.Result;
        if (results == null)
        {
            if (summon.IsFaulted) Debug.LogException(summon.Exception);
            reveal = null;
            ShowMain();
            Say(atFestival && festival.Error != null ? festival.Error : "The summon didn't go through. Try again.");
            yield break;
        }
        SummonLog.Current.Add(banner, pulls, cost, results);
        Refresh();

        // the festival's hero gets a page of its own, the rest of the summon beside it
        var star = atFestival ? results.Find(r => r.kind == GachaRewardKind.Hero && r.hero != null && r.hero.name == festival.HeroId) : null;
        festival.ShowWin(star, pulls, cost);
        var grid = star != null ? festival.Also : v.grid;
        if (star != null)
        {
            results = results.Where(r => r != star).ToList();
            BattleSfx.Play(BattleFxLibrary.Instance != null ? BattleFxLibrary.Instance.victorySound : null, 0.6f);
        }

        v.resultsView.SetActive(true);
        v.resultsTitle.text = $"Summon x{pulls}";
        // x100: the same rewards are added up into one card each, smaller cards in rows of nine that scroll
        bool big = pulls > 10 && grid == v.grid;
        // the tutorial's two Summon x10 give ten of the same shards: one card "x10" instead of ten "x1" (user)
        bool tutorialTen = !Onboarding.IsDone && pulls == 10 && (Onboarding.Step == Onboarding.SummonTenHero || Onboarding.Step == Onboarding.SummonTenSkill);
        if (big || tutorialTen) results = Merge(results);
        var gl = v.grid.GetComponent<GridLayoutGroup>();
        if (gl != null) gl.constraintCount = big ? 9 : 5;
        v.grid.localScale = Vector3.one * (big ? 0.6f : 1f);
        v.grid.anchoredPosition = Vector2.zero;   // each reveal starts at the top row
        skipReveal = false;
        var lib = BattleFxLibrary.Instance;

        // each card sits in a grid slot; it starts in the portal and flies to its slot
        var cards = new List<GachaCards.Card>();
        foreach (var r in results)
        {
            var bgColor = r.kind == GachaRewardKind.Hero && !r.duplicate ? GachaCards.HeroCardBg
                        : r.kind == GachaRewardKind.Skill && !r.duplicate ? GachaCards.SkillCardBg
                        : GachaCards.CardBg;
            var slot = UiKit.Make("Slot", grid);
            var c = GachaCards.Make(ui, slot, bgColor);
            c.root.GetComponent<RewardCardView>()?.SetKind(r.kind == GachaRewardKind.Hero && !r.duplicate ? RewardCardView.Kind.Hero
                : r.kind == GachaRewardKind.Skill && !r.duplicate ? RewardCardView.Kind.Skill : RewardCardView.Kind.Shards);
            UiKit.Stretch(c.root);
            Fill(c, r);
            c.root.localScale = Vector3.zero;
            cards.Add(c);
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(grid);
        var from = portal.transform.position;

        for (int i = 0; i < cards.Count; i++)
        {
            var r = results[i];
            if (skipReveal) break;
            BattleSfx.Play(lib != null ? (r.IsWhole && !r.duplicate ? lib.victorySound : lib.uiClick) : null, r.IsWhole ? 0.6f : 0.8f);
            if (r.IsWhole && !r.duplicate) portal.Burst();
            host.StartCoroutine(Fly(cards[i].root, from, r.IsWhole ? 1.18f : 1.06f));
            if (r.IsWhole && !r.duplicate) host.StartCoroutine(Shine(cards[i].bg, 0.3f));
            yield return new WaitForSecondsRealtime(results.Count > 1 ? 0.16f : 0.35f);
        }
        if (skipReveal)
            foreach (var c in cards)
                if (c.root != null) { c.root.localPosition = Vector3.zero; c.root.localScale = Vector3.one; }

        v.resultsSummary.text = Summary(results);
        reveal = null;
        Refresh();
        RevealDone?.Invoke();
    }

    /// <summary>One reward per hero / skill and kind, its shards added up; new heroes and skills stay single.</summary>
    static List<GachaReward> Merge(List<GachaReward> results)
    {
        var merged = new List<GachaReward>();
        foreach (var r in results)
        {
            var same = r.isNew ? null : merged.Find(m => !m.isNew && m.kind == r.kind && m.duplicate == r.duplicate && m.hero == r.hero && m.skill == r.skill
                                                         && m.wireHeroId == r.wireHeroId && m.wireSkillId == r.wireSkillId);
            if (same != null) { same.amount += r.amount; continue; }
            merged.Add(new GachaReward { kind = r.kind, hero = r.hero, skill = r.skill, wireHeroId = r.wireHeroId, wireSkillId = r.wireSkillId,
                                         amount = r.amount, isNew = r.isNew, duplicate = r.duplicate });
        }
        // the best first: new heroes and skills, then the biggest piles
        return merged.OrderByDescending(m => m.isNew).ThenByDescending(m => m.amount).ToList();
    }

    static string Summary(List<GachaReward> results)
    {
        var parts = new List<string>();
        int heroes = results.Count(r => r.kind == GachaRewardKind.Hero && r.isNew);
        int skills = results.Count(r => r.kind == GachaRewardKind.Skill && r.isNew);
        if (heroes > 0) parts.Add($"{heroes} new hero{(heroes == 1 ? "" : "es")}");
        if (skills > 0) parts.Add($"{skills} new skill{(skills == 1 ? "" : "s")}");
        if (results.Any(r => !(r.IsWhole && r.isNew))) parts.Add("shards added to your Backpack");
        // anything that can now be combined
        var inv = PlayerInventory.Current;
        var ready = results.Where(r => (r.hero != null && inv.CanCombineHero(r.hero.name)) || (r.skill != null && inv.CanCombineSkill(r.skill.name)))
                           .Select(r => r.Name).Distinct().ToList();
        // names only while they fit on the line (a Summon x100 can make ten ready at once)
        if (ready.Count > 0) parts.Add(ready.Count <= 2 ? $"{string.Join(" and ", ready)} can be combined!" : $"{ready.Count} can be combined in your Backpack!");
        return string.Join("  ·  ", parts);
    }

    void Fill(GachaCards.Card c, GachaReward r)
    {
        const string shardCol = "#d4f4ff";
        switch (r.kind)
        {
            case GachaRewardKind.Hero:
                GachaCards.ShowHero(c, r.hero, r.duplicate, r.wireHeroId);
                if (c.tag != null) c.tag.text = r.duplicate ? $"<color={shardCol}>+{r.amount} shards</color>" : "HERO";
                break;
            case GachaRewardKind.Skill:
                GachaCards.ShowSkill(c, r.skill, r.duplicate, r.wireSkillId);
                if (c.tag != null) c.tag.text = r.duplicate ? $"<color={shardCol}>+{r.amount} shards</color>" : "SKILL";
                break;
            case GachaRewardKind.HeroShards:
                GachaCards.ShowHero(c, r.hero, true, r.wireHeroId);
                if (c.tag != null) c.tag.text = $"<color={shardCol}>x{r.amount}</color>";
                break;
            default:
                GachaCards.ShowSkill(c, r.skill, true, r.wireSkillId);
                if (c.tag != null) c.tag.text = $"<color={shardCol}>x{r.amount}</color>";
                break;
        }
        if (c.badge != null)
            c.badge.text = r.isNew ? "NEW" : r.duplicate ? $"<color={shardCol}>DUPE</color>" : "";
        var inv = PlayerInventory.Current;
        if (r.kind == GachaRewardKind.HeroShards || r.kind == GachaRewardKind.SkillShards || r.duplicate)
        {
            int have = ShardTotal(inv, r);
            string col = have >= PlayerInventory.ShardsPerUnit ? "#8dff9a" : shardCol;
            if (c.name != null)
                c.name.text += $"\n<size=80%><color={col}>{have}/{PlayerInventory.ShardsPerUnit} shards</color></size>";
        }
    }

    static int ShardTotal(PlayerInventory inv, GachaReward r)
    {
        if (r.hero != null) return inv.HeroShards(r.hero.name);
        if (r.skill != null) return inv.SkillShards(r.skill.name);
        if (!string.IsNullOrEmpty(r.wireHeroId)) return inv.HeroShards(r.wireHeroId);
        if (!string.IsNullOrEmpty(r.wireSkillId)) return inv.SkillShards(r.wireSkillId);
        return 0;
    }

    // a card flies out of the portal (world position `from`) to its slot, growing as it goes, with a little overshoot
    IEnumerator Fly(RectTransform rt, Vector3 from, float overshoot)
    {
        const float dur = 0.38f;
        var slot = (RectTransform)rt.parent;
        Vector3 start = slot.InverseTransformPoint(from);
        start.z = 0f;
        for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
        {
            if (rt == null) yield break;
            if (skipReveal) break;
            float k = t / dur;
            float move = 1f - Mathf.Pow(1f - k, 3f);                  // ease out
            rt.localPosition = Vector3.Lerp(start, Vector3.zero, move);
            float s = k < 0.75f ? Mathf.Lerp(0.12f, overshoot, k / 0.75f) : Mathf.Lerp(overshoot, 1f, (k - 0.75f) / 0.25f);
            rt.localScale = Vector3.one * s;
            yield return null;
        }
        if (rt != null) { rt.localPosition = Vector3.zero; rt.localScale = Vector3.one; }
    }

    // a whole hero / skill card shimmers for a moment
    static IEnumerator Shine(Image bg, float delay = 0f)
    {
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
        if (bg == null) yield break;
        var baseColor = bg.color;
        for (float t = 0f; t < 1.2f; t += Time.unscaledDeltaTime)
        {
            if (bg == null) yield break;
            float k = Mathf.Sin(t / 1.2f * Mathf.PI * 3f) * 0.5f + 0.5f;
            bg.color = Color.Lerp(baseColor, GachaCards.HeroGlow, k * (1f - t / 1.2f));
            yield return null;
        }
        if (bg != null) bg.color = baseColor;
    }

    // ================================================================ info: drop rates of every hero and skill

    void OpenInfo()
    {
        if (info == null) BuildInfo();
        info.gameObject.SetActive(true);
        info.transform.SetAsLastSibling();
        ShowInfoTab(true);
    }

    void BuildInfo()
    {
        info = Object.Instantiate(UiScreens.Instance.summonInfo, v.transform, false);
        info.name = "SummonInfo";
        UiKit.Stretch((RectTransform)info.transform);
        info.close.onClick.AddListener(() => info.gameObject.SetActive(false));
        info.title.text = $"{banner.displayName} · Drop rates";
        info.note.text = $"Every item in a group is equally likely  ·  {PlayerInventory.ShardsPerUnit} shards combine into one";

        string[] labels = { "Whole hero", "Whole equip skill", $"Hero shards x{banner.shardsMin}-{banner.shardsMax}", $"Skill shards x{banner.shardsMin}-{banner.shardsMax}" };
        GachaRewardKind[] kinds = { GachaRewardKind.Hero, GachaRewardKind.Skill, GachaRewardKind.HeroShards, GachaRewardKind.SkillShards };
        for (int i = 0; i < kinds.Length && i < info.categoryLabels.Length; i++)
        {
            info.categoryLabels[i].text = labels[i];
            info.categoryValues[i].text = Pct(banner.Percent(kinds[i]));
        }

        var cat = GameCatalog.Instance;
        info.heroTabLabel.text = $"Heroes ({cat.heroes.Count(h => h != null)})";
        info.skillTabLabel.text = $"Equip skills ({cat.equipSkills.Count(s => s != null)})";
        info.heroTab.onClick.AddListener(() => ShowInfoTab(true));
        info.skillTab.onClick.AddListener(() => ShowInfoTab(false));
    }

    void ShowInfoTab(bool heroes)
    {
        var t = UiTheme.Instance;
        info.heroTab.image.sprite = heroes ? info.tabOn : info.tabOff;
        info.skillTab.image.sprite = heroes ? info.tabOff : info.tabOn;
        foreach (Transform child in info.list) Object.Destroy(child.gameObject);
        var cat = GameCatalog.Instance;
        if (heroes)
        {
            var list = cat.heroes.Where(h => h != null).ToList();
            float whole = banner.Percent(GachaRewardKind.Hero) / Mathf.Max(1, list.Count);
            float shards = banner.Percent(GachaRewardKind.HeroShards) / Mathf.Max(1, list.Count);
            foreach (var h in list)
                InfoRow(HeroMenuArt.Portrait(h), h.displayName, "Hero", new Color(0.72f, 0.42f, 0.08f), whole, shards);
        }
        else
        {
            var list = cat.equipSkills.Where(s => s != null).OrderBy(s => s.type).ThenBy(s => s.DisplayName).ToList();
            float whole = banner.Percent(GachaRewardKind.Skill) / Mathf.Max(1, list.Count);
            float shards = banner.Percent(GachaRewardKind.SkillShards) / Mathf.Max(1, list.Count);
            foreach (var s in list)
                InfoRow(s.icon != null ? s.icon : t.starIcon, s.DisplayName, $"{s.type} skill", FightTestController.TypeColor(s.type), whole, shards);
        }
        info.scroll.verticalNormalizedPosition = 1f;
    }

    void InfoRow(Sprite pic, string name, string sub, Color accent, float whole, float shards)
    {
        var row = Object.Instantiate(UiScreens.Instance.infoRow, info.list, false);
        row.picture.sprite = pic;
        row.itemName.text = name;
        row.sub.text = sub;
        row.sub.color = Color.Lerp(accent, Ink, 0.35f);   // readable on the parchment
        row.rates.text = $"<color=#2A6F74>{Pct(whole)}</color> whole\n{Pct(shards)} shards";
    }

    static readonly Color Ink = new Color(0.23f, 0.16f, 0.12f);

    static string Pct(float p) => (p >= 10f ? p.ToString("0") : p >= 1f ? p.ToString("0.#") : p >= 0.1f ? p.ToString("0.##") : p.ToString("0.###")) + "%";

    // ================================================================ log: every summon made

    void OpenLog()
    {
        if (log == null)
        {
            log = Object.Instantiate(UiScreens.Instance.summonLog, v.transform, false);
            log.name = "SummonLog";
            UiKit.Stretch((RectTransform)log.transform);
            log.close.onClick.AddListener(() => log.gameObject.SetActive(false));
        }
        log.gameObject.SetActive(true);
        log.transform.SetAsLastSibling();
        FillLog();
    }

    void FillLog()
    {
        foreach (Transform child in log.list) Object.Destroy(child.gameObject);
        var entries = SummonLog.Current.entries;
        var cat = GameCatalog.Instance;

        int pulls = entries.Sum(e => e.pulls), spent = entries.Sum(e => e.cost);
        int heroes = entries.Sum(e => e.items.Count(i => i.kind == GachaRewardKind.Hero));
        int skills = entries.Sum(e => e.items.Count(i => i.kind == GachaRewardKind.Skill));
        log.totals.text = $"{pulls} pull{(pulls == 1 ? "" : "s")}  ·  {RewardItem.Short(spent)} coins spent  ·  " +
                          $"{heroes} hero{(heroes == 1 ? "" : "es")}  ·  {skills} skill{(skills == 1 ? "" : "s")}";
        log.empty.SetActive(entries.Count == 0);

        for (int i = entries.Count - 1; i >= 0; i--)
        {
            var e = entries[i];
            var row = Object.Instantiate(UiScreens.Instance.logEntry, log.list, false);
            row.kind.text = $"Summon x{e.pulls}";
            row.when.text = When(e.When);
            row.cost.text = $"{RewardItem.Short(e.cost)} coins";
            row.items.text = string.Join("   ", e.items.Select(it => LogItem(it, cat)));
        }
        log.scroll.verticalNormalizedPosition = 1f;
    }

    static string LogItem(SummonLogItem it, GameCatalog cat)
    {
        string name = it.kind == GachaRewardKind.Hero || it.kind == GachaRewardKind.HeroShards
            ? cat.Hero(it.id)?.displayName ?? it.id
            : cat.Skill(it.id)?.DisplayName ?? it.id;
        switch (it.kind)
        {
            case GachaRewardKind.Hero:
                return it.duplicate ? $"<color=#A8600F>{name}</color> <color=#2A6F74>(dupe: +{it.amount} shards)</color>"
                                    : $"<color=#A8600F><b>{name} (new hero)</b></color>";
            case GachaRewardKind.Skill:
                return it.duplicate ? $"<color=#2F64A8>{name}</color> <color=#2A6F74>(dupe: +{it.amount} shards)</color>"
                                    : $"<color=#2F64A8><b>{name} (new skill)</b></color>";
            case GachaRewardKind.HeroShards:
                return $"<color=#6B5240>{name} shard x{it.amount}</color>";
            default:
                return $"<color=#3F5F7A>{name} shard x{it.amount}</color>";
        }
    }

    static string When(DateTime t)
    {
        var today = DateTime.Now.Date;
        string day = t.Date == today ? "Today" : t.Date == today.AddDays(-1) ? "Yesterday" : t.ToString("d MMM yyyy");
        return $"{day}, {t:HH:mm}";
    }

    // ================================================================ small widgets (still used by code-built screens)

    internal static RectTransform RoundButton(RectTransform parent, string name, Color color, float size, UnityEngine.Events.UnityAction onClick)
    {
        var rt = UiKit.Make(name, parent);
        rt.sizeDelta = new Vector2(size, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = SummonArt.Circle;
        img.color = color;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(onClick);
        rt.gameObject.AddComponent<UiButtonFx>();
        return rt;
    }

    internal static void AddRing(RectTransform parent, Color color)
    {
        var r = UiKit.Make("Ring", parent);
        UiKit.Stretch(r);
        var img = r.gameObject.AddComponent<Image>();
        img.sprite = SummonArt.Ring;
        img.color = color;
        img.raycastTarget = false;
    }
}
