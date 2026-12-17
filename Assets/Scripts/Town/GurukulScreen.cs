using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The Gurukul screen (GurukulView prefab): the slots page, and the Train-a-hero page opened from an empty slot.
/// The rules are in <see cref="PlayerGurukul"/>.
/// </summary>
public class GurukulScreen
{
    readonly GurukulView v;
    readonly RectTransform canvasRoot;
    readonly List<(HeroTileView tile, string hero)> tiles = new List<(HeroTileView, string)>();
    int slot = -1;          // the slot being filled on the Train page (-1 = slots page)
    string hero;
    int hours = 1;          // index into PlayerGurukul.Hours
    float nextRefresh;

    public bool IsOpen => v.gameObject.activeSelf;

    public GurukulScreen(RectTransform canvasRoot)
    {
        this.canvasRoot = canvasRoot;
        v = Object.Instantiate(UiScreens.Instance.gurukul, canvasRoot, false);
        v.name = "GurukulScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Back);
        for (int i = 0; i < v.slots.Length; i++)
        {
            int k = i;
            v.slots[i].button.onClick.AddListener(() => SlotButton(k));
            v.slots[i].plus.onClick.AddListener(() => SlotButton(k));
        }
        for (int i = 0; i < v.times.Length; i++) { int k = i; v.times[i].onClick.AddListener(() => { hours = k; RefreshPick(); }); }
        v.start.onClick.AddListener(StartTraining);
        PlayerInventory.Changed += OnChanged;
        PlayerGurukul.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    public void Dispose()
    {
        PlayerInventory.Changed -= OnChanged;
        PlayerGurukul.Changed -= OnChanged;
    }

    void OnChanged() { if (v != null && IsOpen) Refresh(); }

    public void Open()
    {
        slot = -1;
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Refresh();
    }

    public void Close()
    {
        v.callout.Hide();
        v.gameObject.SetActive(false);
    }

    /// <summary>Back: from the Train page to the slots, else out.</summary>
    public void Back()
    {
        v.callout.Hide();
        if (slot >= 0) { slot = -1; Refresh(); }
        else Close();
    }

    public void Tick()
    {
        if (!IsOpen || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.5f;
        if (slot < 0) RefreshSlots();
    }

    void Refresh()
    {
        var inv = PlayerInventory.Current;
        v.food.text = inv.food.ToString("N0");
        v.wood.text = inv.wood.ToString("N0");
        v.stone.text = inv.stone.ToString("N0");
        v.slotsPage.SetActive(slot < 0);
        v.pickPage.SetActive(slot >= 0);
        v.title.text = slot < 0 ? "Gurukul" : "Train a hero";
        if (slot < 0) RefreshSlots(); else RefreshPick();
    }

    // ================================================================ slots page

    void RefreshSlots()
    {
        int level = PlayerGurukul.Level, open = PlayerGurukul.OpenSlots;
        v.levelPill.text = $"Level {Buildings.Roman(level)}";
        var art = TownBuildingArt.Instance?.For(Buildings.Gurukul, level);
        if (art != null && art.sprite != null) v.picture.sprite = art.sprite;
        v.picture.enabled = v.picture.sprite != null;
        v.slotCount.text = open.ToString();
        v.bonus.text = $"+{PlayerGurukul.BonusPercent(level)}%";
        int nextSlot = open < PlayerGurukul.MaxSlots ? PlayerGurukul.SlotOpensAt(open) : 0;
        v.next.text = level >= Buildings.MaxLevel ? "Max level"
                    : nextSlot > 0 && nextSlot <= Buildings.MaxLevel ? $"Level {Buildings.Roman(nextSlot)}: slot {open + 1}"
                    : $"Level {Buildings.Roman(level + 1)}: +{PlayerGurukul.BonusPercent(level + 1)}% XP";

        var g = PlayerGurukul.Current;
        for (int i = 0; i < v.slots.Length; i++)
        {
            var sv = v.slots[i];
            var s = g.slots[i];
            bool locked = i >= open, busy = !locked && s.Busy, ready = busy && g.Ready(i);
            var def = busy ? GameCatalog.Instance.Hero(s.hero) : null;
            sv.background.color = locked ? v.lockedBack : ready ? v.readyBack : v.cardColor;
            sv.edge.color = ready ? v.readyEdge : v.pickEdgeOff;
            sv.heroBox.SetActive(busy);
            sv.plusBox.SetActive(!locked && !busy);
            sv.lockBox.SetActive(locked);
            sv.barRow.SetActive(busy);
            sv.level.gameObject.SetActive(busy);
            sv.timeBig.gameObject.SetActive(busy && !ready);
            sv.timeSmall.gameObject.SetActive(busy && !ready);
            sv.button.gameObject.SetActive(!locked && (ready || !busy));
            if (locked)
            {
                sv.heading.text = "Locked";
                sv.line.text = $"Opens at Gurukul level {Buildings.Roman(PlayerGurukul.SlotOpensAt(i))}.";
                sv.line.color = v.mutedInk;
                continue;
            }
            if (!busy)
            {
                sv.heading.text = "Empty slot";
                sv.line.text = "Pick a hero and how long to train.";
                sv.line.color = v.mutedInk;
                sv.buttonImage.sprite = v.tealSprite;
                sv.buttonLabel.text = "Train";
                continue;
            }
            ShowHero(sv.frame, sv.face, def, s.hero);
            sv.heading.text = def != null ? LiveGameData.DisplayName(def) : s.hero;
            int lv = PlayerHeroes.Current.Level(s.hero);
            int after = LevelAfter(s.hero, s.xp);
            sv.level.text = after > lv ? $"Lv.{lv} <color=#2C7440>to {after}</color>" : $"Lv.{lv}";
            sv.line.color = v.greenInk;
            if (ready)
            {
                sv.line.text = $"+{s.xp:N0} XP ready";
                sv.barFill.sprite = v.greenFill;
                sv.bar.Value = 1f;
                sv.buttonImage.sprite = v.goldSprite;
                sv.buttonLabel.text = "Claim";
            }
            else
            {
                sv.line.text = $"+{s.xp:N0} XP when done";
                sv.barFill.sprite = v.goldFill;
                sv.bar.Value = Mathf.Max(0.04f, g.Progress(i));
                sv.timeBig.text = Buildings.Duration(g.SecondsLeft(i));
                sv.timeSmall.text = $"left of {s.hours}h";
            }
        }
    }

    void ShowHero(UnityEngine.UI.Image frame, UnityEngine.UI.Image face, HeroDefinition def, string id)
    {
        var frames = UiScreens.Instance.heroes != null ? UiScreens.Instance.heroes.rarityFrames : null;
        int r = (int)PlayerHeroes.Current.RarityOf(id);
        frame.sprite = frames != null && r < frames.Length ? frames[r] : null;
        face.sprite = def != null ? HeroMenuArt.Portrait(def) : null;
        face.enabled = face.sprite != null;
    }

    /// <summary>The level a hero would reach with <paramref name="xp"/> more (up to its rarity cap).</summary>
    static int LevelAfter(string id, int xp)
    {
        var e = PlayerHeroes.Current.Hero(id);
        int lv = e.level, cap = Progression.LevelCap(e.rarity), at = e.xp + xp;
        while (lv < cap && at >= Progression.XpToNext(lv)) { at -= Progression.XpToNext(lv); lv++; }
        return lv;
    }

    void SlotButton(int i)
    {
        var g = PlayerGurukul.Current;
        if (i >= PlayerGurukul.OpenSlots) return;
        if (g.Ready(i))
        {
            string id = g.slots[i].hero;
            int xp = g.Claim(i);
            if (xp > 0)
            {
                var def = GameCatalog.Instance.Hero(id);
                RewardsPopup.Show(canvasRoot, RewardItem.HeroXp(xp), $"{(def != null ? LiveGameData.DisplayName(def) : id)} trained");
            }
            return;
        }
        if (g.slots[i].Busy) return;
        slot = i;
        hero = null;
        Refresh();
    }

    // ================================================================ train page

    /// <summary>Heroes that can train: owned, not training now; at max level shown but greyed.</summary>
    List<HeroDefinition> Candidates() => PlayerInventory.Current.OwnedHeroes(GameCatalog.Instance)
        .OrderByDescending(h => (int)PlayerHeroes.Current.RarityOf(h.name)).ThenByDescending(h => PlayerHeroes.Current.Level(h.name)).ToList();

    bool CanTrain(string id) => !PlayerGurukul.Current.IsTraining(id) && !PlayerHeroes.Current.AtCap(id);

    void RefreshPick()
    {
        var list = Candidates();
        if (hero == null || !CanTrain(hero)) hero = list.FirstOrDefault(h => CanTrain(h.name))?.name;
        BuildTiles(list);
        foreach (var (t, id) in tiles)
        {
            bool can = CanTrain(id);
            t.face.color = can ? Color.white : new Color(1f, 1f, 1f, 0.4f);
            t.lockedTag.SetActive(!can);
            t.lockedText.text = PlayerGurukul.Current.IsTraining(id) ? "TRAINING" : "MAX LEVEL";
            if (t.selection != null) t.selection.SetActive(id == hero);
            else Ring(t, id == hero);
        }

        for (int i = 0; i < v.times.Length; i++)
        {
            v.timeEdges[i].color = i == hours ? v.pickEdgeOn : v.pickEdgeOff;
            v.timeBacks[i].color = i == hours ? v.pickOn : v.pickOff;
        }
        int h = PlayerGurukul.Hours[hours];
        int cost = PlayerGurukul.Cost(h);
        v.cost.text = cost.ToString("N0");
        v.cost.color = PlayerInventory.Current.food >= cost ? v.inkColor : v.badInk;
        v.startImage.sprite = hero != null ? v.goldSprite : v.disabledSprite;

        var def = hero != null ? GameCatalog.Instance.Hero(hero) : null;
        v.selFace.transform.parent.gameObject.SetActive(def != null);
        if (def == null)
        {
            v.selName.text = "No hero can train";
            v.selCap.text = "Every hero is training or at max level";
            v.selLevel.text = v.selXp.text = "";
            v.barNow.anchorMax = v.barAdd.anchorMin = v.barAdd.anchorMax = new Vector2(0f, 1f);
            return;
        }
        var e = PlayerHeroes.Current.Hero(hero);
        ShowHero(v.selFrame, v.selFace, def, hero);
        v.selName.text = LiveGameData.DisplayName(def);
        v.selCap.text = $"Level cap {Progression.LevelCap(e.rarity)} at {(int)e.rarity + 1} star{((int)e.rarity == 0 ? "" : "s")}";
        int xp = PlayerGurukul.XpFor(hero, h), after = LevelAfter(hero, xp);
        v.selLevel.text = after > e.level ? $"Lv.{e.level} <color=#2C7440>to {after}</color>" : $"Lv.{e.level}";
        v.selXp.text = $"+{xp:N0} XP";
        // the bar: today's XP into the level (gold), the training's part (green); past a level-up only the new level's share
        float need = Progression.XpToNext(e.level), now = after > e.level ? 0f : e.xp / need;
        float end = after > e.level ? Mathf.Clamp01(Remainder(hero, xp) / (float)Progression.XpToNext(after)) : Mathf.Clamp01((e.xp + xp) / need);
        v.barNow.anchorMax = new Vector2(now, 1f);
        v.barAdd.anchorMin = new Vector2(now, 0f);
        v.barAdd.anchorMax = new Vector2(Mathf.Max(now, end), 1f);
    }

    /// <summary>The picked tile's orange ring (the HeroTile prefab has no selection of its own).</summary>
    static void Ring(HeroTileView t, bool on)
    {
        var o = t.frame.GetComponent<UnityEngine.UI.Outline>();
        if (o == null) o = t.frame.gameObject.AddComponent<UnityEngine.UI.Outline>();
        o.effectColor = new Color(0.88f, 0.54f, 0.07f);
        o.effectDistance = new Vector2(7f, -7f);
        o.enabled = on;
    }

    static int Remainder(string id, int xp)
    {
        var e = PlayerHeroes.Current.Hero(id);
        int lv = e.level, cap = Progression.LevelCap(e.rarity), at = e.xp + xp;
        while (lv < cap && at >= Progression.XpToNext(lv)) { at -= Progression.XpToNext(lv); lv++; }
        return at;
    }

    void BuildTiles(List<HeroDefinition> list)
    {
        if (tiles.Count == list.Count && tiles.Select(t => t.hero).SequenceEqual(list.Select(h => h.name))) return;
        foreach (var (t, _) in tiles) Object.Destroy(t.gameObject);
        tiles.Clear();
        var hv = UiScreens.Instance.heroes;
        foreach (var h in list)
        {
            var t = Object.Instantiate(UiScreens.Instance.heroTile, v.grid, false);
            t.name = h.name;
            string id = h.name;
            t.button.onClick.AddListener(() => PickHero(id, t));
            int r = (int)PlayerHeroes.Current.RarityOf(id);
            if (t.frame != null && hv != null && hv.rarityFrames != null && r < hv.rarityFrames.Length) t.frame.sprite = hv.rarityFrames[r];
            t.face.sprite = HeroMenuArt.Portrait(h);
            if (t.backdrop != null) t.backdrop.gameObject.SetActive(false);
            t.heroName.text = LiveGameData.DisplayName(h);
            if (t.level != null) t.level.text = $"Lv.{PlayerHeroes.Current.Level(id)}";
            if (t.stars != null && hv != null)
                for (int i = 0; i < t.stars.Length; i++) t.stars[i].sprite = i <= r ? hv.star : hv.starOff;
            if (t.upBadge != null) t.upBadge.SetActive(false);
            if (t.dot != null) t.dot.SetActive(false);
            t.inTeam.SetActive(false);
            tiles.Add((t, id));
        }
    }

    void PickHero(string id, HeroTileView t)
    {
        if (!CanTrain(id))
        {
            v.callout.Say(PlayerGurukul.Current.IsTraining(id) ? "Already training" : "At max level: star it up first", (RectTransform)t.transform);
            return;
        }
        hero = id;
        RefreshPick();
    }

    void StartTraining()
    {
        if (hero == null) return;
        var err = PlayerGurukul.Current.Start(slot, hero, PlayerGurukul.Hours[hours]);
        if (err != null) { v.callout.Say(err, (RectTransform)v.start.transform); return; }
        slot = -1;
        Refresh();
    }
}
