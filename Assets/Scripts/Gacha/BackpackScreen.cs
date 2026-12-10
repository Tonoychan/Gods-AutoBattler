using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Backpack: a full screen of what the player has collected from the gacha, with tabs along the top.
///   RESOURCES    - coins.
///   HERO SHARDS  - shard stacks per hero (x/10). COMBINE turns 10 shards into the hero.
///   SKILL SHARDS - shard stacks per equip skill, the same way.
/// Whole heroes and skills are not shown here (they get their own screen). A hero or skill already unlocked
/// only appears while it has spare shards, shown as a plain "x2" (kept for star-ups later).
/// Layout: the Backpack and ShardCard prefabs (Assets/UI/Prefabs); this class fills them in.
/// </summary>
public class BackpackScreen
{
    enum Tab { Resources, HeroShards, SkillShards }
    enum Filter { All, Collecting, Ready, Spare }

    const float CardW = 230f;

    // card looks: fill, border
    static readonly Color CollectFill = new Color(0.16f, 0.42f, 0.46f), CollectEdge = new Color(0.6f, 0.9f, 0.92f, 0.5f);
    static readonly Color ReadyFill = new Color(0.78f, 0.47f, 0.12f), ReadyEdge = new Color(1f, 0.88f, 0.4f);
    static readonly Color SpareFill = new Color(0.16f, 0.48f, 0.3f), SpareEdge = new Color(0.45f, 0.95f, 0.6f);

    readonly BackpackView v;
    Tab tab = Tab.HeroShards;
    Filter filter = Filter.All;
    float messageUntil;

    public bool IsOpen => v.gameObject.activeSelf;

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
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        v.message.text = "";
        Populate();
        v.scroll.verticalNormalizedPosition = 1f;
    }

    public void Close() => v.gameObject.SetActive(false);

    public void Tick()
    {
        if (v.message.text.Length > 0 && Time.unscaledTime > messageUntil) v.message.text = "";
    }

    void OnChanged() { if (v != null && v.gameObject.activeSelf) Populate(); }

    public void Dispose() => PlayerInventory.Changed -= OnChanged;

    void StyleTabsAndFilters(PlayerInventory inv, GameCatalog cat)
    {
        var theme = UiTheme.Instance;
        for (int i = 0; i < v.tabs.Length; i++)
        {
            var t = (Tab)i;
            v.tabs[i].image.sprite = t == tab ? theme.yellowSprite : theme.blueSprite;
            v.tabDots[i].SetActive(t == Tab.HeroShards ? cat.heroes.Any(h => h != null && inv.CanCombineHero(h.name))
                                 : t == Tab.SkillShards && cat.equipSkills.Any(s => s != null && inv.CanCombineSkill(s.name)));
        }
        v.filterRow.SetActive(tab != Tab.Resources);
        for (int i = 0; i < v.filters.Length; i++)
            v.filters[i].image.sprite = (Filter)i == filter ? theme.yellowSprite : theme.blueSprite;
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
        foreach (Transform child in v.content) Object.Destroy(child.gameObject);
        // as many columns as fit the panel (fewer on narrow screens)
        var grid = v.content.GetComponent<GridLayoutGroup>();
        float w = v.content.rect.width;
        if (w > 0f) grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt((w - grid.padding.horizontal + grid.spacing.x) / (CardW + grid.spacing.x)));
        var inv = PlayerInventory.Current;
        var cat = GameCatalog.Instance;
        v.coins.text = inv.coins.ToString("N0");
        StyleTabsAndFilters(inv, cat);
        v.empty.gameObject.SetActive(false);

        if (tab == Tab.Resources)
        {
            v.caption.text = "Earn coins from battles and the Coin Mine  ·  spend them on summons and upgrades";
            var c = Card(CollectFill, CollectEdge);
            c.picture.sprite = UiTheme.Instance.coinIcon;
            c.cardName.text = "Coins";
            c.sub.text = "Summons and upgrades";
            c.bigCount.text = $"<color=#ffe27a>{inv.coins:N0}</color>";
            return;
        }
        v.caption.text = $"{PlayerInventory.ShardsPerUnit} shards unlock it  ·  extra shards are kept for star-ups";

        // only shard stacks: an unlocked hero/skill with no spare shards is not shown
        var entries = tab == Tab.HeroShards
            ? cat.heroes.Where(h => h != null && inv.HeroShards(h.name) > 0)
                        .Select(h => new Entry { id = h.name, hero = h, shards = inv.HeroShards(h.name), unlocked = inv.OwnsHero(h.name), ready = inv.CanCombineHero(h.name) })
            : cat.equipSkills.Where(s => s != null && inv.SkillShards(s.name) > 0)
                             .Select(s => new Entry { id = s.name, skill = s, shards = inv.SkillShards(s.name), unlocked = inv.OwnsSkill(s.name), ready = inv.CanCombineSkill(s.name) });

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
            return;
        }
        foreach (var e in list) ShardCard(e, inv);
    }

    void ShardCard(Entry e, PlayerInventory inv)
    {
        var c = Card(e.ready ? ReadyFill : e.unlocked ? SpareFill : CollectFill, e.ready ? ReadyEdge : e.unlocked ? SpareEdge : CollectEdge);
        c.shardMark.SetActive(true);
        c.picture.sprite = e.hero != null ? e.hero.FaceSprite : e.skill.icon != null ? e.skill.icon : UiTheme.Instance.starIcon;
        c.cardName.text = (e.hero != null ? e.hero.displayName : e.skill.DisplayName) + " Shards";
        c.sub.text = e.ready ? $"<color=#8dff9a>{e.shards}/{PlayerInventory.ShardsPerUnit}  ·  ready!</color>"
                   : e.hero != null ? "Hero shards"
                   : $"<color=#{UiKit.Hex(FightTestController.TypeColor(e.skill.type))}>{e.skill.type}</color> skill shards";

        // the bottom slot: COMBINE when ready, the shard bar while collecting, "xN" for spare shards
        if (e.ready)
        {
            c.combine.gameObject.SetActive(true);
            c.combine.onClick.AddListener(() => Combine(e, inv));
        }
        else if (e.unlocked) c.bigCount.text = $"<color=#8dff9a>x{e.shards}</color>";
        else
        {
            c.barRoot.SetActive(true);
            c.bar.Value = Mathf.Clamp01(e.shards / (float)PlayerInventory.ShardsPerUnit);
            c.barCount.text = $"{e.shards}<color=#{UiKit.Hex(HyperColors.Muted)}>/{PlayerInventory.ShardsPerUnit}</color>";
        }
    }

    ShardCardView Card(Color fill, Color edge)
    {
        var c = Object.Instantiate(UiScreens.Instance.shardCard, v.content, false);
        c.background.color = fill;
        c.frame.color = edge;
        c.shardMark.SetActive(false);
        c.bigCount.text = "";
        c.barRoot.SetActive(false);
        c.combine.gameObject.SetActive(false);
        return c;
    }

    void Combine(Entry e, PlayerInventory inv)
    {
        if (e.hero != null) { if (inv.CombineHero(e.id)) Say($"{e.hero.displayName} joins your heroes!"); }
        else if (inv.CombineSkill(e.id)) Say($"{e.skill.DisplayName} is ready to equip!");
    }

    void Say(string msg)
    {
        v.message.text = msg;
        messageUntil = Time.unscaledTime + 3f;
    }
}
