using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// The Skills screen (S in the Town): every equip skill in a grid (filter by type) and, on the right, the selected
/// skill's details: type, trigger, level (bar), effect, which hero carries it, and EQUIP / MOVE (a hero chooser:
/// tap one of a hero's two slots), UNEQUIP and UPGRADE (one level at a time: skill shards and coins, levels 1-11).
/// Layout: the Skills, SkillCard and ChooserRow prefabs (Tools > UI > Parchment > Rebuild Skills Screen); this class
/// fills them in. Cards and chooser rows are reused across refreshes, never destroyed and rebuilt.
/// </summary>
public class SkillsScreen
{
    static readonly SkillType[] FilterTypes = { SkillType.None, SkillType.Assault, SkillType.Active, SkillType.Passive, SkillType.Command };

    readonly SkillsView v;
    readonly RectTransform canvas;
    readonly List<SkillCardView> cards = new List<SkillCardView>();
    readonly List<string> cardSkills = new List<string>();
    readonly List<ChooserRowView> rows = new List<ChooserRowView>();
    SkillType filter = SkillType.None;
    string selected;
    SkillDefinition choosing;
    string barSkill;   // the skill the level bar last showed

    public bool IsOpen => v.gameObject.activeSelf;
    /// <summary>The tutorial points at these: Upgrade (Combine for a skill not owned yet) and Back.</summary>
    public RectTransform UpgradeButton => (RectTransform)v.upgrade.transform;
    /// <summary>A skill's card in the grid (the tutorial lights it), or null.</summary>
    public RectTransform Tile(string skill) => v.gridContent.Find(skill) as RectTransform;
    public RectTransform BackButton => (RectTransform)v.back.transform;
    public void PressUpgrade() => Upgrade();

    public SkillsScreen(UiKit ui, RectTransform canvasRoot)
    {
        canvas = canvasRoot;
        v = Object.Instantiate(UiScreens.Instance.skills, canvasRoot, false);
        v.name = "SkillsScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        for (int i = 0; i < v.filters.Length && i < FilterTypes.Length; i++)
        {
            var type = FilterTypes[i];
            v.filters[i].onClick.AddListener(() => { filter = type; Populate(); v.gridScroll.verticalNormalizedPosition = 1f; });
        }
        v.equip.onClick.AddListener(() => { var s = GameCatalog.Instance.Skill(selected); if (s != null) OpenChooser(s); });
        v.unequip.onClick.AddListener(Unequip);
        v.upgrade.onClick.AddListener(Upgrade);
        v.chooserClose.onClick.AddListener(CloseChooser);
        v.chooser.SetActive(false);

        PlayerInventory.Changed += OnChanged;
        PlayerLoadouts.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    // ================================================================ open / close

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        v.callout.Hide();
        Populate();
        v.gridScroll.verticalNormalizedPosition = 1f;
    }

    /// <summary>Opens with <paramref name="skill"/> selected (all types shown) and scrolled into view.</summary>
    public void OpenSkill(string skill)
    {
        filter = SkillType.None;
        selected = skill;
        Open();
        Canvas.ForceUpdateCanvases();
        int index = cardSkills.IndexOf(skill);
        var grid = v.gridContent.GetComponent<UnityEngine.UI.GridLayoutGroup>();
        int cols = Mathf.Max(1, grid.constraintCount), rows = Mathf.CeilToInt(cardSkills.Count / (float)cols);
        if (index >= 0 && rows > 1) v.gridScroll.verticalNormalizedPosition = 1f - Mathf.Clamp01((index / cols) / (float)(rows - 1));
    }

    public void Close()
    {
        CloseChooser();
        v.gameObject.SetActive(false);
    }

    /// <summary>Esc: closes the hero chooser first, then the screen.</summary>
    public void Back()
    {
        if (v.chooser.activeSelf) CloseChooser();
        else Close();
    }

    void CloseChooser() => v.chooser.SetActive(false);

    public void Tick() { }

    void OnChanged()
    {
        if (v == null || !v.gameObject.activeSelf) return;
        Populate();
        if (v.chooser.activeSelf) FillChooser();
    }

    public void Dispose()
    {
        PlayerInventory.Changed -= OnChanged;
        PlayerLoadouts.Changed -= OnChanged;
    }

    void Say(string msg, Component at = null) => v.callout.Say(msg, at != null ? (RectTransform)at.transform : null);

    // ================================================================ content

    static string HeroName(string id)
    {
        var h = GameCatalog.Instance.Hero(id);
        return h != null ? h.displayName : id;
    }

