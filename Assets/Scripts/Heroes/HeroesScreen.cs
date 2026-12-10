using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// The Heroes screen (H in the Town), two pages:
///   Roster: every hero as a rarity card (level, stars, star-up arrow, shards), filter chips, a sort button, and
///           Lineup / Summon Heroes buttons.
///   Details: tap a card. The hero on a rarity stage (arrows step through the filtered list), level and EXP,
///           stats, skills (signature + 2 equip slots; tap to see, change or clear) and star-up shards.
/// The layout is the prefab Assets/UI/Prefabs/Screens/Heroes.prefab (see HeroesView); this class fills it in.
/// </summary>
public class HeroesScreen
{
    enum Filter { All, Owned, Team, Locked }
    enum Sort { Rarity, Level, Name }

    static readonly Color LockedTint = new Color(0.42f, 0.4f, 0.38f, 1f);
    static readonly Color Ink = new Color(0.231f, 0.165f, 0.118f);
    static readonly Color InkSoft = new Color(0.42f, 0.32f, 0.25f);
    const string Alert = "c8323a";
    const string Soft = "8a6a4c";

    /// <summary>Lineup / Summon Heroes buttons; set by the Town.</summary>
    public System.Action OnLineup, OnSummon;

    readonly UiKit ui;
    readonly HeroesView v;
    readonly SkillPicker picker;
    readonly SkillPopup popup;
    readonly List<HeroDefinition> shown = new List<HeroDefinition>();
    Filter filter = Filter.All;
    Sort sort = Sort.Rarity;
    string selected;
    float messageUntil;

    // the stage's Idle animation
    Sprite[] idleFrames;
    HeroAnimationFrames idleAnim;
    float idleTime;
    int idleShown = -1;
    float idleScale = 1f;

    public bool IsOpen => v.gameObject.activeSelf;
    bool DetailsOpen => v.details.activeSelf;

    public HeroesScreen(UiKit ui, RectTransform canvasRoot)
    {
        this.ui = ui;
        v = Object.Instantiate(UiScreens.Instance.heroes, canvasRoot, false);
        v.name = "HeroesScreen";
        UiKit.Stretch((RectTransform)v.transform);

        v.back.onClick.AddListener(Close);
        v.detailsBack.onClick.AddListener(CloseDetails);
        v.sort.onClick.AddListener(() => { sort = (Sort)(((int)sort + 1) % 3); Populate(); });
        for (int i = 0; i < v.filters.Length; i++)
        {
            var f = (Filter)i;
            v.filters[i].onClick.AddListener(() => { filter = f; Populate(); v.rosterScroll.verticalNormalizedPosition = 1f; });
        }
        v.lineup.onClick.AddListener(() => OnLineup?.Invoke());
        v.summon.onClick.AddListener(() => { Close(); OnSummon?.Invoke(); });
        v.prev.onClick.AddListener(() => Step(-1));
        v.next.onClick.AddListener(() => Step(1));
        v.starUp.onClick.AddListener(StarUp);

        picker = new SkillPicker(ui, canvasRoot, new SkillDefinition[0]);
        popup = new SkillPopup(ui, canvasRoot);

        PlayerInventory.Changed += OnChanged;
        PlayerLoadouts.Changed += OnChanged;
        PlayerHeroes.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    // ================================================================ open / close

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        v.details.SetActive(false);
        HideCallout();
        Populate();
        v.rosterScroll.verticalNormalizedPosition = 1f;
    }

    public void Close()
    {
        StopIdle();
        popup.Close();
        picker.Close();
        v.gameObject.SetActive(false);
    }

    /// <summary>Esc: closes the topmost thing (picker, popup, the details page, then the screen).</summary>
    public void Back()
    {
        if (picker.IsOpen) picker.Close();
        else if (popup.IsOpen) popup.Close();
        else if (DetailsOpen) CloseDetails();
        else Close();
    }

    public void Tick()
    {
        if (v.callout.gameObject.activeSelf && Time.unscaledTime > messageUntil) HideCallout();
        if (DetailsOpen) AnimateIdle();
    }

    void OnChanged()
    {
        if (v == null || !v.gameObject.activeSelf) return;
        Populate();
    }

    public void Dispose()
    {
        PlayerInventory.Changed -= OnChanged;
        PlayerLoadouts.Changed -= OnChanged;
        PlayerHeroes.Changed -= OnChanged;
    }

