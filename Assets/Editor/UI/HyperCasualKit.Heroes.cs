using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Heroes screen in the parchment look (Design sketch board "Heroes"): a roster of rarity cards, and a details page.
///   Tools > UI > Parchment > Rebuild Heroes Screen
/// Writes Items/HeroTile, SkillRow, StatItem and Screens/Heroes (overwriting them) and points UiScreens at them.
/// </summary>
public static partial class HyperCasualKit
{
    static readonly string[] RarityNames = { "Common", "Uncommon", "Rare", "Epic", "Legendary", "Mythic" };

    [MenuItem("Tools/UI/Parchment/Rebuild Heroes Screen", priority = 40)]
    public static void RebuildHeroes()
    {
        var reg = Screens();
        BuildHeroes(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Heroes screen rebuilt (parchment).");
    }

    static void BuildHeroes(UiScreens reg, bool overwrite)
    {
        reg.heroTile = SavePrefab<HeroTileView>(MakeHeroCard(), ItemDir, "HeroTile", overwrite);
        reg.heroSection = SavePrefab<HeroSectionView>(MakeHeroSection(), ItemDir, "HeroSection", overwrite);
        reg.skillRow = SavePrefab<SkillRowView>(MakeSkillRow(), ItemDir, "SkillRow", overwrite);
        reg.statItem = SavePrefab<StatItemView>(MakeStatItem(), ItemDir, "StatItem", overwrite);
        reg.heroes = SavePrefab<HeroesView>(MakeHeroesScreen(), ScreenDir, "Heroes", overwrite);
    }

    // ================================================================ items

    const float CardW = 236f, CardH = 352f;

    /// <summary>A pantheon on the Heroes screen: a slim header bar ("Hindu  4 / 10", an arrow, tap folds it) over its
    /// cards' grid (the old roster grid's settings).</summary>
    static GameObject MakeHeroSection()
    {
        var go = NewUI("HeroSection");
        var v = go.AddComponent<HeroSectionView>();
        var col = go.AddComponent<VerticalLayoutGroup>();
        col.spacing = 10f;
        col.childControlWidth = col.childControlHeight = true;
        col.childForceExpandWidth = true;
        col.childForceExpandHeight = false;

        var bar = PImage(go.transform, "Header", "Card_Outlined", true);
        bar.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
        bar.color = ParchmentKit.Hex("F3E3C3");
        v.header = PTap(bar.gameObject, bar, null, 1f);
        // no hover / press effect on a section header (user 2027-01-02: it grew past the list's edge and was cut)
        var fx = new SerializedObject(bar.GetComponent<UiButtonFx>());
        fx.FindProperty("pressScale").floatValue = 1f;
        fx.ApplyModifiedPropertiesWithoutUndo();
        var hc = v.header.colors;
        hc.highlightedColor = hc.pressedColor = Color.white;
        v.header.colors = hc;
        var arrow = PText(bar.transform, "Arrow", "▼", 26, ParchmentKit.Hex("8A2A1E"), TextAlignmentOptions.Center, PFont.Black, ML, new Vector2(16f, 0f), new Vector2(40f, 40f));
        v.arrow = arrow.rectTransform;
        v.arrow.pivot = new Vector2(0.5f, 0.5f);
        v.title = PText(bar.transform, "Title", "Hindu", 30, ParchmentKit.Hex("8A2A1E"), TextAlignmentOptions.MidlineLeft, PFont.Title, ML, new Vector2(64f, 0f), new Vector2(600f, 50f));
        v.count = PText(bar.transform, "Count", "4 / 10", 26, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineRight, PFont.Black, MR, new Vector2(-20f, 0f), new Vector2(240f, 44f));

        var gridGo = NewUI("Cards", go.transform);
        var grid = gridGo.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(CardW, CardH);
        grid.spacing = new Vector2(20f, 20f);
        grid.childAlignment = TextAnchor.UpperCenter;   // whole columns centred: no empty band on wide screens
        grid.padding = new RectOffset(0, 0, 4, 10);
        v.grid = (RectTransform)gridGo.transform;
        return go;
    }

    static GameObject MakeHeroCard()
    {
        var go = NewUI("HeroTile");
        Size(go, CardW, CardH);
        var view = go.AddComponent<HeroTileView>();
        view.frame = AddImage(go, ParchmentKit.S("Rarity_Legendary"), true);

        var clip = PClip(go.transform, "Art", 6f, 18f);
        var face = NewUI("Hero", clip);
        Pin((RectTransform)face.transform, TC, new Vector2(0f, 10f), new Vector2(520f, 520f));
        view.face = AddImage(face, null, false);
        view.face.raycastTarget = false;
        var fade = PImage(clip, "Fade", "CardFade");
        fade.preserveAspect = false;
        BottomStrip(fade.rectTransform, 0, 0, 0, 170f);

        view.heroName = PText(go.transform, "Name", "Hero", 30, Color.white, TextAlignmentOptions.BottomLeft, PFont.TitleOutlined);
        BottomStrip(view.heroName.rectTransform, 14, 50, 10, 40);
        view.heroName.enableAutoSizing = true;
        view.heroName.fontSizeMin = 20;
        view.heroName.fontSizeMax = 30;
        view.level = PText(go.transform, "Level", "Lv.1", 23, Color.white, TextAlignmentOptions.Left, PFont.Black, BL, new Vector2(14f, 14f), new Vector2(84f, 32f));

        var stars = NewUI("Stars", go.transform);
        Pin((RectTransform)stars.transform, BL, new Vector2(80f, 13f), new Vector2(150f, 30f));
        var h = HRow(stars, -3f, TextAnchor.MiddleLeft);
        h.childControlWidth = h.childControlHeight = false;
        view.stars = new Image[RarityNames.Length];
        for (int i = 0; i < view.stars.Length; i++)
        {
            var s = NewUI("Star" + (i + 1), stars.transform);
            Size(s, 27f, 28f);
            view.stars[i] = AddImage(s, ParchmentKit.S("Star"), false);
            view.stars[i].raycastTarget = false;
        }

        var up = PImage(go.transform, "UpBadge", "Badge_Up", BR, new Vector2(-10f, 54f), new Vector2(46f, 46f));
        PArrow(up.transform, "Arrow", Color.white, -90f, MC, Vector2.zero, new Vector2(30f, 22f));
        view.upBadge = up.gameObject;
        view.dot = PDot(go.transform, TL, new Vector2(8f, -8f), 28f);   // only on heroes you don't have: no team tags there
        view.role = PRole(go.transform, TR, new Vector2(-8f, -8f), 52f);

        view.teamTags = new Image[6];
        view.teamTexts = new TMP_Text[6];
        for (int i = 0; i < view.teamTags.Length; i++)
        {
            var tag = PImage(go.transform, "Team" + i, "Card", TL, new Vector2(8f, -8f - i * 33f), new Vector2(112f, 30f));
            CornerRadius(tag, 9f);
            view.teamTags[i] = tag;
            view.teamTexts[i] = PText(tag.transform, "Text", "CAMPAIGN", 17, Color.white, TextAlignmentOptions.Center, PFont.Black);
            view.teamTexts[i].rectTransform.Fill();
            tag.gameObject.SetActive(false);
        }

        var locked = PImage(go.transform, "Locked", "Pill_Dark", MC, new Vector2(0f, 30f), new Vector2(170f, 48f));
        locked.enabled = false;   // outlined text alone: a dark pill was lost on dark portraits
        view.lockedText = PText(locked.transform, "Text", "LOCKED", 28, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        view.lockedText.rectTransform.Fill();
        view.lockedTag = locked.gameObject;

        view.button = PTap(go, view.frame, null, 1.03f);
        return go;
    }

    /// <summary>The role badge: a coloured disc with a dark rim and the role's icon.</summary>
    static RoleBadgeView PRole(Transform parent, Vector2 anchor, Vector2 pos, float size)
    {
        var rim = PImage(parent, "Role", "Circle", anchor, pos, new Vector2(size, size));
        rim.color = ParchmentKit.Hex("F6ECDB");
        var v = rim.gameObject.AddComponent<RoleBadgeView>();
        v.back = PImage(rim.transform, "Back", "Circle", MC, Vector2.zero, new Vector2(size - 6f, size - 6f));
        v.icon = PIcon(v.back.transform, "Icon", GameIcon("Research_Guard"), MC, Vector2.zero, size * 0.62f, Color.white);
        var theme = UiTheme.Instance;
        if (theme.roleIcons == null || theme.roleIcons.Length != 4)
        {
            theme.roleIcons = new[] { GameIcon("Research_Might"), GameIcon("Research_Guard"), GameIcon("Research_Healer"), GameIcon("Research_Blessing") };
            EditorUtility.SetDirty(theme);
        }
        return v;
    }

    static GameObject MakeSkillRow()
    {
        var go = NewUI("SkillRow");
        Size(go, 1300f, 100f);
        var view = go.AddComponent<SkillRowView>();
        view.background = AddImage(go, ParchmentKit.S("Card_Outlined"), true);
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = 100f;

        // the icon fills a rounded square, with a thin frame drawn over its edge
        var holder = PImage(go.transform, "IconHolder", "Card", ML, new Vector2(12f, 0f), new Vector2(80f, 80f));
        CornerRadius(holder, 14f);
        holder.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        holder.color = ParchmentKit.Hex("E2B981");
        view.iconHolder = holder.rectTransform;
        var icon = NewUI("Icon", holder.transform);
        Stretch((RectTransform)icon.transform, 0, 0, 0, 0);
        view.icon = AddImage(icon, UiTheme.Instance.starIcon, false);
        view.icon.preserveAspect = false;
        view.icon.raycastTarget = false;
        var rim = PImage(go.transform, "IconFrame", "Outline", ML, new Vector2(12f, 0f), new Vector2(80f, 80f));
        CornerRadius(rim, 14f);

        view.title = PText(go.transform, "Title", "Skill", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        Stretch(view.title.rectTransform, 112, 12, 260, 46);
        view.sub = PText(go.transform, "Sub", "Trigger", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        Stretch(view.sub.rectTransform, 112, 54, 70, 12);
        view.sub.overflowMode = TextOverflowModes.Ellipsis;
        PArrow(go.transform, "Arrow", ParchmentKit.InkSoft, 180f, MR, new Vector2(-24f, 0f), new Vector2(34f, 24f));

        var sig = PImage(go.transform, "Signature", "Bar_Fill_Gold", TR, new Vector2(-70f, -12f), new Vector2(170f, 34f));
        PText(sig.transform, "Text", "SIGNATURE", 18, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black).rectTransform.Fill();
        view.signatureFrame = sig.gameObject;

        view.button = PTap(go, view.background, null, 1.01f);
        return go;
    }

    static GameObject MakeStatItem()
    {
        var go = NewUI("StatItem");
        Size(go, 260f, 64f);
        var view = go.AddComponent<StatItemView>();
        AddImage(go, ParchmentKit.S("Card_Outlined"), true).raycastTarget = false;
        view.badge = PImage(go.transform, "Badge", "Chip", ML, new Vector2(10f, 0f), new Vector2(74f, 42f));
        view.shortName = PText(view.badge.transform, "Short", "HP", 19, Color.white, TextAlignmentOptions.Center, PFont.Black);
        view.shortName.rectTransform.Fill();
        view.label = PText(go.transform, "Label", "Stat", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        Stretch(view.label.rectTransform, 94, 0, 80, 2);
        view.label.enableAutoSizing = true;
        view.label.fontSizeMin = 16;
        view.label.fontSizeMax = 22;
        view.value = PText(go.transform, "Value", "0", 30, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title);
        Stretch(view.value.rectTransform, 150, 0, 16, 2);
        return go;
    }

    // ================================================================ screen

    static GameObject MakeHeroesScreen()
    {
        var root = PRoot("Heroes");
        var v = root.AddComponent<HeroesView>();
        v.rarityFrames = new Sprite[RarityNames.Length];
        for (int i = 0; i < RarityNames.Length; i++) v.rarityFrames[i] = ParchmentKit.S("Rarity_" + RarityNames[i]);
        v.chipOn = ParchmentKit.S("Card_Highlight");
        v.chipOff = ParchmentKit.S("Bar_Track");
        v.buttonOn = ParchmentKit.S("Button_Gold");
        v.buttonOff = ParchmentKit.S("Button_Grey");
        v.star = ParchmentKit.S("Star");
        v.starOff = ParchmentKit.S("Star_Off");

        // ---------------------------------------------------------------- roster page
        (v.back, _) = PHeader(root.transform, "Heroes");
        v.count = PText(root.transform, "Count", "0 / 0 collected", 28, PCream, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(370f, -36f), new Vector2(420f, 48f));

        var sort = PImage(root.transform, "Sort", "Bar_Track", TR, new Vector2(-28f, -24f), new Vector2(300f, 68f), true);
        v.sortLabel = PText(sort.transform, "Label", "Rarity", 28, ParchmentKit.Card, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.sortLabel.rectTransform, 24, 0, 60, 4);
        PArrow(sort.transform, "Arrow", ParchmentKit.Hex("F2D27A"), 90f, MR, new Vector2(-22f, 0f), new Vector2(30f, 22f));
        v.sort = PTap(sort.gameObject, sort);

        var chips = NewUI("Filters", root.transform);
        Pin((RectTransform)chips.transform, TR, new Vector2(-352f, -26f), new Vector2(700f, 64f));
        var ch = HRow(chips, 12f, TextAnchor.MiddleRight);
        ch.childControlWidth = ch.childControlHeight = false;
        string[] filterNames = { "All", "Owned", "In team", "Locked" };
        v.filters = new Button[filterNames.Length];
        for (int i = 0; i < filterNames.Length; i++)
        {
            var chip = PImage(chips.transform, filterNames[i], i == 0 ? "Card_Highlight" : "Bar_Track", true);
            chip.rectTransform.sizeDelta = new Vector2(i == 0 ? 110f : 160f, 64f);
            var label = PText(chip.transform, "Label", filterNames[i], 26, i == 0 ? ParchmentKit.Ink : PCream, TextAlignmentOptions.Center, PFont.Black);
            label.rectTransform.Fill();
            v.filters[i] = PTap(chip.gameObject, chip);
        }

        var panel = PImage(root.transform, "Panel", "Panel");
        Stretch(panel.rectTransform, 24, 116, 24, 24);
        v.rosterContent = VerticalScroll(panel.transform, "Cards", 28, 28, 28, 140, out v.rosterScroll);
        // one section a pantheon (HeroSection: header + grid), stacked (user 2027-01-02)
        var stack = v.rosterContent.gameObject.AddComponent<VerticalLayoutGroup>();
        stack.spacing = 14f;
        stack.padding = new RectOffset(0, 0, 4, 24);
        stack.childControlWidth = stack.childControlHeight = true;
        stack.childForceExpandWidth = true;
        stack.childForceExpandHeight = false;

        var line = PSolid(panel.transform, "FooterLine", ParchmentKit.Line);
        BottomStrip(line.rectTransform, 0, 136, 0, 4);
        (v.lineup, _) = PButton(panel.transform, "Lineup", "Button_Teal", "Lineup", 40, BC, new Vector2(-264f, 20f), new Vector2(480f, 100f));
        (v.summon, _) = PButton(panel.transform, "Summon", "Button_Teal", "Summon Heroes", 40, BC, new Vector2(264f, 20f), new Vector2(480f, 100f));

        // ---------------------------------------------------------------- details page
        var details = PRoot("Details");
        details.transform.SetParent(root.transform, false);
        v.details = details;
        (v.detailsBack, v.heroName) = PHeader(details.transform, "Hero");

        // stage (left): the hero on their rarity colour
        v.stageFrame = PImage(details.transform, "Stage", "Rarity_Legendary");
        var srt = v.stageFrame.rectTransform;
        srt.anchorMin = Vector2.zero;
        srt.anchorMax = new Vector2(0f, 1f);
        srt.offsetMin = new Vector2(24f, 24f);
        srt.offsetMax = new Vector2(724f, -116f);
        var stage = PClip(srt, "Clip", 6f, 18f);
        var glow = NewUI("Glow", stage);
        Pin((RectTransform)glow.transform, BC, new Vector2(0f, 200f), new Vector2(820f, 700f));
        var gi = AddImage(glow, Baked("Fx_Glow", SummonArt.Glow), false);
        gi.preserveAspect = false;
        gi.color = new Color(1f, 1f, 1f, 0.55f);
        gi.raycastTarget = false;
        var shadow = PImage(stage, "Shadow", "Circle", BC, new Vector2(0f, 185f - 45f), new Vector2(520f, 90f));
        shadow.color = new Color(0.1f, 0.06f, 0.03f, 0.3f);
        shadow.preserveAspect = false;
        var hero = NewUI("Hero", stage);
        Pin((RectTransform)hero.transform, BC, new Vector2(0f, 185f), new Vector2(660f, 660f));
        v.hero = AddImage(hero, null, false);
        v.hero.raycastTarget = false;
        var fade = PImage(stage, "Fade", "CardFade");
        fade.preserveAspect = false;
        BottomStrip(fade.rectTransform, 0, 0, 0, 170f);
        v.rarity = PText(stage, "Rarity", "Legendary", 44, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined, BL, new Vector2(28f, 66f), new Vector2(500f, 56f));
        var stars = NewUI("Stars", stage);
        v.stars = (RectTransform)stars.transform;
        Pin(v.stars, BL, new Vector2(26f, 16f), new Vector2(320f, 48f));
        var sh = HRow(stars, 4f, TextAnchor.MiddleLeft);
        sh.childControlWidth = sh.childControlHeight = true;
        sh.childForceExpandWidth = sh.childForceExpandHeight = false;

        (v.prev, _) = PButton(srt, "Prev", "Button_Square", "", 1, ML, new Vector2(20f, 40f), new Vector2(88f, 92f));
        PArrow(v.prev.transform, "Arrow", ParchmentKit.InkSoft, 0f, MC, new Vector2(0f, 3f), new Vector2(46f, 34f));
        (v.next, _) = PButton(srt, "Next", "Button_Square", "", 1, MR, new Vector2(-20f, 40f), new Vector2(88f, 92f));
        PArrow(v.next.transform, "Arrow", ParchmentKit.InkSoft, 180f, MC, new Vector2(0f, 3f), new Vector2(46f, 34f));

        var lockedBanner = PImage(srt, "LockedBanner", "Pill_Dark", TC, new Vector2(0f, -24f), new Vector2(660f, 64f));
        v.lockedBanner = lockedBanner.gameObject;
        v.lockedText = PText(lockedBanner.transform, "Text", "Not yet summoned", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        v.lockedText.rectTransform.Fill();

        // info panel (right)
        var info = PImage(details.transform, "Info", "Panel");
        var irt = info.rectTransform;
        irt.anchorMin = Vector2.zero;
        irt.anchorMax = Vector2.one;
        irt.offsetMin = new Vector2(748f, 24f);
        irt.offsetMax = new Vector2(-24f, -116f);

        var hex = PImage(irt, "Level", "Hex", TL, new Vector2(36f, -28f), new Vector2(116f, 104f));
        hex.preserveAspect = true;
        v.level = PText(hex.transform, "Text", "1", 48, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.level.rectTransform, 0, 0, 0, 4);
        v.exp = PText(irt, "Exp", "Level 1 / 10 · EXP 0 / 100", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.exp.rectTransform, 176, 30, 36, 44);
        v.expBar = PBar(irt, "ExpBar", "Bar_Fill_Gold", 5f);
        TopStrip((RectTransform)v.expBar.transform, 176, 84, 36, 40);

        TopStrip(PText(irt, "StatsTitle", "Stats", 34, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 36, 152, 36, 44);
        v.role = PRole(irt, TR, new Vector2(-36f, -146f), 48f);
        v.role.label = PText(irt, "RoleText", "Tank · Melee · Physical", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-96f, -148f), new Vector2(520f, 44f));
        var sg = NewUI("Stats", irt);
        v.statsGrid = TopStrip((RectTransform)sg.transform, 36, 200, 36, 140);
        var g = sg.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(260f, 64f);
        g.spacing = new Vector2(12f, 12f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 4;

        TopStrip(PText(irt, "SkillsTitle", "Skills", 34, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 36, 356, 36, 44);
        var sl = NewUI("Skills", irt);
        v.skillsList = TopStrip((RectTransform)sl.transform, 36, 404, 36, 324);
        var vl = VList(sl, 12f);
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;

        v.shardLabel = PText(irt, "ShardLabel", "Star up", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        BottomStrip(v.shardLabel.rectTransform, 36, 96, 440, 44);
        v.shardBar = PBar(irt, "ShardBar", "Bar_Fill_Green", 5f);
        BottomStrip((RectTransform)v.shardBar.transform, 36, 36, 440, 48);
        v.shardText = PText(v.shardBar.transform, "Text", "0/10", 26, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.shardText.rectTransform, 0, 0, 0, 3);
        (v.starUp, v.starUpLabel) = PButton(irt, "StarUp", "Button_Gold", "Star Up", 44, BR, new Vector2(-36f, 30f), new Vector2(380f, 110f));

        details.SetActive(false);

        // toast, over both pages
        // callout bubble: placed by the code next to the button that caused the message
        var cv = PCallout(root.transform);
        v.callout = (RectTransform)cv.transform;
        v.message = cv.message;
        v.calloutTail = cv.tail;   // CalloutView places, flips and hides it
        var callout = v.callout;
        callout.gameObject.SetActive(false);
        return root;
    }
}

static class RectFillExt
{
    /// <summary>Stretch to fill the parent.</summary>
    public static void Fill(this RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
