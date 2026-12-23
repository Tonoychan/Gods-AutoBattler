using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The summon festival on the Summon screen (phase 6 design board): banner tabs, its banner, the hero's arrival and every chance.
/// Part of the Summon prefab: Tools > UI > Parchment > Rebuild Summon Screen.</summary>
public static partial class HyperCasualKit
{
    static readonly Color FestDark = new Color(0.11f, 0.08f, 0.055f, 0.9f), FestRow = new Color(1f, 1f, 1f, 0.09f),
        FestGold = ParchmentKit.Hex("FFD877"), FestPale = ParchmentKit.Hex("CFE5DC");

    static Image FestCard(Transform parent, string name, Color color, float radius)
    {
        var c = PImage(parent, name, "Card");
        CornerRadius(c, radius);
        c.color = color;
        return c;
    }

    static SummonFestivalView MakeSummonFestival(GameObject root, Transform main, Transform results, GameObject cards, GameObject[] normalOnly, RewardTileView tile)
    {
        const float left = 36f, top = 130f;
        var v = root.AddComponent<SummonFestivalView>();
        v.normalOnly = normalOnly;
        v.cards = cards;
        v.tilePrefab = tile;
        TMP_Text Line(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, float l, float y, float r, float h, PFont font = PFont.Black)
        {
            var t = Fit(PText(parent, name, text, size, color, align, font), size * 0.6f);
            TopStrip(t.rectTransform, l, y, r, h);
            return t;
        }

        // ---------------------------------------------------------------- the banner, under the header's buttons and the message
        var page = NewUI("Festival", main);
        Stretch((RectTransform)page.transform, 0, 0, 0, 0);
        page.transform.SetSiblingIndex(main.Find("Frame").GetSiblingIndex() + 1);
        v.page = page;
        PIcon(page.transform, "Glow", Baked("Fx_Glow", SummonArt.Glow), MC, new Vector2(0f, -20f), 860f, new Color(1f, 0.85f, 0.5f, 0.85f)).raycastTarget = false;
        v.hero = AddImage(NewUI("Hero", page.transform), null, false);
        v.hero.preserveAspect = true;
        v.hero.raycastTarget = false;
        Pin(v.hero.rectTransform, BC, new Vector2(0f, 256f), new Vector2(680f, 690f));
        TMP_Text Plaque(Transform parent, Vector2 anchor, Vector2 pos)
        {
            var p = PImage(parent, "NamePlaque", "Button_Red", anchor, pos, new Vector2(480f, 86f));
            var t = Fit(PText(p.transform, "Text", "Shiva", 50, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined), 26f);
            Stretch(t.rectTransform, 24, 0, 24, 10);
            return t;
        }
        v.heroName = Plaque(page.transform, BC, new Vector2(0f, 200f));

        // the hero's chances
        var info = FestCard(page.transform, "Chances", FestDark, 30f);
        Pin(info.rectTransform, TL, new Vector2(left, -top - 106f), new Vector2(600f, 584f));
        v.calling = Line(info.transform, "Title", "Shiva is calling", 45, FestGold, TextAlignmentOptions.Left, 26, 14, 26, 56, PFont.Title);
        v.about = Line(info.transform, "About", "Attacker. Trident storms that hit every enemy.", 24, Color.white, TextAlignmentOptions.TopLeft, 26, 72, 26, 78);
        v.about.textWrappingMode = TextWrappingModes.Normal;
        v.chances = new SummonFestivalView.ChanceRow[3];
        for (int i = 0; i < 3; i++)
        {
            var row = FestCard(info.transform, "Chance" + (i + 1), FestRow, 18f);
            TopStrip(row.rectTransform, 24, 158 + i * 82, 24, 74);
            v.chances[i] = new SummonFestivalView.ChanceRow
            {
                label = Line(row.transform, "Label", "Any other hero", 27, Color.white, TextAlignmentOptions.Left, 20, 0, 270, 72),
                value = Line(row.transform, "Value", "1%", 31, FestGold, TextAlignmentOptions.Right, 280, 4, 20, 38),
                sub = Line(row.transform, "Sub", "usually 0.025%", 20, FestPale, TextAlignmentOptions.Right, 280, 41, 20, 28),
            };
        }
        var sure = FestCard(info.transform, "Sure", new Color(1f, 0.85f, 0.47f, 0.2f), 22f);
        BottomStrip(sure.rectTransform, 24, 22, 24, 148);
        v.sureLabel = Line(sure.transform, "Label", "Shiva for sure in", 26, Color.white, TextAlignmentOptions.Left, 20, 12, 210, 38);
        v.left = Line(sure.transform, "Left", "62 summons", 27, FestGold, TextAlignmentOptions.Right, 320, 12, 20, 38);
        v.bar = PBar(sure.transform, "Bar", "Bar_Fill_Gold", 4f);
        TopStrip((RectTransform)v.bar.transform, 20, 58, 20, 32);
        Line(sure.transform, "Note", "Kept for the next festival if you stop.", 21, FestPale, TextAlignmentOptions.Left, 20, 98, 20, 34);

        // rewards for summons
        var side = FestCard(page.transform, "Rewards", FestDark, 30f);
        Pin(side.rectTransform, TR, new Vector2(-left, -top), new Vector2(570f, 622f));
        Line(side.transform, "Title", "Summon rewards", 37, Color.white, TextAlignmentOptions.Left, 24, 12, 220, 50, PFont.Title);
        v.count = Line(side.transform, "Count", "88 summons", 25, FestGold, TextAlignmentOptions.Right, 340, 14, 24, 46);
        v.rowTaken = new Color(0.18f, 0.56f, 0.32f, 0.4f);
        v.rowReady = new Color(1f, 0.85f, 0.47f, 0.32f);
        v.rowLocked = FestRow;
        v.rewards = new SummonFestivalView.RewardRow[5];
        for (int i = 0; i < 5; i++)
        {
            var row = FestCard(side.transform, "Reward" + (i + 1), FestRow, 20f);
            TopStrip(row.rectTransform, 18, 70 + i * 100, 18, 92);
            var n = Fit(PText(row.transform, "Summons", "100", 37, Color.white, TextAlignmentOptions.Center, PFont.Title, ML, new Vector2(8f, 0f), new Vector2(84f, 70f)), 22f);
            var tiles = TileRow(row.transform, "Tiles");
            Stretch(tiles, 100, 8, 160, 8);
            var (claim, _) = PButton(row.transform, "Claim", "Button_Gold", "Claim", 28, MR, new Vector2(-12f, 0f), new Vector2(142f, 68f));
            var taken = PText(row.transform, "Taken", "Taken", 24, ParchmentKit.Hex("BFF0CF"), TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-24f, 0f), new Vector2(130f, 50f));
            v.rewards[i] = new SummonFestivalView.RewardRow { root = row.gameObject, back = row, summons = n, tiles = tiles, claim = claim, taken = taken.gameObject };
        }
        BottomStrip(Fit(PText(side.transform, "Note", "What you don't claim comes by Mail at the end.", 21, FestPale, TextAlignmentOptions.Left, PFont.Black), 14f).rectTransform, 24, 12, 24, 32);

