using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// The Skills screen (S in the Town): every equip skill in a grid (filter by type) and, on the right, the selected
/// skill's details: type, trigger, effect, which hero carries it, and EQUIP ON HERO / MOVE TO HERO (a hero chooser:
/// tap one of a hero's two slots), UNEQUIP and UPGRADE (coins, levels 1-11).
/// Layout: the Skills, SkillCard and ChooserRow prefabs (Assets/UI/Prefabs); this class fills them in.
/// </summary>
public class SkillsScreen
{
    static readonly SkillType[] FilterTypes = { SkillType.None, SkillType.Assault, SkillType.Active, SkillType.Passive, SkillType.Command };
    const float CardW = 248f;

    readonly SkillsView v;
    readonly List<(string skill, SkillCardView card)> cards = new List<(string, SkillCardView)>();
    SkillType filter = SkillType.None;
    string selected;
    float messageUntil;
    SkillDefinition choosing;

    public bool IsOpen => v.gameObject.activeSelf;

    public SkillsScreen(UiKit ui, RectTransform canvasRoot)
    {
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
        v.chooserDim.onClick.AddListener(CloseChooser);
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
        v.message.text = "";
        Populate();
        v.gridScroll.verticalNormalizedPosition = 1f;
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

    public void Tick()
    {
        if (v.message.text.Length > 0 && Time.unscaledTime > messageUntil) v.message.text = "";
    }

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

    void Say(string msg)
    {
        v.message.text = msg;
        messageUntil = Time.unscaledTime + 2.5f;
    }

    // ================================================================ content

    static string HeroName(string id)
    {
        var h = GameCatalog.Instance.Hero(id);
        return h != null ? h.displayName : id;
    }

    void Populate()
    {
        // as many columns as fit the panel: wide phones get 5, 16:9 gets 4
        var grid = v.gridContent.GetComponent<GridLayoutGroup>();
        float w = v.gridContent.rect.width;
        if (w > 0f) grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt((w - grid.padding.horizontal + grid.spacing.x) / (CardW + grid.spacing.x)));

        // every equip skill in the game: the ones you have first, then the rest (dimmed, "not yet summoned")
        var inv = PlayerInventory.Current;
        var all = GameCatalog.Instance.equipSkills.Where(s => s != null).ToList();
        v.count.text = $"{all.Count(s => inv.OwnsSkill(s.name))} / {all.Count} unlocked";
        var t = UiTheme.Instance;
        for (int i = 0; i < v.filters.Length && i < FilterTypes.Length; i++)
            v.filters[i].GetComponent<Image>().sprite = FilterTypes[i] == filter ? t.yellowSprite : t.blueSprite;

        var list = all.Where(s => filter == SkillType.None || s.type == filter)
                      .OrderByDescending(s => inv.OwnsSkill(s.name)).ThenBy(s => s.type).ThenBy(s => s.DisplayName).ToList();
        if (list.Count == 0) selected = null;
        else if (selected == null || list.All(s => s.name != selected)) selected = list[0].name;

        foreach (Transform c in v.gridContent) Object.Destroy(c.gameObject);
        cards.Clear();
        foreach (var s in list) cards.Add((s.name, Card(s, inv.OwnsSkill(s.name), inv.SkillShards(s.name))));
        ShowSelected();
    }

    SkillCardView Card(SkillDefinition s, bool owned, int shards)
    {
        var c = Object.Instantiate(UiScreens.Instance.skillCard, v.gridContent, false);
        c.name = s.name;
        c.button.onClick.AddListener(() => { selected = s.name; ShowSelected(); });
        c.background.color = owned ? Color.white : new Color(0.62f, 0.68f, 0.7f);
        SetIcon(c.icon, s, owned);
        c.skillName.text = s.DisplayName;
        c.skillName.color = owned ? Color.white : HyperColors.Muted;
        c.type.text = TypeName(s);
        c.type.color = TypeColor(s);

        var owner = owned ? PlayerLoadouts.Current.OwnerOf(s.name) : null;
        c.ownerText.text = !owned ? (shards > 0 ? $"Not summoned · {shards}/{PlayerInventory.ShardsPerUnit}" : "Not yet summoned")
                         : owner != null ? "On " + HeroName(owner) : "Not equipped";
        c.ownerText.color = owner != null ? HyperColors.Title : Color.white;
        c.ownerPill.color = owner != null ? new Color(1f, 0.75f, 0.2f, 0.35f) : new Color(0f, 0f, 0f, 0.3f);
        return c;
    }

    /// <summary>The skill's icon (greyed out if you don't have it).</summary>
    public static void SetIcon(Image img, SkillDefinition s, bool owned = true)
    {
        img.sprite = s != null && s.icon != null ? s.icon : UiTheme.Instance.starIcon;
        img.color = owned ? Color.white : new Color(0.38f, 0.42f, 0.45f);
    }

