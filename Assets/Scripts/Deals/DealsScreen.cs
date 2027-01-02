using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Deals screen in the Town (DealsView prefab): Bundles, Daily gift, Growth, Monthly card, Hero Packs and Skill
/// Packs tabs. Bundles, Growth and the pack pages are pooled from hidden templates, so any number of offers fits.
/// Purchases are mocked (PlayerDeals gives the contents at once); claims show the Rewards popup.
/// </summary>
public class DealsScreen
{
    static readonly Color Green = new Color32(0x3E, 0x9B, 0x4F, 0xFF);
    static readonly Color Grey = new Color32(0x8A, 0x7C, 0x6A, 0xFF);
    static readonly Color Muted = new Color32(0x8A, 0x6A, 0x4C, 0xFF);
    static readonly Color Gold = new Color32(0xB0, 0x6A, 0x10, 0xFF);
    static readonly Color DayClaimed = new Color32(0xE6, 0xDC, 0xCB, 0xFF);
    static readonly Color DayToday = new Color32(0xFF, 0xF3, 0xC4, 0xFF);

    const int TabBundles = 0, TabGift = 1, TabGrowth = 2, TabCards = 3, TabHeroes = 4, TabSkills = 5, TabResources = 6;

    readonly DealsView v;
    readonly RectTransform canvasRoot;
    readonly List<DealBundleView> bundles = new List<DealBundleView>();
    readonly List<DealGrowthRowView> growth = new List<DealGrowthRowView>();
    readonly List<DealPackView> heroPacks = new List<DealPackView>(), skillPacks = new List<DealPackView>(), resourcePacks = new List<DealPackView>();
    readonly List<DealHeroPickView> picks = new List<DealHeroPickView>();
    int tab;
    float nextTick;

    public bool IsOpen => v.gameObject.activeSelf;

    public DealsScreen(RectTransform canvasRoot)
    {
        this.canvasRoot = canvasRoot;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.deals, canvasRoot, false);
        v.name = "DealsScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        for (int i = 0; i < v.tabs.Length; i++)
        {
            int k = i;
            v.tabs[i].onClick.AddListener(() => PickTab(k));
        }
        v.bundleTemplate.gameObject.SetActive(false);
        v.growthTemplate.gameObject.SetActive(false);
        v.heroPackTemplate.gameObject.SetActive(false);
        v.skillPackTemplate.gameObject.SetActive(false);
        v.resourcePackTemplate.gameObject.SetActive(false);
        v.pickTemplate.gameObject.SetActive(false);
        v.giftClaim.onClick.AddListener(ClaimGift);
        v.giftHeroChange.onClick.AddListener(OpenChooser);
        v.chooserClose.onClick.AddListener(CloseChooser);
        v.chooserRandom.onClick.AddListener(() => PickGiftHero(null));
        v.chooser.SetActive(false);
        for (int i = 0; i < v.cards.Length; i++)
        {
            int k = i;
            v.cards[i].button.onClick.AddListener(() => TapCard(k));
        }
        v.tick = Tick;
        PlayerDeals.Changed += OnChanged;
        PlayerInventory.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    public void Dispose()
    {
        PlayerDeals.Changed -= OnChanged;
        PlayerInventory.Changed -= OnChanged;
    }

