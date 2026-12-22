using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Kurukshetra Draft screen (phase 4 design board), a page for each stage of a run. Prefab: Screens/KurukshetraDraft.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Kurukshetra Draft", priority = 46)]
    public static void RebuildKurukshetraDraft()
    {
        var reg = Screens();
        BuildKurukshetraDraft(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildKurukshetraDraft(UiScreens reg, bool overwrite) =>
        reg.kurukshetraDraft = SavePrefab<KurukshetraDraftView>(MakeKurukshetraDraft(), ScreenDir, "KurukshetraDraft", overwrite);

    static readonly Color DraftRed = ParchmentKit.Hex("732F2B"), DraftDark = ParchmentKit.Hex("541F1C"), DraftMate = ParchmentKit.Hex("8C433C"),
        DraftSoft = ParchmentKit.Hex("F4D9D2"), DraftGold = ParchmentKit.Hex("FFD877"), DraftSand = ParchmentKit.Hex("E6D3B4"), DraftSkill = ParchmentKit.Hex("8A4B00");

    static GameObject MakeKurukshetraDraft()
    {
        const float head = 116f, side = 20f;
        var root = PRoot("KurukshetraDraft");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<KurukshetraDraftView>();
        var header = PHeader(root.transform, "Kurukshetra Draft");
        v.back = header.back;
        v.title = header.title;
        (v.tokens, v.tokensText) = TokenPill(root.transform);
        var chip = PImage(root.transform, "Chip", "Pill_Dark", TL, new Vector2(640f, -30f), new Vector2(300f, 58f));
        v.chipBox = chip.rectTransform;
        v.chip = PText(chip.transform, "Text", "Ends in 3d 09h", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.chip.rectTransform, 0, 0, 0, 3);
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        v.starOn = ParchmentKit.S("Star");
        v.starOff = ParchmentKit.S("Star_Off");
        v.gold = ParchmentKit.S("Button_Gold");
        v.teal = ParchmentKit.S("Button_Teal");
        v.rowNormal = ParchmentKit.Card;
        v.rowNow = ParchmentKit.Hex("FFE3A0");
        v.rimNormal = ParchmentKit.Hex("B98D63");
        v.rimNow = ParchmentKit.Hex("C97A00");
        v.mateNormal = DraftMate;
        v.matePicked = DraftGold;
        v.mateText = Color.white;
        v.matePickedText = ParchmentKit.Ink;

        GameObject Page(string name) { var p = NewUI(name, panel.transform); Stretch((RectTransform)p.transform, 0, 0, 0, 0); return p; }
        MakeDraftStart(v, (v.startPage = Page("Start")).transform);
        MakeDraftPick(v, (v.pickPage = Page("Pick")).transform);
        MakeDraftRun(v, (v.runPage = Page("Run")).transform);
        MakeDraftShop(v, (v.shopPage = Page("Shop")).transform);
        MakeDraftOver(v, (v.overPage = Page("Over")).transform);
        foreach (var p in new[] { v.pickPage, v.runPage, v.shopPage, v.overPage }) p.SetActive(false);

        var ghost = NewUI("Ghost", root.transform);
        v.ghost = (RectTransform)ghost.transform;
        v.ghost.sizeDelta = new Vector2(150f, 150f);
        v.ghostFace = BrawlFace(ghost.transform, "Face", MC, Vector2.zero, 150f);
        ghost.SetActive(false);
        v.callout = PCallout(root.transform);
        return root;
    }

    // ---------------------------------------------------------------- shared parts

    static TextMeshProUGUI Wrapped(TextMeshProUGUI t, float min)
    {
        Fit(t, min).textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    /// <summary>A card with a coloured rim.</summary>
    static (Image rim, Image back) RimCard(Transform parent, string name, float rim, float radius)
    {
        var r = PImage(parent, name, "Card");
        CornerRadius(r, radius);
        var b = PImage(r.transform, "Back", "Card");
        CornerRadius(b, radius - rim);
        b.color = ParchmentKit.Card;
        Stretch(b.rectTransform, rim, rim, rim, rim);
        return (r, b);
    }

    /// <summary>One of n equal columns.</summary>
    static void Column(RectTransform rt, int i, int n, float gap, float top, float bottom)
    {
        rt.anchorMin = new Vector2(i / (float)n, 0f);
        rt.anchorMax = new Vector2((i + 1) / (float)n, 1f);
        rt.offsetMin = new Vector2(i * gap / n, bottom);
        rt.offsetMax = new Vector2(-(n - 1 - i) * gap / n, -top);
    }

    static Image[] StarRow(Transform parent, Vector2 anchor, Vector2 pos, float size)
    {
        var row = NewUI("Stars", parent);
        Pin((RectTransform)row.transform, anchor, pos, new Vector2(size * 5f, size));
        var stars = new Image[5];
        for (int i = 0; i < 5; i++) stars[i] = PIcon(row.transform, "Star" + (i + 1), ParchmentKit.S("Star"), ML, new Vector2(i * size, 0f), size - 3f, Color.white);
        return stars;
    }

    static (Image back, TextMeshProUGUI text) RolePill(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var pill = PImage(parent, "Role", "Card", anchor, pos, size);
        CornerRadius(pill, size.y / 2f);
        var t = Fit(PText(pill.transform, "Text", "Attacker", size.y * 0.58f, Color.white, TextAlignmentOptions.Center, PFont.Black), 14f);
        Stretch(t.rectTransform, 8, 0, 8, 2);
        return (pill, t);
    }

    static RectTransform TileRow(Transform parent, string name, TextAnchor align)
    {
        var go = NewUI(name, parent);
        var hl = go.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 10f;
        hl.childAlignment = align;
        hl.childControlWidth = hl.childControlHeight = true;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        return (RectTransform)go.transform;
    }

    /// <summary>The prizes by wins, sharing the height there is. Eight: one for every number of wins.</summary>
    static KurukshetraDraftView.PrizeRow[] PrizeRows(Transform parent, float top, float bottom)
    {
        var list = NewUI("Prizes", parent);
        Stretch((RectTransform)list.transform, 18, top, 18, bottom);
        var vl = list.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 10f;
        vl.childControlWidth = vl.childControlHeight = vl.childForceExpandWidth = vl.childForceExpandHeight = true;
        var rows = new KurukshetraDraftView.PrizeRow[8];
        for (int i = 0; i < rows.Length; i++)
        {
            var (rim, back) = RimCard(list.transform, "Prize" + (i + 1), 4f, 20f);
            rim.color = ParchmentKit.Card;
            var label = Fit(PText(back.transform, "Label", "2-3 wins", 29, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(18f, 0f), new Vector2(132f, 44f)), 18f);
            var items = TileRow(back.transform, "Items", TextAnchor.MiddleLeft);
            Pin(items, ML, new Vector2(158f, 0f), new Vector2(180f, 80f));
            var note = Wrapped(PText(back.transform, "Note", "Epic chest", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black), 15f);
            Stretch(note.rectTransform, 344, 4, 16, 4);
            rows[i] = new KurukshetraDraftView.PrizeRow { root = rim.gameObject, rim = rim, back = back, label = label, items = items, note = note };
        }
        return rows;
    }

    static KurukshetraDraftView.Record RecordDots(Transform parent, Vector2 anchor, Vector2 pos)
    {
        const float step = 46f, size = 40f, lossAt = 7 * step + 22f;
        var box = NewUI("Record", parent);
        Pin((RectTransform)box.transform, anchor, pos, new Vector2(lossAt + 3 * step, 84f));
        var green = ParchmentKit.Hex("2F8246");
        var red = ParchmentKit.Hex("A8322A");
        (Image, GameObject) Dot(string name, float x, Color color, bool won)
        {
            var rim = PImage(box.transform, name, "Circle", TL, new Vector2(x, 0f), new Vector2(size, size));
            rim.color = ParchmentKit.Ink;
            PImage(rim.transform, "Empty", "Circle", MC, Vector2.zero, new Vector2(size - 6f, size - 6f)).color = ParchmentKit.Parchment;
            var mark = PImage(rim.transform, "Mark", "Circle", MC, Vector2.zero, new Vector2(size - 6f, size - 6f));
            mark.color = color;
            if (won) PIcon(mark.transform, "Icon", AssetDatabase.LoadAssetAtPath<Sprite>(IconDir + "/Hud_Check.png"), MC, Vector2.zero, 24f, Color.white);
            else Stretch(PText(mark.transform, "Icon", "X", 25, Color.white, TextAlignmentOptions.Center, PFont.Black).rectTransform, 0, 0, 0, 1);
            return (rim, mark.gameObject);
        }
        var r = new KurukshetraDraftView.Record { wins = new Image[7], winMarks = new GameObject[7], losses = new Image[3], lossMarks = new GameObject[3] };
        for (int i = 0; i < 7; i++) (r.wins[i], r.winMarks[i]) = Dot("Win" + (i + 1), i * step, green, true);
        for (int i = 0; i < 3; i++) (r.losses[i], r.lossMarks[i]) = Dot("Loss" + (i + 1), lossAt + i * step, red, false);
        r.winText = PText(box.transform, "Wins", "4 of 7 wins", 26, ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(0f, -46f), new Vector2(300f, 36f));
        r.lossText = Fit(PText(box.transform, "Losses", "1 of 3 losses", 26, red, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(lossAt, -46f), new Vector2(160f, 36f)), 18f);
        return r;
    }

    // ---------------------------------------------------------------- the pages

    static void MakeDraftStart(KurukshetraDraftView v, Transform page)
    {
        const float P = 24f, rightW = 700f, boxW = 370f;
        var left = SideColumn(page, "How", DraftRed, 0f, 1f, P, -(P + rightW + 20f)).transform;
        v.posers = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            float h = i == 1 ? 350f : 290f;
            v.posers[i] = PIcon(left, "Hero" + (i + 1), null, TC, new Vector2((i - 1) * 250f, i == 1 ? -18f : -78f), h, Color.white);
        }
        v.posers[1].transform.SetAsLastSibling();
        var steps = new[] { ("Draft five heroes", "Five times, pick one of three. You need not own them."), ("Fight other drafted teams", "Always one with as many wins and losses as yours."), ("Get stronger after each win", "A new hero, a skill or a star for this run.") };
        for (int i = 0; i < 3; i++)
        {
            float y = 392f + i * 100f;
            var dot = PImage(left, "Step" + (i + 1), "Circle", TL, new Vector2(36f, -y), new Vector2(76f, 76f));
            dot.color = DraftGold;
            Stretch(PText(dot.transform, "Number", (i + 1).ToString(), 40, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title).rectTransform, 0, 0, 0, 2);
            TopStrip(Fit(PText(left, "Title" + (i + 1), steps[i].Item1, 34, Color.white, TextAlignmentOptions.Left, PFont.Black), 22f).rectTransform, 136, y - 2, 30, 42);
            TopStrip(Fit(PText(left, "Text" + (i + 1), steps[i].Item2, 26, DraftSoft, TextAlignmentOptions.Left, PFont.Black), 18f).rectTransform, 136, y + 38, 30, 38);
        }
        (v.start, v.startLabel) = PButton(left, "Start", "Button_Gold", "Start: free run", 46, BL, Vector2.zero, new Vector2(300f, 120f));
        BottomStrip((RectTransform)v.start.transform, 36, 28, 36 + boxW + 20, 120);
        var box = PImage(left, "Price", "Card", BR, new Vector2(-36f, 32f), new Vector2(boxW, 112f));
        CornerRadius(box, 20f);
        box.color = DraftDark;
        v.price = Fit(PText(box.transform, "Price", "Then 100 tokens a run", 28, Color.white, TextAlignmentOptions.Center, PFont.Black), 18f);
        TopStrip(v.price.rectTransform, 12, 16, 12, 42);
        v.free = Fit(PText(box.transform, "Free", "Free again in 09:41:20", 24, DraftSoft, TextAlignmentOptions.Center, PFont.Black), 16f);
        TopStrip(v.free.rectTransform, 12, 58, 12, 38);

        var right = SideColumn(page, "Rewards", DraftSand, 1f, 1f, -(P + rightW), -P).transform;
        TopStrip(PText(right, "Title", "Rewards", 42, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 14, 24, 54);
        TopStrip(PText(right, "Sub", "A run ends at 7 wins or 3 losses.", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black).rectTransform, 24, 68, 24, 40);
        v.startPrizes = PrizeRows(right, 118, 112);
        var bar = PImage(right, "Best", "Card");
        CornerRadius(bar, 20f);
        bar.color = DraftGold;
        BottomStrip(bar.rectTransform, 18, 20, 18, 72);
        v.best = Fit(PText(bar.transform, "Text", "Your best run so far: 5 wins", 29, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 18f);
        Stretch(v.best.rectTransform, 22, 0, 22, 2);
    }

    static void MakeDraftPick(KurukshetraDraftView v, Transform page)
    {
        const float P = 24f, teamH = 146f;
        var ink = ParchmentKit.Ink;
        var cards = NewUI("Offer", page);
        Stretch((RectTransform)cards.transform, P, P, P, P + teamH + 20f);
        v.picks = new KurukshetraDraftView.PickCard[3];
        for (int i = 0; i < 3; i++)
        {
            var (rim, back) = RimCard(cards.transform, "Hero" + (i + 1), 6f, 28f);
            rim.color = v.rimNormal;
            Column(rim.rectTransform, i, 3, 24f, 0f, 0f);
            var c = v.picks[i] = new KurukshetraDraftView.PickCard();
            var sky = PImage(back.transform, "Sky", "Card");
            CornerRadius(sky, 20f);
            sky.color = ParchmentKit.Hex("CFDFEC");
            TopStrip(sky.rectTransform, 24, 18, 24, 268);
            c.picture = PIcon(sky.transform, "Picture", null, MC, Vector2.zero, 262f, Color.white);
            (c.roleBack, c.role) = RolePill(sky.transform, TL, new Vector2(14f, -12f), new Vector2(136f, 44f));
            c.title = Fit(PText(back.transform, "Name", "Lakshmi", 42, ink, TextAlignmentOptions.Left, PFont.Title), 24f);
            TopStrip(c.title.rectTransform, 26, 296, 240, 54);
            c.attack = Fit(PText(back.transform, "Attack", "Melee, magical", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-26f, -302f), new Vector2(210f, 42f)), 16f);
            c.skill = Fit(PText(back.transform, "Skill", "Lotus Blessing", 29, DraftSkill, TextAlignmentOptions.Left, PFont.Black), 18f);
            TopStrip(c.skill.rectTransform, 26, 350, 26, 42);
            c.text = Wrapped(PText(back.transform, "Text", "30% chance each round: heals the lowest-HP ally.", 25, ink, TextAlignmentOptions.TopLeft, PFont.Black), 16f);
            Stretch(c.text.rectTransform, 26, 394, 26, 124);
            (c.pick, c.label) = PButton(back.transform, "Pick", "Button_Gold", "Pick Lakshmi", 38, BL, Vector2.zero, new Vector2(300f, 92f));
            Fit((TextMeshProUGUI)c.label, 22f);
            BottomStrip((RectTransform)c.pick.transform, 24, 20, 24, 92);
        }

        var bar = PImage(page, "Team", "Card");
        CornerRadius(bar, 26f);
        bar.color = DraftRed;
        BottomStrip(bar.rectTransform, P, P, P, teamH);
        PText(bar.transform, "Title", "My team", 36, Color.white, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(26f, 0f), new Vector2(160f, 60f));
        v.hint = Wrapped(PText(bar.transform, "Hint", "You have no healer or support yet", 25, DraftGold, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-24f, 0f), new Vector2(250f, 110f)), 17f);
        var row = NewUI("Heroes", bar.transform);
        Stretch((RectTransform)row.transform, 196, 16, 290, 16);
        v.picked = new KurukshetraDraftView.Mate[5];
        for (int i = 0; i < 5; i++)
        {
            var m = v.picked[i] = DraftMateCard(row.transform, i, false);
            m.role = Fit(PText(m.back.transform, "Role", "Tank", 23, DraftSoft, TextAlignmentOptions.TopLeft, PFont.Black), 15f);
            Stretch(m.role.rectTransform, 112, 60, 8, 8);
            m.empty = PText(m.back.transform, "Empty", "Pick 4", 29, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(m.empty.rectTransform, 0, 0, 0, 2);
        }
    }

    /// <summary>A hero on the red bar at the bottom: one of five beside each other.</summary>
    static KurukshetraDraftView.Mate DraftMateCard(Transform row, int i, bool stars)
    {
        var back = PImage(row, "Hero" + (i + 1), "Card", true);
        CornerRadius(back, 20f);
        back.color = DraftMate;
        Column(back.rectTransform, i, 5, 14f, 0f, 0f);
        var m = new KurukshetraDraftView.Mate { back = back, fade = back.gameObject.AddComponent<CanvasGroup>(), icons = new Image[0], slots = new Button[0], stars = new Image[0] };
        m.face = BrawlFace(back.transform, "Face", ML, new Vector2(12f, 0f), 88f);
        m.title = Fit(PText(back.transform, "Name", "Hanuman", 28, Color.white, TextAlignmentOptions.BottomLeft, PFont.Black), 15f);
        Stretch(m.title.rectTransform, 112, 8, 8, 56);
        if (stars) m.stars = StarRow(back.transform, ML, new Vector2(110f, -22f), 30f);
        return m;
    }

    static void MakeDraftRun(KurukshetraDraftView v, Transform page)
    {
        const float P = 24f, gridW = 700f, prizeW = 540f, gap = 20f, topH = 260f;
        var ink = ParchmentKit.Ink;
        var left = SideColumn(page, "Formation", DraftRed, 0f, 0f, P, P + gridW).transform;
        TopStrip(PText(left, "Title", "My team", 42, Color.white, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 10, 300, 54);
        TopStrip(PText(left, "Hint", "Drag heroes to move them", 25, DraftSoft, TextAlignmentOptions.Right, PFont.Black).rectTransform, 300, 18, 24, 40);
        v.cellEmpty = DraftMate;
        v.cellTaken = ParchmentKit.Hex("F8E3DE");
        v.cellPicked = ParchmentKit.Hex("FFC95C");
        v.cells = FormationCells(left, new Vector2(155f, 178f), 130f, v.cellEmpty);
        BottomStrip(PText(left, "Back", "Back", 27, Color.white, TextAlignmentOptions.Left, PFont.Black).rectTransform, 24, 14, 500, 42);
        BottomStrip(PText(left, "Front", "Front: meets the enemy first", 27, DraftGold, TextAlignmentOptions.Right, PFont.Black).rectTransform, 200, 14, 24, 42);

        // ---------------------------------------------------------------- the next fight and the five
        var midGo = NewUI("Middle", page);
        Stretch((RectTransform)midGo.transform, P + gridW + gap, P, P + prizeW + gap, P);
        var top = PImage(midGo.transform, "Next", "Card");
        CornerRadius(top, 24f);
        top.color = ParchmentKit.Card;
        TopStrip(top.rectTransform, 0, 0, 0, topH);
        v.record = RecordDots(top.transform, TL, new Vector2(24f, -20f));
        var foe = PImage(top.transform, "Foe", "Card");
        CornerRadius(foe, 20f);
        foe.color = ParchmentKit.Parchment;
        BottomStrip(foe.rectTransform, 18, 18, 18, 122);
        v.foeFace = BrawlFace(foe.transform, "Face", ML, new Vector2(14f, 0f), 94f);
        v.foeName = Fit(PText(foe.transform, "Name", "Arjun [RK]", 32, ink, TextAlignmentOptions.BottomLeft, PFont.Black), 18f);
        Stretch(v.foeName.rectTransform, 122, 8, 206, 70);
        v.foeSub = Wrapped(PText(foe.transform, "Sub", "Also 4 wins and 1 loss", 25, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black), 18f);
        Stretch(v.foeSub.rectTransform, 122, 54, 206, 6);
        (v.fight, _) = PButton(foe.transform, "Fight", "Button_Gold", "Fight", 42, MR, new Vector2(-14f, 0f), new Vector2(184f, 98f));

        var list = NewUI("Heroes", midGo.transform);
        Stretch((RectTransform)list.transform, 0, topH + 12, 0, 0);
        v.team = new KurukshetraDraftView.Mate[5];
        for (int i = 0; i < 5; i++)
        {
            var row = PImage(list.transform, "Hero" + (i + 1), "Card", true);
            CornerRadius(row, 22f);
            row.color = v.rowNormal;
            row.rectTransform.anchorMin = new Vector2(0f, 1f - (i + 1) / 5f);
            row.rectTransform.anchorMax = new Vector2(1f, 1f - i / 5f);
            row.rectTransform.offsetMin = new Vector2(0f, i == 4 ? 0f : 5f);
            row.rectTransform.offsetMax = new Vector2(0f, i == 0 ? 0f : -5f);
            var m = v.team[i] = new KurukshetraDraftView.Mate { back = row, button = PTap(row.gameObject, row, null, 1.01f), icons = new Image[2], slots = new Button[2] };
            m.face = BrawlFace(row.transform, "Face", ML, new Vector2(14f, 0f), 90f);
            m.title = Fit(PText(row.transform, "Name", "Hanuman", 32, ink, TextAlignmentOptions.BottomLeft, PFont.Black), 18f);
            Stretch(m.title.rectTransform, 118, 10, 196, 58);
            (m.roleBack, m.role) = RolePill(row.transform, ML, new Vector2(118f, -24f), new Vector2(104f, 36f));
            m.stars = StarRow(row.transform, ML, new Vector2(228f, -24f), 27f);
            for (int k = 0; k < 2; k++)
            {
                var pos = new Vector2(k == 0 ? -102f : -14f, 0f);
                var hole = PImage(row.transform, "Empty" + (k + 1), "Card", MR, pos, new Vector2(80f, 80f));
                CornerRadius(hole, 16f);
                hole.color = DraftSand;
                m.icons[k] = BrawlSkill(row.transform, "Skill" + (k + 1), MR, pos, 80f, out var back);
                m.slots[k] = PTap(back.gameObject, back, null, 1.03f);
            }
        }

        var right = SideColumn(page, "Prizes", DraftSand, 1f, 1f, -(P + prizeW), -P).transform;
        TopStrip(PText(right, "Title", "Your reward now", 40, ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 12, 24, 54);
        v.runPrizes = PrizeRows(right, 76, 226);
        var note = Wrapped(PText(right, "Note", "You keep the best row you reach. Bots stand in when no team has your record.", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black), 16f);
        BottomStrip(note.rectTransform, 24, 132, 24, 82);
        (v.stop, v.stopLabel) = PButton(right, "Stop", "Button_Teal", "End the run", 36, BL, Vector2.zero, new Vector2(300f, 94f));
        BottomStrip((RectTransform)v.stop.transform, 24, 22, 24, 94);
    }

    static void MakeDraftShop(KurukshetraDraftView v, Transform page)
    {
        const float P = 24f, teamH = 216f;
        var ink = ParchmentKit.Ink;
        var cards = NewUI("Offer", page);
        Stretch((RectTransform)cards.transform, P, P, P, P + teamH + 20f);
        v.shop = new KurukshetraDraftView.ShopCard[3];
        for (int i = 0; i < 3; i++)
        {
            var (rim, back) = RimCard(cards.transform, "Upgrade" + (i + 1), 6f, 28f);
            Column(rim.rectTransform, i, 3, 24f, 0f, 0f);
            var c = v.shop[i] = new KurukshetraDraftView.ShopCard { root = rim.gameObject, rim = rim, back = back };
            c.kind = PText(back.transform, "Kind", "New hero", 27, DraftSkill, TextAlignmentOptions.Center, PFont.Black);
            TopStrip(c.kind.rectTransform, 24, 14, 24, 40);
            c.picture = PIcon(back.transform, "Picture", ParchmentKit.S("Star"), TC, new Vector2(0f, -174f), 226f, Color.white);
            c.picture.rectTransform.pivot = new Vector2(0.5f, 0.5f);   // smaller pictures stay in the middle
            c.title = Fit(PText(back.transform, "Name", "Krishna", 42, ink, TextAlignmentOptions.Center, PFont.Title), 24f);
            TopStrip(c.title.rectTransform, 24, 296, 24, 54);
            c.text = Wrapped(PText(back.transform, "Text", "One hero is a star stronger for the rest of this run.", 25, ink, TextAlignmentOptions.Top, PFont.Black), 15f);
            Stretch(c.text.rectTransform, 28, 354, 28, 122);
            (c.take, c.label) = PButton(back.transform, "Take", "Button_Gold", "Take", 38, BL, Vector2.zero, new Vector2(300f, 90f));
            BottomStrip((RectTransform)c.take.transform, 24, 20, 24, 90);
        }

        var bar = PImage(page, "Team", "Card");
        CornerRadius(bar, 26f);
        bar.color = DraftRed;
        BottomStrip(bar.rectTransform, P, P, P, teamH);
        v.who = Fit(PText(bar.transform, "Who", "Who learns Vampiric Aura?", 36, Color.white, TextAlignmentOptions.Left, PFont.Title), 22f);
        TopStrip(v.who.rectTransform, 26, 14, 620, 50);
        PText(bar.transform, "Note", "A new hero takes the place of the one you tap.", 25, DraftSoft, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-26f, -20f), new Vector2(600f, 40f));
        var row = NewUI("Heroes", bar.transform);
        Stretch((RectTransform)row.transform, 24, 76, 310, 20);
        v.takers = new KurukshetraDraftView.Mate[5];
        for (int i = 0; i < 5; i++)
        {
            var m = v.takers[i] = DraftMateCard(row.transform, i, true);
            m.button = PTap(m.back.gameObject, m.back, null, 1.02f);
        }
        (v.confirm, _) = PButton(bar.transform, "Confirm", "Button_Gold", "Confirm", 40, BR, new Vector2(-24f, 18f), new Vector2(266f, 122f));
    }

    static void MakeDraftOver(KurukshetraDraftView v, Transform page)
    {
        const float P = 24f, rightW = 740f;
        var ink = ParchmentKit.Ink;
        var left = SideColumn(page, "Result", DraftRed, 0f, 1f, P, -(P + rightW + 20f)).transform;
        v.overWins = PText(left, "Wins", "5 wins", 130, DraftGold, TextAlignmentOptions.Center, PFont.Title);
        TopStrip(v.overWins.rectTransform, 24, 40, 24, 150);
        v.overSub = Fit(PText(left, "Sub", "Your best run so far!", 36, Color.white, TextAlignmentOptions.Center, PFont.Black), 22f);
        TopStrip(v.overSub.rectTransform, 24, 194, 24, 54);
        var box = PImage(left, "Record", "Card", TC, new Vector2(0f, -266f), new Vector2(560f, 124f));
        CornerRadius(box, 26f);
        box.color = ParchmentKit.Card;
        v.overRecord = RecordDots(box.transform, TC, new Vector2(4f, -20f));
        v.overTeam = new KurukshetraDraftView.Mate[5];
        for (int i = 0; i < 5; i++)
        {
            var hit = PImage(left, "Hero" + (i + 1), "Card", TC, new Vector2((i - 2) * 200f, -430f), new Vector2(190f, 250f), true);
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            var m = v.overTeam[i] = new KurukshetraDraftView.Mate { back = hit, button = PTap(hit.gameObject, hit, null, 1.03f), fade = hit.gameObject.AddComponent<CanvasGroup>(), icons = new Image[0], slots = new Button[0] };
            m.face = BrawlFace(hit.transform, "Face", TC, Vector2.zero, 146f);
            m.title = Fit(PText(hit.transform, "Name", "Hanuman", 29, Color.white, TextAlignmentOptions.Center, PFont.Black), 17f);
            TopStrip(m.title.rectTransform, 2, 152, 2, 42);
            m.stars = StarRow(hit.transform, TC, new Vector2(0f, -196f), 32f);
        }
        v.overNote = Fit(PText(left, "Note", "Other players now meet your team in their runs.", 26, DraftSoft, TextAlignmentOptions.Center, PFont.Black), 18f);
        BottomStrip(v.overNote.rectTransform, 24, 26, 24, 44);

        var right = SideColumn(page, "Reward", DraftSand, 1f, 1f, -(P + rightW), -P).transform;
        TopStrip(PText(right, "Title", "Your reward", 46, ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 32, 26, 32, 60);
        var card = PImage(right, "Items", "Card");
        CornerRadius(card, 24f);
        card.color = ParchmentKit.Card;
        TopStrip(card.rectTransform, 32, 104, 32, 220);
        v.reward = TileRow(card.transform, "Row", TextAnchor.MiddleCenter);
        v.reward.GetComponent<HorizontalLayoutGroup>().spacing = 26f;
        Stretch(v.reward, 10, 10, 10, 10);
        v.nextTitle = PText(right, "Next", "Next time: 6 wins", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.nextTitle.rectTransform, 32, 346, 32, 42);
        v.nextReward = TileRow(right, "NextItems", TextAnchor.MiddleLeft);
        Pin(v.nextReward, TL, new Vector2(32f, -396f), new Vector2(190f, 88f));
        v.nextNote = Fit(PText(right, "NextNote", "Epic chest", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(236f, -418f), new Vector2(420f, 44f)), 18f);
        (v.take, _) = PButton(right, "Take", "Button_Gold", "Take the reward", 46, BL, Vector2.zero, new Vector2(300f, 118f));
        BottomStrip((RectTransform)v.take.transform, 32, 78, 32, 118);
        v.again = Fit(PText(right, "Again", "Another run: 100 tokens, or free in 09:41:20", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black), 17f);
        BottomStrip(v.again.rectTransform, 24, 24, 24, 42);
    }
}