    void ShowSelected()
    {
        foreach (var (skill, card) in cards) card.selection.SetActive(skill == selected);
        var s = GameCatalog.Instance.Skill(selected);
        v.detailRoot.SetActive(s != null);
        v.emptyHint.SetActive(s == null);
        if (s == null) return;

        var inv = PlayerInventory.Current;
        bool owned = inv.OwnsSkill(s.name);
        SetIcon(v.detailIcon, s, owned);
        v.detailName.text = s.DisplayName;
        v.detailName.color = owned ? HyperColors.Title : HyperColors.Muted;
        int lvl = PlayerHeroes.Current.SkillLevel(s.name);
        v.detailInfo.text = $"<color=#{UiKit.Hex(HyperColors.Muted)}>Skill type:</color> <color=#{UiKit.Hex(TypeColor(s))}>{TypeName(s)}</color>\n" +
                            $"<color=#{UiKit.Hex(HyperColors.Muted)}>Trigger:</color> {Trigger(s)}\n" +
                            $"<color=#{UiKit.Hex(HyperColors.Muted)}>Skill level:</color> {lvl} / {Progression.MaxSkillLevel}   " +
                            $"<color=#{UiKit.Hex(HyperColors.Title)}><size=85%>{SkillScaler.LevelBonus(lvl)}</size></color>";
        v.detailEffect.text = Effect(owned ? SkillScaler.ForPlayer(s) : s);

        if (!owned)
        {
            int shards = inv.SkillShards(s.name);
            v.ownerText.text = shards > 0 ? $"Not yet summoned   <color=#{UiKit.Hex(HyperColors.Muted)}>{shards}/{PlayerInventory.ShardsPerUnit} shards</color>"
                                          : $"Not yet summoned   <color=#{UiKit.Hex(HyperColors.Muted)}>Summon it at the Summon Shrine</color>";
            v.equip.gameObject.SetActive(false);
            v.unequip.gameObject.SetActive(false);
            v.upgrade.gameObject.SetActive(true);
            v.upgrade.GetComponent<Image>().sprite = UiTheme.Instance.greySprite;
            v.upgradeLabel.text = "NOT YET SUMMONED";
            return;
        }

        var owner = PlayerLoadouts.Current.OwnerOf(s.name);
        v.ownerText.text = owner != null ? $"<color=#{UiKit.Hex(HyperColors.Muted)}>Equipped on</color>   <color=#{UiKit.Hex(HyperColors.Title)}>{HeroName(owner)}</color>"
                                         : $"<color=#{UiKit.Hex(HyperColors.Muted)}>Equipped on</color>   No hero";
        v.equip.gameObject.SetActive(true);
        v.equipLabel.text = owner != null ? "MOVE TO HERO" : "EQUIP ON HERO";
        v.unequip.gameObject.SetActive(owner != null);
        v.upgrade.gameObject.SetActive(true);
        v.upgrade.GetComponent<Image>().sprite = UiTheme.Instance.orangeSprite;
        v.upgradeLabel.text = lvl >= Progression.MaxSkillLevel ? "MAX LEVEL" : $"UPGRADE · {Progression.SkillUpgradeCost(lvl)}";
    }

    void Unequip()
    {
        var s = GameCatalog.Instance.Skill(selected);
        var owner = s != null ? PlayerLoadouts.Current.OwnerOf(s.name) : null;
        if (owner == null) return;
        for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
            if (PlayerLoadouts.Current.Get(owner, i) == s.name) PlayerLoadouts.Current.Set(owner, i, null);
        Say($"{s.DisplayName} unequipped from {HeroName(owner)}");
    }

    void Upgrade()
    {
        var s = GameCatalog.Instance.Skill(selected);
        if (s == null) return;
        if (!PlayerInventory.Current.OwnsSkill(s.name)) { Say("Summon this skill, or combine 10 shards in the Backpack"); return; }
        int lvl = PlayerHeroes.Current.SkillLevel(s.name);
        if (lvl >= Progression.MaxSkillLevel) { Say("Already at the max level"); return; }
        if (!PlayerHeroes.Current.UpgradeSkill(s.name)) { Say($"Need {Progression.SkillUpgradeCost(lvl)} coins ({PlayerInventory.Current.coins} now)"); return; }
        Say($"{s.DisplayName} is now level {lvl + 1}");
        ShowSelected();
    }

    // ================================================================ hero chooser

    void OpenChooser(SkillDefinition s)
    {
        if (!PlayerInventory.Current.OwnedHeroes(GameCatalog.Instance).Any()) { Say("You have no heroes yet: summon some at the Summon Shrine"); return; }
        choosing = s;
        v.chooserTitle.text = $"Equip {s.DisplayName} on…";
        FillChooser();
        v.chooser.SetActive(true);
        v.chooser.transform.SetAsLastSibling();
        v.chooserScroll.verticalNormalizedPosition = 1f;
    }

    void FillChooser()
    {
        foreach (Transform c in v.chooserContent) Object.Destroy(c.gameObject);
        var cat = GameCatalog.Instance;
        var team = PlayerLineup.Load();
        var loadouts = PlayerLoadouts.Current;
        var heroes = PlayerInventory.Current.OwnedHeroes(cat)
                                    .OrderByDescending(h => team.Of(h.name) != null).ThenBy(h => h.displayName);
        var t = UiTheme.Instance;
        foreach (var h in heroes)
        {
            var row = Object.Instantiate(UiScreens.Instance.chooserRow, v.chooserContent, false);
            row.name = h.name;
            row.face.sprite = h.FaceSprite;
            row.heroName.text = h.displayName;
            row.inTeam.SetActive(team.Of(h.name) != null);
            for (int i = 0; i < row.slots.Length && i < SkillLoadout.EquipSlotCount; i++)
            {
                int slot = i;
                var hero = h;
                var cur = cat.Skill(loadouts.Get(h.name, slot));
                bool here = cur != null && choosing != null && cur.name == choosing.name;
                row.slots[i].GetComponent<Image>().sprite = here ? t.yellowSprite : cur != null ? t.blueSprite : t.greySprite;
                row.slotLabels[i].text = $"<size=70%>Slot {slot + 2}</size>\n" + (cur != null ? cur.DisplayName : "Empty");
                row.slotHere[i].SetActive(here);
                row.slots[i].onClick.AddListener(() => PutInSlot(hero, slot));
            }
        }
    }

    void PutInSlot(HeroDefinition h, int slot)
    {
        if (choosing == null) return;
        PlayerLoadouts.Current.Set(h.name, slot, choosing.name);
        Say($"{choosing.DisplayName} equipped on {h.displayName}");
        CloseChooser();
    }
}