    void OnChanged() { if (IsOpen) Refresh(); }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        // start where something is free to take
        var d = PlayerDeals.Current;
        tab = d.GiftReady ? TabGift : d.CardsReady > 0 ? TabCards : TabBundles;
        Refresh();
        PlayerDeals.RefreshFromServer();   // Changed redraws with the server's state
    }

    /// <summary>Opens on the Resources tab (the HUD's resource and builder "+" buttons).</summary>
    public void OpenResources()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        tab = TabResources;
        Refresh();
    }

    public void Close()
    {
        v.callout.Hide();
        v.chooser.SetActive(false);
        v.gameObject.SetActive(false);
    }

    void PickTab(int k)
    {
        if (k == tab) return;
        tab = k;
        v.callout.Hide();
        Refresh();
    }

    void Tick()
    {
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 1f;
        // countdowns; a new day (or period) redraws the lot
        if (tab == TabBundles)
            for (int i = 0; i < bundles.Count && i < PlayerDeals.Bundles.Length; i++)
                bundles[i].timer.text = "Ends in " + PlayerDeals.Span(PlayerDeals.BundleEndsIn(PlayerDeals.Bundles[i]));
        if (tab == TabGift && !PlayerDeals.Current.GiftReady)
            v.giftNext.text = "Next gift in " + PlayerDeals.Span(PlayerDeals.UntilTomorrow);
    }

    // ================================================================ drawing

    void Refresh()
    {
        var d = PlayerDeals.Current;
        var inv = PlayerInventory.Current;
        v.coins.text = RewardItem.Short(inv.coins);
        v.gems.text = RewardItem.Short(inv.gems);
        for (int i = 0; i < v.tabs.Length; i++)
        {
            bool on = i == tab;
            v.tabImages[i].sprite = on ? v.tabOn : v.tabOff;
            v.tabLabels[i].color = on ? v.tabOnText : v.tabOffText;
            if (v.pages[i].activeSelf != on) v.pages[i].SetActive(on);
        }
        v.tabDots[TabGift].SetActive(d.GiftReady);
        v.tabDots[TabGrowth].SetActive(d.GrowthReady > 0);
        v.tabDots[TabCards].SetActive(d.CardsReady > 0);

        if (tab == TabBundles) DrawBundles(d);
        else if (tab == TabGift) DrawGift(d);
        else if (tab == TabGrowth) DrawGrowth(d);
        else if (tab == TabCards) DrawCards(d);
        else if (tab == TabResources) DrawResources();
        else DrawPacks(tab == TabHeroes ? PlayerDeals.OwnedHeroPacks : PlayerDeals.OwnedSkillPacks, tab == TabHeroes ? heroPacks : skillPacks,
                       tab == TabHeroes ? v.heroPackTemplate : v.skillPackTemplate);
        nextTick = 0f;
        Tick();
    }

    void SetButton(Button b, Image img, TMPro.TMP_Text label, string text, Sprite sprite)
    {
        label.text = text;
        img.sprite = sprite;
    }

    /// <summary>Keeps <paramref name="count"/> live copies of a hidden template; new copies get their buttons wired once.</summary>
    static void Fill<T>(List<T> list, T template, int count, Action<T, int> wire) where T : Component
    {
        int before = list.Count;
        PvpUi.Pool(list, template, count);
        for (int i = before; i < list.Count; i++) wire(list[i], i);
    }

    void DrawBundles(PlayerDeals d)
    {
        var cat = GameCatalog.Instance;
        Fill(bundles, v.bundleTemplate, PlayerDeals.Bundles.Length, (bv, k) => bv.buy.onClick.AddListener(() => BuyBundle(k)));
        for (int i = 0; i < PlayerDeals.Bundles.Length; i++)
        {
            var bv = bundles[i];
            var b = PlayerDeals.Bundles[i];
            bv.background.color = b.color;
            bv.edge.color = b.edge;
            var hero = cat != null ? cat.Hero(b.hero) : null;
            bv.art.sprite = hero != null ? hero.PreviewSprite : null;
            bv.art.enabled = bv.art.sprite != null;
            bv.kicker.text = b.kicker;
            bv.title.text = b.name;
            bv.value.text = b.value;
            ShowLines(bv.lineIcons, bv.lineTexts, b.items());
            int left = d.BundleLeft(b);
            bv.limit.text = left <= 0 ? "SOLD OUT" : b.limit == 1 ? "BUY ONCE" : $"{left} OF {b.limit} LEFT";
            SetButton(bv.buy, bv.buyImage, bv.buyLabel, left > 0 ? b.price : "Sold out", left > 0 ? v.goldButton : v.greyButton);
        }
    }

    void ShowLines(Image[] icons, TMPro.TMP_Text[] texts, List<RewardItem> items)
    {
        for (int k = 0; k < icons.Length; k++)
        {
            bool show = k < items.Count;
            icons[k].gameObject.SetActive(show);
            texts[k].gameObject.SetActive(show);
            if (!show) continue;
            icons[k].sprite = Icon(items[k]);
            texts[k].text = Line(items[k]);
        }
    }

    Sprite Icon(RewardItem r) => r.kind switch
    {
        RewardKind.Coins => v.coinIcon,
        RewardKind.Gems => v.gemIcon,
        RewardKind.HeroShards or RewardKind.Hero => r.hero != null ? r.hero.FaceSprite : null,
        RewardKind.SkillShards or RewardKind.Skill => r.skill != null ? r.skill.icon : null,
        _ => null,
    };

    static string Line(RewardItem r) => r.kind switch
    {
        RewardKind.Coins => $"{RewardItem.Short(r.amount)} coins",
        RewardKind.Gems => $"{RewardItem.Short(r.amount)} gems",
        RewardKind.HeroShards => $"{(r.hero != null ? r.hero.displayName : "Hero")} shards x{r.amount}",
        RewardKind.SkillShards => $"{(r.skill != null ? r.skill.DisplayName : "Skill")} shards x{r.amount}",
        _ => r.Label,
    };

    void DrawGift(PlayerDeals d)
    {
        bool ready = d.GiftReady;
        int shown = d.ShownStreak;
        int next = d.NextStreakDay;
        SetButton(v.giftClaim, v.giftImage, v.giftLabel, ready ? $"Claim day {next}" : "Claimed today", ready ? v.goldButton : v.greyButton);
        v.giftNext.text = ready ? "Come back every day to keep the streak" : "Next gift in " + PlayerDeals.Span(PlayerDeals.UntilTomorrow);
        int today = ready ? next : shown;
        v.streakText.text = $"Day {today} of {PlayerDeals.StreakDays} · miss a day and it starts again";
        var gh = d.GiftHero;
        v.giftHeroFace.Show(gh, true, "?");
        v.giftHeroName.text = gh != null ? gh.displayName : "Random hero";
        // a full streak just claimed shows all seven; the next claim starts a new row
        int claimed = ready && next == 1 ? 0 : shown;
        for (int i = 0; i < v.days.Length; i++)
        {
            int day = i + 1;
            var dv = v.days[i];
            bool done = day <= claimed;
            bool isToday = ready && day == next;
            dv.background.color = done ? DayClaimed : isToday ? DayToday : Color.white;
            var prize = d.PreviewStreak(day);
            var main = prize.Find(r => r.kind != RewardKind.Gems) ?? (prize.Count > 0 ? prize[0] : null);
            dv.icon.sprite = main != null ? Icon(main) : null;
            if (dv.icon.sprite == null) dv.icon.sprite = v.coinIcon;
            dv.prize.text = PlayerDeals.StreakLabel(day);
            dv.state.text = done ? "Claimed" : isToday ? "Today" : "";
            dv.state.color = done ? Green : Gold;
        }
    }

    void DrawGrowth(PlayerDeals d)
    {
        Fill(growth, v.growthTemplate, PlayerDeals.Growth.Length, (row, k) => row.buy.onClick.AddListener(() => BuyGrowth(k)));
        for (int i = 0; i < PlayerDeals.Growth.Length; i++)
        {
            var g = PlayerDeals.Growth[i];
            var row = growth[i];
            bool bought = d.GrowthBought(g);
            bool open = PlayerDeals.GrowthUnlocked(g);
            row.need.text = PlayerDeals.GrowthNeed(g);
            row.chip.color = open ? Green : Grey;
            row.background.color = open && !bought ? Color.white : DayClaimed;
            var parts = new List<string>();
            foreach (var r in g.items()) parts.Add(Line(r));
            row.items.text = string.Join(" + ", parts);
            row.value.text = g.value + " value";
            string label = bought ? "Bought" : open ? g.price : PlayerDeals.GrowthNeed(g);
            SetButton(row.buy, row.buyImage, row.buyLabel, label, open && !bought ? v.goldButton : v.greyButton);
        }
    }

    void DrawCards(PlayerDeals d)
    {
        var cat = GameCatalog.Instance;
        for (int i = 0; i < v.cards.Length; i++)
        {
            var c = PlayerDeals.Cards[i];
            var cv = v.cards[i];
            cv.background.color = c.color;
            var hero = cat != null ? cat.Hero(c.hero) : null;
            cv.art.sprite = hero != null ? hero.PreviewSprite : null;
            cv.art.enabled = cv.art.sprite != null;
            cv.size.text = c.size;
            cv.title.text = c.name;
            cv.now.text = $"{RewardItem.Short(c.nowCoins)} coins" + (c.nowGems > 0 ? $" + {c.nowGems} gems" : "") + " right away";
            cv.daily.text = $"+ {RewardItem.Short(c.dailyCoins)} coins every day for {PlayerDeals.CardDays} days";
            cv.total.text = $"{RewardItem.Short(c.TotalCoins)} coins in total";
            cv.extra.text = c.extra;
            int day = d.CardDay(c);
            bool active = day > 0;
            cv.status.text = active ? $"Active · day {day} of {PlayerDeals.CardDays}" : "Not active";
            int left = active ? PlayerDeals.CardDays - day : 0;
            cv.left.text = active ? (left == 0 ? "last day" : $"{left} day{(left == 1 ? "" : "s")} left") : "";
            float fill = active ? day / (float)PlayerDeals.CardDays : 0f;
            cv.bar.Value = fill;   // slides when a day passes while open; snaps on open (UiProgressBar)
            if (!active) SetButton(cv.button, cv.buttonImage, cv.buttonLabel, "Buy " + c.price, v.goldButton);
            else if (d.CardCollectable(c)) SetButton(cv.button, cv.buttonImage, cv.buttonLabel, $"Collect {RewardItem.Short(c.dailyCoins)} today", v.tealButton);
            else SetButton(cv.button, cv.buttonImage, cv.buttonLabel, "Collected today", v.greyButton);
        }
    }

    void DrawPacks(List<DealPack> packs, List<DealPackView> views, DealPackView template)
    {
        FitTwoRows(template);
        Fill(views, template, packs.Count, (pv, k) => pv.buy.onClick.AddListener(() => BuyPack(k)));
        for (int i = 0; i < packs.Count; i++)
        {
            var p = packs[i];
            var pv = views[i];
            bool hero = p.hero != null;
            if (pv.avatar != null) pv.avatar.gameObject.SetActive(hero);
            if (pv.icon != null) pv.icon.gameObject.SetActive(!hero);
            if (hero) pv.avatar.Show(p.hero);
            else pv.icon.sprite = p.skill.icon;
            pv.title.text = hero ? p.hero.displayName : p.skill.DisplayName;
            pv.type.text = hero ? "Hero pack" : $"{p.skill.type} skill pack";
            if (pv.typeChip != null) pv.typeChip.color = hero ? Gold : CollectionUi.TypeColor(p.skill);
            var lines = new List<string>();
            foreach (var r in p.items()) lines.Add(Line(r));
            pv.items.text = string.Join("\n", lines);
            pv.value.text = p.value;
            pv.buyLabel.text = p.price;
        }
    }

    void DrawResources()
    {
        FitTwoRows(v.resourcePackTemplate);
        // rows, not columns: Food S / M / L across the top, Wood across the bottom (PlayerStore.ResourcePacks order)
        var grid = v.resourcePackTemplate.transform.parent.GetComponent<GridLayoutGroup>();
        if (grid != null) grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        var packs = PlayerStore.ResourcePacks;
        var store = PlayerStore.Current;
        Fill(resourcePacks, v.resourcePackTemplate, packs.Length, (pv, k) => pv.buy.onClick.AddListener(() => BuyResource(k)));
        string[] kinds = { "Food", "Wood", "Stone" };
        for (int i = 0; i < packs.Length; i++)
        {
            var p = packs[i];
            var pv = resourcePacks[i];
            pv.icon.sprite = v.resourceIcons != null && p.icon < v.resourceIcons.Length ? v.resourceIcons[p.icon] : null;
            pv.icon.enabled = pv.icon.sprite != null;
            pv.title.text = p.builder ? "2nd builder" : p.icon < 3 ? $"{kinds[p.icon]} pack" : p.label;
            pv.type.text = p.builder ? "Builder" : p.icon < 3 ? p.label : "Bundle";
            if (pv.typeChip != null) pv.typeChip.color = Gold;
            var lines = new List<string>();
            bool first = store.FirstBuyOpen(p);
            if (p.builder) lines.Add(PlayerStore.BuilderOwned ? "Two builds at once (owned)" : "Build two at once, for good");
            else
            {
                var r = first ? p.resources * 2f : p.resources;
                if (r.food > 0) lines.Add($"{RewardItem.Short(r.food)} Food");
                if (r.wood > 0) lines.Add($"{RewardItem.Short(r.wood)} Wood");
                if (r.stone > 0) lines.Add($"{RewardItem.Short(r.stone)} Stone");
            }
            if (p.giftCoins > 0 || p.giftGems > 0)
                lines.Add("Gift: " + string.Join(" + ", new[] { p.giftCoins > 0 ? $"{RewardItem.Short(p.giftCoins)} coins" : null, p.giftGems > 0 ? $"{RewardItem.Short(p.giftGems)} gems" : null }.Where(x => x != null)));
            pv.items.text = string.Join("\n", lines);
            pv.value.text = first ? "FIRST x2" : p.tag ?? "";
            pv.value.transform.parent.gameObject.SetActive(pv.value.text.Length > 0);
            bool owned = p.builder && PlayerStore.BuilderOwned;
            pv.buyLabel.text = owned ? "Owned" : p.price;
            pv.buy.GetComponent<Image>().sprite = owned ? v.greyButton : v.goldButton;
        }
    }

    async void BuyResource(int i)
    {
        var p = PlayerStore.ResourcePacks[i];
        if (p.builder && PlayerStore.BuilderOwned) { Say("You already have both builders", resourcePacks[i].buy); return; }
        if (!GameEnvironment.MockPurchases) { Say(GameEnvironment.NoPurchases, resourcePacks[i].buy); return; }
        var got = await Billing.PayAsync(p.price, () => PlayerStore.Current.BuyAsync(p));
        if (v == null) return;
        if (got == null) { Say("The purchase didn't go through", resourcePacks[i].buy); return; }
        if (p.builder) Say("A second builder joins your town: two builds at once!", resourcePacks[i].buy);
        if (got.Count > 0) Reward(got, p.builder ? "2nd builder" : p.icon < 3 ? $"{p.label} {new[] { "Food", "Wood", "Stone" }[p.icon]} pack" : p.label);
        Refresh();
    }

    /// <summary>Sizes the pack grid's cells so two rows by three columns fill the visible area (any screen shape);
    /// the grid itself is two rows tall and scrolls sideways.</summary>
    static void FitTwoRows(DealPackView template)
    {
        const int cols = 3;
        var grid = template.transform.parent.GetComponent<GridLayoutGroup>();
        var view = template.GetComponentInParent<ScrollRect>(true).viewport.rect;
        if (grid == null || view.height <= 0f) return;
        grid.cellSize = new Vector2((view.width - grid.spacing.x * (cols - 1)) / cols, (view.height - grid.spacing.y) / 2f);
    }

        // ================================================================ gift hero chooser

    void OpenChooser()
    {
        var cat = GameCatalog.Instance;
        var heroes = cat != null ? cat.heroes.FindAll(h => h != null) : new List<HeroDefinition>();
        Fill(picks, v.pickTemplate, heroes.Count, (pk, k) => pk.button.onClick.AddListener(() => PickGiftHero(k)));
        var chosen = PlayerDeals.Current.GiftHero;
        var inv = PlayerInventory.Current;
        for (int i = 0; i < heroes.Count; i++)
        {
            picks[i].avatar.Show(heroes[i], inv.OwnsHero(heroes[i].name));
            picks[i].avatar.SetPicked(heroes[i] == chosen);
            picks[i].label.text = heroes[i].displayName;
        }
        v.chooser.SetActive(true);
        v.chooser.transform.SetAsLastSibling();
    }

    void CloseChooser() => v.chooser.SetActive(false);

    void PickGiftHero(int index)
    {
        var cat = GameCatalog.Instance;
        var heroes = cat != null ? cat.heroes.FindAll(h => h != null) : new List<HeroDefinition>();
        PickGiftHero(index >= 0 && index < heroes.Count ? heroes[index] : null);
    }

    void PickGiftHero(HeroDefinition h)
    {
        PlayerDeals.Current.SetGiftHero(h);   // Changed -> Refresh redraws the streak
        CloseChooser();
        Say(h != null ? $"Day 5 and Day 7 now give {h.displayName} shards" : "Day 5 and Day 7 give a random hero's shards", v.giftHeroChange);
    }

    // ================================================================ actions

    void Reward(List<RewardItem> items, string title)
    {
        if (items == null || items.Count == 0) return;
        RewardsPopup.Show(canvasRoot, RewardItem.Merge(items), title);
    }

    async void BuyBundle(int i)
    {
        var b = PlayerDeals.Bundles[i];
        if (!GameEnvironment.MockPurchases) { Say(GameEnvironment.NoPurchases, bundles[i].buy); return; }
        var items = await Billing.PayAsync(b.price, () => PlayerDeals.Current.BuyBundleAsync(b));
        if (v == null) return;
        if (items == null) { Say("Sold out until the next offer", bundles[i].buy); return; }
        Reward(items, b.name);
    }

    async void ClaimGift()
    {
        var items = await PlayerDeals.Current.ClaimGiftAsync();
        if (v == null) return;
        if (items == null) { Say("Already claimed today. Come back tomorrow!", v.giftClaim); return; }
        Reward(items, "Daily gift");
    }

    async void BuyGrowth(int i)
    {
        var g = PlayerDeals.Growth[i];
        var d = PlayerDeals.Current;
        if (d.GrowthBought(g)) { Say("Already bought", growth[i].buy); return; }
        if (!PlayerDeals.GrowthUnlocked(g))
        {
            Say(g.townHall > 0 ? $"Unlocks at Town Hall {g.townHall}" : $"Unlocks at player level {g.playerLevel}", growth[i].buy);
            return;
        }
        if (!GameEnvironment.MockPurchases) { Say(GameEnvironment.NoPurchases, growth[i].buy); return; }
        Reward(await Billing.PayAsync(g.price, () => d.BuyGrowthAsync(g)), "Growth pack");
    }

    async void BuyPack(int i)
    {
        var p = (tab == TabHeroes ? PlayerDeals.OwnedHeroPacks : PlayerDeals.OwnedSkillPacks)[i];
        if (!GameEnvironment.MockPurchases) { Say(GameEnvironment.NoPurchases, (tab == TabHeroes ? heroPacks : skillPacks)[i].buy); return; }
        Reward(await Billing.PayAsync(p.price, () => PlayerDeals.Current.BuyPackAsync(p)), p.hero != null ? p.hero.displayName + " pack" : p.skill.DisplayName + " pack");
    }

    async void TapCard(int i)
    {
        var c = PlayerDeals.Cards[i];
        var d = PlayerDeals.Current;
        if (!d.CardActive(c))
        {
            if (!GameEnvironment.MockPurchases) { Say(GameEnvironment.NoPurchases, v.cards[i].button); return; }
            Reward(await Billing.PayAsync(c.price, () => d.BuyCardAsync(c)), c.name);
            return;
        }
        var items = await d.CollectCardAsync(c);
        if (v == null) return;
        if (items == null) { Say("Already collected today", v.cards[i].button); return; }
        Reward(items, c.name);
    }

    void Say(string msg, Button at) => v.callout.Say(msg, (RectTransform)at.transform);
}