        (v.allChances, _) = PButton(page.transform, "AllChances", "Button_Teal", "All chances", 32, BL, new Vector2(left, left), new Vector2(285f, 90f));
        (v.pullOne, v.pullOneLabel) = PButton(page.transform, "FestivalOne", "Button_Teal", "Summon x1", 44, BC, new Vector2(-219f, left), new Vector2(345f, 140f));
        (v.pullTen, v.pullTenLabel) = PButton(page.transform, "FestivalTen", "Button_Gold", "Summon x10", 44, BC, new Vector2(189f, left), new Vector2(405f, 140f));
        v.pullOneLabel.lineSpacing = v.pullTenLabel.lineSpacing = -12f;

        // the two banners' tabs
        var tabs = NewUI("BannerTabs", main);
        Pin((RectTransform)tabs.transform, TL, new Vector2(left, -top), new Vector2(660f, 92f));
        v.tabs = tabs;
        v.tabOn = ParchmentKit.Hex("B4532A");
        v.tabOff = FestDark;
        (Button, Image, TMP_Text, TMP_Text) Tab(string name, float x, string title, string sub)
        {
            var b = PImage(tabs.transform, name, "Card", TL, new Vector2(x, 0f), new Vector2(320f, 92f), true);
            CornerRadius(b, 24f);
            return (PTap(b.gameObject, b, null, 1.02f), b, Line(b.transform, "Title", title, 28, Color.white, TextAlignmentOptions.Left, 24, 10, 20, 40), Line(b.transform, "Sub", sub, 21, FestPale, TextAlignmentOptions.Left, 24, 50, 20, 30));
        }
        (v.festivalTab, v.festivalBack, v.festivalName, v.festivalEnds) = Tab("FestivalTab", 0f, "Festival of Shiva", "Ends in 5d 04h");
        (v.normalTab, v.normalBack, _, _) = Tab("NormalTab", 340f, "Divine Summon", "Always open");