    /// <summary>A callout bubble pointing at the button that caused the message (at null: top middle of the screen).</summary>
    void Say(string msg, RectTransform at = null)
    {
        var c = v.callout;
        var parent = (RectTransform)c.parent;
        v.message.text = msg;
        c.gameObject.SetActive(true);
        c.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(c);
        messageUntil = Time.unscaledTime + 2.8f;

        var area = parent.rect;
        float w = c.rect.width, h = c.rect.height;
        const float gap = 22f, margin = 16f;
        if (at == null)
        {
            c.pivot = new Vector2(0.5f, 1f);
            c.anchoredPosition = Vector2.zero;
            c.localPosition = new Vector3(area.center.x, area.yMax - 130f, 0f);
            v.calloutTail.gameObject.SetActive(false);
            return;
        }
        var corners = new Vector3[4];
        at.GetWorldCorners(corners);
        Vector2 top = parent.InverseTransformPoint((corners[1] + corners[2]) * 0.5f);
        Vector2 bottom = parent.InverseTransformPoint((corners[0] + corners[3]) * 0.5f);
        bool above = top.y + gap + h < area.yMax - margin;   // no room above: hang it below the button
        var point = above ? top : bottom;
        float x = Mathf.Clamp(point.x, area.xMin + margin + w / 2f, area.xMax - margin - w / 2f);
        c.pivot = new Vector2(0.5f, above ? 0f : 1f);
        c.localPosition = new Vector3(x, point.y + (above ? gap : -gap), 0f);
        var tail = v.calloutTail;
        tail.gameObject.SetActive(true);
        tail.anchorMin = tail.anchorMax = new Vector2(0.5f, above ? 0f : 1f);
        tail.anchoredPosition = new Vector2(Mathf.Clamp(point.x - x, -w / 2f + 30f, w / 2f - 30f), above ? -10f : 10f);
        tail.localEulerAngles = new Vector3(0f, 0f, above ? 0f : 180f);
    }

    void HideCallout() => v.callout.gameObject.SetActive(false);

    static void Clear(Transform t)
    {
        foreach (Transform c in t) Object.Destroy(c.gameObject);
    }

    // ================================================================ roster page

    List<HeroDefinition> Ordered()
    {
        var inv = PlayerInventory.Current;
        var prog = PlayerHeroes.Current;
        var team = PlayerLineup.Load();
        IEnumerable<HeroDefinition> list = GameCatalog.Instance.heroes.Where(h => h != null);
        list = filter switch
        {
            Filter.Owned => list.Where(h => inv.OwnsHero(h.name)),
            Filter.Team => list.Where(h => team.Of(h.name) != null),
            Filter.Locked => list.Where(h => !inv.OwnsHero(h.name)),
            _ => list,
        };
        // the ones you have first, then the rest (dimmed, "not yet summoned")
        var owned = list.OrderByDescending(h => inv.OwnsHero(h.name));
        return sort switch
        {
            Sort.Level => owned.ThenByDescending(h => prog.Level(h.name)).ThenByDescending(h => prog.RarityOf(h.name)).ThenBy(h => h.displayName).ToList(),
            Sort.Name => owned.ThenBy(h => h.displayName).ToList(),
            _ => owned.ThenByDescending(h => prog.RarityOf(h.name)).ThenByDescending(h => prog.Level(h.name))
                      .ThenByDescending(h => inv.HeroShards(h.name)).ThenBy(h => h.displayName).ToList(),
        };
    }

    void Populate()
    {
        var inv = PlayerInventory.Current;
        var team = PlayerLineup.Load();
        var all = GameCatalog.Instance.heroes.Where(h => h != null).ToList();
        v.count.text = $"{all.Count(h => inv.OwnsHero(h.name))} / {all.Count} collected";
        v.sortLabel.text = sort.ToString();
        for (int i = 0; i < v.filters.Length; i++)
        {
            bool on = i == (int)filter;
            ((Image)v.filters[i].targetGraphic).sprite = on ? v.chipOn : v.chipOff;
            var label = v.filters[i].GetComponentInChildren<TMPro.TMP_Text>();
            if (label != null) label.color = on ? Ink : new Color(0.91f, 0.84f, 0.73f);
        }

        shown.Clear();
        shown.AddRange(Ordered());
        Clear(v.rosterContent);
        foreach (var h in shown) Card(h, team.Of(h.name) != null, inv.OwnsHero(h.name), inv.HeroShards(h.name));
        if (shown.Count == 0) Say(filter == Filter.All ? "Summon heroes at the Summon Shrine" : "No heroes here", (RectTransform)v.filters[(int)filter].transform);

        if (DetailsOpen)
        {
            if (selected == null || GameCatalog.Instance.Hero(selected) == null) CloseDetails();
            else ShowSelected();
        }
    }

