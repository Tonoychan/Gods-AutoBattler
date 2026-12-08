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
/// - top: a back button (to the Town), the Log button and the Gacha Token count;
/// - middle: the summon portal over the banner's background;
/// - bottom: the banner's name with an info button (odds of every hero and skill), SUMMON x1 / x10.
/// Summoning switches to the results view, which reveals the cards one at a time (tap to skip), then offers
/// DONE or SUMMON AGAIN. Every summon is recorded in the <see cref="SummonLog"/>.
/// </summary>
public class GachaScreen
{
    const float CardW = 260, CardH = 336, CardGap = 22;
    // where the portal sits on the background (fraction of the picture from its bottom-left) and its size
    // (fraction of the picture's height): just above the lotus altar of SummonBackGround_Art
    static readonly Vector2 PortalAnchor = new Vector2(0.5f, 0.535f);
    const float PortalHeight = 0.36f;
    static readonly Color TitleGold = new Color(1f, 0.91f, 0.66f);
    static readonly Color Lilac = new Color(0.8f, 0.72f, 0.94f);
    static readonly Color SkillCyan = new Color(0.5f, 0.83f, 1f);
    static readonly Color DarkPanel = new Color(0.06f, 0.03f, 0.14f, 0.6f);

    readonly UiKit ui;
    readonly MonoBehaviour host;
    readonly GachaBanner banner;
    readonly bool debug;
    readonly RectTransform root, mainView, resultsView, grid;
    readonly PortalFx portal;
    readonly TMP_Text tokensLabel, hint, message, resultsTitle, resultsSummary, againLabel;
    readonly Button pullOne, pullTen, doneBtn, againBtn;
    GameObject infoOverlay, logOverlay;
    RectTransform infoList, logList;
    Button heroTab, skillTab;
    TMP_Text logTotals;
    Coroutine reveal;
    bool skipReveal;
    int lastPulls = 10;
    float messageUntil;

    public bool IsOpen => root.gameObject.activeSelf;

