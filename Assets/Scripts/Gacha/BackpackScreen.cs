using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Backpack: a full screen of what the player has collected from the gacha, with tabs along the top.
///   Resources    - coins.
///   Hero shards  - shard stacks per hero (x/10). Combine turns 10 shards into the hero.
///   Skill shards - shard stacks per equip skill, the same way.
/// Whole heroes and skills are not shown here (they get their own screen). A hero or skill already unlocked
/// only appears while it has spare shards, shown as "x2 spare" (kept for star-ups).
/// Layout: the Backpack and ShardCard prefabs (built by HyperCasualKit.MakeBackpackScreen); this class fills them in.
/// Cards are pooled and refilled, never rebuilt; a card's shard bar slides only when the same stack changes.
/// </summary>
public class BackpackScreen
{
    enum Tab { Resources, HeroShards, SkillShards }
    enum Filter { All, Collecting, Ready, Spare }

    const float CardW = 230f;
    static readonly Color Ink = new Color(0.23f, 0.16f, 0.12f), Cream = new Color(0.91f, 0.84f, 0.73f);

    readonly BackpackView v;
    readonly List<ShardCardView> pool = new List<ShardCardView>();
    readonly Dictionary<ShardCardView, string> shownId = new Dictionary<ShardCardView, string>();
    Tab tab = Tab.Resources;
    Filter filter = Filter.All;

    public bool IsOpen => v.gameObject.activeSelf;
    /// <summary>The tutorial points at these and presses them.</summary>
    public RectTransform HeroTab => (RectTransform)v.tabs[(int)Tab.HeroShards].transform;
    public void PressHeroTab() => v.tabs[(int)Tab.HeroShards].onClick.Invoke();
    public RectTransform BackButton => (RectTransform)v.back.transform;
    Button FirstCombineButton => v.GetComponentsInChildren<ShardCardView>(false).Select(c => c.combine).FirstOrDefault(b => b != null && b.gameObject.activeInHierarchy);
    public RectTransform FirstCombine => FirstCombineButton != null ? (RectTransform)FirstCombineButton.transform : null;
    public void PressFirstCombine() => FirstCombineButton?.onClick.Invoke();

    /// <summary>Tapping a hero / skill shard card: the Town opens its details (Heroes / Skills screen).</summary>
    public System.Action<HeroDefinition> OnHero;
    public System.Action<SkillDefinition> OnSkill;