    void Card(HeroDefinition h, bool inTeam, bool owned, int shards)
    {
        var t = Object.Instantiate(UiScreens.Instance.heroTile, v.rosterContent, false);
        t.name = h.name;
        t.button.onClick.AddListener(() => OpenDetails(h.name));
        var prog = PlayerHeroes.Current.Hero(h.name);
        int r = (int)prog.rarity;
        if (t.frame != null && v.rarityFrames != null && r < v.rarityFrames.Length) t.frame.sprite = v.rarityFrames[owned ? r : 0];
        if (t.frame != null) t.frame.color = owned ? Color.white : new Color(0.8f, 0.8f, 0.8f);
        t.face.sprite = HeroMenuArt.Portrait(h);
        t.face.color = owned ? Color.white : LockedTint;
        if (t.backdrop != null) t.backdrop.gameObject.SetActive(false);
        t.heroName.text = h.displayName;
        if (t.level != null) t.level.text = owned ? $"Lv.{prog.level}" : "";
        if (t.stars != null)
            for (int i = 0; i < t.stars.Length; i++)
            {
                t.stars[i].gameObject.SetActive(owned);
                t.stars[i].sprite = i <= r ? v.star : v.starOff;
            }
        if (t.upBadge != null) t.upBadge.SetActive(owned && PlayerHeroes.Current.CanStarUp(h.name));
        if (t.dot != null) t.dot.SetActive(PlayerInventory.Current.CanCombineHero(h.name));
        t.inTeam.SetActive(inTeam);
        t.lockedTag.SetActive(!owned);
        t.lockedText.text = shards > 0 ? $"{shards}/{PlayerInventory.ShardsPerUnit}" : "LOCKED";
        if (t.selection != null) t.selection.SetActive(false);
    }

    // ================================================================ details page

    void OpenDetails(string hero)
    {
        selected = hero;
        v.details.SetActive(true);
        v.details.transform.SetAsLastSibling();
        v.message.transform.SetAsLastSibling();
        ShowSelected();
    }

    void CloseDetails()
    {
        StopIdle();
        popup.Close();
        picker.Close();
        v.details.SetActive(false);
    }

    /// <summary>The arrows: the previous / next hero in the roster's current filter and order.</summary>
    void Step(int dir)
    {
        if (shown.Count == 0) return;
        int i = shown.FindIndex(h => h.name == selected);
        i = ((i < 0 ? 0 : i + dir) % shown.Count + shown.Count) % shown.Count;
        selected = shown[i].name;
        ShowSelected();
    }