        // ---------------------------------------------------------------- the hero comes
        var win = NewUI("Win", results);
        Stretch((RectTransform)win.transform, 0, 0, 0, 0);
        v.win = win;
        var stage = NewUI("Stage", win.transform);
        var srt = (RectTransform)stage.transform;
        srt.anchorMin = new Vector2(0.34f, 0f);
        srt.anchorMax = new Vector2(0.34f, 1f);
        srt.sizeDelta = new Vector2(760f, 0f);
        var rays = PImage(stage.transform, "Rays", "Rays", MC, new Vector2(0f, 10f), new Vector2(2000f, 2000f));
        rays.color = new Color(1f, 0.89f, 0.55f, 0.3f);
        PIcon(stage.transform, "Glow", Baked("Fx_Glow", SummonArt.Glow), MC, new Vector2(0f, 0f), 960f, new Color(1f, 0.85f, 0.5f, 0.85f)).raycastTarget = false;
        v.winHero = AddImage(NewUI("Hero", stage.transform), null, false);
        v.winHero.preserveAspect = true;
        v.winHero.raycastTarget = false;
        Pin(v.winHero.rectTransform, BC, new Vector2(0f, 120f), new Vector2(740f, 800f));
        v.winTitle = PText(stage.transform, "Title", "New hero!", 84, FestGold, TextAlignmentOptions.Center, PFont.TitleOutlined, TC, new Vector2(0f, -30f), new Vector2(760f, 110f));
        v.winName = Plaque(stage.transform, BC, new Vector2(0f, 64f));
        // the usual cards, smaller, three in a row
        const float scale = 0.64f, alsoW = 260f * 3 + 18f * 2;
        v.alsoLabel = PText(win.transform, "AlsoLabel", "Also in this summon", 42, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined, TR, new Vector2(-230f, -120f), new Vector2(alsoW * scale, 60f)).gameObject;
        var also = NewUI("Also", win.transform);
        v.also = (RectTransform)also.transform;
        Pin(v.also, TR, new Vector2(-230f, -200f), new Vector2(alsoW, 336f * 3 + 18f * 2));
        v.also.localScale = Vector3.one * scale;
        var g = also.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(260f, 336f);
        g.spacing = new Vector2(18f, 18f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 3;
        (v.again, _) = PButton(win.transform, "Again", "Button_Gold", "Summon x10", 38, BR, new Vector2(-120f, 36f), new Vector2(390f, 112f));
        v.again.GetComponentInChildren<TMP_Text>().lineSpacing = -14f;
        (v.done, _) = PButton(win.transform, "Done", "Button_Teal", "Done", 40, BR, new Vector2(-534f, 36f), new Vector2(285f, 112f));
        win.SetActive(false);

        // ---------------------------------------------------------------- every chance
        var odds = NewUI("AllChances", root.transform);
        Stretch((RectTransform)odds.transform, 0, 0, 0, 0);
        v.odds = odds;
        var panel = PModal(odds, new Vector2(1410f, 880f), "All chances", out _, out v.oddsClose, out _);
        void Column(string text, float right) => PText(panel, text, text, 26, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, TR, new Vector2(-right, -16f), new Vector2(250f, 38f));
        Column("Festival", 300f);
        Column("Divine Summon", 40f);
        v.oddsRows = new SummonFestivalView.OddsRow[5];
        for (int i = 0; i < 5; i++)
        {
            var row = FestCard(panel, "Row" + (i + 1), i == 0 ? FestGold : ParchmentKit.Card, 20f);
            TopStrip(row.rectTransform, 24, 60 + i * 104, 24, 94);
            v.oddsRows[i] = new SummonFestivalView.OddsRow
            {
                label = Line(row.transform, "Label", "Shiva", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, 26, 10, 540, 42),
                sub = Line(row.transform, "Sub", "For sure at the latest with the 150th summon", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Left, 26, 51, 540, 34),
                festival = PText(row.transform, "Festival", "1%", 36, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black, MR, new Vector2(-276f, 0f), new Vector2(250f, 70f)),
                normal = PText(row.transform, "Normal", "0.025%", 30, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, MR, new Vector2(-16f, 0f), new Vector2(250f, 70f)),
            };
        }
        var note = FestCard(panel, "Note", ParchmentKit.Hex("E6D3B4"), 22f);
        BottomStrip(note.rectTransform, 24, 24, 24, 150);
        v.oddsNote = Fit(PText(note.transform, "Text", "", 26, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 18f);
        v.oddsNote.textWrappingMode = TextWrappingModes.Normal;
        Stretch(v.oddsNote.rectTransform, 26, 8, 26, 10);
        odds.SetActive(false);

        v.callout = PCallout(root.transform);
        return v;
    }
}
