using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Kingdom Knockout with the laurel shop (phase 6 design board). Prefab: Screens/KingdomKnockout.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Kingdom Knockout", priority = 46)]
    public static void RebuildKingdomKnockout()
    {
        var reg = Screens();
        BuildKingdomKnockout(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildKingdomKnockout(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        UiTheme.Instance.laurelIcon = GameIcon("Laurel");
        EditorUtility.SetDirty(UiTheme.Instance);
        reg.kingdomKnockout = SavePrefab<KingdomKnockoutView>(MakeKingdomKnockout(reg.rewardTile), ScreenDir, "KingdomKnockout", overwrite);
    }

    static readonly Color KoPurple = ParchmentKit.Hex("4B2A5E"), KoDark = ParchmentKit.Hex("341C43"), KoPale = ParchmentKit.Hex("E3D2EE"), KoGold = ParchmentKit.Hex("FFD877"), KoSand = ParchmentKit.Hex("E6D3B4"), KoGreen = ParchmentKit.Hex("1F6135");

    static Image LaurelIcon(Transform parent, Vector2 anchor, Vector2 pos, float size)
    {
        var img = PImage(parent, "Laurel", "Card", anchor, pos, new Vector2(size, size));
        img.sprite = GameIcon("Laurel");
        img.type = Image.Type.Simple;
        img.preserveAspect = true;
        return img;
    }

    static Image KoBox(Transform parent, string name, Color color, float radius = 22f, bool raycast = false)
    {
        var b = PImage(parent, name, "Card", raycast);
        CornerRadius(b, radius);
        b.color = color;
        return b;
    }

    static TextMeshProUGUI KoText(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, bool wrap = false, PFont font = PFont.Black)
    {
        var t = Fit(PText(parent, name, text, size, color, align, font), size * 0.62f);
        if (wrap) t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    static VerticalLayoutGroup KoColumn(GameObject go, float gap, bool fill)
    {
        var l = go.AddComponent<VerticalLayoutGroup>();
        l.spacing = gap;
        l.childControlWidth = l.childControlHeight = l.childForceExpandWidth = true;
        l.childForceExpandHeight = fill;
        return l;
    }

    static TMP_Text[] KoRules(Transform box, int count, float size, float gap)
    {
        var list = NewUI("Rules", box);
        Stretch((RectTransform)list.transform, 22, 16, 20, 16);
        KoColumn(list, gap, true);
        var texts = new TMP_Text[count];
        for (int i = 0; i < count; i++)
        {
            var row = NewUI("Rule" + (i + 1), list.transform);
            var dot = PImage(row.transform, "Dot", "Circle", ML, Vector2.zero, new Vector2(14f, 14f));
            dot.color = KoGold;
            texts[i] = KoText(row.transform, "Text", "One fight decides a match.", size, Color.white, TextAlignmentOptions.Left, true);
            Stretch(texts[i].rectTransform, 30, 0, 0, 0);
        }
        return texts;
    }

    static GameObject MakeKingdomKnockout(RewardTileView tile)
    {
        const float head = 116f, side = 20f, P = 24f;
        var root = PRoot("KingdomKnockout");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<KingdomKnockoutView>();
        v.tilePrefab = tile;
        (v.card, v.mine, v.won, v.lost, v.soon) = (ParchmentKit.Card, KoGold, ParchmentKit.Hex("D3EBD9"), ParchmentKit.Hex("EBCFC8"), ParchmentKit.Hex("5F3C74"));
        var header = PHeader(root.transform, "Kingdom Knockout");
        v.back = header.back;
        v.title = Fit(header.title, 30f);
        Stretch(header.title.rectTransform, 156, 0, 800, 0);
        TopStrip(header.title.rectTransform, 156, 22, 800, 76);
        var pill = PImage(root.transform, "Laurels", "Pill_Dark", TR, new Vector2(-28f, -24f), new Vector2(330f, 70f), true);
        LaurelIcon(pill.transform, ML, new Vector2(12f, 0f), 50f);
        v.laurelsText = PText(pill.transform, "Count", "240", 30, Color.white, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(74f, 1f), new Vector2(120f, 50f));
        var shop = PImage(pill.transform, "Shop", "Card", MR, new Vector2(-10f, 0f), new Vector2(116f, 50f));
        CornerRadius(shop, 25f);
        shop.color = ParchmentKit.Gold;
        Stretch(PText(shop.transform, "Text", "Shop", 27, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title).rectTransform, 0, 0, 0, 2);
        v.laurels = PTap(pill.gameObject, pill, null, 1.03f);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-378f, -30f), new Vector2(400f, 58f));
        v.timer = Fit(PText(timer.transform, "Text", "Quarterfinal in 24:05", 26, Color.white, TextAlignmentOptions.Center, PFont.Black), 16f);
        Stretch(v.timer.rectTransform, 14, 0, 14, 3);
        var panel = KoBox(root.transform, "Panel", ParchmentKit.Parchment, 26f);
        Stretch(panel.rectTransform, side, head, side, side);
        GameObject Page(string name) { var p = NewUI(name, panel.transform); Stretch((RectTransform)p.transform, P, P, P, P); p.SetActive(false); return p; }
        MakeKoSign(v, (v.signPage = Page("SignUp")).transform);
        MakeKoDuel(v, (v.duelPage = Page("NextOpponent")).transform);
        MakeKoTree(v, (v.treePage = Page("Bracket")).transform);
        MakeKoMatch(v, (v.matchPage = Page("Match")).transform);
        MakeKoBets(v, (v.betsPage = Page("MyBets")).transform);
        MakeKoShop(v, (v.shopPage = Page("LaurelShop")).transform);
        v.callout = PCallout(root.transform);
        return root;
    }

    /// <summary>A column at the left (width > 0) or right (width < 0) edge of a page.</summary>
    static RectTransform KoSide(Graphic g, float width)
    {
        var rt = g.rectTransform;
        bool left = width > 0f;
        rt.anchorMin = new Vector2(left ? 0f : 1f, 0f);
        rt.anchorMax = new Vector2(left ? 0f : 1f, 1f);
        rt.offsetMin = new Vector2(left ? 0f : width, 0f);
        rt.offsetMax = new Vector2(left ? width : 0f, 0f);
        return rt;
    }

    static void MakeKoSign(KingdomKnockoutView v, Transform page)
    {
        const float leftW = 640f, rightW = 580f, gap = 20f;
        var leftBox = KoBox(page, "Team", KoPurple, 26f);
        KoSide(leftBox, leftW);
        var left = leftBox.transform;
        v.teamTitle = KoText(left, "Title", "Your tournament team", 40, Color.white, TextAlignmentOptions.Left, false, PFont.Title);
        TopStrip(v.teamTitle.rectTransform, 24, 16, 24, 52);
        v.team = new AvatarIconView[5];
        for (int i = 0; i < 5; i++) v.team[i] = BrawlFace(left, "Hero" + (i + 1), TL, new Vector2(24f + i * 120f, -82f), 110f);
        v.teamPower = KoText(left, "Power", "Power 9,040", 32, KoGold, TextAlignmentOptions.Left);
        TopStrip(v.teamPower.rectTransform, 26, 210, 260, 66);
        (v.change, _) = PButton(left, "Change", "Button_Teal", "Change", 30, TR, new Vector2(-24f, -208f), new Vector2(210f, 74f));
        var rules = KoBox(left, "RulesBox", KoDark);
        Stretch(rules.rectTransform, 20, 300, 20, 206);
        v.rules = KoRules(rules.transform, 4, 25, 8);
        v.signNote = KoText(left, "Note", "87 players are in.", 25, KoPale, TextAlignmentOptions.Center, true);
        BottomStrip(v.signNote.rectTransform, 24, 128, 24, 68);
        (v.sign, v.signLabel) = PButton(left, "Sign", "Button_Gold", "Sign up", 46, BL, Vector2.zero, new Vector2(300f, 100f));
        BottomStrip((RectTransform)v.sign.transform, 22, 20, 22, 104);

        var mid = NewUI("Day", page);
        Stretch((RectTransform)mid.transform, leftW + gap, 0, rightW + gap, 0);
        KoColumn(mid, 9f, true);
        v.day = new KingdomKnockoutView.DayRow[9];
        for (int i = 0; i < 9; i++)
        {
            var row = KoBox(mid.transform, "Row" + (i + 1), ParchmentKit.Card, 20f);
            var time = KoText(row.transform, "Time", "17:00", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, false, PFont.Title);
            Stretch(time.rectTransform, 22, 0, 0, 2);
            time.rectTransform.anchorMax = new Vector2(0f, 1f);
            time.rectTransform.offsetMax = new Vector2(132f, 0f);
            var texts = NewUI("Texts", row.transform);
            Stretch((RectTransform)texts.transform, 142, 6, 16, 6);
            KoColumn(texts, 0f, false).childAlignment = TextAnchor.MiddleLeft;
            var title = PText(texts.transform, "Title", "Round of 16", 27, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
            title.textWrappingMode = TextWrappingModes.Normal;
            var note = PText(texts.transform, "Note", "Bracket and bets open", 22, KoGreen, TextAlignmentOptions.Left, PFont.Black);
            v.day[i] = new KingdomKnockoutView.DayRow { root = row.gameObject, back = row, time = time, title = title, note = note };
        }

        var rightBox = KoBox(page, "Rewards", KoSand, 26f);
        KoSide(rightBox, -rightW);
        TopStrip(PText(rightBox.transform, "Title", "Rewards", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 22, 12, 22, 50);
        var list = NewUI("List", rightBox.transform);
        Stretch((RectTransform)list.transform, 18, 70, 18, 78);
        KoColumn(list, 8f, true);
        v.prizes = new KingdomKnockoutView.PrizeRow[7];
        for (int i = 0; i < 7; i++)
        {
            var row = KoBox(list.transform, "Prize" + (i + 1), ParchmentKit.Card, 20f);
            var title = KoText(row.transform, "Title", "Round of 32", 26, ParchmentKit.Ink, TextAlignmentOptions.Left);
            Stretch(title.rectTransform, 18, 0, 366, 2);
            var tiles = TileRow(row.transform, "Tiles", TextAnchor.MiddleRight);
            tiles.GetComponent<HorizontalLayoutGroup>().childControlWidth = tiles.GetComponent<HorizontalLayoutGroup>().childControlHeight = false;
            Stretch(tiles, 180, 4, 14, 4);
            v.prizes[i] = new KingdomKnockoutView.PrizeRow { root = row.gameObject, title = title, tiles = tiles };
        }
        var top = KoText(rightBox.transform, "Note", "The top three win a frame nobody else can have.", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Center, true);
        BottomStrip(top.rectTransform, 18, 10, 18, 62);
    }

    static KingdomKnockoutView.TeamCard KoCard(Transform parent, string name, Color color)
    {
        var box = KoBox(parent, name, color, 26f);
        var c = new KingdomKnockoutView.TeamCard { root = box.gameObject, face = BrawlFace(box.transform, "Face", TL, new Vector2(24f, -22f), 116f) };
        c.who = KoText(box.transform, "Name", "Meera", 44, Color.white, TextAlignmentOptions.Left, false, PFont.Title);
        TopStrip(c.who.rectTransform, 160, 22, 190, 62);
        c.sub = KoText(box.transform, "Sub", "Seed 4, [LTS]", 26, ParchmentKit.Hex("CFD9F0"), TextAlignmentOptions.Left);
        TopStrip(c.sub.rectTransform, 160, 84, 190, 40);
        c.power = PText(box.transform, "Power", "9,310", 42, KoGold, TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(-24f, -22f), new Vector2(170f, 60f));
        PText(box.transform, "Unit", "power", 23, ParchmentKit.Hex("CFD9F0"), TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-24f, -84f), new Vector2(170f, 36f));
        var row = NewUI("Heroes", box.transform);
        TopStrip((RectTransform)row.transform, 24, 154, 24, 108);
        c.heroes = new AvatarIconView[5];
        for (int i = 0; i < 5; i++)
        {
            c.heroes[i] = BrawlFace(row.transform, "Hero" + (i + 1), ML, Vector2.zero, 104f);
            var rt = (RectTransform)c.heroes[i].transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(i / 4f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
        }
        return c;
    }

    /// <summary>The two teams side by side at the top of a page.</summary>
    static (KingdomKnockoutView.TeamCard, KingdomKnockoutView.TeamCard, RectTransform) KoVersus(Transform page)
    {
        var a = KoCard(page, "TeamA", ParchmentKit.Hex("2A4B78"));
        var b = KoCard(page, "TeamB", ParchmentKit.Hex("7A2B24"));
        void Place(GameObject go, float x0, float x1, float l, float r)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(x0, 1f);
            rt.anchorMax = new Vector2(x1, 1f);
            rt.offsetMin = new Vector2(l, -286f);
            rt.offsetMax = new Vector2(r, 0f);
        }
        Place(a.root, 0f, 0.5f, 0f, -60f);
        Place(b.root, 0.5f, 1f, 60f, 0f);
        PText(page, "Versus", "VS", 62, ParchmentKit.Hex("B5382D"), TextAlignmentOptions.Center, PFont.Title, TC, new Vector2(0f, -100f), new Vector2(120f, 84f));
        return (a, b, (RectTransform)b.root.transform);
    }

    static void MakeKoDuel(KingdomKnockoutView v, Transform page)
    {
        RectTransform foe;
        (v.duelMe, v.duelFoe, foe) = KoVersus(page);
        var wait = KoBox(page, "Wait", KoSand, 26f);   // stands where the opponent will
        wait.rectTransform.anchorMin = foe.anchorMin;
        wait.rectTransform.anchorMax = foe.anchorMax;
        wait.rectTransform.offsetMin = foe.offsetMin;
        wait.rectTransform.offsetMax = foe.offsetMax;
        wait.transform.SetSiblingIndex(foe.GetSiblingIndex());
        v.duelWait = KoText(wait.transform, "Text", "Your opponent is found when this round is fought.", 32, ParchmentKit.Ink, TextAlignmentOptions.Center, true);
        Stretch(v.duelWait.rectTransform, 40, 20, 40, 20);

        var next = KoBox(page, "Next", KoPurple, 26f).transform;
        TopStrip((RectTransform)next, 0, 306, 0, 130);
        v.duelTitle = KoText(next, "Title", "Your next match: 16:00", 42, Color.white, TextAlignmentOptions.Left, false, PFont.Title);
        TopStrip(v.duelTitle.rectTransform, 28, 14, 400, 56);
        v.duelSub = KoText(next, "Sub", "One fight decides.", 27, KoPale, TextAlignmentOptions.Left);
        TopStrip(v.duelSub.rectTransform, 28, 70, 400, 42);
        (v.duelChange, _) = PButton(next, "Change", "Button_Gold", "Change my team", 34, MR, new Vector2(-22f, 0f), new Vector2(350f, 90f));

        var list = NewUI("Past", page);
        Stretch((RectTransform)list.transform, 0, 456, 0, 110);
        var col = KoColumn(list, 9f, false);
        col.childAlignment = TextAnchor.UpperCenter;
        v.past = new KingdomKnockoutView.PastRow[4];
        for (int i = 0; i < 4; i++)
        {
            var row = KoBox(list.transform, "Round" + (i + 1), ParchmentKit.Card, 20f);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 76f;
            var r = new KingdomKnockoutView.PastRow { root = row.gameObject };
            r.title = KoText(row.transform, "Title", "Round of 64", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left);
            Pin(r.title.rectTransform, ML, new Vector2(24f, 0f), new Vector2(260f, 50f));
            r.text = KoText(row.transform, "Text", "You beat Kiran", 30, ParchmentKit.Ink, TextAlignmentOptions.Left);
            Stretch(r.text.rectTransform, 300, 0, 380, 2);
            r.state = PText(row.transform, "State", "Won", 28, KoGreen, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-206f, 0f), new Vector2(150f, 50f));
            (r.watch, _) = PButton(row.transform, "Watch", "Button_Teal", "Watch", 26, MR, new Vector2(-14f, 0f), new Vector2(170f, 62f));
            v.past[i] = r;
        }
        var note = KoBox(page, "Note", KoGold);
        BottomStrip(note.rectTransform, 0, 0, 0, 90);
        v.duelNote = KoText(note.transform, "Text", "When 16 players are left, the bracket opens.", 28, ParchmentKit.Ink, TextAlignmentOptions.Left, true);
        Stretch(v.duelNote.rectTransform, 28, 4, 380, 6);
        v.duelStill = PText(note.transform, "Still", "32 of 87 still in", 32, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, MR, new Vector2(-28f, 0f), new Vector2(340f, 60f));
    }

    static KingdomKnockoutView.Seat KoSeat(Transform match, string name, bool top)
    {
        const float H = 50f;
        var back = KoBox(match, name, ParchmentKit.Card, 14f);
        var rt = back.rectTransform;
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(1f, 0.5f);
        rt.offsetMin = new Vector2(0f, top ? 1.5f : -H - 1.5f);
        rt.offsetMax = new Vector2(0f, top ? H + 1.5f : -1.5f);
        var s = new KingdomKnockoutView.Seat { back = back, fade = back.gameObject.AddComponent<CanvasGroup>(), face = BrawlFace(back.transform, "Face", ML, new Vector2(6f, 0f), 42f) };
        s.seed = PText(back.transform, "Seed", "16", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, ML, new Vector2(50f, 0f), new Vector2(38f, 40f));
        s.who = KoText(back.transform, "Name", "Meera", 26, ParchmentKit.Ink, TextAlignmentOptions.Left);
        Stretch(s.who.rectTransform, 92, 0, 66, 2);
        s.state = PText(back.transform, "State", "Won", 21, KoGreen, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-12f, 0f), new Vector2(60f, 40f));
        return s;
    }

    static void MakeKoTree(KingdomKnockoutView v, Transform page)
    {
        const float rightW = 480f, gap = 20f, colW = 0.225f, colStep = 0.258f;
        var area = KoBox(page, "Tree", KoPurple, 26f);
        Stretch(area.rectTransform, 0, 0, rightW + gap, 0);
        var inner = NewUI("Inner", area.transform).transform;
        Stretch((RectTransform)inner, 16, 10, 16, 10);
        v.tree = new KingdomKnockoutView.Match[16];
        float X(int round) => (4 - round) * colStep;
        float Y(int round, int slot) => round == 1 ? slot == 0 ? 0.5f : 0.16f : 1f - (slot + 0.5f) / (1 << (round - 1));
        for (int i = 0; i < 16; i++)
        {
            var (round, slot) = i < 8 ? (4, i) : i < 12 ? (3, i - 8) : i < 14 ? (2, i - 12) : (1, i - 14);
            var hit = PImage(inner, $"Match{round}_{slot + 1}", "Card", true);
            hit.color = Color.clear;
            var rt = hit.rectTransform;
            rt.anchorMin = new Vector2(X(round), Y(round, slot));
            rt.anchorMax = new Vector2(X(round) + colW, Y(round, slot));
            rt.offsetMin = new Vector2(0f, -53f);
            rt.offsetMax = new Vector2(0f, 53f);
            var m = v.tree[i] = new KingdomKnockoutView.Match { root = hit.gameObject, tap = PTap(hit.gameObject, hit, null, 1.01f) };
            m.a = KoSeat(hit.transform, "A", true);
            m.b = KoSeat(hit.transform, "B", false);
            if (round == 1)
            {
                var t = PText(hit.transform, "Title", slot == 0 ? "Final" : "Third place", slot == 0 ? 40 : 28, slot == 0 ? KoGold : Color.white, TextAlignmentOptions.Center, PFont.Title);
                t.rectTransform.anchorMin = new Vector2(0f, 1f);
                t.rectTransform.anchorMax = Vector2.one;
                t.rectTransform.offsetMin = new Vector2(0f, 4f);
                t.rectTransform.offsetMax = new Vector2(0f, 58f);
                m.wires = new Image[0];
                continue;
            }
            // out of the match, along to the height of the next one, and into it. Under the matches, in the space of the whole tree
            float x0 = X(round) + colW, x2 = X(round - 1), x1 = (x0 + x2) / 2f, y0 = Y(round, slot), y1 = Y(round - 1, slot / 2);
            Image Line(string name, float ax, float ay, float bx, float by, bool flat)
            {
                var w = PSolid(hit.transform, name, KoPale);
                w.transform.SetParent(inner, false);
                w.transform.SetAsFirstSibling();
                w.rectTransform.anchorMin = new Vector2(Mathf.Min(ax, bx), Mathf.Min(ay, by));
                w.rectTransform.anchorMax = new Vector2(Mathf.Max(ax, bx), Mathf.Max(ay, by));
                w.rectTransform.offsetMin = flat ? new Vector2(0f, -2.5f) : new Vector2(-2.5f, -2.5f);
                w.rectTransform.offsetMax = flat ? new Vector2(0f, 2.5f) : new Vector2(2.5f, 2.5f);
                return w;
            }
            m.wires = new[] { Line($"Wire{round}_{slot}a", x0, y0, x1, y0, true), Line($"Wire{round}_{slot}b", x1, y0, x1, y1, false), Line($"Wire{round}_{slot}c", x1, y1, x2, y1, true) };
        }

        var right = NewUI("Side", page).transform;
        var rrt = (RectTransform)right;
        rrt.anchorMin = new Vector2(1f, 0f);
        rrt.anchorMax = Vector2.one;
        rrt.offsetMin = new Vector2(-rightW, 0f);
        rrt.offsetMax = Vector2.zero;
        v.listTitle = KoText(right, "Title", "Bet on the winners", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, false, PFont.Title);
        TopStrip(v.listTitle.rectTransform, 6, 0, 6, 48);
        v.listSub = KoText(right, "Sub", "Tap a match to bet laurels on who wins.", 24, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, true);
        TopStrip(v.listSub.rectTransform, 6, 50, 6, 66);
        v.list = VerticalScroll(right, "Open", 0, 122, 0, 356, out _);
        KoColumn(v.list.gameObject, 8f, false);
        var row = KoBox(v.list, "Match", ParchmentKit.Card, 18f, true);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
        var rv = v.listTemplate = row.gameObject.AddComponent<KnockoutRowView>();
        rv.back = row;
        rv.tap = PTap(row.gameObject, row, null, 1.01f);
        rv.title = KoText(row.transform, "Players", "Meera, Kabir", 27, ParchmentKit.Ink, TextAlignmentOptions.Left);
        Stretch(rv.title.rectTransform, 18, 0, 190, 2);
        rv.text = KoText(row.transform, "Bet", "60 on Meera", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Right);
        rv.text.rectTransform.anchorMin = new Vector2(1f, 0f);
        rv.text.rectTransform.anchorMax = Vector2.one;
        rv.text.rectTransform.offsetMin = new Vector2(-186f, 2f);
        rv.text.rectTransform.offsetMax = new Vector2(-16f, 0f);

        var next = KoBox(right, "NextMatch", KoGold);
        BottomStrip(next.rectTransform, 0, 104, 0, 240);
        v.nextBox = next.gameObject;
        v.nextTitle = KoText(next.transform, "Title", "Your next match", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, false, PFont.Title);
        TopStrip(v.nextTitle.rectTransform, 22, 10, 22, 44);
        v.nextFace = BrawlFace(next.transform, "Face", TL, new Vector2(20f, -58f), 78f);
        v.nextWho = KoText(next.transform, "Name", "Isha, seed 1", 28, ParchmentKit.Ink, TextAlignmentOptions.Left);
        TopStrip(v.nextWho.rectTransform, 112, 58, 20, 38);
        v.nextSub = KoText(next.transform, "Sub", "At 18:00", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Left, true);
        TopStrip(v.nextSub.rectTransform, 112, 96, 20, 44);
        (v.next, v.nextLabel) = PButton(next.transform, "Look", "Button_Gold", "Look at the match", 29, BC, new Vector2(0f, 14f), new Vector2(rightW - 40f, 74f));
        (v.treeTeam, _) = PButton(right, "MyTeam", "Button_Gold", "My team", 32, BL, Vector2.zero, new Vector2(rightW / 2f - 6f, 86f));
        (v.treeBets, _) = PButton(right, "MyBets", "Button_Teal", "My bets", 32, BR, Vector2.zero, new Vector2(rightW / 2f - 6f, 86f));
    }

    static void MakeKoMatch(KingdomKnockoutView v, Transform page)
    {
        (v.matchA, v.matchB, _) = KoVersus(page);
        var box = KoBox(page, "Bet", KoPurple, 26f);
        Stretch(box.rectTransform, 0, 310, 0, 0);
        v.betBox = box.gameObject;
        var b = box.transform;
        v.betTitle = PText(b, "Title", "Bet on the winner", 42, Color.white, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.betTitle.rectTransform, 28, 16, 700, 56);
        v.betCloses = PText(b, "Closes", "Closes in 24:05", 29, KoGold, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-28f, -20f), new Vector2(500f, 48f));
        v.sideOn = KoGold;
        v.sideOff = ParchmentKit.Card;
        KingdomKnockoutView.Side Side(string name, float x0, float x1, float l, float r)
        {
            var back = KoBox(b, name, v.sideOff, 24f, true);
            back.rectTransform.anchorMin = new Vector2(x0, 1f);
            back.rectTransform.anchorMax = new Vector2(x1, 1f);
            back.rectTransform.offsetMin = new Vector2(l, -212f);
            back.rectTransform.offsetMax = new Vector2(r, -86f);
            var s = new KingdomKnockoutView.Side { back = back, tap = PTap(back.gameObject, back, null, 1.01f) };
            s.who = KoText(back.transform, "Name", "Meera wins", 40, ParchmentKit.Ink, TextAlignmentOptions.Left, false, PFont.Title);
            TopStrip(s.who.rectTransform, 28, 14, 230, 56);
            s.sub = KoText(back.transform, "Sub", "1,700 laurels bet on Meera", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left);
            BottomStrip(s.sub.rectTransform, 28, 14, 230, 38);
            s.odds = PText(back.transform, "Odds", "1.41 x", 44, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(-28f, -12f), new Vector2(200f, 58f));
            PText(back.transform, "Pays", "pays now", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, BR, new Vector2(-28f, 14f), new Vector2(200f, 38f));
            return s;
        }
        v.sideA = Side("SideA", 0f, 0.5f, 28f, -10f);
        v.sideB = Side("SideB", 0.5f, 1f, 10f, -28f);
        var bar = KoBox(b, "Split", ParchmentKit.Hex("F07B6E"), 12f);
        TopStrip(bar.rectTransform, 28, 230, 28, 24);
        var a = KoBox(bar.transform, "A", ParchmentKit.Hex("5DA2F0"), 12f);
        v.splitA = a.rectTransform;
        Stretch(v.splitA, 0, 0, 0, 0);
        (v.less, _) = PButton(b, "Less", "Button_Teal", "-", 48, TL, new Vector2(28f, -278f), new Vector2(96f, 92f));
        var amount = KoBox(b, "Amount", ParchmentKit.Card);
        Pin(amount.rectTransform, TL, new Vector2(138f, -278f), new Vector2(220f, 86f));
        LaurelIcon(amount.transform, ML, new Vector2(20f, 0f), 52f);
        v.betAmount = PText(amount.transform, "Text", "60", 44, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
        Stretch(v.betAmount.rectTransform, 76, 0, 14, 2);
        (v.more, _) = PButton(b, "More", "Button_Teal", "+", 48, TL, new Vector2(372f, -278f), new Vector2(96f, 92f));
        (v.most, _) = PButton(b, "Most", "Button_Teal", "Max", 32, TL, new Vector2(482f, -278f), new Vector2(140f, 92f));
        (v.bet, v.betLabel) = PButton(b, "Go", "Button_Gold", "Bet 60 on Meera", 36, TR, new Vector2(-28f, -274f), new Vector2(430f, 100f));
        Fit((TextMeshProUGUI)v.betLabel, 20f);
        v.betGain = KoText(b, "Gain", "You get 84 if Meera wins", 29, Color.white, TextAlignmentOptions.Right, true);
        TopStrip(v.betGain.rectTransform, 640, 278, 480, 88);
        v.betRules = KoText(b, "Rules", "Everything bet on this match goes to those who bet on the winner.", 25, KoPale, TextAlignmentOptions.TopLeft, true);
        Stretch(v.betRules.rectTransform, 28, 396, 28, 16);

        var res = KoBox(page, "Result", KoPurple, 26f);
        Stretch(res.rectTransform, 0, 310, 0, 0);
        v.resultBox = res.gameObject;
        v.resultTitle = KoText(res.transform, "Title", "Meera won!", 64, Color.white, TextAlignmentOptions.Center, false, PFont.Title);
        TopStrip(v.resultTitle.rectTransform, 40, 120, 40, 90);
        v.resultSub = KoText(res.transform, "Sub", "You bet 60 laurels and got 84 back.", 32, KoGold, TextAlignmentOptions.Center, true);
        TopStrip(v.resultSub.rectTransform, 40, 214, 40, 90);
        (v.watch, _) = PButton(res.transform, "Watch", "Button_Teal", "Watch the fight", 36, BC, new Vector2(0f, 90f), new Vector2(420f, 104f));
        (v.matchTeam, _) = PButton(res.transform, "MyTeam", "Button_Gold", "Change my team", 36, BC, new Vector2(0f, 90f), new Vector2(420f, 104f));
        v.resultBox.SetActive(false);
    }

    static void MakeKoBets(KingdomKnockoutView v, Transform page)
    {
        const float rightW = 600f, gap = 20f;
        TopStrip(PText(page, "Title", "My bets today", 40, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 6, 0, rightW + 500, 52);
        var sub = v.betsSub = PText(page, "Sub", "3 of 4 right, 53 won", 28, KoGreen, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-(rightW + gap + 6f), -2f), new Vector2(460f, 48f));
        v.noBets = KoText(page, "Empty", "No bets yet.", 30, ParchmentKit.InkSoft, TextAlignmentOptions.Center, true);
        Stretch(v.noBets.rectTransform, 20, 60, rightW + gap + 20, 20);
        v.bets = VerticalScroll(page, "Bets", 0, 62, rightW + gap, 0, out _);
        KoColumn(v.bets.gameObject, 10f, false);
        var row = KoBox(v.bets, "Bet", ParchmentKit.Card, 20f);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 112f;
        var r = v.betTemplate = row.gameObject.AddComponent<KnockoutRowView>();
        r.back = row;
        r.round = KoText(row.transform, "Round", "Quarterfinal", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left);
        Pin(r.round.rectTransform, ML, new Vector2(20f, 0f), new Vector2(150f, 60f));
        r.face = BrawlFace(row.transform, "Face", ML, new Vector2(180f, 0f), 78f);
        r.title = KoText(row.transform, "Players", "Meera against Kabir", 30, ParchmentKit.Ink, TextAlignmentOptions.Left);
        TopStrip(r.title.rectTransform, 276, 16, 540, 44);
        r.text = KoText(row.transform, "Text", "60 on Meera, pays 84 now", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left);
        BottomStrip(r.text.rectTransform, 276, 14, 540, 38);
        r.state = KoText(row.transform, "State", "At 18:00", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Right);
        Pin(r.state.rectTransform, MR, new Vector2(-346f, 0f), new Vector2(180f, 60f));
        LaurelIcon(row.transform, MR, new Vector2(-284f, 0f), 46f);
        r.amount = PText(row.transform, "Amount", "+57", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, MR, new Vector2(-182f, 0f), new Vector2(94f, 50f));
        (r.watch, _) = PButton(row.transform, "Watch", "Button_Teal", "Watch", 26, MR, new Vector2(-14f, 0f), new Vector2(156f, 70f));

        var box = KoBox(page, "Prophets", KoSand, 26f);
        KoSide(box, -rightW);
        TopStrip(PText(box.transform, "Title", "Best prophets", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 22, 12, 200, 50);
        TopStrip(PText(box.transform, "Unit", "laurels won", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black).rectTransform, 300, 16, 22, 44);
        v.prophets = VerticalScroll(box.transform, "Rows", 18, 72, 18, 122, out _);
        KoColumn(v.prophets.gameObject, 8f, false);
        v.prophetTemplate = MakeBoardRow(v.prophets);
        v.prophetsNote = KoText(box.transform, "Empty", "Filled when the first bets are paid.", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Center, true);
        Stretch(v.prophetsNote.rectTransform, 30, 72, 30, 122);
        (v.prophetRewards, _) = PButton(box.transform, "Rewards", "Button_Teal", "Rank rewards", 30, BL, new Vector2(18f, 18f), new Vector2(rightW / 2f - 24f, 86f));
        (v.openShop, _) = PButton(box.transform, "Shop", "Button_Gold", "Laurel shop", 30, BR, new Vector2(-18f, 18f), new Vector2(rightW / 2f - 24f, 86f));
    }

    static void MakeKoShop(KingdomKnockoutView v, Transform page)
    {
        const float rightW = 580f, gap = 20f, half = 8f;
        v.buyOn = ParchmentKit.S("Button_Gold");
        v.buyOff = ParchmentKit.S("Button_Grey");
        var grid = NewUI("Items", page);
        Stretch((RectTransform)grid.transform, 0, 0, rightW + gap, 0);
        v.items = new KingdomKnockoutView.Item[6];
        for (int i = 0; i < 6; i++)
        {
            int col = i % 3, line = i / 3;
            var card = PImage(grid.transform, "Item" + (i + 1), "Card_Outlined");
            var rt = card.rectTransform;
            rt.anchorMin = new Vector2(col / 3f, line == 0 ? 0.5f : 0f);
            rt.anchorMax = new Vector2((col + 1) / 3f, line == 0 ? 1f : 0.5f);
            rt.offsetMin = new Vector2(col == 0 ? 0f : half, line == 0 ? half : 0f);
            rt.offsetMax = new Vector2(col == 2 ? 0f : -half, line == 0 ? 0f : -half);
            var it = new KingdomKnockoutView.Item { root = card.gameObject, fade = card.gameObject.AddComponent<CanvasGroup>() };
            it.title = KoText(card.transform, "Name", "Hero shards", 32, ParchmentKit.Ink, TextAlignmentOptions.Center, false, PFont.Title);
            TopStrip(it.title.rectTransform, 12, 14, 12, 42);
            it.slot = (RectTransform)NewUI("Slot", card.transform).transform;
            Pin(it.slot, TC, new Vector2(0f, -62f), new Vector2(172f, 172f));
            it.text = PText(card.transform, "Text", "10 shards", 27, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
            BottomStrip(it.text.rectTransform, 12, 138, 12, 38);
            it.stock = PText(card.transform, "Stock", "3 of 3 left", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
            BottomStrip(it.stock.rectTransform, 12, 104, 12, 34);
            (it.buy, it.price) = PButton(card.transform, "Buy", "Button_Gold", "100", 33, BC, new Vector2(0f, 18f), new Vector2(260f, 80f));
            it.buyImage = it.buy.GetComponent<Image>();
            it.coin = LaurelIcon(it.buy.transform, ML, new Vector2(34f, 4f), 46f).gameObject;
            v.items[i] = it;
        }
        v.shopMessage = KoText(page, "Message", "Asking the server...", 34, ParchmentKit.InkSoft, TextAlignmentOptions.Center, true);
        Stretch(v.shopMessage.rectTransform, 20, 20, rightW + gap + 20, 20);

        var box = KoBox(page, "About", KoPurple, 26f);
        KoSide(box, -rightW);
        LaurelIcon(box.transform, TL, new Vector2(28f, -24f), 96f);
        PText(box.transform, "Title", "Laurels", 48, Color.white, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(144f, -36f), new Vector2(380f, 70f));
        var rules = NewUI("RulesBox", box.transform);
        Stretch((RectTransform)rules.transform, 8, 140, 8, 60);
        v.shopRules = KoRules(rules.transform, 5, 28, 10);
    }
}