    void ShowSelected()
    {
        var cat = GameCatalog.Instance;
        var h = cat.Hero(selected);
        Clear(v.statsGrid);
        Clear(v.skillsList);
        Clear(v.stars);
        if (h == null) { CloseDetails(); return; }
        bool many = shown.Count > 1;
        v.prev.gameObject.SetActive(many);
        v.next.gameObject.SetActive(many);

        bool owned = PlayerInventory.Current.OwnsHero(h.name);
        int shardCount = PlayerInventory.Current.HeroShards(h.name);
        var prog = PlayerHeroes.Current.Hero(h.name);
        int r = (int)prog.rarity;
        StartIdle(h);
        v.hero.color = owned ? Color.white : LockedTint;
        if (v.stageFrame != null && v.rarityFrames != null && r < v.rarityFrames.Length) v.stageFrame.sprite = v.rarityFrames[owned ? r : 0];
        v.lockedBanner.SetActive(!owned);
        v.lockedText.text = shardCount > 0 ? $"Not yet summoned · {shardCount}/{PlayerInventory.ShardsPerUnit} shards" : "Not yet summoned";
        v.heroName.text = h.displayName;

        v.rarity.text = Progression.RarityName(prog.rarity);
        int total = (int)Progression.TopRarity + 1;
        for (int i = 0; i < total; i++) Star(v.stars, i <= r ? v.star : v.starOff);

        int cap = Progression.LevelCap(prog.rarity), need = Progression.XpToNext(prog.level);
        bool atCap = prog.level >= cap;
        v.level.text = prog.level.ToString();
        v.exp.text = atCap
            ? $"Level {prog.level} / {cap} · <color=#{Alert}>max: star up</color>"
            : $"Level {prog.level} / {cap} · EXP {prog.xp} / {need}";
        v.expBar.Value = atCap ? 1f : prog.xp / (float)need;

        var s = PlayerHeroes.Current.StatsOf(h);
        Stat("HP", "Health", PlayerHeroes.Current.MaxHealthOf(h), new Color(0.88f, 0.33f, 0.3f));
        Stat("ATK", "Attack", s.attack, new Color(0.93f, 0.55f, 0.2f));
        Stat("DEF", "Defense", s.defense, new Color(0.25f, 0.55f, 0.85f));
        Stat("SPD", "Speed", s.speed, new Color(0.3f, 0.7f, 0.4f));
        Stat("ARM", "Armour", s.armour, new Color(0.47f, 0.52f, 0.58f));
        Stat("INT", "Intelligence", s.intelligence, new Color(0.55f, 0.38f, 0.85f));
        Stat("LCK", "Luck", s.luck, new Color(0.85f, 0.65f, 0.1f));

        SkillRow(h.skills != null ? h.skills.unique : null, -1, h, owned);
        for (int i = 0; i < SkillLoadout.EquipSlotCount; i++)
            SkillRow(cat.Skill(PlayerLoadouts.Current.Get(h.name, i)), i, h, owned);

        bool top = prog.rarity >= Progression.TopRarity;
        int cost = owned ? (top ? 0 : Progression.StarUpCost(prog.rarity)) : PlayerInventory.ShardsPerUnit;
        bool canStar = owned && PlayerHeroes.Current.CanStarUp(h.name);
        v.shardLabel.text = !owned ? "Shards to unlock (combine in the Backpack)"
                          : top ? "Mythic: the highest rarity"
                          : $"Star up to <color=#{UiKit.Hex(Color.Lerp(Progression.RarityColor(prog.rarity + 1), Ink, 0.4f))}>{Progression.RarityName(prog.rarity + 1)}</color> · +{Mathf.RoundToInt(Progression.PerRarity * 100)}% stats, Lv {Progression.LevelCap(prog.rarity + 1)} max";
        v.starUpLabel.text = !owned ? "Locked" : top ? "Max" : "Star Up";
        ((Image)v.starUp.targetGraphic).sprite = canStar ? v.buttonOn : v.buttonOff;
        v.shardText.text = top ? "" : $"{shardCount}/{cost}";
        v.shardBar.Value = top ? 1f : shardCount / (float)Mathf.Max(1, cost);
    }

    static void Star(RectTransform row, Sprite sprite)
    {
        var go = new GameObject("Star", typeof(RectTransform), typeof(Image), typeof(LayoutElement)) { layer = 5 };
        go.transform.SetParent(row, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        var le = go.GetComponent<LayoutElement>();
        le.preferredWidth = le.preferredHeight = 46f;
    }

    // ================================================================ stage animation

    const float StageHeight = 660f;   // the tallest Idle frame gets this height on the stage

    void StartIdle(HeroDefinition h)
    {
        StopIdle();
        idleFrames = HeroMenuArt.Idle(h);
        idleAnim = h.GetAnimation(HeroAnimation.Idle);
        idleTime = 0f;
        idleShown = -1;
        float tallest = 1f, widest = 1f;
        foreach (var f in idleFrames) { tallest = Mathf.Max(tallest, f.rect.height); widest = Mathf.Max(widest, f.rect.width); }
        idleScale = Mathf.Min(StageHeight / tallest, 640f / widest);
        v.hero.enabled = idleFrames.Length > 0;
        AnimateIdle();
    }

    void StopIdle()
    {
        HeroMenuArt.Release(idleFrames);
        idleFrames = null;
    }

    /// <summary>Shows the Idle frame for the time; each frame at its own size around its pivot, so the feet stay put.</summary>
    void AnimateIdle()
    {
        if (idleFrames == null || idleFrames.Length == 0) return;
        idleTime += Time.unscaledDeltaTime;
        int i = 0;
        if (idleAnim != null && idleAnim.Duration > 0f && idleAnim.frames.Count == idleFrames.Length)
            i = Mathf.Max(0, idleAnim.FrameAtLoopTime(idleTime / idleAnim.Duration));
        else i = (int)(idleTime * 8f) % idleFrames.Length;
        if (i == idleShown) return;
        idleShown = i;
        var sp = idleFrames[i];
        var rt = v.hero.rectTransform;
        v.hero.sprite = sp;
        v.hero.preserveAspect = false;
        rt.pivot = new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height);
        rt.sizeDelta = sp.rect.size * idleScale;
    }

