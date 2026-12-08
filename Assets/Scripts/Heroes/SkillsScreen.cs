using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// The Skills screen (S in the Town): your unlocked equip skills in a grid (filter by type) and, on the right, the
/// selected skill's details: type, trigger, effect, which hero carries it, and EQUIP ON HERO / MOVE TO HERO
/// (a hero chooser: tap one of a hero's two slots), UNEQUIP and UPGRADE (coins, levels 1-11).
/// </summary>
public class SkillsScreen
{
    const float CardW = 248, CardH = 290;
    const float GridHover = 1.03f;    // gentle, so a hovered card and its gold frame stay inside the scroll area

    readonly UiKit ui;
    readonly RectTransform root, grid, detailCard, actions, chooserList;
    readonly ScrollRect gridScroll, chooserScroll;
    readonly TMP_Text countLabel, detailName, detailInfo, detailEffect, ownerText, message, chooserTitle;
    readonly GameObject detailRoot, emptyHint, chooser;
    readonly List<(SkillType type, (Image bg, TMP_Text label) chip)> filters = new List<(SkillType, (Image, TMP_Text))>();
    readonly List<(string skill, Image frame)> cards = new List<(string, Image)>();
    RectTransform detailGem;
    SkillType filter = SkillType.None;
    string selected;
    float messageUntil;

    public bool IsOpen => root.gameObject.activeSelf;