    /// <summary>The type chip colour: the type's colour darkened so white text reads on it.</summary>
    /// <summary>The type colour darkened for a white-text chip on parchment.</summary>
    public static Color ChipColor(SkillDefinition s) => Color.Lerp(TypeColor(s), new Color(0.23f, 0.16f, 0.12f), 0.35f);

    void Populate()
    {
        // as many columns as fit the panel: 16:9 gets 5, wide phones more
        var grid = v.gridContent.GetComponent<GridLayoutGroup>();
        float w = v.gridContent.rect.width;
        if (w > 0f) grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt((w - grid.padding.horizontal + grid.spacing.x) / (grid.cellSize.x + grid.spacing.x)));

        // every equip skill in the game: the ones you have first, then the rest (locked)
        var inv = PlayerInventory.Current;
        var all = LiveGameData.FilterSkills(GameCatalog.Instance.equipSkills.Where(s => s != null)).ToList();
        v.count.text = $"{all.Count(s => inv.OwnsSkill(s.name))} / {all.Count} unlocked";
        for (int i = 0; i < v.filters.Length && i < FilterTypes.Length; i++)
        {
            bool on = FilterTypes[i] == filter;
            v.filterImages[i].sprite = on ? v.chipOn : v.chipOff;
            v.filterLabels[i].color = on ? new Color(0.23f, 0.16f, 0.12f) : new Color(0.91f, 0.84f, 0.73f);
        }

        var list = all.Where(s => filter == SkillType.None || s.type == filter)
                      .OrderByDescending(s => inv.CanCombineSkill(s.name)).ThenByDescending(s => inv.OwnsSkill(s.name)).ThenBy(s => s.type).ThenBy(s => LiveGameData.DisplayName(s)).ToList();
        if (list.Count == 0) selected = null;
        else if (selected == null || list.All(s => s.name != selected)) selected = list[0].name;