    public GachaScreen(UiKit ui, RectTransform canvasRoot, MonoBehaviour host, GachaBanner banner, bool debug = false)
    {
        this.ui = ui;
        this.host = host;
        this.banner = banner;
        this.debug = debug;

        // the whole screen blocks the Town behind it
        root = UiKit.Make("SummonScreen", canvasRoot);
        UiKit.Stretch(root);
        UiKit.Img(root, null, new Color(0.05f, 0.02f, 0.12f, 1f));
        root.gameObject.AddComponent<RectMask2D>();
        var bgRt = UiKit.Make("Background", root);
        var bg = bgRt.gameObject.AddComponent<Image>();
        bg.sprite = banner.background != null ? banner.background : SummonArt.Background;
        bg.raycastTarget = false;
        var fit = bgRt.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = bg.sprite.rect.width / Mathf.Max(1f, bg.sprite.rect.height);

        // the portal hangs over the altar: placed on the background, so it stays on the altar when the picture is cropped
        portal = PortalFx.Create(banner.portal, bgRt);
        portal.heightOfParent = PortalHeight;
        var prt = (RectTransform)portal.transform;
        prt.anchorMin = prt.anchorMax = PortalAnchor;
        prt.anchoredPosition = Vector2.zero;

        // ---------------------------------------------------------------- main view
        mainView = UiKit.Make("Main", root);
        UiKit.Stretch(mainView);

        BackButton(mainView);
        var tokens = Pill(mainView, "Tokens", new Vector2(-36f, -27f), debug ? 400f : 340f);
        var icon = UiKit.Make("Icon", tokens);
        icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
        icon.pivot = new Vector2(0f, 0.5f);
        icon.anchoredPosition = new Vector2(10f, 0f);
        icon.sizeDelta = new Vector2(54f, 54f);
        var iconImg = icon.gameObject.AddComponent<Image>();
        iconImg.sprite = GachaCards.TokenSprite;
        iconImg.raycastTarget = false;
        tokensLabel = ui.Text(tokens, "0", 34, Color.white, TextAlignmentOptions.Left, true);
        UiKit.Stretch(tokensLabel.rectTransform, 76, 4, 0, 8);
        var tokenName = ui.Text(tokens, PlayerInventory.TokenName + "s", 20, Lilac, TextAlignmentOptions.Right);
        UiKit.Stretch(tokenName.rectTransform, 0, 4, debug ? 84 : 26, 6);
        if (debug)
        {
            // debug only: tokens can't be earned yet
            var plus = RoundButton(tokens, "AddTokens", new Color(0.22f, 0.76f, 0.42f), 50f, () => PlayerInventory.Current.AddTokens(100));
            plus.anchorMin = plus.anchorMax = new Vector2(1f, 0.5f);
            plus.anchoredPosition = new Vector2(-38f, 0f);
            var p = ui.Text(plus, "+", 40, Color.white, TextAlignmentOptions.Center, true);
            UiKit.Stretch(p.rectTransform, 0, 0, 0, 4);
        }
        var log = Pill(mainView, "LogButton", new Vector2(-36f - (debug ? 400f : 340f) - 18f, -27f), 150f);
        AddClick(log, OpenLog);
        var logText = ui.Text(log, "LOG", 26, UiKit.Gold, TextAlignmentOptions.Center, true);
        UiKit.Stretch(logText.rectTransform, 0, 4, 0, 6);

        // a dark fade behind the bottom controls, so they read over the altar
        var shade = UiKit.Make("Shade", mainView);
        shade.anchorMin = new Vector2(0f, 0f);
        shade.anchorMax = new Vector2(1f, 0f);
        shade.pivot = new Vector2(0.5f, 0f);
        shade.sizeDelta = new Vector2(0f, 400f);
        var shadeImg = shade.gameObject.AddComponent<Image>();
        shadeImg.sprite = SummonArt.FadeUp;
        shadeImg.color = new Color(0.04f, 0.02f, 0.1f, 0.9f);
        shadeImg.raycastTarget = false;

        // bottom: title + info, the summon buttons, the token hint
        var bottom = UiKit.Make("Bottom", mainView);
        bottom.anchorMin = new Vector2(0f, 0f);
        bottom.anchorMax = new Vector2(1f, 0f);
        bottom.pivot = new Vector2(0.5f, 0f);
        bottom.anchoredPosition = new Vector2(0f, 34f);
        bottom.sizeDelta = new Vector2(0f, 300f);
        var col = UiKit.Column(bottom, 14);
        UiKit.Stretch(col);
        var cv = col.GetComponent<VerticalLayoutGroup>();
        cv.childAlignment = TextAnchor.LowerCenter;
        cv.childForceExpandWidth = false;     // each row is as wide as its content, centred

        message = ui.Text(col, "", 24, new Color(1f, 0.75f, 0.5f), TextAlignmentOptions.Center);
        UiKit.Height(message.rectTransform, 30);

        var titleRow = UiKit.Row(col, 72, 16);
        var trImg = titleRow.gameObject.AddComponent<Image>();      // a dark pill so the title reads over the altar
        trImg.sprite = SummonArt.Pill;
        trImg.type = Image.Type.Sliced;
        trImg.raycastTarget = false;
        var trh = titleRow.GetComponent<HorizontalLayoutGroup>();
        trh.padding = new RectOffset(40, 10, 6, 6);
        trh.childForceExpandHeight = false;
        var title = ui.Text(titleRow, banner.displayName.ToUpper(), 46, TitleGold, TextAlignmentOptions.Center, true);
        title.outlineWidth = 0.15f;
        title.outlineColor = new Color(0.1f, 0.04f, 0.2f);
        var info = RoundButton(titleRow, "Info", new Color(0.1f, 0.05f, 0.22f, 0.9f), 54f, OpenInfo);
        UiKit.Width(info.gameObject, 54f);
        UiKit.Height(info, 54f);
        AddRing(info, UiKit.Gold);
        var iText = ui.Text(info, "i", 34, UiKit.Gold, TextAlignmentOptions.Center, true);
        UiKit.Stretch(iText.rectTransform, 0, 0, 0, 4);

        var buttons = UiKit.Row(col, 117, 34);
        pullOne = ui.Btn(buttons, "", ui.Violet, () => Summon(1), 117, 36);
        UiKit.Width(pullOne.gameObject, 380);
        pullTen = ui.Btn(buttons, "", ui.Orange, () => Summon(10), 117, 38);
        UiKit.Width(pullTen.gameObject, 440);
        SetPullLabel(pullOne, 1);
        SetPullLabel(pullTen, 10);

        hint = ui.Text(col, "", 22, new Color(0.9f, 0.86f, 1f), TextAlignmentOptions.Center);
        UiKit.Height(hint.rectTransform, 30);

        // ---------------------------------------------------------------- results view
        resultsView = UiKit.Make("Results", root);
        UiKit.Stretch(resultsView);
        var dim = UiKit.Img(resultsView, null, new Color(0.05f, 0.02f, 0.13f, 0.55f));
        var skip = resultsView.gameObject.AddComponent<Button>();
        skip.transition = Selectable.Transition.None;
        skip.targetGraphic = dim;
        skip.onClick.AddListener(() => skipReveal = true);

        resultsTitle = ui.Text(resultsView, "", 50, TitleGold, TextAlignmentOptions.Center, true);
        var rt = resultsTitle.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -28f);
        rt.sizeDelta = new Vector2(1400f, 64f);

