using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// The Town's HUD, "Glass Dock" style: dark see-through pills over the painted town.
/// Top: profile (avatar + team power), coins, settings. Right: Store. Bottom-left: FIGHT. Bottom-right: a dock with
/// Heroes, Skills, Backpack (green dot when something can be combined) and Lineup.
/// </summary>
public class TownHud
{
    public struct Actions
    {
        public Action profile, settings, store, fight, heroes, skills, backpack, lineup;
    }

    static readonly Color Glass = new Color(0.055f, 0.024f, 0.133f, 0.66f);
    static readonly Color GlassEdge = new Color(1f, 1f, 1f, 0.22f);
    static readonly Color DockKey = new Color(1f, 1f, 1f, 0.09f);

    readonly UiKit ui;
    readonly RectTransform root;
    readonly Image avatar;
    readonly TMP_Text avatarInitial, power, coins, fightLevel, powerLabel;
    readonly GameObject backpackDot;

    public RectTransform Root => root;

    /// <summary>The player's name (no way to set it yet: a profile screen will).</summary>
    public static string PlayerName => PlayerPrefs.GetString("player.name", "Player");

    public TownHud(UiKit ui, RectTransform canvasRoot, Actions act)
    {
        this.ui = ui;
        root = UiKit.Make("TownHud", canvasRoot);
        UiKit.Stretch(root);

        // soft dark fade behind the top row so the pills read over bright grass
        var fade = UiKit.Make("TopFade", root);
        fade.anchorMin = new Vector2(0f, 1f);
        fade.anchorMax = new Vector2(1f, 1f);
        fade.pivot = new Vector2(0.5f, 1f);
        fade.sizeDelta = new Vector2(0f, 170f);
        var fi = fade.gameObject.AddComponent<Image>();
        fi.sprite = FadeSprite;
        fi.color = new Color(0.04f, 0.015f, 0.1f, 0.55f);
        fi.raycastTarget = false;

        // ---------------------------------------------------------------- profile (top left)
        var profile = Pill(At(UiKit.Make("Profile", root), TopLeft, new Vector2(24f, -21f), new Vector2(300f, 96f)), 48f, act.profile);
        var ring = At(UiKit.Make("Avatar", profile), new Vector2(0f, 0.5f), new Vector2(9f, 0f), new Vector2(78f, 78f));
        var ringImg = ring.gameObject.AddComponent<Image>();
        ringImg.sprite = SummonArt.Circle;
        ringImg.color = Gold;
        ringImg.raycastTarget = false;
        var hole = At(UiKit.Make("Mask", ring), Center, Vector2.zero, new Vector2(70f, 70f));
        var holeImg = hole.gameObject.AddComponent<Image>();
        holeImg.sprite = SummonArt.Circle;
        holeImg.color = new Color(0.23f, 0.13f, 0.5f);
        holeImg.raycastTarget = false;
        hole.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var face = At(UiKit.Make("Face", hole), Center, Vector2.zero, new Vector2(70f, 70f));
        avatar = face.gameObject.AddComponent<Image>();
        avatar.preserveAspect = true;
        avatar.raycastTarget = false;
        avatarInitial = ui.Text(hole, "?", 34, Lilac, TextAlignmentOptions.Center, true);
        UiKit.Stretch(avatarInitial.rectTransform, 0, 0, 0, 4);

        powerLabel = ui.Text(profile, PlayerName, 22, new Color(1f, 0.9f, 0.78f), TextAlignmentOptions.Left, true);
        At(powerLabel.rectTransform, TopLeft, new Vector2(102f, -14f), new Vector2(180f, 24f));
        powerLabel.enableAutoSizing = true;
        powerLabel.fontSizeMin = 14;
        powerLabel.fontSizeMax = 22;
        var bolt = Icon(profile, HudIcons.Bolt, new Color(1f, 0.7f, 0.28f), 28f);
        At(bolt, TopLeft, new Vector2(100f, -46f), new Vector2(28f, 28f));
        power = ui.Text(profile, "0", 33, Color.white, TextAlignmentOptions.Left, true);
        At(power.rectTransform, TopLeft, new Vector2(132f, -38f), new Vector2(170f, 44f));

        // ---------------------------------------------------------------- coins (top middle)
        var coinPill = Pill(At(UiKit.Make("Coins", root), Top, new Vector2(0f, -33f), new Vector2(220f, 69f)), 34.5f, null);
        var coinIcon = At(UiKit.Make("Coin", coinPill), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(46f, 46f));
        var ci = coinIcon.gameObject.AddComponent<Image>();
        ci.sprite = HudIcons.Coin;
        ci.raycastTarget = false;
        coins = ui.Text(coinPill, "0", 31, Color.white, TextAlignmentOptions.Left, true);
        UiKit.Stretch(coins.rectTransform, 70, 0, 22, 3);

        // ---------------------------------------------------------------- settings (top right)
        var settings = Pill(At(UiKit.Make("Settings", root), TopRight, new Vector2(-27f, -27f), new Vector2(78f, 78f)), 24f, act.settings);
        At(Icon(settings, HudIcons.Settings, Color.white, 40f), Center, Vector2.zero, new Vector2(40f, 40f));

        // ---------------------------------------------------------------- store (right middle)
        var store = Pill(At(UiKit.Make("Store", root), new Vector2(1f, 0.5f), new Vector2(-27f, 30f), new Vector2(108f, 132f)), 27f, act.store);
        store.Find("Frame").GetComponent<Image>().color = new Color(1f, 0.82f, 0.48f, 0.65f);
        At(Icon(store, HudIcons.Store, Gold, 50f), Top, new Vector2(0f, -22f), new Vector2(50f, 50f));
        var storeLabel = ui.Text(store, "Store", 21, Gold, TextAlignmentOptions.Center, true);
        At(storeLabel.rectTransform, Bottom, new Vector2(0f, 14f), new Vector2(100f, 30f));

        // ---------------------------------------------------------------- fight (bottom left)
        var glow = SummonArt.Deco(root, "FightGlow", SummonArt.Glow, new Color(1f, 0.5f, 0.15f, 0.55f), new Vector2(560f, 260f), Vector2.zero);
        At(glow.rectTransform, BottomLeft, new Vector2(-60f, -40f), new Vector2(560f, 260f));
        var fight = At(UiKit.Make("Fight", root), BottomLeft, new Vector2(27f, 27f), new Vector2(430f, 126f));
        Rounded(fight, new Color(0.96f, 0.45f, 0.13f), 63f);
        Frame(fight, new Color(1f, 0.91f, 0.66f), 63f);
        Clickable(fight, () => act.fight?.Invoke());
        var disc = At(UiKit.Make("Disc", fight), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(88f, 88f));
        var di = disc.gameObject.AddComponent<Image>();
        di.sprite = SummonArt.Circle;
        di.color = new Color(0.3f, 0.07f, 0f, 0.4f);
        di.raycastTarget = false;
        At(Icon(disc, HudIcons.Swords, Color.white, 52f), Center, Vector2.zero, new Vector2(52f, 52f));
        var fightText = ui.Text(fight, "FIGHT", 46, Color.white, TextAlignmentOptions.Left, true);
        At(fightText.rectTransform, TopLeft, new Vector2(126f, -16f), new Vector2(290f, 56f));
        fightText.characterSpacing = 4f;
        fightText.fontStyle = FontStyles.Bold;
        fightLevel = ui.Text(fight, "", 22, Color.white, TextAlignmentOptions.Left, true);
        fightLevel.fontStyle = FontStyles.Bold;
        At(fightLevel.rectTransform, TopLeft, new Vector2(128f, -74f), new Vector2(290f, 30f));

        // ---------------------------------------------------------------- dock (bottom right)
        var dock = At(UiKit.Make("Dock", root), BottomRight, new Vector2(-27f, 27f), new Vector2(4 * 126f + 3 * 9f + 24f, 126f));
        Rounded(dock, Glass, 36f);
        Frame(dock, GlassEdge, 36f);
        DockButton(dock, 0, "Heroes", HudIcons.Heroes, act.heroes);
        DockButton(dock, 1, "Skills", HudIcons.Skills, act.skills);
        var bp = DockButton(dock, 2, "Backpack", HudIcons.Backpack, act.backpack);
        var dot = At(UiKit.Make("ReadyDot", bp), TopRight, new Vector2(-18f, -12f), new Vector2(18f, 18f));
        var dotImg = dot.gameObject.AddComponent<Image>();
        dotImg.sprite = SummonArt.Circle;
        dotImg.color = new Color(0.24f, 0.79f, 0.35f);
        dotImg.raycastTarget = false;
        backpackDot = dot.gameObject;
        DockButton(dock, 3, "Lineup", HudIcons.Lineup, act.lineup);

        PlayerInventory.Changed += Refresh;
        PlayerHeroes.Changed += Refresh;
        PlayerLoadouts.Changed += Refresh;
        Refresh();
    }

