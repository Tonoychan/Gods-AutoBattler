using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Kingdom War (phase 5 design board). Prefab: Screens/KingdomWar.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Kingdom War", priority = 46)]
    public static void RebuildKingdomWar()
    {
        var reg = Screens();
        BuildKingdomWar(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildKingdomWar(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.kingdomWar = SavePrefab<KingdomWarView>(MakeKingdomWar(reg.rewardTile), ScreenDir, "KingdomWar", overwrite);
    }

    static readonly Color KvRoyal = ParchmentKit.Hex("4A1D3A"), KvDark = ParchmentKit.Hex("321027"), KvPale = ParchmentKit.Hex("EBCFDF"), KvUs = ParchmentKit.Hex("2A4B78"), KvThem = ParchmentKit.Hex("7A2B24"),
        KvBlue = ParchmentKit.Hex("5DA2F0"), KvRed = ParchmentKit.Hex("F07B6E"), KvBlueInk = ParchmentKit.Hex("2F6FB8"), KvRedInk = ParchmentKit.Hex("B5382D");

    /// <summary>Two shares in one bar: ours blue from the left, theirs red behind it.</summary>
    static UiProgressBar KvShare(Transform parent, string name)
    {
        var b = PBar(parent, name, "Card", 0f);
        var track = b.GetComponent<Image>();
        track.sprite = ParchmentKit.S("Card");
        track.color = KvRed;
        b.SetColor(KvBlue);
        return b;
    }

    static GameObject MakeKingdomWar(RewardTileView tile)
    {
        const float head = 116f, side = 20f, P = 24f;
        var root = PRoot("KingdomWar");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<KingdomWarView>();
        v.tilePrefab = tile;
        (v.card, v.gold, v.royal, v.good, v.ink, v.soft, v.pale) = (ParchmentKit.Card, KoGold, KvRoyal, ParchmentKit.Hex("D3EBD9"), ParchmentKit.Ink, ParchmentKit.InkSoft, KvPale);
        (v.buttonGold, v.buttonTeal) = (ParchmentKit.S("Button_Gold"), ParchmentKit.S("Button_Teal"));
        var header = PHeader(root.transform, "Kingdom War");
        v.back = header.back;
        v.title = Fit(header.title, 30f);
        TopStrip(header.title.rectTransform, 156, 22, 560, 76);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-28f, -30f), new Vector2(500f, 58f));
        v.timer = Fit(PText(timer.transform, "Text", "Day 5 of 7, ends in 09:41:20", 26, Color.white, TextAlignmentOptions.Center, PFont.Black), 16f);
        Stretch(v.timer.rectTransform, 14, 0, 14, 3);
        var panel = KoBox(root.transform, "Panel", ParchmentKit.Parchment, 26f);
        Stretch(panel.rectTransform, side, head, side, side);
        GameObject Page(string name) { var p = NewUI(name, panel.transform); Stretch((RectTransform)p.transform, P, P, P, P); p.SetActive(false); return p; }
        MakeKvWeek(v, (v.weekPage = Page("Week")).transform);
        MakeKvDay(v, (v.dayPage = Page("Day")).transform);
        MakeKvVote(v, (v.votePage = Page("Election")).transform);
        MakeKvPick(v, (v.pickPage = Page("Fighters")).transform);
        MakeKvEnd(v, (v.endPage = Page("Result")).transform);
        v.callout = PCallout(root.transform);
        return root;
    }

    static KingdomWarView.Banner KvBanner(Transform parent, string name, Color color, float x0, float x1, float l, float r)
    {
        var box = KoBox(parent, name, color, 24f, true);
        box.rectTransform.anchorMin = new Vector2(x0, 1f);
        box.rectTransform.anchorMax = new Vector2(x1, 1f);
        box.rectTransform.offsetMin = new Vector2(l, -110f);
        box.rectTransform.offsetMax = new Vector2(r, 0f);
        var b = new KingdomWarView.Banner { tap = PTap(box.gameObject, box, null, 1.01f) };
        b.kingdom = KoText(box.transform, "Kingdom", "Kingdom 3", 40, Color.white, TextAlignmentOptions.Left, false, PFont.Title);
        TopStrip(b.kingdom.rectTransform, 24, 10, 170, 52);
        b.king = KoText(box.transform, "King", "King Kabir", 24, ParchmentKit.Hex("DCE4F2"), TextAlignmentOptions.Left);
        BottomStrip(b.king.rectTransform, 24, 10, 170, 36);
        b.points = PText(box.transform, "Points", "264", 62, KoGold, TextAlignmentOptions.Right, PFont.Title, MR, new Vector2(-22f, 0f), new Vector2(150f, 80f));
        return b;
    }

    static void MakeKvWeek(KingdomWarView v, Transform page)
    {
        const float rightW = 580f, gap = 20f;
        var left = NewUI("Left", page).transform;
        Stretch((RectTransform)left, 0, 0, rightW + gap, 0);
        v.us = KvBanner(left, "Us", KvUs, 0f, 0.5f, 0f, -52f);
        v.them = KvBanner(left, "Them", KvThem, 0.5f, 1f, 52f, 0f);
        v.them.tap.enabled = false;
        PText(left, "Versus", "VS", 50, KvRedInk, TextAlignmentOptions.Center, PFont.Title, TC, new Vector2(0f, -20f), new Vector2(100f, 70f));
        var list = NewUI("Days", left);
        Stretch((RectTransform)list.transform, 0, 122, 0, 0);
        KoColumn(list, 8f, true);
        v.days = new KingdomWarView.DayRow[7];
        for (int i = 0; i < 7; i++)
        {
            bool last = i == 6;
            var row = KoBox(list.transform, "Day" + (i + 1), last ? KvRoyal : ParchmentKit.Card, 20f);
            Color ink = last ? Color.white : ParchmentKit.Ink, soft = last ? KvPale : ParchmentKit.InkSoft;
            var d = new KingdomWarView.DayRow { root = row.gameObject, back = row };
            d.day = PText(row.transform, "Day", "Day 1", 32, ink, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(22f, 0f), new Vector2(120f, 50f));
            var texts = NewUI("Texts", row.transform);
            Stretch((RectTransform)texts.transform, 146, 4, last ? 560 : 400, 6);
            KoColumn(texts, 0f, false).childAlignment = TextAnchor.MiddleLeft;
            d.title = KoText(texts.transform, "Title", "Power Surge", 29, ink, TextAlignmentOptions.Left);
            d.sub = KoText(texts.transform, "Sub", "Build, research, summon, grow heroes", 22, soft, TextAlignmentOptions.Left);
            float shift = last ? -236f : -20f;
            var share = NewUI("Share", row.transform);
            Pin((RectTransform)share.transform, MR, new Vector2(shift, 0f), new Vector2(330f, 60f));
            d.share = share;
            d.mine = PText(share.transform, "Mine", "55", 38, last ? ParchmentKit.Hex("9CC8FF") : KvBlueInk, TextAlignmentOptions.Right, PFont.Title, ML, Vector2.zero, new Vector2(76f, 54f));
            d.foe = PText(share.transform, "Foe", "45", 38, last ? ParchmentKit.Hex("FFB3A8") : KvRedInk, TextAlignmentOptions.Left, PFont.Title, MR, Vector2.zero, new Vector2(76f, 54f));
            d.bar = KvShare(share.transform, "Bar");
            Pin((RectTransform)d.bar.transform, MC, Vector2.zero, new Vector2(156f, 24f));
            d.note = PText(row.transform, "Note", "Worth 100", 27, soft, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(shift, 0f), new Vector2(170f, 50f));
            if (!last) d.note.rectTransform.anchoredPosition = new Vector2(-22f, 0f);
            (d.action, d.actionLabel) = PButton(row.transform, "Action", "Button_Gold", "Sign up", 27, MR, new Vector2(-14f, 0f), new Vector2(212f, 72f));
            Fit((TextMeshProUGUI)d.actionLabel, 18f);
            if (!last) d.action.gameObject.SetActive(false);
            v.days[i] = d;
        }

        var right = KoBox(page, "Rewards", KoSand, 26f);
        KoSide(right, -rightW);
        TopStrip(PText(right.transform, "Title", "All seven days count", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 22, 12, 22, 50);
        v.rule = KoText(right.transform, "Rule", "A day is worth 100 war points, the battle 300.", 25, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, true);
        TopStrip(v.rule.rectTransform, 22, 66, 22, 102);
        var prizes = NewUI("Prizes", right.transform);
        Stretch((RectTransform)prizes.transform, 18, 176, 18, 262);
        KoColumn(prizes, 10f, true);
        RectTransform Prize(string text)
        {
            var row = KoBox(prizes.transform, text, ParchmentKit.Card, 20f);
            Stretch(KoText(row.transform, "Text", text, 27, ParchmentKit.Ink, TextAlignmentOptions.Left, true).rectTransform, 20, 4, 200, 6);
            var tiles = TileRow(row.transform, "Tiles", TextAnchor.MiddleRight);
            var hl = tiles.GetComponent<HorizontalLayoutGroup>();
            hl.childControlWidth = hl.childControlHeight = false;
            Stretch(tiles, 200, 4, 16, 4);
            return tiles;
        }
        v.winTiles = Prize("Everyone in the kingdom that wins");
        v.loseTiles = Prize("Everyone in the other one");
        v.bestTiles = Prize("Best 10 of the week in each kingdom");
        var bless = KoBox(right.transform, "Blessing", KoGold);
        BottomStrip(bless.rectTransform, 18, 124, 18, 126);
        v.blessing = KoText(bless.transform, "Text", "The winner's blessing, until the next war", 25, ParchmentKit.Ink, TextAlignmentOptions.Left, true);
        Stretch(v.blessing.rectTransform, 20, 6, 20, 8);
        (v.today, v.todayLabel) = PButton(right.transform, "Today", "Button_Gold", "Today: Asura Invasion", 34, BL, Vector2.zero, new Vector2(300f, 92f));
        Fit((TextMeshProUGUI)v.todayLabel, 20f);
        BottomStrip((RectTransform)v.today.transform, 18, 18, 18, 92);
    }

    static void MakeKvDay(KingdomWarView v, Transform page)
    {
        const float rightW = 600f, gap = 20f;
        var left = NewUI("Left", page).transform;
        Stretch((RectTransform)left, 0, 0, rightW + gap, 0);
        var top = KoBox(left, "Score", KvRoyal, 26f).transform;
        TopStrip((RectTransform)top, 0, 0, 0, 300);
        v.dayUs = PText(top, "Us", "Kingdom 3", 38, Color.white, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(30f, -18f), new Vector2(330f, 52f));
        v.dayThem = PText(top, "Them", "Kingdom 5", 38, Color.white, TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(-30f, -18f), new Vector2(330f, 52f));
        v.dayCount = KoText(top, "Count", "The best 50 players of each kingdom count", 25, KvPale, TextAlignmentOptions.Center, true);
        TopStrip(v.dayCount.rectTransform, 370, 12, 370, 70);
        v.dayMine = PText(top, "Mine", "284,600", 68, ParchmentKit.Hex("9CC8FF"), TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(30f, -78f), new Vector2(520f, 88f));
        v.dayFoe = PText(top, "Foe", "273,400", 68, ParchmentKit.Hex("FFB3A8"), TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(-30f, -78f), new Vector2(520f, 88f));
        v.dayBar = KvShare(top, "Bar");
        TopStrip((RectTransform)v.dayBar.transform, 30, 178, 30, 34);
        v.dayPoints = PText(top, "Points", "51 war points now", 31, KoGold, TextAlignmentOptions.Left, PFont.Title, BL, new Vector2(30f, 20f), new Vector2(480f, 46f));
        v.dayFoePoints = PText(top, "FoePoints", "49 war points now", 31, KoGold, TextAlignmentOptions.Right, PFont.Title, BR, new Vector2(-30f, 20f), new Vector2(480f, 46f));

        var how = KoBox(left, "How", ParchmentKit.Card, 26f).transform;
        Stretch((RectTransform)how, 0, 320, 0, 170);
        TopStrip(PText(how, "Title", "How to score today", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 30, 22, 30, 52);
        v.how = KoText(how, "Text", "Play the event as always.", 29, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, true);
        Stretch(v.how.rectTransform, 30, 82, 30, 130);
        (v.open, v.openLabel) = PButton(how, "Open", "Button_Gold", "Open Asura Invasion", 36, BL, new Vector2(30f, 24f), new Vector2(500f, 98f));
        Fit((TextMeshProUGUI)v.openLabel, 22f);

        var war = KoBox(left, "War", KoSand, 26f).transform;
        BottomStrip((RectTransform)war, 0, 0, 0, 150);
        v.soFar = PText(war, "Points", "264 : 236", 58, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title, ML, new Vector2(20f, 0f), new Vector2(300f, 80f));
        TopStrip(PText(war, "Title", "The war so far", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 340, 16, 24, 44);
        v.soFarText = KoText(war, "Text", "Nothing is decided yet.", 26, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, true);
        Stretch(v.soFarText.rectTransform, 340, 62, 24, 10);

        var right = KoBox(page, "Board", KoSand, 26f).transform;
        KoSide(right.GetComponent<Image>(), -rightW);
        TopStrip(PText(right, "Title", "Best of our kingdom today", 36, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 22, 12, 22, 50);
        v.dayRows = VerticalScroll(right, "Rows", 18, 70, 18, 326, out _);
        KoColumn(v.dayRows.gameObject, 8f, false);
        v.rowTemplate = MakeBoardRow(v.dayRows);
        v.dayEmpty = KoText(right, "Empty", "Nobody has points today yet.", 27, ParchmentKit.InkSoft, TextAlignmentOptions.Center, true);
        Stretch(v.dayEmpty.rectTransform, 40, 70, 40, 326);
        v.chestsTitle = KoText(right, "ChestsTitle", "Your chests today: 12,150 points", 28, ParchmentKit.Ink, TextAlignmentOptions.Left);
        BottomStrip(v.chestsTitle.rectTransform, 22, 272, 22, 42);
        var chests = NewUI("Chests", right);
        BottomStrip((RectTransform)chests.transform, 18, 124, 18, 140);
        var hl = chests.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 10f;
        hl.childControlWidth = hl.childControlHeight = hl.childForceExpandWidth = hl.childForceExpandHeight = true;
        v.chests = new KingdomWarView.Chest[4];
        for (int i = 0; i < 4; i++)
        {
            var box = KoBox(chests.transform, "Chest" + (i + 1), ParchmentKit.Card, 18f);
            var tiles = TileRow(box.transform, "Tiles", TextAnchor.MiddleCenter);
            var tl = tiles.GetComponent<HorizontalLayoutGroup>();
            tl.childControlWidth = tl.childControlHeight = false;
            Stretch(tiles, 4, 8, 4, 46);
            var need = KoText(box.transform, "Need", "500", 24, ParchmentKit.Ink, TextAlignmentOptions.Center);
            BottomStrip(need.rectTransform, 4, 6, 4, 36);
            v.chests[i] = new KingdomWarView.Chest { root = box.gameObject, back = box, tiles = tiles, need = need };
        }
        (v.claim, v.claimLabel) = PButton(right, "Claim", "Button_Gold", "Claim 3 chests", 34, BL, Vector2.zero, new Vector2(300f, 92f));
        BottomStrip((RectTransform)v.claim.transform, 18, 18, 18, 92);
    }

    static void MakeKvVote(KingdomWarView v, Transform page)
    {
        const float rightW = 600f, gap = 20f;
        var left = NewUI("Left", page).transform;
        Stretch((RectTransform)left, 0, 0, rightW + gap, 0);
        v.voteTitle = KoText(left, "Title", "Who leads Kingdom 3?", 40, ParchmentKit.Ink, TextAlignmentOptions.Left, false, PFont.Title);
        TopStrip(v.voteTitle.rectTransform, 6, 0, 480, 54);
        TopStrip(KoText(left, "Sub", "The leaders of the five strongest alliances", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Right).rectTransform, 520, 4, 6, 46);
        v.noCandidates = KoText(left, "Empty", "", 30, ParchmentKit.InkSoft, TextAlignmentOptions.Center, true);
        Stretch(v.noCandidates.rectTransform, 40, 70, 40, 20);
        var list = NewUI("Candidates", left);
        Stretch((RectTransform)list.transform, 0, 66, 0, 0);
        KoColumn(list, 12f, false);
        v.candidates = new KingdomWarView.Candidate[5];
        for (int i = 0; i < 5; i++)
        {
            var row = KoBox(list.transform, "Candidate" + (i + 1), ParchmentKit.Card, 24f);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 154f;
            var c = new KingdomWarView.Candidate { root = row.gameObject, back = row, face = BrawlFace(row.transform, "Face", ML, new Vector2(20f, 0f), 112f) };
            var texts = NewUI("Texts", row.transform);
            var rt = (RectTransform)texts.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(0.55f, 1f);
            rt.offsetMin = new Vector2(150f, 10f);
            rt.offsetMax = new Vector2(0f, -10f);
            KoColumn(texts, 2f, false).childAlignment = TextAnchor.MiddleLeft;
            c.who = KoText(texts.transform, "Name", "Kabir", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, false, PFont.Title);
            c.alliance = KoText(texts.transform, "Alliance", "Leads Lotus Guard, 128,400 power", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left);
            c.bar = PBar(row.transform, "Bar", "Bar_Fill_Gold", 3f);
            var bt = (RectTransform)c.bar.transform;
            bt.anchorMin = new Vector2(0.57f, 0.5f);
            bt.anchorMax = new Vector2(1f, 0.5f);
            bt.offsetMin = new Vector2(0f, 2f);
            bt.offsetMax = new Vector2(-236f, 30f);
            c.votes = PText(row.transform, "Votes", "64 votes", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
            c.votes.rectTransform.anchorMin = new Vector2(0.57f, 0.5f);
            c.votes.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            c.votes.rectTransform.offsetMin = new Vector2(0f, -40f);
            c.votes.rectTransform.offsetMax = new Vector2(-236f, -4f);
            (c.vote, c.voteLabel) = PButton(row.transform, "Vote", "Button_Gold", "Vote", 30, MR, new Vector2(-18f, 0f), new Vector2(200f, 84f));
            c.voteBack = c.vote.GetComponent<Image>();
            v.candidates[i] = c;
        }

        var right = KoBox(page, "Rules", KvRoyal, 26f).transform;
        KoSide(right.GetComponent<Image>(), -rightW);
        TopStrip(PText(right, "Title", "How it works", 40, Color.white, TextAlignmentOptions.Left, PFont.Title).rectTransform, 28, 18, 28, 54);
        var rules = NewUI("VoteRules", right);
        TopStrip((RectTransform)rules.transform, 4, 76, 4, 290);
        v.voteRules = KoRules(rules.transform, 3, 27, 8);
        var king = KoBox(right, "King", KvDark).transform;
        Stretch((RectTransform)king, 22, 380, 22, 150);
        TopStrip(PText(king, "Title", "The King", 34, KoGold, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 12, 24, 46);
        var duties = NewUI("Duties", king);
        Stretch((RectTransform)duties.transform, 0, 50, 0, 0);
        v.kingRules = KoRules(duties.transform, 4, 26, 4);
        var note = KoBox(right, "Note", KoGold);
        BottomStrip(note.rectTransform, 22, 22, 22, 112);
        v.voteNote = KoText(note.transform, "Text", "Your vote counts 26.", 26, ParchmentKit.Ink, TextAlignmentOptions.Left, true);
        Stretch(v.voteNote.rectTransform, 20, 6, 20, 8);
    }

    static void MakeKvPick(KingdomWarView v, Transform page)
    {
        const float rightW = 580f, gap = 20f;
        var left = NewUI("Left", page).transform;
        Stretch((RectTransform)left, 0, 0, rightW + gap, 0);
        v.pickCount = PText(left, "Count", "Fighters 34 of 40", 40, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(6f, -8f), new Vector2(400f, 54f));
        v.pickSigned = KoText(left, "Signed", "58 signed up", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Right, true);
        TopStrip(v.pickSigned.rectTransform, 410, 6, 330, 62);
        (v.fill, _) = PButton(left, "Fill", "Button_Teal", "Fill with the strongest", 25, TR, Vector2.zero, new Vector2(316f, 74f));
        v.signs = VerticalScroll(left, "List", 0, 88, 0, 112, out _);
        var g = v.signs.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(390f, 96f);
        g.spacing = new Vector2(12f, 10f);
        g.childAlignment = TextAnchor.UpperLeft;
        var card = KoBox(v.signs, "Player", ParchmentKit.Card, 18f, true);
        var s = v.signTemplate = card.gameObject.AddComponent<WarSignView>();
        s.back = card;
        s.tap = PTap(card.gameObject, card, null, 1.01f);
        (s.none, s.fighter, s.substitute) = (ParchmentKit.Card, ParchmentKit.Hex("D3EBD9"), KoGold);
        s.face = BrawlFace(card.transform, "Face", ML, new Vector2(12f, 0f), 72f);
        s.who = KoText(card.transform, "Name", "Meera", 28, ParchmentKit.Ink, TextAlignmentOptions.Left);
        TopStrip(s.who.rectTransform, 96, 10, 124, 40);
        s.power = KoText(card.transform, "Power", "9,900 power, LTS", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left);
        BottomStrip(s.power.rectTransform, 96, 12, 14, 32);
        s.mark = PImage(card.transform, "Mark", "Pill_Dark", TR, new Vector2(-10f, -10f), new Vector2(116f, 36f));
        s.role = Fit(PText(s.mark.transform, "Role", "Fights", 20, Color.white, TextAlignmentOptions.Center, PFont.Black), 13f);
        Stretch(s.role.rectTransform, 6, 0, 6, 2);
        v.noSigned = KoText(left, "Empty", "", 30, ParchmentKit.InkSoft, TextAlignmentOptions.Center, true);
        Stretch(v.noSigned.rectTransform, 40, 100, 40, 120);
        var subs = KoBox(left, "Substitutes", KoSand);
        BottomStrip(subs.rectTransform, 0, 0, 0, 96);
        v.subCount = KoText(subs.transform, "Text", "Substitutes 6 of 10", 26, ParchmentKit.Ink, TextAlignmentOptions.Left, true);
        Stretch(v.subCount.rectTransform, 24, 4, 24, 6);

        var right = KoBox(page, "Hour", KvRoyal, 26f).transform;
        KoSide(right.GetComponent<Image>(), -rightW);
        v.hourTitle = PText(right, "Title", "The hour of the battle", 40, Color.white, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.hourTitle.rectTransform, 28, 18, 28, 54);
        v.hourText = KoText(right, "Text", "You choose for both kingdoms.", 26, KvPale, TextAlignmentOptions.TopLeft, true);
        TopStrip(v.hourText.rectTransform, 28, 78, 28, 100);
        v.hours = new KingdomWarView.Hour[3];
        for (int i = 0; i < 3; i++)
        {
            var b = KoBox(right, "Hour" + (i + 1), ParchmentKit.Card, 22f, true);
            TopStrip(b.rectTransform, 26, 190 + i * 104, 26, 90);
            var t = KoText(b.transform, "Text", "18:30 on Sunday", 34, ParchmentKit.Ink, TextAlignmentOptions.Center, false, PFont.Title);
            Stretch(t.rectTransform, 10, 0, 10, 3);
            v.hours[i] = new KingdomWarView.Hour { root = b.gameObject, tap = PTap(b.gameObject, b, null, 1.01f), back = b, text = t };
        }
        var rule = KoText(right, "Rule", "Places you leave empty go to the strongest who signed up. Without an hour the battle is at the one in the middle.", 25, KvPale, TextAlignmentOptions.TopLeft, true);
        Stretch(rule.rectTransform, 28, 516, 28, 236);
        (v.fightToo, v.fightTooLabel) = PButton(right, "FightToo", "Button_Teal", "I fight too", 32, BL, Vector2.zero, new Vector2(300f, 86f));
        BottomStrip((RectTransform)v.fightToo.transform, 22, 136, 22, 86);
        (v.confirm, _) = PButton(right, "Confirm", "Button_Gold", "Confirm", 40, BL, Vector2.zero, new Vector2(300f, 104f));
        BottomStrip((RectTransform)v.confirm.transform, 22, 20, 22, 104);
    }

    static void MakeKvEnd(KingdomWarView v, Transform page)
    {
        const float rightW = 540f, gap = 20f;
        var left = NewUI("Left", page).transform;
        Stretch((RectTransform)left, 0, 0, rightW + gap, 0);
        var top = KoBox(left, "Score", KvRoyal, 26f).transform;
        TopStrip((RectTransform)top, 0, 0, 0, 270);
        v.endTitle = KoText(top, "Title", "Kingdom 3 wins the war!", 58, Color.white, TextAlignmentOptions.Center, false, PFont.Title);
        TopStrip(v.endTitle.rectTransform, 30, 14, 30, 76);
        v.endMine = PText(top, "Mine", "468", 88, ParchmentKit.Hex("9CC8FF"), TextAlignmentOptions.Right, PFont.Title, TC, new Vector2(-176f, -92f), new Vector2(300f, 110f));
        PText(top, "Colon", ":", 70, KoGold, TextAlignmentOptions.Center, PFont.Title, TC, new Vector2(0f, -92f), new Vector2(50f, 100f));
        v.endFoe = PText(top, "Foe", "432", 88, ParchmentKit.Hex("FFB3A8"), TextAlignmentOptions.Left, PFont.Title, TC, new Vector2(176f, -92f), new Vector2(300f, 110f));
        v.endBar = KvShare(top, "Bar");
        BottomStrip((RectTransform)v.endBar.transform, 30, 24, 30, 32);
        var days = NewUI("Days", left);
        TopStrip((RectTransform)days.transform, 0, 288, 0, 190);
        var hl = days.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 10f;
        hl.childControlWidth = hl.childControlHeight = hl.childForceExpandWidth = hl.childForceExpandHeight = true;
        v.endDays = new KingdomWarView.EndDay[7];
        for (int i = 0; i < 7; i++)
        {
            bool last = i == 6;
            var box = KoBox(days.transform, "Day" + (i + 1), last ? KvRoyal : ParchmentKit.Card, 20f).transform;
            TopStrip(PText(box, "Day", $"Day {i + 1}", 22, last ? KvPale : ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black).rectTransform, 14, 8, 8, 30);
            var d = new KingdomWarView.EndDay { title = KoText(box, "Title", "Power Surge", 24, last ? Color.white : ParchmentKit.Ink, TextAlignmentOptions.TopLeft, true) };
            TopStrip(d.title.rectTransform, 14, 38, 8, 62);
            d.mine = PText(box, "Mine", "55", 36, last ? ParchmentKit.Hex("9CC8FF") : KvBlueInk, TextAlignmentOptions.Left, PFont.Title, BL, new Vector2(14f, 38f), new Vector2(84f, 46f));
            d.foe = PText(box, "Foe", "45", 36, last ? ParchmentKit.Hex("FFB3A8") : KvRedInk, TextAlignmentOptions.Right, PFont.Title, BR, new Vector2(-14f, 38f), new Vector2(84f, 46f));
            d.bar = KvShare(box, "Bar");
            BottomStrip((RectTransform)d.bar.transform, 14, 16, 14, 18);
            v.endDays[i] = d;
        }
        Image Half(string name, Color c, float x0, float x1, float l, float r)
        {
            var b = KoBox(left, name, c, 24f);
            b.rectTransform.anchorMin = new Vector2(x0, 0f);
            b.rectTransform.anchorMax = new Vector2(x1, 1f);
            b.rectTransform.offsetMin = new Vector2(l, 124f);
            b.rectTransform.offsetMax = new Vector2(r, -496f);
            return b;
        }
        var you = Half("You", KoGold, 0f, 0.5f, 0f, -9f).transform;
        v.endYou = KoText(you, "Place", "Place 2 in Kingdom 3", 34, ParchmentKit.Ink, TextAlignmentOptions.Left, false, PFont.Title);
        TopStrip(v.endYou.rectTransform, 24, 14, 20, 46);
        v.endPlace = KoText(you, "Points", "74,300 points in the week", 25, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, true);
        TopStrip(v.endPlace.rectTransform, 24, 62, 20, 66);
        v.endTiles = TileRow(you, "Tiles", TextAnchor.LowerLeft);
        var et = v.endTiles.GetComponent<HorizontalLayoutGroup>();
        et.childControlWidth = et.childControlHeight = false;
        Stretch(v.endTiles, 24, 130, 20, 18);
        var bless = Half("Blessing", KoSand, 0.5f, 1f, 9f, 0f).transform;
        TopStrip(PText(bless, "Title", "A blessing for a month", 34, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 14, 20, 46);
        v.endBlessing = KoText(bless, "Text", "+5% production and +5% march speed.", 27, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, true);
        Stretch(v.endBlessing.rectTransform, 24, 66, 20, 14);
        (v.take, v.takeLabel) = PButton(left, "Take", "Button_Gold", "Take the rewards", 42, BL, Vector2.zero, new Vector2(300f, 104f));
        BottomStrip((RectTransform)v.take.transform, 0, 0, 0, 104);

        var right = KoBox(page, "Week", KoSand, 26f).transform;
        KoSide(right.GetComponent<Image>(), -rightW);
        TopStrip(PText(right, "Title", "Best of the week", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 22, 12, 22, 50);
        v.endRows = VerticalScroll(right, "Rows", 18, 72, 18, 90, out _);
        KoColumn(v.endRows.gameObject, 8f, false);
        BottomStrip(KoText(right, "Note", "The best player of a day has 10,000 points, the battle counts three times that.", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Center, true).rectTransform, 20, 10, 20, 72);
    }
}