    public BackpackScreen(UiKit ui, RectTransform canvasRoot)
    {
        v = Object.Instantiate(UiScreens.Instance.backpack, canvasRoot, false);
        v.name = "BackpackScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        for (int i = 0; i < v.tabs.Length; i++)
        {
            var t = (Tab)i;
            v.tabs[i].onClick.AddListener(() => { tab = t; filter = Filter.All; Populate(); v.scroll.verticalNormalizedPosition = 1f; });
        }
        for (int i = 0; i < v.filters.Length; i++)
        {
            var f = (Filter)i;
            v.filters[i].onClick.AddListener(() => { filter = f; Populate(); v.scroll.verticalNormalizedPosition = 1f; });
        }
        PlayerInventory.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    // ================================================================ open / close

    public void Open()
    {
        tab = Tab.Resources;   // always opens on the first tab
        filter = Filter.All;
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Populate();
        v.scroll.verticalNormalizedPosition = 1f;
    }

    public void Close() => v.gameObject.SetActive(false);

    public void Tick() { }

    void OnChanged() { if (v != null && v.gameObject.activeSelf) Populate(); }

    public void Dispose() => PlayerInventory.Changed -= OnChanged;

    void StyleTabsAndFilters(PlayerInventory inv, GameCatalog cat)
    {
        for (int i = 0; i < v.tabs.Length; i++)
        {
            var t = (Tab)i;
            Chip(v.tabImages[i], v.tabLabels[i], t == tab);
            v.tabDots[i].SetActive(t == Tab.HeroShards ? cat.heroes.Any(h => h != null && inv.CanCombineHero(h.name))
                                 : t == Tab.SkillShards && cat.equipSkills.Any(s => s != null && inv.CanCombineSkill(s.name)));
        }
        v.filterRow.SetActive(tab != Tab.Resources);
        for (int i = 0; i < v.filters.Length; i++) Chip(v.filterImages[i], v.filterLabels[i], (Filter)i == filter);
    }

    void Chip(UnityEngine.UI.Image image, TMPro.TMP_Text label, bool on)
    {
        image.sprite = on ? v.chipOn : v.chipOff;
        label.color = on ? Ink : Cream;
    }

    // ================================================================ content

    struct Entry
    {
        public string id;
        public int shards;
        public bool unlocked, ready;
        public HeroDefinition hero;
        public SkillDefinition skill;
    }

    void Populate()
    {
        // as many columns as fit the panel (fewer on narrow screens)
        var grid = v.content.GetComponent<UnityEngine.UI.GridLayoutGroup>();
        float w = v.content.rect.width;
        if (w > 0f) grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt((w - grid.padding.horizontal + grid.spacing.x) / (CardW + grid.spacing.x)));
        var inv = PlayerInventory.Current;
        var cat = GameCatalog.Instance;
        v.coins.text = RewardItem.Short(inv.coins);
        if (v.gems != null) v.gems.text = RewardItem.Short(inv.gems);
        if (v.food != null) v.food.text = RewardItem.Short(inv.food);
        if (v.wood != null) v.wood.text = RewardItem.Short(inv.wood);
        if (v.stone != null)
        {
            v.stone.text = RewardItem.Short(inv.stone);
            v.stone.transform.parent.gameObject.SetActive(TownFeatures.IsUnlocked(TownFeatures.Quarry));
        }
        StyleTabsAndFilters(inv, cat);
        v.empty.gameObject.SetActive(false);
        int used = 0;

        if (tab == Tab.Resources)
        {
            v.caption.text = "Earn coins from battles and the Coin Mine · gems from deals, quests and events";
            var c = Card(used++, "coins");
            ShowIcon(c, UiTheme.Instance.coinIcon);
            c.cardName.text = "Coins";
            c.sub.text = "Summons and skills";
            c.countRoot.SetActive(true);
            c.countText.text = RewardItem.Short(inv.coins);
            var g = Card(used++, "gems");   // gems were missing from the list
            ShowIcon(g, UiTheme.Instance.gemIcon);
            g.cardName.text = "Gems";
            g.sub.text = "Speed-ups and shields";
            g.countRoot.SetActive(true);
            g.countText.text = RewardItem.Short(inv.gems);
            // Town resources (Stone once the Quarry opens)
            var res = new[] { (SaveSync.Currency.Food, "Food", "From the Farm"), (SaveSync.Currency.Wood, "Wood", "From the Lumber Mill"),
                              (SaveSync.Currency.Stone, "Stone", "From the Quarry") };
            foreach (var (cur, name, what) in res)
            {
                if (cur == SaveSync.Currency.Stone && !TownFeatures.IsUnlocked(TownFeatures.Quarry)) continue;
                var r = Card(used++, name.ToLowerInvariant());
                ShowIcon(r, UiTheme.Instance.ResourceIcon(cur));
                r.cardName.text = name;
                r.sub.text = what;
                r.countRoot.SetActive(true);
                r.countText.text = RewardItem.Short(inv.Amount(cur));
            }
            HideRest(used);
            return;
        }
        v.caption.text = $"{PlayerInventory.ShardsPerUnit} shards unlock it · extra shards are kept for star-ups";

        // only shard stacks: an unlocked hero/skill with no spare shards is not shown
        var entries = tab == Tab.HeroShards
            ? cat.heroes.Where(h => h != null && inv.HeroShards(h.name) > 0)
                        .Select(h => new Entry { id = "h:" + h.name, hero = h, shards = inv.HeroShards(h.name), unlocked = inv.OwnsHero(h.name), ready = inv.CanCombineHero(h.name) })
            : cat.equipSkills.Where(s => s != null && inv.SkillShards(s.name) > 0)
                             .Select(s => new Entry { id = "s:" + s.name, skill = s, shards = inv.SkillShards(s.name), unlocked = inv.OwnsSkill(s.name), ready = inv.CanCombineSkill(s.name) });

        var list = entries.Where(e => filter == Filter.All
                                   || (filter == Filter.Ready && e.ready)
                                   || (filter == Filter.Spare && e.unlocked)
                                   || (filter == Filter.Collecting && !e.unlocked && !e.ready))
                          .OrderByDescending(e => e.ready).ThenBy(e => e.unlocked).ThenByDescending(e => e.shards)
                          .ToList();

        if (list.Count == 0)
        {
            string what = tab == Tab.HeroShards ? "hero" : "skill";
            v.empty.text = filter == Filter.All ? $"No {what} shards yet.\nSummon at the Summon Shrine in the Town." : "Nothing here with this filter.";
            v.empty.gameObject.SetActive(true);
        }
        foreach (var e in list) ShardCard(Card(used++, e.id), e, inv);
        HideRest(used);
    }