    void StarUp()
    {
        var inv = PlayerInventory.Current;
        var at = (RectTransform)v.starUp.transform;
        if (!inv.OwnsHero(selected)) { Say($"Collect {PlayerInventory.ShardsPerUnit} shards or summon this hero to unlock them", at); return; }
        var r = PlayerHeroes.Current.RarityOf(selected);
        if (r >= Progression.TopRarity) { Say("Already Mythic: the highest rarity", at); return; }
        int cost = Progression.StarUpCost(r);
        if (inv.HeroShards(selected) < cost) { Say($"Need {cost} shards to star up ({inv.HeroShards(selected)} now)", at); return; }
        if (PlayerHeroes.Current.StarUp(selected))
        {
            var name = GameCatalog.Instance.Hero(selected)?.displayName ?? selected;
            Say($"{name} is now {Progression.RarityName(PlayerHeroes.Current.RarityOf(selected))}!", at);
            ShowSelected();
        }
    }

    void Stat(string shortName, string label, int value, Color color)
    {
        var item = Object.Instantiate(UiScreens.Instance.statItem, v.statsGrid, false);
        item.name = label;
        item.Set(shortName, label, value, color);
    }

    /// <summary>One skill row: the signature (slot -1) or an equip slot (0, 1), empty or filled.</summary>
    void SkillRow(SkillDefinition s, int slot, HeroDefinition h, bool owned)
    {
        bool signature = slot < 0;
        var row = Object.Instantiate(UiScreens.Instance.skillRow, v.skillsList, false);
        row.name = signature ? "Signature" : "Slot" + (slot + 2);
        row.signatureFrame.SetActive(signature);
        row.button.onClick.AddListener(() =>
        {
            if (!owned && !signature) { Say($"Summon {h.displayName} to equip skills", (RectTransform)row.transform); return; }
            if (s == null) { if (!signature) OpenPicker(h, slot); }
            else popup.Show(s, signature ? "Signature" : $"Equip slot {slot + 2}", owned ? h.displayName : h.displayName + " (not yet summoned)",
                            signature ? null : (System.Action)(() => OpenPicker(h, slot)),
                            signature ? null : (System.Action)(() => { PlayerLoadouts.Current.Set(h.name, slot, null); popup.Close(); Say($"{s.DisplayName} unequipped", v.skillsList); }),
                            signature ? null : (System.Action<string>)(m => Say(m, v.skillsList)));
        });

        SkillIcon(ui, row, s);
        if (!owned && !signature) Dim(row.iconHolder);
        row.title.text = s != null ? s.DisplayName : owned || signature ? "Empty slot" : "Locked slot";
        row.title.color = s != null ? Ink : InkSoft;
        row.sub.text = s == null ? (owned ? "Tap to equip a skill" : "Summon this hero to equip skills")
                     : $"<color=#{UiKit.Hex(Color.Lerp(TypeColor(s), Ink, 0.35f))}>{TypeName(s)}</color> · {Trigger(s)}";
    }

    /// <summary>The skill's icon in a row; skills without art get the old coloured gem.</summary>
    public static void SkillIcon(UiKit ui, SkillRowView row, SkillDefinition s)
    {
        bool hasIcon = s != null && s.icon != null;
        row.icon.gameObject.SetActive(hasIcon);
        if (hasIcon) { row.icon.sprite = s.icon; return; }
        var gem = Gem(ui, row.iconHolder, s, row.iconHolder.rect.width > 0 ? row.iconHolder.rect.width : 72f);
        UiKit.Stretch(gem);
    }

    void OpenPicker(HeroDefinition h, int slot)
    {
        var cat = GameCatalog.Instance;
        var loadouts = PlayerLoadouts.Current;
        picker.SetSkills(PlayerInventory.Current.OwnedSkills(cat));
        picker.Open($"{h.displayName} · equip slot {slot + 2}", "Each equip skill can be on one hero at a time: picking one moves it here",
            cat.Skill(loadouts.Get(h.name, slot)),
            s =>
            {
                var owner = loadouts.OwnerOf(s.name);
                if (owner == null) return "";
                if (owner == h.name) return "<color=#ffe27a>ON THIS HERO</color>";
                var oh = cat.Hero(owner);
                return $"<color=#ffb347>ON {(oh != null ? oh.displayName : owner).ToUpper()}</color>";
            },
            s =>
            {
                popup.Close();
                loadouts.Set(h.name, slot, s != null ? s.name : null);
                Say(s != null ? $"{s.DisplayName} equipped on {h.displayName}" : "Slot cleared", v.skillsList);
            });
    }
}
