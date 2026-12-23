using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Arena, Unranked and Ranked pages of the Events screen and the tournament bracket, in the parchment look
/// (Design boards "Arena", "Unranked", "Ranked", "Bracket", drawn at half size: every number here is the board's x2).
/// The three pages are built into the Events prefab by MakeEventsScreen; the bracket is its own screen.
///   Tools > UI > Parchment > Rebuild Events Screen   (pages)
///   Tools > UI > Parchment > Rebuild Bracket
/// </summary>
public static partial class HyperCasualKit
{
    static readonly Color PvGreen = ParchmentKit.Hex("3E9B4F");
    static readonly Color PvRed = ParchmentKit.Hex("D24539");
    static readonly Color PvTealCard = ParchmentKit.Hex("2F9FB0");
    static readonly Color PvOrangeCard = ParchmentKit.Hex("D9862F");
    static readonly Color PvPurpleCard = ParchmentKit.Hex("6A46B8");

    [MenuItem("Tools/UI/Parchment/Rebuild Bracket", priority = 46)]
    public static void RebuildBracket()
    {
        var reg = Screens();
        reg.bracket = SavePrefab<BracketView>(MakeBracket(), ScreenDir, "Bracket", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Bracket rebuilt (parchment).");
    }

    // ================================================================ layout helpers

    static RectTransform PvLeft(Transform p, string name, float x, float w, float t, float b, string sprite = "Card_Outlined")
    {
        var rt = sprite != null ? PImage(p, name, sprite).rectTransform : (RectTransform)NewUI(name, p).transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.offsetMin = new Vector2(x, b);
        rt.offsetMax = new Vector2(x + w, -t);
        return rt;
    }

    static RectTransform PvRight(Transform p, string name, float x, float w, float t, float b, string sprite = "Card_Outlined")
    {
        var rt = sprite != null ? PImage(p, name, sprite).rectTransform : (RectTransform)NewUI(name, p).transform;
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(1f, 1f);
        rt.offsetMin = new Vector2(-x - w, b);
        rt.offsetMax = new Vector2(-x, -t);
        return rt;
    }

    static RectTransform PvFill(Transform p, string name, float l, float t, float r, float b, string sprite = "Card_Outlined")
    {
        var rt = sprite != null ? PImage(p, name, sprite).rectTransform : (RectTransform)NewUI(name, p).transform;
        Stretch(rt, l, t, r, b);
        return rt;
    }

    static RectTransform PvTop(Transform p, string name, float l, float t, float r, float h, string sprite = "Card_Outlined")
    {
        var rt = sprite != null ? PImage(p, name, sprite).rectTransform : (RectTransform)NewUI(name, p).transform;
        TopStrip(rt, l, t, r, h);
        return rt;
    }

    /// <summary>A flat coloured card with rounded corners (the teal / orange / purple feature cards).</summary>
    static RectTransform PvTint(RectTransform rt, Color c)
    {
        var img = rt.GetComponent<Image>();
        img.sprite = ParchmentKit.S("Card");
        img.type = Image.Type.Sliced;
        CornerRadius(img, 28f);
        img.color = c;
        return rt;
    }

    static TextMeshProUGUI PvLabel(Transform p, string name, string text, float size, Color c, PFont font, Vector2 anchor, Vector2 pos, Vector2 box,
                                   TextAlignmentOptions align = TextAlignmentOptions.Left)
    {
        box.y = Mathf.Max(box.y, size * 1.45f);
        var t = PText(p, name, text, size, c, align, font, anchor, pos, box);
        t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    static TextMeshProUGUI PvWrap(Transform p, string name, string text, float size, Color c, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var t = PText(p, name, text, size, c, TextAlignmentOptions.TopLeft, PFont.Black, anchor, pos, box);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    static T PvSpan<T>(T c, float l, float r) where T : Component
    {
        var rt = (RectTransform)c.transform;
        float y = rt.anchoredPosition.y, h = rt.sizeDelta.y;
        Vector2 a = rt.anchorMin;
        rt.anchorMin = new Vector2(0f, a.y);
        rt.anchorMax = new Vector2(1f, a.y);
        rt.pivot = new Vector2(0.5f, rt.pivot.y);
        rt.offsetMin = new Vector2(l, 0f);
        rt.offsetMax = new Vector2(-r, 0f);
        rt.anchoredPosition = new Vector2((l - r) * 0.5f, y);
        rt.sizeDelta = new Vector2(-(l + r), h);
        return c;
    }

    static AvatarIconView PvFace(Transform p, string name, Vector2 anchor, Vector2 pos, float size)
    {
        var go = NestItem(AvatarIconPrefab(), p, name);
        Pin((RectTransform)go.transform, anchor, pos, new Vector2(size, size));
        return go.GetComponent<AvatarIconView>();
    }

    static AvatarIconView[] PvFaces(Transform p, string name, int n, float x, float y, float size, float step)
    {
        var faces = new AvatarIconView[n];
        for (int i = 0; i < n; i++) faces[i] = PvFace(p, name + i, TL, new Vector2(x + i * step, y), size);
        return faces;
    }

    /// <summary>A pooled list in a card: title, then rows laid out top-down (the template stays hidden).</summary>
    static RectTransform PvLogList(RectTransform card, string title, out LogRowView template)
    {
        PvLabel(card, "Title", title, 32, ParchmentKit.Ink, PFont.Title, TL, new Vector2(24f, -14f), new Vector2(600f, 44f));
        var list = PvFill(card, "Lines", 24, 66, 24, 16, null);
        var v = VList(list.gameObject, 10f);
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        v.childAlignment = TextAnchor.UpperLeft;

        var row = NewUI("Line", list);
        row.AddComponent<LayoutElement>().preferredHeight = 40f;
        template = row.AddComponent<LogRowView>();
        template.chip = PImage(row.transform, "Chip", "Chip", ML, Vector2.zero, new Vector2(84f, 34f));
        CornerRadius(template.chip, 10f);
        template.chip.color = PvGreen;
        template.tag = PText(template.chip.transform, "Tag", "WIN", 20, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(template.tag.rectTransform, 2, 0, 2, 2);
        template.text = PText(row.transform, "Text", "You beat Shakti", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        Stretch(template.text.rectTransform, 96, 0, 76, 0);
        template.text.overflowMode = TextOverflowModes.Ellipsis;
        template.text.enableAutoSizing = true; template.text.fontSizeMin = 15; template.text.fontSizeMax = 22;
        template.delta = PText(row.transform, "Delta", "+5", 24, PvGreen, TextAlignmentOptions.Right, PFont.Black, MR, Vector2.zero, new Vector2(70f, 40f));
        row.SetActive(false);
        return list;
    }

    /// <summary>A scrolling leaderboard; ladder = extra power and wins columns.</summary>
    static RectTransform PvBoard(RectTransform card, float top, bool ladder, out ScrollRect scroll, out PvpRowView template)
    {
        var content = VerticalScroll(card, "Board", 12, top, 12, 12, out scroll);
        var vl = content.GetComponent<VerticalLayoutGroup>();
        if (vl == null) vl = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 6f;
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        var row = NewUI("Row", content);
        row.AddComponent<LayoutElement>().preferredHeight = 70f;
        template = row.AddComponent<PvpRowView>();
        template.background = row.AddComponent<Image>();
        template.background.sprite = ParchmentKit.S("Card");
        template.background.type = Image.Type.Sliced;
        CornerRadius(template.background, 16f);
        template.background.color = new Color(1f, 1f, 1f, 0f);
        template.rank = PText(row.transform, "Rank", "1", 32, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Title, ML, new Vector2(6f, 0f), new Vector2(56f, 48f));
        template.face = PvFace(row.transform, "Face", ML, new Vector2(70f, 0f), 58f);
        template.title = PText(row.transform, "Name", "Name", 26, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
        template.title.overflowMode = TextOverflowModes.Ellipsis;
        Stretch(template.title.rectTransform, 140, 0, ladder ? 370 : 130, 0);
        template.value = PText(row.transform, "Value", "0", 26, ladder ? PvPurpleCard : ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-12f, 0f), new Vector2(110f, 48f));
        if (ladder)
        {
            template.power = PText(row.transform, "Power", "0", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-232f, 0f), new Vector2(130f, 48f));
            template.wins = PText(row.transform, "Wins", "0", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-132f, 0f), new Vector2(90f, 48f));
        }
        row.SetActive(false);
        return content;
    }

    /// <summary>Ranks 1-3 on a medal podium: 2nd left, 1st in the middle (tallest, trophy), 3rd right. Index 0 = 1st.</summary>
    static PvpRowView[] PvPodium(RectTransform card, float top, float height)
    {
        var box = (RectTransform)NewUI("Podium", card).transform;
        box.anchorMin = new Vector2(0f, 1f); box.anchorMax = Vector2.one; box.pivot = new Vector2(0.5f, 1f);
        box.offsetMin = new Vector2(12f, -top - height); box.offsetMax = new Vector2(-12f, -top);
        var bg = AddImage(box.gameObject, ParchmentKit.S("Card"), false);
        bg.type = Image.Type.Sliced;
        CornerRadius(bg, 18f);
        bg.color = ParchmentKit.Hex("F4EAD9");
        float[] stand = { 96f, 70f, 50f }, face = { 104f, 88f, 80f };
        int[] column = { 1, 0, 2 };
        string[] medal = { "E0A526", "9AA5B3", "B8743F" };
        var seats = new PvpRowView[3];
        for (int i = 0; i < 3; i++)
        {
            var seat = (RectTransform)NewUI("Place" + (i + 1), box).transform;
            seat.anchorMin = new Vector2(column[i] / 3f, 0f); seat.anchorMax = new Vector2((column[i] + 1) / 3f, 1f);
            seat.offsetMin = new Vector2(6f, 0f); seat.offsetMax = new Vector2(-6f, 0f);
            var s = seat.gameObject.AddComponent<PvpRowView>();
            s.background = PImage(seat, "Stand", "Card");
            var st = s.background.rectTransform;
            st.anchorMin = Vector2.zero; st.anchorMax = new Vector2(1f, 0f); st.pivot = new Vector2(0.5f, 0f);
            st.offsetMin = Vector2.zero; st.offsetMax = new Vector2(0f, stand[i]);
            s.background.type = Image.Type.Sliced;
            CornerRadius(s.background, 14f);
            s.background.color = ParchmentKit.Hex(medal[i]);
            s.rank = PText(st, "Rank", (i + 1).ToString(), i == 0 ? 52 : 44, Color.white, TextAlignmentOptions.Top, PFont.TitleOutlined);
            Stretch(s.rank.rectTransform, 0, 4, 0, 0);
            s.value = PvSpan(PText(seat, "Value", "0", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, stand[i] + 4f), new Vector2(100f, 30f)), 0f, 0f);
            s.title = PvSpan(PText(seat, "Name", "Name", 24, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, stand[i] + 32f), new Vector2(100f, 40f)), 0f, 0f);
            s.title.overflowMode = TextOverflowModes.Ellipsis;
            s.title.enableAutoSizing = true; s.title.fontSizeMin = 15; s.title.fontSizeMax = 24;
            s.face = PvFace(seat, "Face", BC, new Vector2(0f, stand[i] + 74f), face[i]);
            if (i == 0) PIcon(seat, "Trophy", GameIcon("Tile_Rankings"), BC, new Vector2(0f, stand[i] + 76f + face[i]), 44f, Color.white);
            seats[i] = s;
        }
        return seats;
    }

    // ================================================================ Arena

    static ArenaPageView MakeArenaPage(RectTransform page)
    {
        const float P = 24f, side = 480f;
        var v = page.gameObject.AddComponent<ArenaPageView>();
        var ink = ParchmentKit.Ink;
        var soft = ParchmentKit.InkSoft;

        // ---------------------------------------------------------------- left: you, defence, hero of the week
        var left = PvLeft(page, "Left", P, side, P, P, null);
        var you = PvTop(left, "You", 0, 0, 0, 172);
        v.you = PvFace(you, "Face", TL, new Vector2(20f, -22f), 128f);
        v.youName = PvLabel(you, "Name", "Player", 30, ink, PFont.Black, TL, new Vector2(168f, -16f), new Vector2(290f, 44f));
        v.youRank = PvLabel(you, "Rank", "Rank #— · 0 pts", 24, soft, PFont.Black, TL, new Vector2(168f, -62f), new Vector2(290f, 34f));
        PvLabel(you, "AttacksHead", "Attacks today", 22, soft, PFont.Black, TL, new Vector2(168f, -98f), new Vector2(290f, 30f));
        v.attackPips = new Image[Arena.AttacksPerDay];
        for (int i = 0; i < v.attackPips.Length; i++)
        {
            var pip = PImage(you, "Attack" + i, "Card", TL, new Vector2(168f + i * 54f, -136f), new Vector2(44f, 16f));
            CornerRadius(pip, 8f);
            pip.color = ParchmentKit.Gold;
            v.attackPips[i] = pip;
        }

        var def = PvTop(left, "Defence", 0, 192, 0, 300);
        PvLabel(def, "Title", "Lineup", 32, ink, PFont.Title, TL, new Vector2(20f, -14f), new Vector2(330f, 44f));
        v.defencePower = PvLabel(def, "Power", "Power 0", 24, PvGreen, PFont.Black, TR, new Vector2(-20f, -20f), new Vector2(230f, 34f), TextAlignmentOptions.Right);
        v.defence = PvFaces(def, "Hero", 5, 20f, -70f, 76f, 86f);
        v.defenceWarning = PvLabel(def, "Warning", "No lineup set. Attacks on you are losses.", 22, PvRed, PFont.Black, TL, new Vector2(20f, -156f), new Vector2(440f, 30f));
        PvSpan(v.defenceWarning, 20f, 20f);
        (v.setLineup, _) = PButton(def, "SetLineup", "Button_Teal", "Set lineup", 34, BC, new Vector2(0f, 18f), new Vector2(440f, 80f));
        PvSpan(v.setLineup, 20f, 20f);

        var hero = PvTint(PvFill(left, "HeroOfWeek", 0, 512, 0, 0), PvOrangeCard);
        hero.gameObject.AddComponent<RectMask2D>();
        var art = NewUI("Art", hero);
        Pin((RectTransform)art.transform, BR, new Vector2(30f, -30f), new Vector2(250f, 320f));
        v.heroArt = AddImage(art, null, false);
        v.heroArt.raycastTarget = false;
        var tag = PChip(hero, "Tag", "HERO OF THE WEEK", 22, TL, new Vector2(20f, -18f), new Vector2(290f, 40f));
        tag.chip.color = new Color(0.23f, 0.12f, 0.04f, 0.6f);
        tag.text.color = ParchmentKit.Hex("FFE27A");
        v.heroName = PvLabel(hero, "Name", "Hero", 50, Color.white, PFont.TitleOutlined, TL, new Vector2(20f, -66f), new Vector2(420f, 64f));
        v.heroNote = PvWrap(hero, "Note", "Finish in the top 10 to win this hero.", 24, Color.white, TL, new Vector2(20f, -136f), new Vector2(230f, 200f));

        // ---------------------------------------------------------------- middle: challengers, log
        var mid = PvFill(page, "Middle", P + side + P, P, P + side + P, P, null);
        PvLabel(mid, "Title", "Challengers", 40, ink, PFont.Title, TL, Vector2.zero, new Vector2(330f, 52f));
        PvSpan(PvLabel(mid, "Sub", $"Near your rank · win +{Arena.PointsPerFight}, lose -{Arena.PointsPerFight}", 24, soft, PFont.Black,
                TL, new Vector2(280f, -12f), new Vector2(500f, 36f), TextAlignmentOptions.Right), 240f, 176f);
        (v.reroll, _) = PButton(mid, "Reroll", "Button_Teal", "Reroll", 28, TR, new Vector2(0f, 4f), new Vector2(160f, 60f));
        var cards = PvTop(mid, "Rivals", 0, 64, 0, 440, null);
        var h = HRow(cards.gameObject, 20f, TextAnchor.UpperLeft);
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = true;
        v.rivals = new RivalCardView[Arena.RivalCount];
        for (int i = 0; i < v.rivals.Length; i++)
        {
            var c = PImage(cards, "Rival" + i, "Card_Outlined").rectTransform;
            var r = c.gameObject.AddComponent<RivalCardView>();
            r.face = PvFace(c, "Face", TC, new Vector2(0f, -20f), 150f);
            r.title = PvSpan(PvLabel(c, "Name", "Name", 30, ink, PFont.Black, TC, new Vector2(0f, -178f), new Vector2(200f, 44f), TextAlignmentOptions.Center), 10f, 10f);
            r.sub = PvSpan(PvLabel(c, "Sub", "Rank #0 · 0 pts", 22, soft, PFont.Black, TC, new Vector2(0f, -224f), new Vector2(200f, 32f), TextAlignmentOptions.Center), 10f, 10f);
            r.power = PvSpan(PvLabel(c, "Power", "0", 24, soft, PFont.Black, TC, new Vector2(0f, -260f), new Vector2(200f, 36f), TextAlignmentOptions.Center), 10f, 10f);
            (r.button, r.buttonLabel) = PButton(c, "Fight", "Button_Gold", "Fight", 32, BC, new Vector2(0f, 20f), new Vector2(200f, 80f));
            PvSpan(r.button, 14f, 14f);
            r.buttonImage = r.button.GetComponent<Image>();
            v.rivals[i] = r;
        }
        v.rivalsEmpty = PvWrap(mid, "NoRivals", "No challengers near your rank right now.", 28, soft, TL, new Vector2(0f, -220f), new Vector2(900f, 80f));
        var log = PvFill(mid, "Log", 0, 524, 0, 0);
        v.logList = PvLogList(log, "Battle log", out v.logTemplate);

        // ---------------------------------------------------------------- right: ranking
        var right = PvRight(page, "Ranking", P, side, P, P);
        PvLabel(right, "Title", "Ranking", 36, ink, PFont.Title, TL, new Vector2(20f, -16f), new Vector2(300f, 48f));
        (v.rewards, _) = PButton(right, "Rewards", "Button_Brown", "Rewards", 24, TR, new Vector2(-14f, -12f), new Vector2(150f, 60f));
        v.podium = PvPodium(right, 80f, 330f);
        v.boardContent = PvBoard(right, 418, false, out v.boardScroll, out v.rowTemplate);
        (v.lockedCover, v.lockedText) = LockedCover(page);
        return v;
    }

    /// <summary>A page locked until a Town Hall level: dark cover with a lock and the level (text set at runtime).</summary>
    static (GameObject, TMP_Text) LockedCover(Transform page)
    {
        var cover = NewUI("Locked", page);
        Stretch((RectTransform)cover.transform, 0, 0, 0, 0);
        var dark = cover.AddComponent<Image>();   // plain (the Card sprite is mostly see-through); swallows taps
        dark.color = new Color(0.03f, 0.02f, 0.01f, 0.92f);
        PIcon(cover.transform, "Lock", Baked("Hud_Lock", HudIcons.Lock), MC, new Vector2(0f, 60f), 120f, Color.white);
        var text = PText(cover.transform, "Text", "", 44, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, MC, new Vector2(0f, -50f), new Vector2(1200f, 70f));
        cover.SetActive(false);
        return (cover, text);
    }

    // ================================================================ Unranked / Ranked

    static PvpPageView MakePvpPage(RectTransform page, bool ranked)
    {
        const float P = 24f;
        var v = page.gameObject.AddComponent<PvpPageView>();
        var ink = ParchmentKit.Ink;
        var soft = ParchmentKit.InkSoft;
        float leftW = ranked ? 480f : 540f, rightW = ranked ? 460f : 480f;

        // ---------------------------------------------------------------- left
        var left = PvLeft(page, "Left", P, leftW, P, P, null);
        float lineupTop;
        RectTransform lineupCard;
        // the season roster: note, 10 hero faces or 30 skill icons (locked when not owned), and the swap button.
        // dy moves it up inside the Ranked popup, which has no title row of its own
        void Roster(RectTransform card, float dy, int skillCols)
        {
            v.rosterNote = PvSpan(PvWrap(card, "Note", "", 22, soft, TL, new Vector2(24f, -74f + dy), new Vector2(490f, 70f)), 24f, 24f);
            v.roster = new AvatarIconView[Pvp.RosterHeroes];
            v.rosterNames = new TMP_Text[Pvp.RosterHeroes];
            var heroes = (RectTransform)NewUI("Heroes", card).transform;
            Stretch(heroes, 0, 0, 0, 0);
            v.heroesGroup = heroes.gameObject;
            for (int i = 0; i < v.roster.Length; i++)
            {
                float x = 24f + (i % 5) * 100f, y = -156f + dy - (i / 5) * 140f;
                v.roster[i] = PvFace(heroes, "Hero" + i, TL, new Vector2(x, y), 88f);
                v.rosterNames[i] = PvLabel(heroes, "HeroName" + i, "", 18, soft, PFont.Black, TL, new Vector2(x - 6f, y - 92f), new Vector2(100f, 28f), TextAlignmentOptions.Center);
                v.rosterNames[i].enableAutoSizing = true; v.rosterNames[i].fontSizeMin = 13; v.rosterNames[i].fontSizeMax = 18;
            }
            // the same card, skills instead: 5 x 6 icons with names, greyed when not owned
            var skills = (RectTransform)NewUI("Skills", card).transform;
            Stretch(skills, 0, 0, 0, 0);
            v.skillsGroup = skills.gameObject;
            v.skillIcons = new Image[Pvp.RosterSkills];
            v.skillNames = new TMP_Text[Pvp.RosterSkills];
            v.skillLocks = new GameObject[Pvp.RosterSkills];
            for (int i = 0; i < v.skillIcons.Length; i++)
            {
                float x = 24f + (i % skillCols) * 100f, y = -150f + dy - (i / skillCols) * 96f;
                var tile = PImage(skills, "Skill" + i, "Card", TL, new Vector2(x + 12f, y), new Vector2(64f, 64f));
                CornerRadius(tile, 12f);
                tile.color = ParchmentKit.Hex("7A5D45");
                v.skillIcons[i] = PIcon(tile.transform, "Icon", null, MC, Vector2.zero, 54f, Color.white);
                v.skillLocks[i] = PIcon(tile.transform, "Lock", Baked("Hud_Lock", HudIcons.Lock), BR, new Vector2(8f, -8f), 30f, Color.white).gameObject;
                v.skillNames[i] = PvLabel(skills, "SkillName" + i, "", 15, soft, PFont.Black, TL, new Vector2(x - 6f, y - 66f), new Vector2(100f, 24f), TextAlignmentOptions.Center);
                v.skillNames[i].overflowMode = TextOverflowModes.Ellipsis;
            }
            skills.gameObject.SetActive(false);
            (v.seasonSkills, v.seasonSkillsLabel) = PButton(card, "Skills", "Button_Brown", "See the season skills", 28, BC, new Vector2(0f, 20f), new Vector2(490f, 76f));
            PvSpan(v.seasonSkills, 24f, 24f);
        }

        if (!ranked)
        {
            var roster = PvFill(left, "Roster", 0, 0, 0, 0);
            v.rosterTitle = PvLabel(roster, "Title", "Season heroes", 38, ink, PFont.Title, TL, new Vector2(24f, -16f), new Vector2(380f, 50f));
            var chip = PChip(roster, "Timer", "New in 0d", 22, TR, new Vector2(-20f, -22f), new Vector2(200f, 42f));
            chip.chip.color = ParchmentKit.Teal;
            v.rosterTimer = chip.text;
            Roster(roster, 0f, 5);
            lineupCard = PvTop(PvFill(page, "Middle", P + leftW + P, P, P + rightW + P, P, null), "Lineup", 0, 0, 0, 290);
            lineupTop = 0f;
        }
        else
        {
            var elo = PvTint(PvTop(left, "Elo", 0, 0, 0, 500), PvPurpleCard);
            var badge = PImage(elo, "Badge", "Star", TC, new Vector2(0f, -22f), new Vector2(116f, 116f));
            badge.type = Image.Type.Simple;
            badge.preserveAspect = true;
            badge.color = ParchmentKit.Hex("FFD36B");
            v.elo = PvLabel(elo, "Elo", "0 ELO", 72, Color.white, PFont.TitleOutlined, TC, new Vector2(0f, -146f), new Vector2(440f, 104f), TextAlignmentOptions.Center);
            v.eloRank = PvLabel(elo, "Rank", "", 26, ParchmentKit.Hex("E8DCFF"), PFont.Black, TC, new Vector2(0f, -248f), new Vector2(440f, 38f), TextAlignmentOptions.Center);
            var info = PImage(elo, "Info", "Card");
            CornerRadius(info, 20f);
            info.color = new Color(0.12f, 0.06f, 0.2f, 0.45f);
            TopStrip(info.rectTransform, 24, 290, 24, 186);
            PvLabel(info.transform, "Win", "Win", 24, Color.white, PFont.Black, TL, new Vector2(20f, -14f), new Vector2(200f, 34f));
            PvLabel(info.transform, "WinValue", "+1 to +7 ELO", 24, ParchmentKit.Hex("8EF0A8"), PFont.Black, TR, new Vector2(-20f, -14f), new Vector2(260f, 34f), TextAlignmentOptions.Right);
            PvLabel(info.transform, "Loss", "Loss", 24, Color.white, PFont.Black, TL, new Vector2(20f, -52f), new Vector2(200f, 34f));
            PvLabel(info.transform, "LossValue", "-1 to -7 ELO", 24, ParchmentKit.Hex("FFB0A8"), PFont.Black, TR, new Vector2(-20f, -52f), new Vector2(260f, 34f), TextAlignmentOptions.Right);
            PvWrap(info.transform, "How", "Win fast, with heroes alive, against a stronger team for more.", 22, ParchmentKit.Hex("E2CFFC"),
                   TL, new Vector2(20f, -96f), new Vector2(390f, 76f));
            lineupCard = PvFill(left, "Lineup", 0, 520, 0, 0);
            lineupTop = 0f;
        }

        // ---------------------------------------------------------------- lineup card
        float faceSize = ranked ? 76f : 96f;
        PvLabel(lineupCard, "Title", ranked ? "Ranked lineup" : "Your PvP lineup", ranked ? 32 : 36, ink, PFont.Title, TL, new Vector2(24f, -14f - lineupTop), new Vector2(400f, 48f));
        v.lineupPower = PvLabel(lineupCard, "Power", "Power 0", 24, PvGreen, PFont.Black, TR, new Vector2(-24f, -22f), new Vector2(240f, 34f), TextAlignmentOptions.Right);
        v.lineup = PvFaces(lineupCard, "Hero", 5, 24f, -72f, faceSize, faceSize + 10f);
        if (ranked)
        {
            v.lineupNote = PvSpan(PvWrap(lineupCard, "Note", "", 22, soft, TL, new Vector2(24f, -160f), new Vector2(430f, 70f)), 24f, 24f);
            (v.setLineup, _) = PButton(lineupCard, "SetLineup", "Button_Teal", "Set lineup", 34, BC, new Vector2(0f, 18f), new Vector2(430f, 80f));
            PvSpan(v.setLineup, 24f, 24f);
        }
        else
        {
            (v.setLineup, _) = PButton(lineupCard, "SetLineup", "Button_Teal", "Set lineup", 30, BR, new Vector2(-24f, 20f), new Vector2(220f, 80f));
            v.lineupNote = PvWrap(lineupCard, "Note", "", 22, soft, BL, new Vector2(24f, 22f), new Vector2(300f, 70f));
            var nrt = v.lineupNote.rectTransform;
            nrt.anchorMin = Vector2.zero; nrt.anchorMax = new Vector2(1f, 0f); nrt.pivot = new Vector2(0f, 0f);
            nrt.offsetMin = new Vector2(24f, 20f); nrt.offsetMax = new Vector2(-264f, 90f);
        }

        // ---------------------------------------------------------------- middle (ranked: the ladder)
        if (ranked)
        {
            var ladder = PvFill(page, "Ladder", P + leftW + P, P, P + rightW + P, P);
            PvLabel(ladder, "Title", "Season ladder", 38, ink, PFont.Title, TL, new Vector2(24f, -14f), new Vector2(360f, 50f));
            (v.rewards, _) = PButton(ladder, "Rewards", "Button_Brown", "Rewards", 24, TR, new Vector2(-14f, -12f), new Vector2(150f, 60f));
            (v.openSeason, _) = PButton(ladder, "Season", "Button_Brown", "Season heroes", 24, TR, new Vector2(-178f, -12f), new Vector2(230f, 60f));
            v.podium = PvPodium(ladder, 70f, 330f);
            var heads = PvTop(ladder, "Columns", 12, 408, 12, 32, null);
            PvLabel(heads, "Rank", "#", 22, soft, PFont.Black, ML, new Vector2(6f, 0f), new Vector2(56f, 30f), TextAlignmentOptions.Center);
            PvLabel(heads, "Player", "Player", 22, soft, PFont.Black, ML, new Vector2(140f, 0f), new Vector2(200f, 30f));
            PvLabel(heads, "Power", "Power", 22, soft, PFont.Black, MR, new Vector2(-232f, 0f), new Vector2(130f, 30f), TextAlignmentOptions.Right);
            PvLabel(heads, "Wins", "Wins", 22, soft, PFont.Black, MR, new Vector2(-132f, 0f), new Vector2(90f, 30f), TextAlignmentOptions.Right);
            PvLabel(heads, "Elo", "ELO", 22, soft, PFont.Black, MR, new Vector2(-12f, 0f), new Vector2(110f, 30f), TextAlignmentOptions.Right);
            v.ladderContent = PvBoard(ladder, 446, true, out v.ladderScroll, out v.rowTemplate);
        }
        else
        {
            var mid = lineupCard.parent;
            var log = PvFill(mid, "Log", 0, 310, 0, 0);
            v.logList = PvLogList(log, "Recent fights", out v.logTemplate);
        }

        // ---------------------------------------------------------------- right: play
        var right = PvRight(page, "Right", P, rightW, P, P, null);
        if (!ranked)
        {
            var quick = PvTint(PvTop(right, "Quick", 0, 0, 0, 436), PvTealCard);
            PvLabel(quick, "Title", "Quick match", 48, Color.white, PFont.TitleOutlined, TL, new Vector2(24f, -20f), new Vector2(520f, 62f));
            PvWrap(quick, "Text", "One fight against a player near your level.", 26, Color.white, TL, new Vector2(24f, -92f), new Vector2(400f, 100f));
            (v.findMatch, _) = PButton(quick, "Find", "Button_Gold", "Find match", 40, BC, new Vector2(0f, 24f), new Vector2(432f, 96f));
            PvSpan(v.findMatch, 24f, 24f);

            var cup = PvTint(PvFill(right, "Tournament", 0, 456, 0, 0), PvOrangeCard);
            PvLabel(cup, "Title", "Tournament", 48, Color.white, PFont.TitleOutlined, TL, new Vector2(24f, -20f), new Vector2(520f, 62f));
            PvWrap(cup, "Text", "8 players, knockout. Win 3 fights in a row to be champion.", 26, Color.white, TL, new Vector2(24f, -92f), new Vector2(420f, 100f));
            var st = PChip(cup, "Status", "In progress", 24, TL, new Vector2(24f, -200f), new Vector2(380f, 44f));
            st.chip.color = new Color(0.23f, 0.12f, 0.04f, 0.6f);
            st.text.color = ParchmentKit.Hex("FFE27A");
            v.tournamentStatus = st.chip.gameObject;
            v.tournamentStatusText = st.text;
            (v.tournament, v.tournamentLabel) = PButton(cup, "Enter", "Button_Teal", "Enter", 40, BC, new Vector2(0f, 24f), new Vector2(432f, 96f));
            PvSpan(v.tournament, 24f, 24f);
        }
        else
        {
            var play = PvTint(PvTop(right, "Play", 0, 0, 0, 384), PvTealCard);
            PvLabel(play, "Title", "Ranked match", 44, Color.white, PFont.TitleOutlined, TL, new Vector2(24f, -18f), new Vector2(410f, 64f));
            PvWrap(play, "Text", "Matched to a player close to your ELO.", 24, Color.white, TL, new Vector2(24f, -82f), new Vector2(410f, 72f));
            (v.findMatch, _) = PButton(play, "Find", "Button_Gold", "Find match", 36, TL, new Vector2(24f, -160f), new Vector2(412f, 96f));
            PvSpan(v.findMatch, 24f, 24f);
            (v.tournament, v.tournamentLabel) = PButton(play, "Tournament", "Button_Gold", "Ranked tournament", 36, TL, new Vector2(24f, -272f), new Vector2(412f, 96f));
            PvSpan(v.tournament, 24f, 24f);
            var log = PvFill(right, "Log", 0, 404, 0, 0);
            v.logList = PvLogList(log, "Recent fights", out v.logTemplate);

            // the season roster in a popup (the ladder fills the middle here)
            var pop = NewUI("SeasonPopup", page);
            Stretch((RectTransform)pop.transform, 0, 0, 0, 0);
            var panel = PModal(pop, new Vector2(700f, 860f), "Season heroes", out _, out v.closeSeason, out var popTitle);
            v.rosterTitle = popTitle;
            var chip = PChip(panel.parent, "Timer", "New in 0d", 22, TL, new Vector2(20f, -26f), new Vector2(170f, 42f));
            chip.chip.color = ParchmentKit.Teal;
            v.rosterTimer = chip.text;
            Roster(panel, 54f, 6);
            v.seasonPopup = pop;
            pop.SetActive(false);
        }

        // locked until the Town Hall level
        (v.lockedCover, v.lockedText) = LockedCover(page);
        return v;
    }

    // ================================================================ Bracket

    static GameObject MakeBracket()
    {
        var root = PRoot("Bracket");
        var v = root.AddComponent<BracketView>();
        (v.back, v.title) = PHeader(root.transform, "Tournament");
        v.title.rectTransform.sizeDelta = new Vector2(600f, 76f);
        v.subtitle = PText(root.transform, "Subtitle", "8 players · knockout · lose once and you're out", 26, PCream, TextAlignmentOptions.Left, PFont.Black,
                           TL, new Vector2(720f, -40f), new Vector2(560f, 44f));
        var pill = PImage(root.transform, "Status", "Chip", TR, new Vector2(-28f, -28f), new Vector2(520f, 60f));
        CornerRadius(pill, 28f);
        pill.color = ParchmentKit.Teal;
        v.status = PText(pill.transform, "Text", "", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.status.rectTransform, 12, 0, 12, 3);
        v.status.enableAutoSizing = true;
        v.status.fontSizeMin = 16;
        v.status.fontSizeMax = 26;

        var panel = PImage(root.transform, "Panel", "Panel");
        Stretch(panel.rectTransform, 24, 116, 24, 24);
        var area = NewUI("Tree", panel.transform);
        var art = (RectTransform)area.transform;
        art.anchorMin = art.anchorMax = art.pivot = new Vector2(0.5f, 1f);
        art.anchoredPosition = new Vector2(0f, -28f);
        art.sizeDelta = new Vector2(1720f, 800f);

        // round names
        string[] rounds = { "Quarterfinals", "Semifinals", "Final", "Champion" };
        const float SW = 360f;
        float[] colX = { 0f, 420f, 840f, 1300f };
        float[] colW = { SW, SW, SW, 420f };
        for (int c = 0; c < 4; c++)
            PvLabel(art, "Round" + c, rounds[c], 26, ParchmentKit.InkSoft, PFont.Black, TL, new Vector2(colX[c], 0f), new Vector2(colW[c], 36f), TextAlignmentOptions.Center);
        const float top = 48f;

        // seat geometry (centres from the top of the tree)
        float[] cy = new float[15];
        float[] hy = new float[15];
        for (int i = 0; i < 8; i++) { cy[i] = top + i * 92f + 40f; hy[i] = 80f; }
        for (int i = 0; i < 4; i++) { cy[8 + i] = (cy[i * 2] + cy[i * 2 + 1]) * 0.5f; hy[8 + i] = 88f; }
        for (int i = 0; i < 2; i++) { cy[12 + i] = (cy[8 + i * 2] + cy[9 + i * 2]) * 0.5f; hy[12 + i] = 96f; }
        cy[14] = (cy[12] + cy[13]) * 0.5f;
        float SeatX(int i) => i < 8 ? colX[0] : i < 12 ? colX[1] : colX[2];

        // wires first so the seats draw over them
        var wires = new System.Collections.Generic.List<Image>();
        var match = new System.Collections.Generic.List<int>();
        Image Wire(float x, float y, float w, float h, int id)
        {
            var img = PSolid(art, "Wire", ParchmentKit.Line);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            img.raycastTarget = false;
            wires.Add(img);
            match.Add(id);
            return img;
        }
        const float T = 8f;
        for (int i = 0; i < 14; i++)
        {
            int next = i < 8 ? 8 + i / 2 : i < 12 ? 12 + (i - 8) / 2 : 14;
            float x0 = SeatX(i) + SW;
            float reach = next == 14 ? 50f : 30f;
            float spine = x0 + reach;
            Wire(x0, cy[i] - T * 0.5f, reach + T * 0.5f, T, i);                  // out of seat i
            float y0 = Mathf.Min(cy[i], cy[next]), y1 = Mathf.Max(cy[i], cy[next]);
            Wire(spine - T * 0.5f, y0 - T * 0.5f, T, y1 - y0 + T, i);            // down / up to the next seat's line
        }
        for (int j = 8; j < 15; j++)                                              // into seat j
        {
            float xin = j < 12 ? colX[1] : j < 14 ? colX[2] : colX[3];
            float spine = j == 14 ? colX[2] + SW + 50f : xin - 30f;
            Wire(spine - T * 0.5f, cy[j] - T * 0.5f, xin - spine + T * 0.5f, T, 15 + j);
        }
        v.wires = wires.ToArray();
        v.wireMatch = match.ToArray();

        // seats 0-13
        v.seats = new BracketSeatView[15];
        for (int i = 0; i < 14; i++)
        {
            var bg = PImage(art, "Seat" + i, "Card");
            CornerRadius(bg, 18f);
            var rt = bg.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(SeatX(i), -(cy[i] - hy[i] * 0.5f));
            rt.sizeDelta = new Vector2(SW, hy[i]);
            var s = bg.gameObject.AddComponent<BracketSeatView>();
            s.background = bg;
            s.group = bg.gameObject.AddComponent<CanvasGroup>();
            float face = hy[i] - 20f;
            s.face = PvFace(rt, "Face", ML, new Vector2(10f, 0f), face);
            s.title = PText(rt, "Name", "Name", 24, ParchmentKit.Ink, TextAlignmentOptions.BottomLeft, PFont.Black);
            Stretch(s.title.rectTransform, face + 22f, 2, 104, hy[i] * 0.5f - 6f);
            s.title.overflowMode = TextOverflowModes.Ellipsis;
            s.title.enableAutoSizing = true; s.title.fontSizeMin = 15; s.title.fontSizeMax = 24;
            s.sub = PText(rt, "Sub", "", 18, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black);
            Stretch(s.sub.rectTransform, face + 22f, hy[i] * 0.5f - 2f, 104, 0);
            s.sub.overflowMode = TextOverflowModes.Ellipsis;
            var chip = PChip(rt, "Tag", "WAIT", 20, MR, new Vector2(-12f, 0f), new Vector2(88f, 34f));
            s.tagChip = chip.chip;
            s.tag = chip.text;
            v.seats[i] = s;
        }

        // champion
        var champ = PImage(art, "Champion", "Card");
        CornerRadius(champ, 30f);
        champ.color = ParchmentKit.Hex("FFF4D6");
        var crt = champ.rectTransform;
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0f, 1f);
        crt.anchoredPosition = new Vector2(colX[3], -(cy[14] - 140f));
        crt.sizeDelta = new Vector2(420f, 280f);
        var rim = PImage(crt, "Rim", "Outline");
        Stretch(rim.rectTransform, 0, 0, 0, 0);
        CornerRadius(rim, 30f);
        rim.color = ParchmentKit.Hex("D9A21B");
        var trophy = PIcon(crt, "Trophy", GameIcon("Tile_Rankings"), TC, new Vector2(0f, -24f), 110f, Color.white);
        v.championTrophy = trophy.gameObject;
        v.championFace = PvFace(crt, "Face", TC, new Vector2(0f, -20f), 120f);
        v.championName = PvLabel(crt, "Name", "Not decided yet", 40, ParchmentKit.Ink, PFont.Title, TC, new Vector2(0f, -150f), new Vector2(400f, 58f), TextAlignmentOptions.Center);
        v.championNote = PvLabel(crt, "Note", "", 24, ParchmentKit.InkSoft, PFont.Black, TC, new Vector2(0f, -212f), new Vector2(400f, 36f), TextAlignmentOptions.Center);

        // buttons
        var actions = NewUI("Actions", panel.transform);
        var act = (RectTransform)actions.transform;
        act.anchorMin = new Vector2(1f, 0f);
        act.anchorMax = new Vector2(1f, 0f);
        act.pivot = new Vector2(1f, 0f);
        act.anchoredPosition = new Vector2(-48f, 40f);
        act.sizeDelta = new Vector2(680f, 96f);
        v.actions = actions;
        (v.giveUp, _) = PButton(act, "GiveUp", "Button_Red", "Give up", 32, ML, Vector2.zero, new Vector2(230f, 88f));
        (v.fight, v.fightLabel) = PButton(act, "Fight", "Button_Gold", "Fight", 38, MR, Vector2.zero, new Vector2(420f, 96f));
        PvWrap(panel.transform, "Hint", "Other matches are played out while you fight.", 24, ParchmentKit.InkSoft, BL, new Vector2(48f, 64f), new Vector2(1200f, 40f));

        v.callout = PCallout(root.transform);
        return root;
    }
}