    void ShardCard(ShardCardView c, Entry e, PlayerInventory inv)
    {
        var tapped = e;
        c.button.onClick.AddListener(() => { if (tapped.hero != null) OnHero?.Invoke(tapped.hero); else OnSkill?.Invoke(tapped.skill); });
        c.background.sprite = e.ready ? v.cardReady : v.cardNormal;
        if (c.shardMark != null) c.shardMark.SetActive(true);
        if (e.hero != null)
        {
            c.iconRoot.SetActive(false);
            c.avatar.gameObject.SetActive(true);
            c.avatar.Show(e.hero);
            c.avatar.SetPicked(e.ready);
            c.cardName.text = e.hero.displayName;
            c.sub.text = "Hero shards";
        }
        else
        {
            ShowIcon(c, null);
            SkillsScreen.SetIcon(c.icon, e.skill);
            c.cardName.text = e.skill.DisplayName;
            var col = SkillsScreen.ChipColor(e.skill);
            c.sub.text = $"<color=#{UiKit.Hex(col)}>{e.skill.type}</color> skill shards";
        }

        // the bottom slot: Combine when ready, the shard bar while collecting, "xN spare" once unlocked
        if (e.ready)
        {
            c.combine.gameObject.SetActive(true);
            c.combine.onClick.RemoveAllListeners();
            var entry = e;
            c.combine.onClick.AddListener(() => Combine(entry, inv));
        }
        else if (e.unlocked)
        {
            c.countRoot.SetActive(true);
            c.countText.text = $"x{e.shards} spare";
        }
        else
        {
            c.barRoot.SetActive(true);
            c.barCount.text = $"{e.shards}/{PlayerInventory.ShardsPerUnit}";
        }
        float fill = Mathf.Clamp01(e.shards / (float)PlayerInventory.ShardsPerUnit);
        // slide only when this card still shows the same stack (a new summon); otherwise show it as it is
        if (c.barRoot.activeSelf && shownId.TryGetValue(c, out var before) && before == e.id) c.bar.Value = fill;
        else c.bar.SetInstant(fill);
        shownId[c] = e.id;
    }

    void ShowIcon(ShardCardView c, Sprite sprite)
    {
        c.avatar.gameObject.SetActive(false);
        c.iconRoot.SetActive(true);
        if (sprite != null) { c.icon.sprite = sprite; c.icon.preserveAspect = true; }
        else c.icon.preserveAspect = false;
    }

    /// <summary>The pooled card at <paramref name="index"/>, reset to blank.</summary>
    ShardCardView Card(int index, string id)
    {
        while (pool.Count <= index)
        {
            var made = Object.Instantiate(UiScreens.Instance.shardCard, v.content, false);
            pool.Add(made);
        }
        var c = pool[index];
        c.name = id;
        c.gameObject.SetActive(true);
        c.background.sprite = v.cardNormal;
        if (c.shardMark != null) c.shardMark.SetActive(false);
        c.barRoot.SetActive(false);
        c.combine.gameObject.SetActive(false);
        c.countRoot.SetActive(false);
        if (shownId.TryGetValue(c, out var before) && before != id) shownId.Remove(c);
        c.button.onClick.RemoveAllListeners();
        return c;
    }

    void HideRest(int used)
    {
        for (int i = used; i < pool.Count; i++) pool[i].gameObject.SetActive(false);
    }

    void Combine(Entry e, PlayerInventory inv)
    {
        var at = (RectTransform)v.tabs[(int)tab].transform;   // the card may move or vanish once combined
        if (e.hero != null) { if (inv.CombineHero(e.hero.name)) v.callout.Say($"{e.hero.displayName} joins your heroes!", at); }
        else if (inv.CombineSkill(e.skill.name)) v.callout.Say($"{e.skill.DisplayName} is ready to equip!", at);
    }
}
