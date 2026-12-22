using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The new player's first 7 days (design board "New player 7-day tasks"). Prefab: Screens/NewPlayer.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild New Player Tasks", priority = 46)]
    public static void RebuildNewPlayer()
    {
        var reg = Screens();
        BuildNewPlayer(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildNewPlayer(UiScreens reg, bool overwrite) =>
        reg.newPlayer = SavePrefab<NewPlayerView>(MakeNewPlayer(), ScreenDir, "NewPlayer", overwrite);

    /// <summary>The picture of each counted activity (world-server Activity and NewPlayer kinds).</summary>
    static PowerSurgeView.KindIcon[] ActivityIcons()
    {
        PowerSurgeView.KindIcon K(string kind, string sprite) => new PowerSurgeView.KindIcon { kind = kind, icon = GameIcon(sprite) };
        return new[]
        {
            K("build", "Research_Builder"), K("research", "Research_Scholar"), K("summon", "Nav_Summon"), K("heroLevel", "XpTome"), K("heroStar", "HeroShard"),
            K("trainHours", "Training"), K("pilgrimage", "TempleKey"), K("campaignWin", "Nav_Campaign"), K("beastKill", "Research_Might"), K("pointWin", "Food"),
            K("buildingWin", "Tile_Temples"), K("castleWin", "Tile_War"), K("defenceWin", "Research_Guard"), K("rallyJoin", "Nav_Alliance"), K("rallyWin", "Nav_Alliance"), K("skillUpgrade", "SkillBook"),
            K("campaign", "Nav_Campaign"), K("townHall", "Research_Builder"), K("rebuilt", "Research_Masonry"), K("collect", "CoinPouch"), K("coinsSpent", "CoinStack"),
            K("inAlliance", "Nav_Alliance"), K("help", "Tile_Gifts"), K("scout", "Find"), K("heroTop", "Nav_Heroes"), K("arenaFight", "Research_Arena"), K("mapWin", "Tile_War"), K("daysDone", "Tile_Quests"),
        };
    }

    static GameObject MakeNewPlayer()
    {
        const float head = 116f, side = 20f, P = 24f, trackH = 270f, gap = 20f, daysW = 420f, heroW = 380f;
        var root = PRoot("NewPlayer");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<NewPlayerView>();
        v.icons = ActivityIcons();
        v.dayOn = ParchmentKit.Teal;
        v.dayOpen = v.taskOpen = ParchmentKit.Card;
        v.dayLocked = v.taskDone = ParchmentKit.Hex("E3D7C2");
        v.taskReady = ParchmentKit.Hex("FFE9B0");

        var header = PHeader(root.transform, "Your First 7 Days");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(560f, 76f);
        var next = PImage(root.transform, "NextDay", "Pill_Dark", TL, new Vector2(740f, -30f), new Vector2(430f, 58f));
        v.nextDay = PText(next.transform, "Text", "Day 4 opens in 09:41:20", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.nextDay.rectTransform, 10, 0, 10, 3);
        var ends = PImage(root.transform, "Ends", "Pill_Dark", TR, new Vector2(-28f, -30f), new Vector2(330f, 58f));
        v.ends = PText(ends.transform, "Text", "Ends in 4d 09h", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.ends.rectTransform, 10, 0, 10, 3);

        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ---------------------------------------------------------------- the track
        var top = PImage(panel.transform, "Track", "Card");
        CornerRadius(top, 26f);
        top.color = ParchmentKit.Hex("E6D3B4");
        TopStrip(top.rectTransform, P, P, P, trackH);
        v.points = PText(top.transform, "Points", "370", 64, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(30f, -76f), new Vector2(190f, 74f));
        v.goal = PText(top.transform, "Goal", "of 1,000 points", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(32f, -150f), new Vector2(200f, 34f));
        var line = NewUI("Line", top.transform);
        Stretch((RectTransform)line.transform, 250, 0, heroW + 60, 0);
        v.bar = PBar(line.transform, "Bar", "Bar_Fill_Gold", 5f);
        TopStrip((RectTransform)v.bar.transform, 0, 142, 0, 38);
        v.chestArt = new[] { GameIcon("Chest_Common"), GameIcon("Chest_Common"), GameIcon("Chest_Rare"), GameIcon("Chest_Epic") };
        v.openChest = GameIcon("Chest_Common_Open");
        v.chests = new NewPlayerView.Chest[4];
        float[] at = { 0.15f, 0.35f, 0.6f, 0.8f };
        for (int i = 0; i < 4; i++)
        {
            var c = NewUI("Chest" + (i + 1), line.transform);
            var rt = (RectTransform)c.transform;
            rt.anchorMin = new Vector2(at[i], 0f);
            rt.anchorMax = new Vector2(at[i], 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(-80f, 0f);
            rt.offsetMax = new Vector2(80f, 0f);
            var hit = c.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0.001f);
            var tap = PTap(c, hit, null, 1.03f);
            var art = PImage(c.transform, "Art", "Card");
            art.sprite = v.chestArt[i];
            art.type = Image.Type.Simple;
            art.preserveAspect = true;
            TopStrip(art.rectTransform, 0, 10, 0, 96);
            var pts = PText(c.transform, "Points", "150", 26, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
            TopStrip(pts.rectTransform, 0, 106, 0, 34);
            var st = PText(c.transform, "State", "Claimed", 23, ParchmentKit.Hex("2C6B3E"), TextAlignmentOptions.Center, PFont.Black);
            TopStrip(st.rectTransform, 0, 188, 0, 60);
            var (claim, _) = PButton(c.transform, "Claim", "Button_Gold", "Claim", 25, TC, new Vector2(0f, -188f), new Vector2(134f, 66f));
            v.chests[i] = new NewPlayerView.Chest { root = c, tap = tap, art = art, points = pts, state = st, claim = claim };
        }

        var hero = PImage(top.transform, "Hero", "Card");
        CornerRadius(hero, 24f);
        hero.color = ParchmentKit.Hex("A8443C");
        var hrt = hero.rectTransform;
        hrt.anchorMin = new Vector2(1f, 0f);
        hrt.anchorMax = Vector2.one;
        hrt.offsetMin = new Vector2(-heroW - 16f, 16f);
        hrt.offsetMax = new Vector2(-16f, -16f);
        hero.raycastTarget = true;
        v.heroTap = PTap(hero.gameObject, hero, null, 1.01f);
        var clip = PClip(hero.transform, "Clip", 0f, 24f);
        var rays = NewUI("Rays", clip);
        Pin((RectTransform)rays.transform, MR, new Vector2(190f, 0f), new Vector2(560f, 560f));
        var ri = AddImage(rays, ParchmentKit.S("Rays"), false);
        ri.color = new Color(1f, 1f, 1f, 0.18f);
        ri.raycastTarget = false;
        v.heroArt = AddImage(NewUI("Art", clip), null, false);
        v.heroArt.preserveAspect = true;
        v.heroArt.raycastTarget = false;
        Pin(v.heroArt.rectTransform, BR, new Vector2(4f, -14f), new Vector2(210f, 250f));
        v.heroName = PText(hero.transform, "Name", "Durga", 40, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined, TL, new Vector2(20f, -14f), new Vector2(230f, 52f));
        v.heroName.enableAutoSizing = true;
        v.heroName.fontSizeMin = 24f;
        v.heroName.fontSizeMax = 40f;
        v.heroPoints = PText(hero.transform, "At", "1,000 points", 24, ParchmentKit.Hex("FFE3DC"), TextAlignmentOptions.TopLeft, PFont.Black, TL, new Vector2(22f, -68f), new Vector2(200f, 66f));
        var pill = PImage(hero.transform, "State", "Pill_Dark", BL, new Vector2(16f, 18f), new Vector2(170f, 52f));
        v.heroState = PText(pill.transform, "Text", "630 to go", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.heroState.rectTransform, 6, 0, 6, 3);
        (v.heroClaim, _) = PButton(hero.transform, "Claim", "Button_Gold", "Claim", 30, BL, new Vector2(16f, 14f), new Vector2(176f, 78f));

        // ---------------------------------------------------------------- the days
        float below = P + trackH + gap;
        var list = NewUI("Days", panel.transform);
        var lrt = (RectTransform)list.transform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = new Vector2(0f, 1f);
        lrt.offsetMin = new Vector2(P, P);
        lrt.offsetMax = new Vector2(P + daysW, -below);
        v.days = new NewPlayerView.DayTab[7];
        for (int i = 0; i < 7; i++)
        {
            var b = PImage(list.transform, "Day" + (i + 1), "Card", true);
            CornerRadius(b, 18f);
            var rt = b.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f - (i + 1) / 7f);
            rt.anchorMax = new Vector2(1f, 1f - i / 7f);
            rt.offsetMin = new Vector2(0f, i == 6 ? 0f : 5f);
            rt.offsetMax = new Vector2(0f, i == 0 ? 0f : -5f);
            var t = PText(b.transform, "Title", "1. First steps", 27, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
            Stretch(t.rectTransform, 22, 0, 120, 3);
            t.overflowMode = TextOverflowModes.Ellipsis;
            var n = PText(b.transform, "Count", "150/150", 23, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-20f, 1f), new Vector2(120f, 40f));
            var lk = PImage(b.transform, "Lock", "Card", MR, new Vector2(-22f, 0f), new Vector2(34f, 38f));
            lk.sprite = HudIcon("Lock");
            lk.type = Image.Type.Simple;
            lk.preserveAspect = true;
            lk.color = ParchmentKit.InkSoft;
            var dot = PDot(b.transform, TR, new Vector2(8f, 8f), 38f);
            var dt = PText(dot.transform, "Count", "1", 21, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(dt.rectTransform, 0, 0, 0, 3);
            v.days[i] = new NewPlayerView.DayTab { button = PTap(b.gameObject, b, null, 1.01f), back = b, title = t, count = n, locked = lk.gameObject, dot = dot, dotText = dt };
        }

        // ---------------------------------------------------------------- the tasks
        var area = NewUI("Tasks", panel.transform);
        Stretch((RectTransform)area.transform, P + daysW + gap, below, P, P);
        v.tasks = new NewPlayerView.TaskRow[5];
        for (int i = 0; i < 5; i++)
        {
            var r = PImage(area.transform, "Task" + (i + 1), "Card");
            CornerRadius(r, 22f);
            var rt = r.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f - (i + 1) / 5f);
            rt.anchorMax = new Vector2(1f, 1f - i / 5f);
            rt.offsetMin = new Vector2(0f, i == 4 ? 0f : 6f);
            rt.offsetMax = new Vector2(0f, i == 0 ? 0f : -6f);
            var icon = PImage(r.transform, "Icon", "Card", ML, new Vector2(20f, 0f), new Vector2(78f, 78f));
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            var text = PText(r.transform, "Text", "Reach Town Hall III", 29, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
            TopStrip(text.rectTransform, 118, 10, 350, 42);
            text.overflowMode = TextOverflowModes.Ellipsis;
            var bar = PBar(r.transform, "Bar", "Bar_Fill_Green", 4f);
            BottomStrip((RectTransform)bar.transform, 118, 16, 350, 32);
            var pt = PText(bar.transform, "Text", "2 / 3", 21, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
            Stretch(pt.rectTransform, 0, 0, 0, 2);
            var pts = PText(r.transform, "Points", "+50", 36, ParchmentKit.Hex("8A5410"), TextAlignmentOptions.Center, PFont.Title, MR, new Vector2(-208f, 0f), new Vector2(136f, 90f));
            pts.lineSpacing = -20f;
            var st = PText(r.transform, "State", "Claimed", 26, ParchmentKit.Hex("2C6B3E"), TextAlignmentOptions.Center, PFont.Black, MR, new Vector2(-18f, 0f), new Vector2(180f, 60f));
            var (goB, _) = PButton(r.transform, "Go", "Button_Teal", "Go", 32, MR, new Vector2(-18f, 0f), new Vector2(180f, 78f));
            var (cl, _) = PButton(r.transform, "Claim", "Button_Gold", "Claim", 32, MR, new Vector2(-18f, 0f), new Vector2(180f, 78f));
            v.tasks[i] = new NewPlayerView.TaskRow { root = r.gameObject, back = r, icon = icon, text = text, progressText = pt, points = pts, state = st, bar = bar, go = goB, claim = cl };
        }

        var fly = PImage(root.transform, "Fly", "Card", MC, Vector2.zero, new Vector2(70f, 70f));
        fly.sprite = ParchmentKit.S("Star");
        fly.type = Image.Type.Simple;
        fly.preserveAspect = true;
        v.flyIcon = fly.rectTransform;
        v.callout = PCallout(root.transform);
        return root;
    }
}