        // reuse the cards: a refresh only rewrites them (no flicker under the cursor)
        while (cards.Count < list.Count)
        {
            var c = Object.Instantiate(UiScreens.Instance.skillCard, v.gridContent, false);
            int index = cards.Count;
            c.button.onClick.AddListener(() => { if (index < cardSkills.Count) { selected = cardSkills[index]; ShowSelected(); } });
            cards.Add(c);
        }
        cardSkills.Clear();
        for (int i = 0; i < cards.Count; i++)
        {
            bool used = i < list.Count;
            if (cards[i].gameObject.activeSelf != used) cards[i].gameObject.SetActive(used);
            if (!used) continue;
            var s = list[i];
            cardSkills.Add(s.name);
            FillCard(cards[i], s, inv.OwnsSkill(s.name), inv.SkillShards(s.name));
        }
        ShowSelected();
    }

    void FillCard(SkillCardView c, SkillDefinition s, bool owned, int shards)
    {
        c.name = s.name;
        c.background.color = owned ? Color.white : new Color(0.86f, 0.82f, 0.76f);
        SetIcon(c.icon, s, owned);
        c.skillName.text = LiveGameData.DisplayName(s);
        c.skillName.color = owned ? new Color(0.23f, 0.16f, 0.12f) : new Color(0.42f, 0.32f, 0.25f);
        c.type.text = TypeName(s);
        c.typeChip.color = ChipColor(s);
        bool ready = !owned && PlayerInventory.Current.CanCombineSkill(s.name);
        c.locked.SetActive(!owned);
        var lockLabel = c.locked.GetComponentInChildren<TMPro.TMP_Text>(true);
        if (lockLabel != null) lockLabel.text = ready ? "Combine" : "Locked";
        if (c.upBadge != null) c.upBadge.SetActive((owned && PlayerHeroes.Current.CanUpgradeSkill(s.name)) || ready);

        var owner = owned ? PlayerLoadouts.Current.OwnerOf(s.name) : null;
        c.owner.gameObject.SetActive(owner != null);
        if (owner != null) c.owner.Show(GameCatalog.Instance.Hero(owner));
        c.sub.text = owned ? $"Lv {PlayerHeroes.Current.SkillLevel(s.name)}"
                   : ready ? $"<color=#2E8B3E>{shards}/{PlayerInventory.ShardsPerUnit} · Combine</color>"
                   : shards > 0 ? $"{shards}/{PlayerInventory.ShardsPerUnit} shards" : "Not summoned";
    }

    /// <summary>The skill's icon (greyed out if you don't have it).</summary>
    public static void SetIcon(Image img, SkillDefinition s, bool owned = true)
    {
        img.sprite = s != null && s.icon != null ? s.icon : UiTheme.Instance.starIcon;
        img.color = owned ? Color.white : new Color(0.45f, 0.45f, 0.45f);
    }

    void ShowSelected()
    {
        for (int i = 0; i < cardSkills.Count; i++) cards[i].selection.SetActive(cardSkills[i] == selected);
        var s = GameCatalog.Instance.Skill(selected);
        v.detailRoot.SetActive(s != null);
        v.emptyHint.SetActive(s == null);
        if (s == null) return;

        var inv = PlayerInventory.Current;
        bool owned = inv.OwnsSkill(s.name);
        SetIcon(v.detailIcon, s, owned);
        v.detailName.text = LiveGameData.DisplayName(s);
        v.typeText.text = TypeName(s);
        v.typeChip.color = ChipColor(s);
        v.trigger.text = Trigger(s);
        int lvl = PlayerHeroes.Current.SkillLevel(s.name);
        int max = Progression.MaxSkillLevel;
        int shardsHave = inv.SkillShards(s.name), shardsNeed = PlayerInventory.ShardsPerUnit;
        // owned: the level (the bar slides after an upgrade); locked: progress towards combining its shards
        v.levelText.text = owned ? $"Level {lvl} / {max}" : $"Shards {shardsHave} / {shardsNeed}";
        v.bonusText.text = owned ? SkillScaler.LevelBonus(lvl) : shardsHave >= shardsNeed ? "Ready: tap Combine" : $"Collect {shardsNeed} shards to combine it";
        float fill = owned ? (float)lvl / max : Mathf.Clamp01((float)shardsHave / shardsNeed);
        if (barSkill == s.name) v.levelBar.Value = fill;   // the same skill levelled up: slide
        else v.levelBar.SetInstant(fill);                  // another skill picked: just show its level
        barSkill = s.name;
        v.detailEffect.text = Effect(s);

        var owner = owned ? PlayerLoadouts.Current.OwnerOf(s.name) : null;
        v.ownerFace.gameObject.SetActive(owner != null);
        v.ownerNone.SetActive(owner == null);
        if (owner != null) v.ownerFace.Show(GameCatalog.Instance.Hero(owner));

        if (!owned)
        {
            int shards = inv.SkillShards(s.name);
            v.ownerText.text = shards > 0 ? $"Not summoned yet · {shards}/{PlayerInventory.ShardsPerUnit} shards"
                                          : "Not summoned yet. Find it at the Summon Shrine.";
            v.equip.gameObject.SetActive(false);
            v.unequip.gameObject.SetActive(false);
            if (inv.CanCombineSkill(s.name)) SetUpgrade(true, "Combine", 0, 0, 0);
            else SetUpgrade(false, "Locked", 0, 0, 0);
            return;
        }

        v.ownerText.text = owner != null ? $"Equipped on <color=#9A5A12>{HeroName(owner)}</color>" : "Not equipped on any hero";
        v.equip.gameObject.SetActive(true);
        v.equipLabel.text = owner != null ? "Move" : "Equip";
        v.unequip.gameObject.SetActive(owner != null);
        if (lvl >= max) SetUpgrade(false, "Max level", 0, 0, 0);
        else
        {
            int shardCost = Progression.SkillShardCost(lvl);
            bool can = shardsHave >= shardCost && inv.coins >= Progression.SkillUpgradeCost(lvl);
            SetUpgrade(can, "Upgrade", Progression.SkillUpgradeCost(lvl), shardsHave, shardCost);
        }
    }

    void SetUpgrade(bool affordable, string label, int coins, int shardsHave, int shardsNeed)
    {
        bool showCost = shardsNeed > 0;
        v.upgradeImage.sprite = affordable ? v.upgradeOn : v.upgradeOff;
        v.upgradeLabel.text = label;
        v.upgradeCoin.SetActive(showCost);
        if (!showCost) return;
        var cost = v.upgradeCoin.GetComponentInChildren<TMPro.TMP_Text>();
        if (cost == null) return;
        cost.text = $"{RewardItem.Short(coins)} · {shardsHave}/{shardsNeed} shards";
        cost.enableAutoSizing = true;
        cost.fontSizeMin = 14;
        cost.fontSizeMax = 28;
    }

    void Unequip()
    {
        var s = GameCatalog.Instance.Skill(selected);
        var owner = s != null ? PlayerLoadouts.Current.OwnerOf(s.name) : null;
        if (owner == null) return;
        for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
            if (PlayerLoadouts.Current.Get(owner, i) == s.name) PlayerLoadouts.Current.Set(owner, i, null);
        Say($"Unequipped from {HeroName(owner)}", v.unequip);
    }

    void Upgrade()
    {
        var s = GameCatalog.Instance.Skill(selected);
        if (s == null) return;
        if (!PlayerInventory.Current.OwnsSkill(s.name))
        {
            if (PlayerInventory.Current.CombineSkill(s.name)) { Say($"{s.DisplayName} is ready to equip!", v.upgrade); Populate(); }
            else Say($"Summon it, or collect {PlayerInventory.ShardsPerUnit} shards to combine it", v.upgrade);
            return;
        }
        int lvl = PlayerHeroes.Current.SkillLevel(s.name);
        if (lvl >= Progression.MaxSkillLevel) { Say("Already at the max level", v.upgrade); return; }
        int shardCost = Progression.SkillShardCost(lvl);
        int have = PlayerInventory.Current.SkillShards(s.name);
        if (have < shardCost) { Say($"Need {shardCost} shards to upgrade ({have} now)", v.upgrade); return; }
        int coins = Progression.SkillUpgradeCost(lvl);
        if (!Gems.EnsureCoins(coins, canvas, () => Upgrade())) return;
        if (!PlayerHeroes.Current.UpgradeSkill(s.name)) { Say($"Need {RewardItem.Short(coins)} coins", v.upgrade); return; }
        Say($"{s.DisplayName} is now level {lvl + 1}", v.upgrade);
        Populate();   // shard and coin spends refresh before the level is saved, so draw the new level here
    }

    // ================================================================ hero chooser

    void OpenChooser(SkillDefinition s)
    {
        if (!PlayerInventory.Current.OwnedHeroes(GameCatalog.Instance).Any()) { Say("You have no heroes yet: summon some first", v.equip); return; }
        choosing = s;
        v.chooserTitle.text = $"Equip {s.DisplayName} on…";
        FillChooser();
        v.chooser.SetActive(true);
        v.chooser.transform.SetAsLastSibling();
        v.chooserScroll.verticalNormalizedPosition = 1f;
    }

    void FillChooser()
    {
        var cat = GameCatalog.Instance;
        var team = PlayerLineup.Load();
        var loadouts = PlayerLoadouts.Current;
        var heroes = PlayerInventory.Current.OwnedHeroes(cat)
                                    .OrderByDescending(h => team.Of(h.name) != null).ThenBy(h => h.displayName).ToList();
        while (rows.Count < heroes.Count)
        {
            var row = Object.Instantiate(UiScreens.Instance.chooserRow, v.chooserContent, false);
            int index = rows.Count;
            for (int i = 0; i < row.slots.Length; i++)
            {
                int slot = i;
                row.slots[i].onClick.AddListener(() => PutInSlot(index, slot));
            }
            rows.Add(row);
        }
        chooserHeroes.Clear();
        for (int r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            bool used = r < heroes.Count;
            if (row.gameObject.activeSelf != used) row.gameObject.SetActive(used);
            if (!used) continue;
            var h = heroes[r];
            chooserHeroes.Add(h);
            row.name = h.name;
            row.face.Show(h);
            row.heroName.text = h.displayName;
            row.inTeam.SetActive(team.Of(h.name) != null);
            for (int i = 0; i < row.slots.Length && i < SkillLoadout.EquipSlotCount; i++)
            {
                var cur = cat.Skill(loadouts.Get(h.name, i));
                bool here = cur != null && choosing != null && cur.name == choosing.name;
                row.slotImages[i].sprite = here ? row.slotThis : cur != null ? row.slotUsed : row.slotEmpty;
                row.slotIcons[i].transform.parent.gameObject.SetActive(cur != null);
                if (cur != null) SetIcon(row.slotIcons[i], cur);
                var lt = (RectTransform)row.slotLabels[i].transform;
                lt.offsetMin = new Vector2(cur != null ? 96f : 20f, lt.offsetMin.y);
                row.slotLabels[i].text = $"<size=75%><color=#6B5240>Slot {i + 2}</color></size>\n" + (cur != null ? cur.DisplayName : "Empty");
                row.slotHere[i].SetActive(here);
            }
        }
    }

    readonly List<HeroDefinition> chooserHeroes = new List<HeroDefinition>();

    void PutInSlot(int heroIndex, int slot)
    {
        if (choosing == null || heroIndex >= chooserHeroes.Count) return;
        var h = chooserHeroes[heroIndex];
        var skill = choosing;
        PlayerLoadouts.Current.Set(h.name, slot, skill.name);
        CloseChooser();
        Say($"Equipped on {h.displayName}", v.equip);
    }
}