    public void Dispose()
    {
        PlayerInventory.Changed -= Refresh;
        PlayerHeroes.Changed -= Refresh;
        PlayerLoadouts.Changed -= Refresh;
    }

    // ================================================================ pieces

    static Sprite fadeSprite;
    /// <summary>White at the top fading to clear at the bottom.</summary>
    static Sprite FadeSprite
    {
        get
        {
            if (fadeSprite != null) return fadeSprite;
            var tex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++) tex.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, y / 63f)));
            tex.Apply();
            return fadeSprite = Sprite.Create(tex, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    RectTransform Pill(RectTransform rt, float radius, Action onClick)
    {
        Rounded(rt, Glass, radius);
        Frame(rt, GlassEdge, radius);
        if (onClick != null) Clickable(rt, () => onClick());
        else rt.GetComponent<Image>().raycastTarget = true;   // still blocks taps on the town under it
        return rt;
    }

    static RectTransform Icon(RectTransform parent, Sprite sprite, Color color, float size)
    {
        var rt = UiKit.Make("Icon", parent);
        rt.sizeDelta = new Vector2(size, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    RectTransform DockButton(RectTransform dock, int index, string label, Sprite icon, Action onClick)
    {
        var b = At(UiKit.Make(label, dock), new Vector2(0f, 0.5f), new Vector2(12f + index * 135f, 0f), new Vector2(126f, 102f));
        Rounded(b, DockKey, 24f);
        Clickable(b, () => onClick?.Invoke());
        At(Icon(b, icon, Color.white, 42f), Top, new Vector2(0f, -14f), new Vector2(42f, 42f));
        var t = ui.Text(b, label, 20, Color.white, TextAlignmentOptions.Center, true);
        At(t.rectTransform, Bottom, new Vector2(0f, 10f), new Vector2(120f, 28f));
        return b;
    }

    // ================================================================ values

    bool refreshing;

    public void Refresh()
    {
        if (refreshing) return;      // loading the lineup can save data, which raises Changed again
        refreshing = true;
        try { RefreshValues(); }
        finally { refreshing = false; }
    }

    void RefreshValues()
    {
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;
        var team = PlayerLineup.Load();

        // avatar: the first hero in the team, else any hero you own
        var hero = team.entries.Select(e => cat.Hero(e.hero)).FirstOrDefault(h => h != null)
                   ?? inv.OwnedHeroes(cat).FirstOrDefault();
        avatar.enabled = hero != null;
        if (hero != null) avatar.sprite = hero.FaceSprite;
        avatarInitial.gameObject.SetActive(hero == null);

        powerLabel.text = PlayerName;
        power.text = TeamPower(team, cat).ToString("N0");
        coins.text = inv.coins.ToString("N0");

        var db = LevelDatabase.Instance;
        var level = db != null ? db.Get(Mathf.Min(PlayerProgress.HighestUnlocked, db.Count - 1)) : null;
        fightLevel.text = level != null ? $"Level {level.Id}  ·  Next battle" : "Next battle";

        backpackDot.SetActive(cat.heroes.Any(h => h != null && inv.CanCombineHero(h.name)) ||
                              cat.equipSkills.Any(s => s != null && inv.CanCombineSkill(s.name)));
    }

    /// <summary>
    /// A rough strength number for the team in the Lineup (placeholder formula), using each hero's level and rarity stats:
    /// each hero's HP plus 4x the sum of its other stats, plus 50 per equipped skill.
    /// </summary>
    public static int TeamPower(PlayerLineup team, GameCatalog cat)
    {
        int total = 0;
        foreach (var e in team.entries)
        {
            var h = cat.Hero(e.hero);
            if (h == null) continue;
            var s = PlayerHeroes.Current.StatsOf(h);    // level + rarity
            total += PlayerHeroes.Current.MaxHealthOf(h) + 4 * (s.attack + s.defense + s.speed + s.armour + s.intelligence + s.luck);
            for (int i = 0; i < SkillLoadout.EquipSlotCount; i++) if (!string.IsNullOrEmpty(e.GetEquipped(i))) total += 50;
        }
        return total;
    }
}