    public SkillsScreen(UiKit ui, RectTransform canvasRoot)
    {
        this.ui = ui;
        root = UiKit.Make("SkillsScreen", canvasRoot);
        UiKit.Stretch(root);
        UiKit.Img(root, null, ScreenBg);
        SummonArt.Deco(root, "Glow", SummonArt.Glow, new Color(0.42f, 0.24f, 0.85f, 0.55f), new Vector2(2200f, 1500f), new Vector2(-200f, 120f));

        BackButton(root, Close);
        ScreenTitle(ui, root, "SKILLS");
        countLabel = ui.Text(root, "", 24, Gold, TextAlignmentOptions.Left, true);
        At(countLabel.rectTransform, TopLeft, new Vector2(370f, -44f), new Vector2(300f, 44f));

        var chips = At(UiKit.Make("Filters", root), TopRight, new Vector2(-36f, -36f), new Vector2(820f, 56f));
        var ch = chips.gameObject.AddComponent<HorizontalLayoutGroup>();
        ch.spacing = 10;
        ch.childAlignment = TextAnchor.MiddleRight;
        ch.childControlWidth = ch.childControlHeight = true;
        ch.childForceExpandWidth = ch.childForceExpandHeight = false;
        foreach (var t in new[] { SkillType.None, SkillType.Assault, SkillType.Active, SkillType.Passive, SkillType.Command })
        {
            var type = t;
            var chip = Chip(ui, chips, t == SkillType.None ? "All" : t.ToString(), t == SkillType.None ? 110f : 160f, 54f,
                            () => { filter = type; Populate(); gridScroll.verticalNormalizedPosition = 1f; });
            filters.Add((t, chip));
        }

        // ---------------------------------------------------------------- grid (left)
        var left = UiKit.Make("Grid", root);
        left.anchorMin = new Vector2(0f, 0f);
        left.anchorMax = new Vector2(1f, 1f);
        left.offsetMin = new Vector2(36f, 36f);
        left.offsetMax = new Vector2(-760f, -126f);
        Rounded(left, PanelFill, 22f);
        var area = UiKit.Make("Area", left);
        UiKit.Stretch(area, 20, 20, 20, 20);
        grid = UiKit.ScrollArea(area, false, out gridScroll);
        var g = grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(CardW, CardH);
        g.spacing = new Vector2(18f, 18f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 4;
        g.padding = new RectOffset(12, 12, 12, 12);   // room for the hover grow + gold frame
        g.childAlignment = TextAnchor.UpperCenter;      // leftover width splits evenly on both sides
        grid.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // ---------------------------------------------------------------- detail (right)
        var panel = UiKit.Make("Detail", root);
        panel.anchorMin = new Vector2(1f, 0f);
        panel.anchorMax = new Vector2(1f, 1f);
        panel.pivot = new Vector2(1f, 0.5f);
        panel.offsetMin = new Vector2(-740f, 36f);
        panel.offsetMax = new Vector2(-36f, -126f);
        Rounded(panel, new Color(0.15f, 0.09f, 0.32f, 1f), 24f);
        Frame(panel, new Color(1f, 0.82f, 0.48f, 0.55f), 24f);

        emptyHint = ui.Text(panel, "No skills yet.\nSummon at the Summon Shrine in the Town.", 26, Lilac, TextAlignmentOptions.Center).gameObject;
        UiKit.Stretch((RectTransform)emptyHint.transform, 40, 40, 40, 40);

        var d = UiKit.Make("Content", panel);
        UiKit.Stretch(d);
        detailRoot = d.gameObject;
        detailCard = At(UiKit.Make("Card", d), TopLeft, new Vector2(30f, -30f), new Vector2(200f, 250f));
        Rounded(detailCard, new Color(0.23f, 0.13f, 0.47f), 20f);
        Frame(detailCard, Gold, 20f);
        detailName = ui.Text(d, "", 38, TitleGold, TextAlignmentOptions.TopLeft, true);
        At(detailName.rectTransform, TopLeft, new Vector2(258f, -34f), new Vector2(430f, 96f));
        detailName.textWrappingMode = TextWrappingModes.Normal;
        detailInfo = ui.Text(d, "", 22, Color.white, TextAlignmentOptions.TopLeft);
        At(detailInfo.rectTransform, TopLeft, new Vector2(258f, -136f), new Vector2(430f, 140f));
        detailInfo.textWrappingMode = TextWrappingModes.Normal;
        detailInfo.lineSpacing = 8f;

        var box = At(UiKit.Make("Effect", d), TopLeft, new Vector2(30f, -304f), new Vector2(644f, 250f));
        detailEffect = EffectBox(ui, box);

        var owner = At(UiKit.Make("Owner", d), TopLeft, new Vector2(30f, -572f), new Vector2(644f, 62f));
        Rounded(owner, new Color(1f, 1f, 1f, 0.07f), 14f);
        ownerText = ui.Text(owner, "", 24, Color.white, TextAlignmentOptions.Left);
        UiKit.Stretch(ownerText.rectTransform, 20, 0, 20, 3);
        var rule = ui.Text(d, "Each skill can be equipped on one hero at a time. Equipping it on another hero moves it.", 19, Lilac, TextAlignmentOptions.TopLeft);
        At(rule.rectTransform, TopLeft, new Vector2(32f, -650f), new Vector2(640f, 60f));
        rule.textWrappingMode = TextWrappingModes.Normal;

        actions = At(UiKit.Make("Actions", d), BottomLeft, new Vector2(30f, 28f), new Vector2(644f, 72f));
        var ah = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
        ah.spacing = 14;
        ah.childControlWidth = ah.childControlHeight = true;
        ah.childForceExpandWidth = true;
        ah.childForceExpandHeight = true;

        message = ui.Text(root, "", 26, new Color(1f, 0.85f, 0.55f), TextAlignmentOptions.Center, true);
        At(message.rectTransform, Bottom, new Vector2(0f, 4f), new Vector2(1200f, 36f));
        message.outlineWidth = 0.2f;
        message.outlineColor = Ink;

        // ---------------------------------------------------------------- hero chooser
        var co = UiKit.Make("HeroChooser", canvasRoot);
        UiKit.Stretch(co);
        var dim = UiKit.Img(co, null, new Color(0.03f, 0.01f, 0.09f, 0.75f));
        var dimBtn = co.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.targetGraphic = dim;
        dimBtn.onClick.AddListener(CloseChooser);
        chooser = co.gameObject;
        var win = At(UiKit.Make("Window", co), Center, Vector2.zero, new Vector2(1100f, 860f));
        Rounded(win, new Color(0.15f, 0.09f, 0.32f, 1f), 28f);
        Frame(win, new Color(1f, 0.82f, 0.48f, 0.6f), 28f);
        win.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
        chooserTitle = ui.Text(win, "", 36, TitleGold, TextAlignmentOptions.Center, true);
        At(chooserTitle.rectTransform, Top, new Vector2(0f, -24f), new Vector2(900f, 52f));
        var sub = ui.Text(win, "Tap the slot to put it in. Whatever was there goes back to your skills.", 20, Lilac, TextAlignmentOptions.Center);
        At(sub.rectTransform, Top, new Vector2(0f, -80f), new Vector2(1000f, 30f));
        var x = GachaScreen.RoundButton(win, "Close", new Color(0f, 0f, 0f, 0.3f), 60f, CloseChooser);
        At(x, TopRight, new Vector2(-22f, -20f), new Vector2(60f, 60f));
        GachaScreen.AddRing(x, new Color(1f, 0.82f, 0.48f, 0.55f));
        var xt = ui.Text(x, "×", 40, Gold, TextAlignmentOptions.Center, true);
        UiKit.Stretch(xt.rectTransform, 0, 0, 0, 5);
        var listArea = UiKit.Make("List", win);
        UiKit.Stretch(listArea, 30, 126, 30, 30);
        chooserList = UiKit.ScrollArea(listArea, false, out chooserScroll);
        var lv = chooserList.gameObject.AddComponent<VerticalLayoutGroup>();
        lv.spacing = 12;
        lv.childControlWidth = lv.childControlHeight = true;
        lv.childForceExpandWidth = true;
        lv.childForceExpandHeight = false;
        chooserList.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        chooser.SetActive(false);

        PlayerInventory.Changed += OnChanged;
        PlayerLoadouts.Changed += OnChanged;
        root.gameObject.SetActive(false);
    }

    // ================================================================ open / close

    public void Open()
    {
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        message.text = "";
        Populate();
        gridScroll.verticalNormalizedPosition = 1f;
    }

    public void Close()
    {
        CloseChooser();
        root.gameObject.SetActive(false);
    }

    /// <summary>Esc: closes the hero chooser first, then the screen.</summary>
    public void Back()
    {
        if (chooser.activeSelf) CloseChooser();
        else Close();
    }

    void CloseChooser() => chooser.SetActive(false);

    public void Tick()
    {
        if (message.text.Length > 0 && Time.unscaledTime > messageUntil) message.text = "";
    }

    void OnChanged()
    {
        if (root == null || !root.gameObject.activeSelf) return;
        Populate();
        if (chooser.activeSelf) FillChooser();
    }

    public void Dispose()
    {
        PlayerInventory.Changed -= OnChanged;
        PlayerLoadouts.Changed -= OnChanged;
    }

    void Say(string msg)
    {
        message.text = msg;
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
        float w = grid.rect.width;
        if (w > 0f) grid.GetComponent<GridLayoutGroup>().constraintCount = Mathf.Max(1, Mathf.FloorToInt((w - 24f + 18f) / (CardW + 18f)));
        // every equip skill in the game: the ones you have first, then the rest (dimmed, "not yet summoned")
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;
        var all = cat.equipSkills.Where(s => s != null).ToList();
        countLabel.text = $"{all.Count(s => inv.OwnsSkill(s.name))} / {all.Count} unlocked";
        foreach (var (t, chip) in filters) StyleChip(chip, t == filter);

        var list = all.Where(s => filter == SkillType.None || s.type == filter)
                      .OrderByDescending(s => inv.OwnsSkill(s.name)).ThenBy(s => s.type).ThenBy(s => s.DisplayName).ToList();
        if (list.Count == 0) selected = null;
        else if (selected == null || list.All(s => s.name != selected)) selected = list[0].name;

        foreach (Transform c in grid) Object.Destroy(c.gameObject);
        cards.Clear();
        foreach (var s in list) cards.Add((s.name, Card(s, inv.OwnsSkill(s.name), inv.SkillShards(s.name))));
        ShowSelected();
    }

    Image Card(SkillDefinition s, bool owned, int shards)
    {
        var rt = UiKit.Make(s.name, grid);
        Rounded(rt, owned ? new Color(0.24f, 0.14f, 0.47f) : new Color(0.1f, 0.06f, 0.2f), 20f);
        Clickable(rt, () => { selected = s.name; ShowSelected(); }, GridHover);
        var gem = Gem(ui, rt, s, 110f);
        At(gem, Top, new Vector2(0f, -22f), new Vector2(110f, 110f));
        if (!owned) Dim(gem);
        var n = ui.Text(rt, s.DisplayName, 23, owned ? Color.white : Lilac, TextAlignmentOptions.Center, true);
        At(n.rectTransform, Top, new Vector2(0f, -146f), new Vector2(CardW - 16f, 34f));
        n.enableAutoSizing = true;
        n.fontSizeMin = 15;
        n.fontSizeMax = 23;
        var tc = TypeColor(s);
        var t = ui.Text(rt, TypeName(s), 19, owned ? tc : Color.Lerp(tc, new Color(0.3f, 0.25f, 0.4f), 0.5f), TextAlignmentOptions.Center);
        At(t.rectTransform, Top, new Vector2(0f, -182f), new Vector2(CardW - 16f, 28f));

        var owner = owned ? PlayerLoadouts.Current.OwnerOf(s.name) : null;
        string pillText = !owned ? (shards > 0 ? $"Not summoned · {shards}/{PlayerInventory.ShardsPerUnit}" : "Not yet summoned")
                        : owner != null ? "On " + HeroName(owner) : "Not equipped";
        var pill = At(UiKit.Make("Owner", rt), Bottom, new Vector2(0f, 16f), new Vector2(CardW - 32f, 40f));
        Rounded(pill, owner != null ? new Color(1f, 0.82f, 0.48f, 0.2f) : !owned ? new Color(0f, 0f, 0f, 0.35f) : new Color(1f, 1f, 1f, 0.06f), 12f);
        var ot = ui.Text(pill, pillText, 18, owner != null ? Gold : Lilac, TextAlignmentOptions.Center, true);
        UiKit.Stretch(ot.rectTransform, 4, 0, 4, 2);
        ot.enableAutoSizing = true;
        ot.fontSizeMin = 12;
        ot.fontSizeMax = 18;
        return Frame(rt, new Color(1f, 1f, 1f, 0.14f), 20f);
    }

    void ShowSelected()
    {
        foreach (var (skill, frame) in cards) frame.color = skill == selected ? Gold : new Color(1f, 1f, 1f, 0.14f);
        var s = GameCatalog.Instance.Skill(selected);
        detailRoot.SetActive(s != null);
        emptyHint.SetActive(s == null);
        if (s == null) return;

        if (detailGem != null) Object.Destroy(detailGem.gameObject);
        var inv = PlayerInventory.Current;
        bool owned = inv.OwnsSkill(s.name);
        detailGem = Gem(ui, detailCard, s, 130f);
        At(detailGem, Center, Vector2.zero, new Vector2(130f, 130f));
        if (!owned) Dim(detailGem);
        detailName.text = s.DisplayName;
        detailName.color = owned ? TitleGold : Lilac;
        detailInfo.text = $"<color=#cbb8f0>Skill type:</color> <b><color=#{UiKit.Hex(TypeColor(s))}>{TypeName(s)}</color></b>\n" +
                          $"<color=#cbb8f0>Trigger:</color> <b>{Trigger(s)}</b>\n" +
                          $"<color=#cbb8f0>Skill level:</color> <b>{PlayerHeroes.Current.SkillLevel(s.name)}</b> / {Progression.MaxSkillLevel}   <color=#ffd27a><size=85%>{SkillScaler.LevelBonus(PlayerHeroes.Current.SkillLevel(s.name))}</size></color>";
        detailEffect.text = Effect(owned ? SkillScaler.ForPlayer(s) : s);

        foreach (Transform c in actions) Object.Destroy(c.gameObject);
        if (!owned)
        {
            int shards = inv.SkillShards(s.name);
            ownerText.text = shards > 0 ? $"<b>Not yet summoned</b>   <color=#cbb8f0>{shards}/{PlayerInventory.ShardsPerUnit} shards collected</color>"
                                        : "<b>Not yet summoned</b>   <color=#cbb8f0>Summon it at the Summon Shrine</color>";
            var locked = ActionButton(ui, actions, "NOT YET SUMMONED", false, () => Say("Summon this skill, or combine 10 shards in the Backpack"), 22f);
            locked.GetComponent<Image>().color = new Color(0.5f, 0.5f, 0.6f, 0.7f);
            return;
        }

        var owner = PlayerLoadouts.Current.OwnerOf(s.name);
        ownerText.text = owner != null ? $"<color=#cbb8f0>Equipped on</color>   <b><color=#ffd27a>{HeroName(owner)}</color></b>"
                                       : "<color=#cbb8f0>Equipped on</color>   <b>No hero</b>";

        ActionButton(ui, actions, owner != null ? "MOVE TO HERO" : "EQUIP ON HERO", false, () => OpenChooser(s), 22f);
        if (owner != null)
            ActionButton(ui, actions, "UNEQUIP", false, () =>
            {
                for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
                    if (PlayerLoadouts.Current.Get(owner, i) == s.name) PlayerLoadouts.Current.Set(owner, i, null);
                Say($"{s.DisplayName} unequipped from {HeroName(owner)}");
            }, 22f);
        int lvl = PlayerHeroes.Current.SkillLevel(s.name);
        bool max = lvl >= Progression.MaxSkillLevel;
        ActionButton(ui, actions, max ? "MAX LEVEL" : $"UPGRADE · {Progression.SkillUpgradeCost(lvl)}", true, () =>
        {
            if (max) { Say("Already at the max level"); return; }
            if (!PlayerHeroes.Current.UpgradeSkill(s.name)) { Say($"Need {Progression.SkillUpgradeCost(lvl)} coins ({PlayerInventory.Current.coins} now)"); return; }
            Say($"{s.DisplayName} is now level {lvl + 1}");
            ShowSelected();
        }, 22f);
    }

    // ================================================================ hero chooser

    SkillDefinition choosing;

    void OpenChooser(SkillDefinition s)
    {
        var heroes = PlayerInventory.Current.OwnedHeroes(GameCatalog.Instance).ToList();
        if (heroes.Count == 0) { Say("You have no heroes yet: summon some at the Summon Shrine"); return; }
        choosing = s;
        chooserTitle.text = $"Equip {s.DisplayName} on…";
        FillChooser();
        chooser.SetActive(true);
        chooser.transform.SetAsLastSibling();
        chooserScroll.verticalNormalizedPosition = 1f;
    }

    void FillChooser()
    {
        foreach (Transform c in chooserList) Object.Destroy(c.gameObject);
        var cat = GameCatalog.Instance;
        var team = PlayerLineup.Load();
        var loadouts = PlayerLoadouts.Current;
        var heroes = PlayerInventory.Current.OwnedHeroes(cat)
                                    .OrderByDescending(h => team.Of(h.name) != null).ThenBy(h => h.displayName);
        foreach (var h in heroes)
        {
            var row = UiKit.Make(h.name, chooserList);
            UiKit.Height(row, 100f);
            Rounded(row, new Color(1f, 1f, 1f, 0.06f), 16f);
            var face = At(UiKit.Make("Face", row), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(84f, 84f));
            var fi = face.gameObject.AddComponent<Image>();
            fi.sprite = h.FaceSprite;
            fi.preserveAspect = true;
            fi.raycastTarget = false;
            var n = ui.Text(row, h.displayName, 26, Color.white, TextAlignmentOptions.Left, true);
            At(n.rectTransform, new Vector2(0f, 0.5f), new Vector2(110f, 12f), new Vector2(260f, 40f));
            if (team.Of(h.name) != null)
            {
                var t = ui.Text(row, "IN TEAM", 16, new Color(1f, 0.6f, 0.25f), TextAlignmentOptions.Left, true);
                At(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(110f, -22f), new Vector2(200f, 26f));
            }
            for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
            {
                int slot = i;
                var cur = cat.Skill(loadouts.Get(h.name, slot));
                var b = At(UiKit.Make("Slot" + (slot + 2), row), new Vector2(1f, 0.5f), new Vector2(-14f - (1 - slot) * 296f, 0f), new Vector2(282f, 72f));
                bool here = cur != null && choosing != null && cur.name == choosing.name;
                Rounded(b, here ? new Color(1f, 0.82f, 0.48f, 0.3f) : cur != null ? new Color(0.36f, 0.22f, 0.66f) : new Color(0f, 0f, 0f, 0.3f), 14f);
                Frame(b, here ? Gold : new Color(1f, 1f, 1f, 0.22f), 14f);
                Clickable(b, () => PutInSlot(h, slot));
                var label = ui.Text(b, $"<size=70%><color=#cbb8f0>Slot {slot + 2}</color></size>\n" + (cur != null ? cur.DisplayName : "<color=#cbb8f0>Empty</color>"),
                                    22, Color.white, TextAlignmentOptions.Center, true);
                UiKit.Stretch(label.rectTransform, 8, 4, 8, 6);
                label.enableAutoSizing = true;
                label.fontSizeMin = 14;
                label.fontSizeMax = 22;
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
