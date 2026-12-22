using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Relic Labyrinth screen (phase 5 design board), a page for each stage of a run. Prefab: Screens/RelicLabyrinth.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Relic Labyrinth", priority = 46)]
    public static void RebuildRelicLabyrinth()
    {
        var reg = Screens();
        BuildRelicLabyrinth(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildRelicLabyrinth(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.relicLabyrinth = SavePrefab<RelicLabyrinthView>(MakeRelicLabyrinth(reg.rewardTile), ScreenDir, "RelicLabyrinth", overwrite);
    }

    const int LabHeroes = 10, LabRelics = 30, LabRoster = 40;
    static readonly Color LabJade = ParchmentKit.Hex("24483F"), LabDark = ParchmentKit.Hex("17322B"), LabPale = ParchmentKit.Hex("CFE5DC"), LabGreen = ParchmentKit.Hex("2F8F52"), LabRed = ParchmentKit.Hex("A8322A");

    static GameObject MakeRelicLabyrinth(RewardTileView tile)
    {
        const float head = 116f, side = 20f;
        var root = PRoot("RelicLabyrinth");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<RelicLabyrinthView>();
        var header = PHeader(root.transform, "Relic Labyrinth");
        v.back = header.back;
        v.title = header.title;
        (v.tokens, v.tokensText) = TokenPill(root.transform);
        var chip = PImage(root.transform, "Chip", "Pill_Dark", TL, new Vector2(640f, -30f), new Vector2(300f, 58f));
        v.chipBox = chip.rectTransform;
        v.chip = PText(chip.transform, "Text", "New map in 3d 09h", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.chip.rectTransform, 0, 0, 0, 3);
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        v.tilePrefab = tile;
        v.barGood = ParchmentKit.S("Bar_Fill_Green");
        v.barLow = ParchmentKit.S("Bar_Fill_Gold");
        v.barBad = ParchmentKit.S("Bar_Fill_Red");
        v.iconNames = new[] { "Guard", "Armour", "Might", "Fortune", "Vitality", "Swiftness", "Wisdom", "Sun", "Lotus", "Fire", "War" };
        v.icons = new[] { GameIcon("Research_Guard"), GameIcon("Research_Armour"), GameIcon("Research_Might"), GameIcon("Research_Fortune"), GameIcon("Research_Vitality"), GameIcon("Research_Swiftness"),
            GameIcon("Research_Wisdom"), GameIcon("Research_Blessing"), GameIcon("Research_Ascension"), GameIcon("Blessing"), GameIcon("Tile_War") };

        GameObject Page(string name) { var p = NewUI(name, panel.transform); Stretch((RectTransform)p.transform, 0, 0, 0, 0); return p; }
        MakeLabStart(v, (v.startPage = Page("Start")).transform);
        MakeLabMap(v, (v.mapPage = Page("Map")).transform);
        MakeLabFight(v, (v.fightPage = Page("Fight")).transform);
        MakeLabRelic(v, (v.relicPage = Page("Relic")).transform);
        MakeLabShop(v, (v.shopPage = Page("Shop")).transform);
        MakeLabOver(v, (v.overPage = Page("Over")).transform);
        foreach (var p in new[] { v.mapPage, v.fightPage, v.relicPage, v.shopPage, v.overPage }) p.SetActive(false);

        var ghost = NewUI("Ghost", root.transform);
        v.ghost = (RectTransform)ghost.transform;
        v.ghost.sizeDelta = new Vector2(150f, 150f);
        v.ghostFace = BrawlFace(ghost.transform, "Face", MC, Vector2.zero, 150f);
        ghost.SetActive(false);
        v.callout = PCallout(root.transform);
        return root;
    }

    // ---------------------------------------------------------------- shared parts

    static RelicLabyrinthView.HealthBar LabBar(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var bar = PBar(parent, "Health", "Bar_Fill_Green", 3f);
        Pin((RectTransform)bar.transform, anchor, pos, size);
        foreach (var g in bar.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        return new RelicLabyrinthView.HealthBar { bar = bar, fill = bar.transform.Find("Fill").GetComponent<Image>() };
    }

    static GridLayoutGroup LabGrid(Transform parent, string name, Vector2 cell, float gap, TextAnchor align)
    {
        var g = NewUI(name, parent).AddComponent<GridLayoutGroup>();
        g.cellSize = cell;
        g.spacing = new Vector2(gap, gap);
        g.childAlignment = align;
        return g;
    }

    static RelicLabyrinthView.Mate[] LabMates(Transform grid, float face)
    {
        var mates = new RelicLabyrinthView.Mate[LabHeroes];
        for (int i = 0; i < mates.Length; i++)
        {
            var hit = PImage(grid, "Hero" + (i + 1), "Card", true);
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            var m = mates[i] = new RelicLabyrinthView.Mate { root = hit.gameObject, button = PTap(hit.gameObject, hit, null, 1.03f), fade = hit.gameObject.AddComponent<CanvasGroup>() };
            m.face = BrawlFace(hit.transform, "Face", TC, Vector2.zero, face);
            m.health = LabBar(hit.transform, TC, new Vector2(0f, -face - 8f), new Vector2(face, 18f));
            m.fallen = PText(hit.transform, "Fallen", "Fallen", 21, ParchmentKit.Hex("FFC2BA"), TextAlignmentOptions.Center, PFont.Black, TC, new Vector2(0f, -face - 2f), new Vector2(face + 16f, 30f));
        }
        return mates;
    }

    static RelicLabyrinthView.RelicTile LabRelic(Transform parent, string name, float size)
    {
        var (rim, back) = RimCard(parent, name, size > 100f ? 6f : 4f, size * 0.22f);
        rim.raycastTarget = true;
        rim.rectTransform.sizeDelta = new Vector2(size, size);
        var icon = PIcon(back.transform, "Icon", GameIcon("Research_Might"), MC, Vector2.zero, size * 0.74f, Color.white);
        return new RelicLabyrinthView.RelicTile { root = rim.gameObject, rim = rim, back = back, icon = icon, button = PTap(rim.gameObject, rim, null, 1.04f) };
    }

    static RelicLabyrinthView.RelicTile[] LabRelicGrid(Transform grid, float size)
    {
        var row = new RelicLabyrinthView.RelicTile[LabRelics];
        for (int i = 0; i < row.Length; i++) row[i] = LabRelic(grid, "Relic" + (i + 1), size);
        return row;
    }

    /// <summary>A row for RewardTiles: it sizes its own slots.</summary>
    static RectTransform LabItems(Transform parent, TextAnchor align)
    {
        var row = TileRow(parent, "Items", align);
        var hl = row.GetComponent<HorizontalLayoutGroup>();
        hl.childControlWidth = hl.childControlHeight = false;
        return row;
    }

    static RelicLabyrinthView.Floor LabFloor(Transform parent, int i, float top, Color back, Color text, Color soft, bool boss)
    {
        var box = PImage(parent, "Floor" + (i + 1), "Card");
        CornerRadius(box, 22f);
        box.color = back;
        TopStrip(box.rectTransform, 24, top + i * 132f, 24, 120);
        var f = new RelicLabyrinthView.Floor { root = box.gameObject, fade = box.gameObject.AddComponent<CanvasGroup>() };
        float x = 24f;
        if (boss) { f.face = BrawlFace(box.transform, "Boss", ML, new Vector2(18f, 0f), 88f); x = 124f; }
        f.title = PText(box.transform, "Title", "Floor 1", 32, text, TextAlignmentOptions.BottomLeft, PFont.Black);
        Stretch(f.title.rectTransform, x, 12, 220, 60);
        f.sub = Fit(PText(box.transform, "Sub", "Cleared", 25, soft, TextAlignmentOptions.TopLeft, PFont.Black), 16f);
        Stretch(f.sub.rectTransform, x, 62, 220, 14);
        f.items = LabItems(box.transform, TextAnchor.MiddleRight);
        Pin(f.items, MR, new Vector2(-18f, 0f), new Vector2(290f, 84f));
        return f;
    }

    static TextMeshProUGUI LabGold(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, float font, Color color)
    {
        var row = NewUI("Gold", parent);
        Pin((RectTransform)row.transform, anchor, pos, size);
        PIcon(row.transform, "Coin", GameIcon("Coin"), ML, Vector2.zero, size.y, Color.white);
        var t = Fit(PText(row.transform, "Amount", text, font, color, TextAlignmentOptions.Left, PFont.Black), 16f);
        Stretch(t.rectTransform, size.y + 8f, 0, 0, 2);
        return t;
    }

    // ---------------------------------------------------------------- the pages

    static void MakeLabStart(RelicLabyrinthView v, Transform page)
    {
        const float P = 24f, rightW = 780f;
        var ink = ParchmentKit.Ink;
        var left = SideColumn(page, "Heroes", ParchmentKit.Card, 0f, 1f, P, -(P + rightW + 20f)).transform;
        TopStrip(Fit(PText(left, "Title", "Choose up to ten heroes", 42, ink, TextAlignmentOptions.Left, PFont.Title), 28f).rectTransform, 30, 16, 230, 56);
        TopStrip(Fit(PText(left, "Sub", "Only these can fight in this run. Five fight at a time.", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black), 18f).rectTransform, 30, 72, 30, 38);
        var pill = PImage(left, "Count", "Card", TR, new Vector2(-28f, -20f), new Vector2(180f, 52f));
        CornerRadius(pill, 26f);
        pill.color = DraftSand;
        v.count = PText(pill.transform, "Text", "8 of 10", 28, ink, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.count.rectTransform, 0, 0, 0, 2);
        var content = VerticalScroll(left, "Roster", 22, 122, 22, 156, out _);
        var g = content.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(156f, 236f);
        g.spacing = new Vector2(6f, 8f);
        g.padding = new RectOffset(4, 4, 10, 10);
        g.childAlignment = TextAnchor.UpperCenter;
        v.picks = new RelicLabyrinthView.Pick[LabRoster];
        for (int i = 0; i < v.picks.Length; i++)
        {
            var hit = PImage(content, "Hero" + (i + 1), "Card", true);
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            var p = v.picks[i] = new RelicLabyrinthView.Pick { root = hit.gameObject, button = PTap(hit.gameObject, hit, null, 1.03f) };
            var card = PImage(hit.transform, "Card", "Card", TC, new Vector2(0f, -4f), new Vector2(150f, 188f));   // the face, and the level under it
            CornerRadius(card, 20f);
            card.color = ParchmentKit.Hex("2E2118");
            p.face = BrawlFace(card.transform, "Face", TC, Vector2.zero, 150f);
            p.level = Fit(PText(card.transform, "Level", "Level 34", 25, Color.white, TextAlignmentOptions.Center, PFont.Black), 15f);
            BottomStrip(p.level.rectTransform, 4, 1, 4, 36);
            p.label = Fit(PText(hit.transform, "Name", "Hanuman", 25, ink, TextAlignmentOptions.Center, PFont.Black), 14f);
            BottomStrip(p.label.rectTransform, 0, 4, 0, 38);
            var tick = PImage(hit.transform, "Tick", "Circle", TR, new Vector2(2f, 4f), new Vector2(44f, 44f));
            tick.color = LabGreen;
            PIcon(tick.transform, "Icon", AssetDatabase.LoadAssetAtPath<Sprite>(IconDir + "/Hud_Check.png"), MC, Vector2.zero, 28f, Color.white);
            p.tick = tick.gameObject;
        }
        (v.strongest, _) = PButton(left, "Strongest", "Button_Teal", "Pick my strongest", 32, BL, new Vector2(28f, 26f), new Vector2(360f, 110f));
        (v.start, v.startLabel) = PButton(left, "Start", "Button_Gold", "Enter the Labyrinth", 44, BL, Vector2.zero, new Vector2(300f, 110f));
        Fit((TextMeshProUGUI)v.startLabel, 26f);
        BottomStrip((RectTransform)v.start.transform, 408, 26, 28, 110);

        var right = SideColumn(page, "Rules", LabJade, 1f, 1f, -(P + rightW), -P).transform;
        TopStrip(PText(right, "Title", "Three floors, one run a day", 42, Color.white, TextAlignmentOptions.Left, PFont.Title).rectTransform, 30, 18, 30, 56);
        var rules = new[] { "Wounds stay: health carries over from fight to fight.", "A fallen hero is out for the rest of the run.", "Relics make your team stronger until the run ends.", "Lose, and the enemies keep their wounds: try again." };
        for (int i = 0; i < rules.Length; i++)
        {
            var dot = PImage(right, "Dot" + (i + 1), "Circle", TL, new Vector2(34f, -98f - i * 46f), new Vector2(16f, 16f));
            dot.color = DraftGold;
            TopStrip(Fit(PText(right, "Rule" + (i + 1), rules[i], 27, Color.white, TextAlignmentOptions.Left, PFont.Black), 18f).rectTransform, 64, 84 + i * 46, 24, 44);
        }
        TopStrip(PText(right, "Bosses", "Floor bosses", 36, DraftGold, TextAlignmentOptions.Left, PFont.Title).rectTransform, 30, 278, 30, 50);
        v.floors = new RelicLabyrinthView.Floor[3];
        for (int i = 0; i < 3; i++) v.floors[i] = LabFloor(right, i, 336f, LabDark, Color.white, LabPale, true);
        var bar = PImage(right, "Best", "Card");
        CornerRadius(bar, 20f);
        bar.color = DraftGold;
        BottomStrip(bar.rectTransform, 24, 24, 24, 72);
        v.best = Fit(PText(bar.transform, "Text", "Best run this week: floor 2", 29, ink, TextAlignmentOptions.Left, PFont.Black), 18f);
        Stretch(v.best.rectTransform, 22, 0, 22, 2);
    }

    static void MakeLabMap(RelicLabyrinthView v, Transform page)
    {
        const float P = 24f, bottomH = 236f, teamW = 1020f, sideW = 320f;
        var ink = ParchmentKit.Ink;
        var card = PImage(page, "Map", "Card");
        CornerRadius(card, 26f);
        card.color = LabJade;
        Stretch(card.rectTransform, P, P, P, P + bottomH + 20f);
        v.tabOn = ParchmentKit.S("Button_Gold");
        v.tabOff = ParchmentKit.S("Button_Teal");
        v.floorTabs = new RelicLabyrinthView.FloorTab[3];
        for (int i = 0; i < 3; i++)
        {
            var (b, label) = PButton(card.transform, "Tab" + (i + 1), "Button_Teal", "Floor " + (i + 1), 32, TL, new Vector2(18f + i * 306f, -14f), new Vector2(296f, 72f));
            v.floorTabs[i] = new RelicLabyrinthView.FloorTab { button = b, back = (Image)b.targetGraphic, label = label };
        }
        v.roomNow = Fit(PText(card.transform, "Where", "You are on floor 1, room 3 of 8", 27, LabPale, TextAlignmentOptions.Right, PFont.Black), 18f);
        TopStrip(v.roomNow.rectTransform, 960, 24, 26, 48);
        v.map = VerticalScroll(card.transform, "Rooms", 12, 96, 12, 12, out v.mapScroll);
        v.mapScroll.vertical = false;   // it goes sideways
        v.mapScroll.horizontal = true;
        Object.DestroyImmediate(v.map.GetComponent<ContentSizeFitter>());
        v.map.anchorMin = Vector2.zero;
        v.map.anchorMax = new Vector2(0f, 1f);
        v.map.pivot = new Vector2(0f, 0.5f);
        v.map.sizeDelta = new Vector2(2400f, 0f);
        v.lineDone = v.ringDone = ParchmentKit.Hex("F5A623");
        v.lineNext = v.ringNext = Color.white;
        v.lineLater = ParchmentKit.Hex("4F7A6D");
        v.ringLater = LabDark;
        v.textNext = DraftGold;
        v.roomColors = new[] { ParchmentKit.Hex("C8553D"), ParchmentKit.Hex("7A2E6B"), LabGreen, ParchmentKit.Hex("2F6FB8"), ParchmentKit.Hex("B07A1E"), ParchmentKit.Hex("8A1F1F") };
        v.roomIcons = new[] { AssetDatabase.LoadAssetAtPath<Sprite>(IconDir + "/Hud_Swords.png"), GameIcon("Tile_War"), GameIcon("Research_Vitality"), GameIcon("Research_Ascension"), GameIcon("Nav_Shop"), null };
        v.lines = new Image[9 * 9];
        for (int i = 0; i < v.lines.Length; i++)
        {
            v.lines[i] = PSolid(v.map, "Line" + (i + 1), v.lineLater);
            var rt = v.lines[i].rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
        }
        v.nodes = new RelicLabyrinthView.Node[3 * 11];
        for (int i = 0; i < v.nodes.Length; i++)
        {
            var hit = PImage(v.map, "Room" + (i + 1), "Circle", true);
            var rt = hit.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(106f, 106f);
            var n = v.nodes[i] = new RelicLabyrinthView.Node { root = rt, ring = hit, button = PTap(hit.gameObject, hit, null, 1.06f), fade = hit.gameObject.AddComponent<CanvasGroup>() };
            n.back = PImage(hit.transform, "Back", "Circle", MC, Vector2.zero, new Vector2(92f, 92f));
            n.icon = PIcon(n.back.transform, "Icon", v.roomIcons[0], MC, Vector2.zero, 60f, Color.white);
            n.label = PText(hit.transform, "Label", "Healing shrine", 24, Color.white, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, -33f), new Vector2(210f, 32f));
        }

        var team = PImage(page, "Heroes", "Card");
        CornerRadius(team, 26f);
        team.color = LabDark;
        Pin(team.rectTransform, BL, new Vector2(P, P), new Vector2(teamW, bottomH));
        PText(team.transform, "Title", "My heroes", 36, Color.white, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(26f, -14f), new Vector2(400f, 50f));
        v.standing = PText(team.transform, "Standing", "9 of 10 standing", 26, LabPale, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-26f, -18f), new Vector2(400f, 42f));
        var grid = LabGrid(team.transform, "Row", new Vector2(92f, 130f), 5f, TextAnchor.MiddleCenter);
        Stretch((RectTransform)grid.transform, 20, 72, 20, 12);
        v.mapHeroes = LabMates(grid.transform, 88f);

        var relics = PImage(page, "Relics", "Card");
        CornerRadius(relics, 26f);
        relics.color = DraftSand;
        BottomStrip(relics.rectTransform, P + teamW + 20f, P, P + sideW + 20f, bottomH);
        PText(relics.transform, "Title", "Relics", 36, ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(24f, -14f), new Vector2(200f, 50f));
        PText(relics.transform, "Hint", "Tap to read", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-24f, -18f), new Vector2(200f, 42f));
        var rg = VerticalScroll(relics.transform, "Row", 20, 68, 12, 12, out _).gameObject.AddComponent<GridLayoutGroup>();
        rg.cellSize = new Vector2(62f, 62f);
        rg.spacing = new Vector2(7f, 7f);
        v.mapRelics = LabRelicGrid(rg.transform, 62f);

        var gold = PImage(page, "Gold", "Card", BR, new Vector2(-P, P + 102f), new Vector2(sideW, bottomH - 102f));
        CornerRadius(gold, 26f);
        gold.color = ParchmentKit.Card;
        v.gold = LabGold(gold.transform, MC, new Vector2(0f, 20f), new Vector2(190f, 58f), "140", 46, ink);
        PText(gold.transform, "Label", "run gold", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, 8f), new Vector2(240f, 36f));
        (v.stop, v.stopLabel) = PButton(page, "Stop", "Button_Teal", "End the run", 34, BR, new Vector2(-P, P), new Vector2(sideW, 90f));
    }

    static void MakeLabFight(RelicLabyrinthView v, Transform page)
    {
        const float P = 24f, gridW = 700f, foeW = 560f, gap = 20f;
        var ink = ParchmentKit.Ink;
        var soft = ParchmentKit.InkSoft;
        var left = SideColumn(page, "Formation", LabJade, 0f, 0f, P, P + gridW).transform;
        PText(left, "Title", "Who fights?", 42, Color.white, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(24f, -8f), new Vector2(320f, 54f));
        v.myPower = PText(left, "Power", "Power 8,240", 32, DraftGold, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-24f, -2f), new Vector2(330f, 38f));
        v.myFull = PText(left, "Full", "9,510 at full health", 22, LabPale, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-24f, -36f), new Vector2(330f, 28f));
        v.cellEmpty = ParchmentKit.Hex("34604F");
        v.cellTaken = LabPale;
        v.cellPicked = ParchmentKit.Hex("FFC95C");
        v.cells = FormationCells(left, new Vector2(155f, 172f), 122f, v.cellEmpty);
        v.cellHealth = new RelicLabyrinthView.HealthBar[v.cells.Length];
        for (int i = 0; i < v.cells.Length; i++)
        {
            ((RectTransform)v.cells[i].face.transform).anchoredPosition = new Vector2(0f, 12f);
            v.cellHealth[i] = LabBar(v.cells[i].back.transform, BC, new Vector2(0f, 10f), new Vector2(122f, 20f));
        }
        BottomStrip(PText(left, "Back", "Back", 26, Color.white, TextAlignmentOptions.Left, PFont.Black).rectTransform, 24, 58, 500, 36);
        BottomStrip(PText(left, "Front", "Front: meets the enemy first", 26, DraftGold, TextAlignmentOptions.Right, PFont.Black).rectTransform, 200, 58, 24, 36);
        BottomStrip(Fit(PText(left, "Hint", "Drag heroes to move them. Tap one twice to let them rest.", 24, LabPale, TextAlignmentOptions.Center, PFont.Black), 16f).rectTransform, 24, 16, 24, 36);

        // ---------------------------------------------------------------- the others
        var midGo = NewUI("Resting", page);
        Stretch((RectTransform)midGo.transform, P + gridW + gap, P, P + foeW + gap, P);
        TopStrip(PText(midGo.transform, "Title", "Resting", 38, ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 4, 0, 4, 50);
        var list = VerticalScroll(midGo.transform, "Heroes", 0, 58, 0, 0, out _);
        var vl = list.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 10f;
        vl.childControlWidth = vl.childControlHeight = vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        v.rest = new RelicLabyrinthView.Rest[LabHeroes];
        for (int i = 0; i < v.rest.Length; i++)
        {
            var row = PImage(list, "Hero" + (i + 1), "Card");
            CornerRadius(row, 22f);
            row.color = ParchmentKit.Card;
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 124f;
            var r = v.rest[i] = new RelicLabyrinthView.Rest { root = row.gameObject, fade = row.gameObject.AddComponent<CanvasGroup>() };
            r.face = BrawlFace(row.transform, "Face", ML, new Vector2(14f, 0f), 94f);
            r.title = Fit(PText(row.transform, "Name", "Rama", 31, ink, TextAlignmentOptions.BottomLeft, PFont.Black), 18f);
            Pin(r.title.rectTransform, TL, new Vector2(122f, -14f), new Vector2(130f, 44f));
            r.power = Fit(PText(row.transform, "Power", "Power 883", 24, DraftSkill, TextAlignmentOptions.BottomLeft, PFont.Black), 16f);
            Pin(r.power.rectTransform, TL, new Vector2(258f, -14f), new Vector2(122f, 42f));
            r.health = LabBar(row.transform, TL, new Vector2(122f, -70f), new Vector2(186f, 24f));
            r.percent = Fit(PText(row.transform, "Percent", "47%", 24, soft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(316f, -64f), new Vector2(64f, 36f)), 16f);
            r.fallen = PText(row.transform, "Fallen", "Fallen: out for this run", 24, LabRed, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(122f, -64f), new Vector2(330f, 36f));
            (r.send, _) = PButton(row.transform, "Send", "Button_Gold", "Send in", 28, MR, new Vector2(-12f, 0f), new Vector2(132f, 76f));
        }

        // ---------------------------------------------------------------- the enemies
        var right = SideColumn(page, "Enemies", DraftSand, 1f, 1f, -(P + foeW), -P).transform;
        v.fightTitle = PText(right, "Title", "Elite fight", 40, ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(24f, -12f), new Vector2(280f, 54f));
        v.foePower = PText(right, "Power", "Power 7,900", 32, LabRed, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-24f, -16f), new Vector2(280f, 46f));
        var box = PImage(right, "Foes", "Card");
        CornerRadius(box, 22f);
        box.color = ParchmentKit.Card;
        TopStrip(box.rectTransform, 18, 74, 18, 172);
        v.foes = new RelicLabyrinthView.Foe[5];
        for (int i = 0; i < 5; i++)
        {
            var cell = NewUI("Foe" + (i + 1), box.transform);
            Pin((RectTransform)cell.transform, TC, new Vector2((i - 2) * 101f, -12f), new Vector2(96f, 150f));
            v.foes[i] = new RelicLabyrinthView.Foe
            {
                root = cell, face = BrawlFace(cell.transform, "Face", TC, Vector2.zero, 90f), health = LabBar(cell.transform, TC, new Vector2(0f, -96f), new Vector2(90f, 18f)),
                level = Fit(PText(cell.transform, "Level", "Level 32", 22, soft, TextAlignmentOptions.Center, PFont.Black, TC, new Vector2(0f, -118f), new Vector2(98f, 30f)), 14f),
            };
        }
        TopStrip(PText(right, "Win", "You win", 32, ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 254, 24, 42);
        var win = PImage(right, "Prize", "Card");
        CornerRadius(win, 20f);
        win.color = ParchmentKit.Card;
        TopStrip(win.rectTransform, 18, 300, 18, 72);
        PIcon(win.transform, "Coin", GameIcon("Coin"), ML, new Vector2(16f, 0f), 46f, Color.white);
        v.winText = Fit(PText(win.transform, "Text", "60 run gold and a relic to choose", 26, ink, TextAlignmentOptions.Left, PFont.Black), 16f);
        Stretch(v.winText.rectTransform, 74, 0, 14, 2);
        TopStrip(PText(right, "Relics", "Your relics", 32, ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 382, 24, 42);
        v.noRelics = PText(right, "None", "None yet", 25, soft, TextAlignmentOptions.TopLeft, PFont.Black);
        TopStrip(v.noRelics.rectTransform, 24, 430, 24, 40);
        var rl = VerticalScroll(right, "RelicList", 18, 430, 18, 156, out _);
        var rv = rl.gameObject.AddComponent<VerticalLayoutGroup>();
        rv.spacing = 8f;
        rv.childControlWidth = rv.childControlHeight = rv.childForceExpandWidth = true;
        rv.childForceExpandHeight = false;
        v.fightRelics = new RelicLabyrinthView.RelicRow[LabRelics];
        for (int i = 0; i < v.fightRelics.Length; i++)
        {
            var row = NewUI("Relic" + (i + 1), rl);
            row.AddComponent<LayoutElement>().preferredHeight = 78f;
            var r = v.fightRelics[i] = new RelicLabyrinthView.RelicRow { root = row, tile = LabRelic(row.transform, "Tile", 72f) };
            Pin(r.tile.rim.rectTransform, ML, new Vector2(4f, 0f), new Vector2(72f, 72f));
            r.title = PText(row.transform, "Name", "Trishula", 27, ink, TextAlignmentOptions.BottomLeft, PFont.Black);
            Stretch(r.title.rectTransform, 90, 0, 4, 40);
            r.text = Fit(PText(row.transform, "Text", "+15% damage for the front row", 23, soft, TextAlignmentOptions.TopLeft, PFont.Black), 14f);
            Stretch(r.text.rectTransform, 90, 40, 4, 0);
        }
        (v.fight, _) = PButton(right, "Fight", "Button_Gold", "Fight", 50, BL, Vector2.zero, new Vector2(300f, 114f));
        BottomStrip((RectTransform)v.fight.transform, 24, 22, 24, 114);
    }

    static void MakeLabRelic(RelicLabyrinthView v, Transform page)
    {
        const float P = 24f, haveH = 126f;
        var ink = ParchmentKit.Ink;
        var cards = NewUI("Offer", page);
        Stretch((RectTransform)cards.transform, P, P, P, P + haveH + 20f);
        v.offers = new RelicLabyrinthView.Offer[3];
        for (int i = 0; i < 3; i++)
        {
            var (rim, back) = RimCard(cards.transform, "Relic" + (i + 1), 7f, 30f);
            Column(rim.rectTransform, i, 3, 24f, 0f, 0f);
            var o = v.offers[i] = new RelicLabyrinthView.Offer { root = rim.gameObject, rim = rim };
            (o.pill, o.rarity) = RolePill(back.transform, TC, new Vector2(0f, -30f), new Vector2(150f, 46f));
            o.tile = LabRelic(back.transform, "Tile", 236f);
            Pin(o.tile.rim.rectTransform, TC, new Vector2(0f, -92f), new Vector2(236f, 236f));
            o.title = Fit(PText(back.transform, "Name", "Sudarshan", 48, ink, TextAlignmentOptions.Center, PFont.Title), 28f);
            TopStrip(o.title.rectTransform, 24, 344, 24, 62);
            o.text = Wrapped(PText(back.transform, "Text", "The first attack of each fight hits every enemy", 30, ink, TextAlignmentOptions.Top, PFont.Black), 20f);
            Stretch(o.text.rectTransform, 40, 414, 40, 140);
            (o.take, o.label) = PButton(back.transform, "Take", "Button_Gold", "Take Sudarshan", 40, BL, Vector2.zero, new Vector2(300f, 100f));
            Fit((TextMeshProUGUI)o.label, 22f);
            BottomStrip((RectTransform)o.take.transform, 28, 26, 28, 100);
        }
        var bar = PImage(page, "Have", "Card");
        CornerRadius(bar, 26f);
        bar.color = LabJade;
        BottomStrip(bar.rectTransform, P, P, P, haveH);
        PText(bar.transform, "Title", "My relics", 36, Color.white, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(28f, 0f), new Vector2(190f, 60f));
        var g = LabGrid(bar.transform, "Row", new Vector2(52f, 52f), 7f, TextAnchor.MiddleLeft);
        Stretch((RectTransform)g.transform, 224, 6, 340, 6);
        v.offerRelics = LabRelicGrid(g.transform, 52f);
        Wrapped(PText(bar.transform, "Note", "They work in every fight until the run ends.", 25, LabPale, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-28f, 0f), new Vector2(300f, 90f)), 17f);
    }

    static void MakeLabShop(RelicLabyrinthView v, Transform page)
    {
        const float P = 24f, rightW = 800f;
        var ink = ParchmentKit.Ink;
        var soft = ParchmentKit.InkSoft;
        var left = NewUI("Wares", page);
        Stretch((RectTransform)left.transform, P, P, P + rightW + 20f, P);
        TopStrip(PText(left.transform, "Title", "Relics for sale", 40, ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 4, 0, 4, 54);
        var list = NewUI("List", left.transform);
        Stretch((RectTransform)list.transform, 0, 64, 0, 0);
        v.wares = new RelicLabyrinthView.Ware[3];
        for (int i = 0; i < 3; i++)
        {
            var card = PImage(list.transform, "Ware" + (i + 1), "Card");
            CornerRadius(card, 26f);
            card.color = ParchmentKit.Card;
            card.rectTransform.anchorMin = new Vector2(0f, 1f - (i + 1) / 3f);
            card.rectTransform.anchorMax = new Vector2(1f, 1f - i / 3f);
            card.rectTransform.offsetMin = new Vector2(0f, i == 2 ? 0f : 8f);
            card.rectTransform.offsetMax = new Vector2(0f, i == 0 ? 0f : -8f);
            var w = v.wares[i] = new RelicLabyrinthView.Ware { root = card.gameObject, tile = LabRelic(card.transform, "Tile", 150f) };
            Pin(w.tile.rim.rectTransform, ML, new Vector2(30f, 0f), new Vector2(150f, 150f));
            w.title = Fit(PText(card.transform, "Name", "Kamandalu", 42, ink, TextAlignmentOptions.BottomLeft, PFont.Title, ML, new Vector2(208f, 58f), new Vector2(500f, 56f)), 26f);
            w.rarity = PText(card.transform, "Rarity", "Rare", 26, soft, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(208f, 14f), new Vector2(300f, 36f));
            w.text = Wrapped(PText(card.transform, "Text", "Everyone heals 5% each round", 28, soft, TextAlignmentOptions.TopLeft, PFont.Black), 18f);
            w.text.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            w.text.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            w.text.rectTransform.offsetMin = new Vector2(208f, -86f);
            w.text.rectTransform.offsetMax = new Vector2(-290f, -8f);
            (w.buy, w.price) = LabBuy(card.transform, "Buy", MR, new Vector2(-28f, 0f), new Vector2(240f, 104f), 40);
        }

        var right = SideColumn(page, "Healing", LabJade, 1f, 1f, -(P + rightW), -P).transform;
        PText(right, "Title", "Healing", 42, Color.white, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(28f, -18f), new Vector2(400f, 58f));
        var pill = PImage(right, "Purse", "Card", TR, new Vector2(-26f, -18f), new Vector2(210f, 62f));
        CornerRadius(pill, 31f);
        pill.color = ParchmentKit.Card;
        v.shopGold = LabGold(pill.transform, ML, new Vector2(20f, 0f), new Vector2(176f, 44f), "140", 34, ink);
        (Button, TMP_Text, TMP_Text) Salve(string name, float top, string title, string sub)
        {
            var row = PImage(right, name, "Card");
            CornerRadius(row, 24f);
            row.color = ParchmentKit.Card;
            TopStrip(row.rectTransform, 26, top, 26, 122);
            PIcon(row.transform, "Icon", GameIcon("Research_Vitality"), ML, new Vector2(18f, 0f), 84f, Color.white);
            var t = PText(row.transform, "Title", title, 31, ink, TextAlignmentOptions.BottomLeft, PFont.Black);
            Stretch(t.rectTransform, 120, 14, 240, 58);
            var s = Fit(PText(row.transform, "Sub", sub, 25, soft, TextAlignmentOptions.TopLeft, PFont.Black), 16f);
            Stretch(s.rectTransform, 120, 66, 240, 12);
            var (b, price) = LabBuy(row.transform, "Buy", MR, new Vector2(-18f, 0f), new Vector2(204f, 86f), 34);
            return (b, price, s);
        }
        (v.buyOne, v.healOne, _) = Salve("One", 96, "Heal one hero", "To full health: tap who");
        (v.buyAll, v.healAll, v.healAllText) = Salve("All", 230, "Heal everyone", "20% of their health");
        TopStrip(PText(right, "Heroes", "My heroes", 36, Color.white, TextAlignmentOptions.Left, PFont.Title).rectTransform, 28, 364, 28, 50);
        var g = LabGrid(right, "Row", new Vector2(130f, 158f), 10f, TextAnchor.UpperCenter);
        Stretch((RectTransform)g.transform, 24, 420, 24, 130);
        v.shopHeroes = LabMates(g.transform, 116f);
        (v.leave, _) = PButton(right, "Leave", "Button_Teal", "Leave the shop", 40, BL, Vector2.zero, new Vector2(300f, 96f));
        BottomStrip((RectTransform)v.leave.transform, 26, 22, 26, 96);
    }

    /// <summary>A gold button with the run's coin and a price.</summary>
    static (Button, TMP_Text) LabBuy(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, float font)
    {
        var (b, label) = PButton(parent, name, "Button_Gold", "90", font, anchor, pos, size);
        PIcon(b.transform, "Coin", GameIcon("Coin"), ML, new Vector2(size.x * 0.17f, 5f), size.y * 0.46f, Color.white);
        label.rectTransform.offsetMin += new Vector2(size.x * 0.24f, 0f);
        return (b, label);
    }

    static void MakeLabOver(RelicLabyrinthView v, Transform page)
    {
        const float P = 24f, rightW = 760f;
        var ink = ParchmentKit.Ink;
        var left = SideColumn(page, "Result", LabJade, 0f, 1f, P, -(P + rightW + 20f)).transform;
        v.overTitle = Fit(PText(left, "Title", "Floor 2 cleared", 100, DraftGold, TextAlignmentOptions.Center, PFont.Title), 50f);
        TopStrip(v.overTitle.rectTransform, 24, 34, 24, 120);
        v.overSub = PText(left, "Sub", "Your best run this week!", 36, Color.white, TextAlignmentOptions.Center, PFont.Black);
        TopStrip(v.overSub.rectTransform, 24, 156, 24, 52);
        TMP_Text Stat(int i, string label)
        {
            var box = PImage(left, "Stat" + (i + 1), "Card", TC, new Vector2((i - 1.5f) * 232f, -232f), new Vector2(218f, 122f));
            CornerRadius(box, 22f);
            box.color = LabDark;
            var t = PText(box.transform, "Value", "7", 50, Color.white, TextAlignmentOptions.Center, PFont.Title);
            TopStrip(t.rectTransform, 8, 10, 8, 62);
            TopStrip(PText(box.transform, "Label", label, 25, LabPale, TextAlignmentOptions.Center, PFont.Black).rectTransform, 8, 72, 8, 38);
            return t;
        }
        (v.overRooms, v.overFights, v.overRelicCount, v.overGold) = (Stat(0, "rooms"), Stat(1, "fights won"), Stat(2, "relics"), Stat(3, "gold earned"));
        var g = LabGrid(left, "Heroes", new Vector2(94f, 134f), 8f, TextAnchor.MiddleCenter);
        TopStrip((RectTransform)g.transform, 10, 388, 10, 140);
        v.overHeroes = LabMates(g.transform, 90f);
        var r = LabGrid(left, "Relics", new Vector2(70f, 70f), 10f, TextAnchor.UpperCenter);
        TopStrip((RectTransform)r.transform, 30, 546, 30, 240);
        v.overRelics = LabRelicGrid(r.transform, 70f);
        v.overNote = Fit(PText(left, "Note", "All your heroes have fallen. They are well again for your next run.", 26, LabPale, TextAlignmentOptions.Center, PFont.Black), 17f);
        BottomStrip(v.overNote.rectTransform, 24, 26, 24, 44);

        var right = SideColumn(page, "Reward", DraftSand, 1f, 1f, -(P + rightW), -P).transform;
        TopStrip(PText(right, "Title", "Your reward", 46, ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 30, 20, 30, 60);
        v.overFloors = new RelicLabyrinthView.Floor[3];
        for (int i = 0; i < 3; i++) v.overFloors[i] = LabFloor(right, i, 90f, ParchmentKit.Card, ink, ParchmentKit.InkSoft, false);
        var card = PImage(right, "Sum", "Card");
        CornerRadius(card, 24f);
        card.color = ParchmentKit.Card;
        TopStrip(card.rectTransform, 24, 494, 24, 172);
        v.overItems = LabItems(card.transform, TextAnchor.MiddleCenter);
        v.overItems.GetComponent<HorizontalLayoutGroup>().spacing = 24f;
        Stretch(v.overItems, 10, 10, 10, 10);
        (v.take, v.takeLabel) = PButton(right, "Take", "Button_Gold", "Take the reward", 46, BL, Vector2.zero, new Vector2(300f, 118f));
        BottomStrip((RectTransform)v.take.transform, 30, 78, 30, 118);
        v.overNext = PText(right, "Next", "Next run in 09:41:20", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        BottomStrip(v.overNext.rectTransform, 24, 24, 24, 42);
    }
}