        grid = UiKit.Make("Grid", resultsView);
        grid.anchorMin = grid.anchorMax = new Vector2(0.5f, 0.5f);
        grid.anchoredPosition = new Vector2(0f, 30f);
        grid.sizeDelta = new Vector2(CardW * 5 + CardGap * 4, CardH * 2 + CardGap);
        var g = grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(CardW, CardH);
        g.spacing = new Vector2(CardGap, CardGap);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 5;
        g.childAlignment = TextAnchor.MiddleCenter;

        resultsSummary = ui.Text(resultsView, "", 24, new Color(0.55f, 1f, 0.6f), TextAlignmentOptions.Center);
        var srt = resultsSummary.rectTransform;
        srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0f);
        srt.pivot = new Vector2(0.5f, 0f);
        srt.anchoredPosition = new Vector2(0f, 150f);
        srt.sizeDelta = new Vector2(1600f, 32f);

        var resultButtons = UiKit.Row(resultsView, 96, 30);
        var rb = resultButtons;
        rb.anchorMin = rb.anchorMax = new Vector2(0.5f, 0f);
        rb.pivot = new Vector2(0.5f, 0f);
        rb.anchoredPosition = new Vector2(0f, 36f);
        rb.sizeDelta = new Vector2(1000f, 96f);
        doneBtn = ui.Btn(resultButtons, "DONE", ui.Violet, ShowMain, 96, 34);
        UiKit.Width(doneBtn.gameObject, 330);
        againBtn = ui.Btn(resultButtons, "", ui.Orange, () => Summon(lastPulls), 96, 32);
        UiKit.Width(againBtn.gameObject, 450);
        againLabel = againBtn.GetComponentInChildren<TMP_Text>();
        resultsView.gameObject.SetActive(false);

        PlayerInventory.Changed += Refresh;
        root.gameObject.SetActive(false);
    }

    // ================================================================ open / close

    public void Open()
    {
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        ShowMain();
        Refresh();
    }

    public void Close()
    {
        StopReveal();
        if (infoOverlay != null) infoOverlay.SetActive(false);
        if (logOverlay != null) logOverlay.SetActive(false);
        root.gameObject.SetActive(false);
    }

    public void Tick()
    {
        if (message.text.Length > 0 && Time.unscaledTime > messageUntil) message.text = "";
    }

    public void Dispose() => PlayerInventory.Changed -= Refresh;

    void ShowMain()
    {
        StopReveal();
        portal.Close();
        resultsView.gameObject.SetActive(false);
        mainView.gameObject.SetActive(true);
        Refresh();
    }

    void StopReveal()
    {
        if (reveal != null) { host.StopCoroutine(reveal); reveal = null; }
    }

    void Say(string msg)
    {
        message.text = msg;
        messageUntil = Time.unscaledTime + 3f;
    }

    void Refresh()
    {
        if (root == null) return;
        int t = PlayerInventory.Current.tokens;
        tokensLabel.text = t.ToString();
        int ten = banner.Cost(10), one = banner.Cost(1);
        hint.text = t <= 0 || t < one ? $"You're out of {PlayerInventory.TokenName}s"
                  : t >= ten && ten > 0 ? $"You have {t} tokens  ·  enough for {t / ten} x10 summon{(t / ten == 1 ? "" : "s")}"
                  : $"You have {t} token{(t == 1 ? "" : "s")}  ·  enough for {(one > 0 ? t / one : t)} x1 summon{(one > 0 && t / one == 1 ? "" : "s")}";
        bool busy = reveal != null;
        doneBtn.interactable = againBtn.interactable = !busy;
        int againCost = banner.Cost(lastPulls);
        againLabel.text = $"SUMMON x{lastPulls} AGAIN\n<size=62%><color=#4a2200>{againCost} token{(againCost == 1 ? "" : "s")}  ·  {t} left</color></size>";
    }

    void SetPullLabel(Button b, int pulls)
    {
        int cost = banner.Cost(pulls);
        b.GetComponentInChildren<TMP_Text>().text =
            $"SUMMON x{pulls}\n<size=60%><color=#{(pulls == 10 ? "4a2200" : "ffe7a8")}>{cost} token{(cost == 1 ? "" : "s")}</color></size>";
    }

    // ================================================================ summoning

    void Summon(int pulls)
    {
        if (reveal != null) return;
        var inv = PlayerInventory.Current;
        int cost = banner.Cost(pulls);
        if (inv.tokens < cost)
        {
            Say($"Not enough {PlayerInventory.TokenName}s: x{pulls} needs {cost}, you have {inv.tokens}.");
            if (resultsView.gameObject.activeSelf) ShowMain();
            return;
        }
        var results = banner.Summon(pulls, inv, GameCatalog.Instance);
        if (results == null) { Say("Nothing to summon."); return; }
        SummonLog.Current.Add(banner, pulls, cost, results);
        lastPulls = pulls;
        portal.Burst();
        reveal = host.StartCoroutine(Reveal(results));
        Refresh();
    }

    IEnumerator Reveal(List<GachaReward> results)
    {
        // the portal opens over the altar and flares; then the results fly out of it
        mainView.gameObject.SetActive(false);
        resultsSummary.text = "";
        foreach (Transform child in grid) Object.Destroy(child.gameObject);
        bool wasOpen = portal.IsOpen;
        portal.Open();
        portal.Burst();
        yield return new WaitForSecondsRealtime(wasOpen ? 0.35f : 0.75f);

        resultsView.gameObject.SetActive(true);
        resultsTitle.text = $"SUMMON RESULTS  <size=55%><color=#{UiKit.Hex(Lilac)}>{banner.displayName} x{results.Count}</color></size>";
        skipReveal = false;
        var lib = BattleFxLibrary.Instance;

        // each card sits in a grid slot; it starts in the portal and flies to its slot
        var cards = new List<GachaCards.Card>();
        foreach (var r in results)
        {
            var bgColor = r.kind == GachaRewardKind.Hero && !r.duplicate ? new Color(0.62f, 0.42f, 0.16f, 1f)
                        : r.kind == GachaRewardKind.Skill && !r.duplicate ? new Color(0.12f, 0.4f, 0.55f, 1f)
                        : GachaCards.CardBg;
            var slot = UiKit.Make("Slot", grid);
            var c = GachaCards.Make(ui, slot, bgColor);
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

        resultsSummary.text = Summary(results);
        reveal = null;
        Refresh();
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
        if (ready.Count > 0) parts.Add($"{string.Join(", ", ready)} can be combined!");
        return string.Join("  ·  ", parts);
    }

    void Fill(GachaCards.Card c, GachaReward r)
    {
        switch (r.kind)
        {
            case GachaRewardKind.Hero:
                GachaCards.ShowHero(c, r.hero, r.duplicate);
                c.tag.text = r.duplicate ? $"<color=#c9b8ff>+{r.amount} shards</color>" : "<color=#ffd27a>HERO</color>";
                break;
            case GachaRewardKind.Skill:
                GachaCards.ShowSkill(c, r.skill, r.duplicate);
                c.tag.text = r.duplicate ? $"<color=#c9b8ff>+{r.amount} shards</color>" : "<color=#7fd3ff>SKILL</color>";
                break;
            case GachaRewardKind.HeroShards:
                GachaCards.ShowHero(c, r.hero, true);
                c.tag.text = $"<color=#c9b8ff>x{r.amount}</color>";
                break;
            default:
                GachaCards.ShowSkill(c, r.skill, true);
                c.tag.text = $"<color=#c9b8ff>x{r.amount}</color>";
                break;
        }
        c.badge.text = r.isNew ? "NEW" : r.duplicate ? "<color=#c9b8ff>DUPE</color>" : "";
        var inv = PlayerInventory.Current;
        if (r.kind == GachaRewardKind.HeroShards || r.kind == GachaRewardKind.SkillShards || r.duplicate)
        {
            int have = r.hero != null ? inv.HeroShards(r.hero.name) : inv.SkillShards(r.skill.name);
            string col = have >= PlayerInventory.ShardsPerUnit ? "#8dff9a" : "#c9b8ff";
            c.name.text += $"\n<size=80%><color={col}>{have}/{PlayerInventory.ShardsPerUnit} shards</color></size>";
        }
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
        if (infoOverlay == null) BuildInfo();
        infoOverlay.SetActive(true);
        infoOverlay.transform.SetAsLastSibling();
        ShowInfoTab(true);
    }

    void BuildInfo()
    {
        var win = ui.Popup(root, "SummonInfo", new Vector2(1400, 920), () => infoOverlay.SetActive(false), out infoOverlay);
        var col = UiKit.Column(win, 16);
        UiKit.Stretch(col, 40, 32, 40, 34);

        var head = UiKit.Row(col, 64, 16);
        var title = ui.Text(head, $"{banner.displayName.ToUpper()}  ·  DROP RATES", 38, TitleGold, TextAlignmentOptions.Left, true);
        UiKit.Flex(title.gameObject);
        UiKit.Width(ui.Btn(head, "X", ui.Orange, () => infoOverlay.SetActive(false), 64, 28).gameObject, 70);

        var cats = UiKit.Row(col, 100, 14);
        cats.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
        CategoryBox(cats, "Whole hero", GachaRewardKind.Hero, UiKit.Gold);
        CategoryBox(cats, "Whole equip skill", GachaRewardKind.Skill, SkillCyan);
        CategoryBox(cats, $"Hero shards x{banner.shardsMin}-{banner.shardsMax}", GachaRewardKind.HeroShards, Lilac);
        CategoryBox(cats, $"Skill shards x{banner.shardsMin}-{banner.shardsMax}", GachaRewardKind.SkillShards, Lilac);

        var tabs = UiKit.Row(col, 60, 12);
        tabs.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        var cat = GameCatalog.Instance;
        heroTab = ui.Btn(tabs, $"HEROES ({cat.heroes.Count(h => h != null)})", ui.Orange, () => ShowInfoTab(true), 60, 24);
        UiKit.Width(heroTab.gameObject, 260);
        skillTab = ui.Btn(tabs, $"EQUIP SKILLS ({cat.equipSkills.Count(s => s != null)})", ui.Violet, () => ShowInfoTab(false), 60, 24);
        UiKit.Width(skillTab.gameObject, 330);
        var note = ui.Text(tabs, $"Every item in a group is equally likely  ·  {PlayerInventory.ShardsPerUnit} shards combine into one",
                           20, UiKit.Muted, TextAlignmentOptions.Right);
        UiKit.Flex(note.gameObject);

        var area = UiKit.Make("List", col);
        UiKit.Layout(area.gameObject).flexibleHeight = 1;
        UiKit.Img(area, null, DarkPanel);
        infoList = UiKit.ScrollArea(area, false, out _);
        var g = infoList.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(424, 92);
        g.spacing = new Vector2(12, 12);
        g.padding = new RectOffset(14, 14, 14, 14);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 3;
        infoList.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    void CategoryBox(RectTransform parent, string label, GachaRewardKind kind, Color color)
    {
        var box = UiKit.Make("Category", parent);
        UiKit.Flex(box.gameObject);
        UiKit.Img(box, null, new Color(color.r, color.g, color.b, 0.14f));
        var l = ui.Text(box, label, 20, color, TextAlignmentOptions.TopLeft);
        UiKit.Stretch(l.rectTransform, 16, 10, 10, 10);
        var v = ui.Text(box, Pct(banner.Percent(kind)), 40, Color.white, TextAlignmentOptions.BottomLeft, true);
        UiKit.Stretch(v.rectTransform, 16, 10, 10, 8);
    }

    void ShowInfoTab(bool heroes)
    {
        heroTab.image.sprite = heroes ? ui.Orange : ui.Violet;
        skillTab.image.sprite = heroes ? ui.Violet : ui.Orange;
        foreach (Transform child in infoList) Object.Destroy(child.gameObject);
        var cat = GameCatalog.Instance;
        if (heroes)
        {
            var list = cat.heroes.Where(h => h != null).ToList();
            float whole = banner.Percent(GachaRewardKind.Hero) / Mathf.Max(1, list.Count);
            float shards = banner.Percent(GachaRewardKind.HeroShards) / Mathf.Max(1, list.Count);
            foreach (var h in list)
                InfoRow(h.FaceSprite, Color.white, "", h.displayName, "Hero", UiKit.Gold, whole, shards);
        }
        else
        {
            var list = cat.equipSkills.Where(s => s != null).OrderBy(s => s.type).ThenBy(s => s.DisplayName).ToList();
            float whole = banner.Percent(GachaRewardKind.Skill) / Mathf.Max(1, list.Count);
            float shards = banner.Percent(GachaRewardKind.SkillShards) / Mathf.Max(1, list.Count);
            foreach (var s in list)
            {
                var col = FightTestController.TypeColor(s.type);
                bool icon = s.icon != null;
                InfoRow(icon ? s.icon : GachaCards.GemSprite, icon ? Color.white : col, icon ? "" : s.DisplayName.Substring(0, 1),
                        s.DisplayName, $"{s.type} skill", col, whole, shards);
            }
        }
        var sr = infoList.GetComponentInParent<ScrollRect>();
        if (sr != null) sr.verticalNormalizedPosition = 1f;
    }

    void InfoRow(Sprite pic, Color picColor, string initial, string name, string sub, Color accent, float whole, float shards)
    {
        var row = UiKit.Make("Row", infoList);
        UiKit.Img(row, null, new Color(1f, 1f, 1f, 0.06f));
        var p = UiKit.Make("Picture", row);
        p.anchorMin = p.anchorMax = new Vector2(0f, 0.5f);
        p.pivot = new Vector2(0f, 0.5f);
        p.anchoredPosition = new Vector2(12f, 0f);
        p.sizeDelta = new Vector2(68f, 68f);
        var img = p.gameObject.AddComponent<Image>();
        img.sprite = pic;
        img.color = picColor;
        img.preserveAspect = true;
        img.raycastTarget = false;
        if (!string.IsNullOrEmpty(initial))
        {
            var it = ui.Text(p, initial, 30, Color.white, TextAlignmentOptions.Center, true);
            UiKit.Stretch(it.rectTransform);
            it.outlineWidth = 0.2f;
            it.outlineColor = new Color(0.1f, 0.05f, 0.2f);
        }
        var n = ui.Text(row, name, 24, Color.white, TextAlignmentOptions.TopLeft, true);
        UiKit.Stretch(n.rectTransform, 94, 12, 150, 10);
        n.overflowMode = TextOverflowModes.Ellipsis;
        var s = ui.Text(row, sub, 18, Lilac, TextAlignmentOptions.BottomLeft);
        UiKit.Stretch(s.rectTransform, 94, 10, 150, 14);
        var rates = ui.Text(row, $"<color=#{UiKit.Hex(accent)}><b>{Pct(whole)}</b></color> whole\n<b>{Pct(shards)}</b> shards",
                            18, Color.white, TextAlignmentOptions.Right);
        UiKit.Stretch(rates.rectTransform, 0, 8, 14, 8);
    }

    static string Pct(float p) => (p >= 10f ? p.ToString("0") : p >= 1f ? p.ToString("0.#") : p >= 0.1f ? p.ToString("0.##") : p.ToString("0.###")) + "%";

    // ================================================================ log: every summon made

    void OpenLog()
    {
        if (logOverlay == null) BuildLog();
        logOverlay.SetActive(true);
        logOverlay.transform.SetAsLastSibling();
        FillLog();
    }

    void BuildLog()
    {
        var win = ui.Popup(root, "SummonLog", new Vector2(1400, 920), () => logOverlay.SetActive(false), out logOverlay);
        var col = UiKit.Column(win, 16);
        UiKit.Stretch(col, 40, 32, 40, 34);

        var head = UiKit.Row(col, 64, 20);
        var title = ui.Text(head, "SUMMON LOG", 38, TitleGold, TextAlignmentOptions.Left, true);
        UiKit.Width(title.gameObject, 300);
        logTotals = ui.Text(head, "", 22, Lilac, TextAlignmentOptions.Left);
        UiKit.Flex(logTotals.gameObject);
        UiKit.Width(ui.Btn(head, "X", ui.Orange, () => logOverlay.SetActive(false), 64, 28).gameObject, 70);

        var area = UiKit.Make("List", col);
        UiKit.Layout(area.gameObject).flexibleHeight = 1;
        UiKit.Img(area, null, DarkPanel);
        logList = UiKit.ScrollArea(area, false, out _);
        var v = logList.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 12;
        v.padding = new RectOffset(14, 14, 14, 14);
        v.childControlHeight = v.childControlWidth = true;
        v.childForceExpandHeight = false;
        v.childForceExpandWidth = true;
        logList.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var foot = ui.Text(col, "Newest first. Every summon is kept, with all the shards it gave.", 20, UiKit.Muted, TextAlignmentOptions.Left);
        UiKit.Height(foot.rectTransform, 26);
    }

    void FillLog()
    {
        foreach (Transform child in logList) Object.Destroy(child.gameObject);
        var entries = SummonLog.Current.entries;
        var cat = GameCatalog.Instance;

        int pulls = entries.Sum(e => e.pulls), spent = entries.Sum(e => e.cost);
        int heroes = entries.Sum(e => e.items.Count(i => i.kind == GachaRewardKind.Hero));
        int skills = entries.Sum(e => e.items.Count(i => i.kind == GachaRewardKind.Skill));
        logTotals.text = $"{pulls} pull{(pulls == 1 ? "" : "s")}  ·  {spent} token{(spent == 1 ? "" : "s")} spent  ·  " +
                         $"{heroes} hero{(heroes == 1 ? "" : "es")}  ·  {skills} skill{(skills == 1 ? "" : "s")}";

        if (entries.Count == 0)
        {
            var empty = ui.Text(logList, "No summons yet. Summon from the portal and every result will be recorded here.",
                                24, UiKit.Muted, TextAlignmentOptions.Center);
            UiKit.Height(empty.rectTransform, 120);
            return;
        }

        for (int i = entries.Count - 1; i >= 0; i--)
        {
            var e = entries[i];
            var box = UiKit.Make("Entry", logList);
            UiKit.Img(box, null, new Color(1f, 1f, 1f, 0.06f));
            var v = box.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(18, 18, 12, 14);
            v.spacing = 6;
            v.childControlHeight = v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childForceExpandWidth = true;

            var top = UiKit.Row(box, 34, 18);
            top.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            var kind = ui.Text(top, $"SUMMON x{e.pulls}", 26, UiKit.Gold, TextAlignmentOptions.Left, true);
            UiKit.Width(kind.gameObject, 200);
            var when = ui.Text(top, When(e.When), 20, Lilac, TextAlignmentOptions.Left);
            UiKit.Flex(when.gameObject);
            var cost = ui.Text(top, $"{e.cost} token{(e.cost == 1 ? "" : "s")}", 20, new Color(0.9f, 0.86f, 1f), TextAlignmentOptions.Right);
            UiKit.Width(cost.gameObject, 160);

            var items = ui.Text(box, string.Join("   ", e.items.Select(it => LogItem(it, cat))), 21, Color.white, TextAlignmentOptions.TopLeft);
            items.textWrappingMode = TextWrappingModes.Normal;
            items.lineSpacing = 12;
        }
        var sr = logList.GetComponentInParent<ScrollRect>();
        if (sr != null) sr.verticalNormalizedPosition = 1f;
    }

    static string LogItem(SummonLogItem it, GameCatalog cat)
    {
        string name = it.kind == GachaRewardKind.Hero || it.kind == GachaRewardKind.HeroShards
            ? cat.Hero(it.id)?.displayName ?? it.id
            : cat.Skill(it.id)?.DisplayName ?? it.id;
        switch (it.kind)
        {
            case GachaRewardKind.Hero:
                return it.duplicate ? $"<color=#ffd27a>{name}</color> <color=#c9b8ff>(dupe: +{it.amount} shards)</color>"
                                    : $"<color=#ffd27a><b>* {name}</b> (new hero)</color>";
            case GachaRewardKind.Skill:
                return it.duplicate ? $"<color=#7fd3ff>{name}</color> <color=#c9b8ff>(dupe: +{it.amount} shards)</color>"
                                    : $"<color=#7fd3ff><b>* {name}</b> (new skill)</color>";
            case GachaRewardKind.HeroShards:
                return $"<color=#f3e6c8>{name} shard x{it.amount}</color>";
            default:
                return $"<color=#d6ecff>{name} shard x{it.amount}</color>";
        }
    }

    static string When(DateTime t)
    {
        var today = DateTime.Now.Date;
        string day = t.Date == today ? "Today" : t.Date == today.AddDays(-1) ? "Yesterday" : t.ToString("d MMM yyyy");
        return $"{day}, {t:HH:mm}";
    }

    // ================================================================ small widgets

    RectTransform Pill(RectTransform parent, string name, Vector2 topRight, float width)
    {
        var rt = UiKit.Make(name, parent);
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = topRight;
        rt.sizeDelta = new Vector2(width, 72f);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = SummonArt.Pill;
        img.type = Image.Type.Sliced;
        return rt;
    }

    void BackButton(RectTransform parent)
    {
        var b = RoundButton(parent, "Back", new Color(0.08f, 0.04f, 0.18f, 0.85f), 78f, Close);
        b.anchorMin = b.anchorMax = new Vector2(0f, 1f);
        b.pivot = new Vector2(0f, 1f);
        b.anchoredPosition = new Vector2(36f, -27f);
        AddRing(b, new Color(1f, 0.82f, 0.48f, 0.6f));
        SummonArt.Deco(b, "Chevron", SummonArt.Chevron, UiKit.Gold, new Vector2(40f, 40f), new Vector2(-3f, 0f));
    }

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

    static void AddClick(RectTransform rt, UnityEngine.Events.UnityAction onClick)
    {
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = rt.GetComponent<Image>();
        b.onClick.AddListener(onClick);
        rt.gameObject.AddComponent<UiButtonFx>();
    }
}
