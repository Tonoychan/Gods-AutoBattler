using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Samudra Manthan screen (phase 5 design board): sign-up, call, result and the battlefield. Prefab: Screens/SamudraManthan.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Samudra Manthan", priority = 46)]
    public static void RebuildSamudraManthan()
    {
        var reg = Screens();
        BuildSamudraManthan(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildSamudraManthan(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.samudraManthan = SavePrefab<SamudraManthanView>(MakeSamudraManthan(reg), ScreenDir, "SamudraManthan", overwrite);
    }

    static readonly Color ManSea = ParchmentKit.Hex("1D5F7A"), ManDeep = ParchmentKit.Hex("123F54"), ManFoam = ParchmentKit.Hex("CFE8F0"), ManBlue = ParchmentKit.Hex("2F6FB8"), ManRed = ParchmentKit.Hex("B5382D"),
        ManGold = ParchmentKit.Hex("FFD877"), ManSand = ParchmentKit.Hex("E6D3B4"), ManDark = new Color(0.11f, 0.08f, 0.055f, 0.9f), ManGreen = ParchmentKit.Hex("1F6135");

    static Image ManBox(Transform parent, string name, Color color, float radius, bool raycast = false)
    {
        var b = PImage(parent, name, "Card", raycast);
        CornerRadius(b, radius);
        b.color = color;
        return b;
    }

    static TextMeshProUGUI ManText(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, PFont font, float l, float top, float r, float h, float min = 0f)
    {
        var t = PText(parent, name, text, size, color, align, font);
        TopStrip(t.rectTransform, l, top, r, h);
        return Fit(t, min > 0f ? min : size * 0.65f);
    }

    /// <summary>A round or flat island: the Circle, stretched.</summary>
    static Image ManIsland(Transform parent, string name, Vector2 size, Color color, float y = 0f)
    {
        var i = PImage(parent, name, "Circle", MC, new Vector2(0f, y), size);
        i.type = Image.Type.Simple;
        i.preserveAspect = false;   // an oval
        i.color = color;
        return i;
    }

    static GameObject MakeSamudraManthan(UiScreens reg)
    {
        const float head = 116f, side = 20f;
        var root = PRoot("SamudraManthan");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<SamudraManthanView>();
        v.tilePrefab = reg.rewardTile;
        v.gold = ParchmentKit.S("Button_Gold");
        v.teal = ParchmentKit.S("Button_Teal");
        v.grey = ParchmentKit.S("Button_Grey");
        v.cardColor = ParchmentKit.Card;
        v.goldColor = ManGold;
        v.us = ManBlue;
        v.them = ManRed;
        v.nobody = ParchmentKit.Hex("6B5240");
        v.mineRing = ParchmentKit.Hex("8FC3FF");

        v.frame = NewUI("Frame", root.transform);
        Stretch((RectTransform)v.frame.transform, 0, 0, 0, 0);
        var f = v.frame.transform;
        var header = PHeader(f, "Samudra Manthan");
        v.back = header.back;
        v.title = header.title;
        (v.tokens, v.tokensText) = TokenPill(f);
        var chip = PImage(f, "Chip", "Pill_Dark", TL, new Vector2(660f, -30f), new Vector2(480f, 58f));
        v.chip = Fit(PText(chip.transform, "Text", "Sign-up closes in 1d 06h", 26, Color.white, TextAlignmentOptions.Center, PFont.Black), 18f);
        Stretch(v.chip.rectTransform, 14, 0, 14, 3);
        var panel = PImage(f, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);
        GameObject Page(string name, Transform parent) { var p = NewUI(name, parent); Stretch((RectTransform)p.transform, 0, 0, 0, 0); return p; }
        MakeManSign(v, (v.signPage = Page("SignUp", panel.transform)).transform);
        MakeManCall(v, reg, (v.callPage = Page("Call", panel.transform)).transform);
        MakeManEnd(v, (v.endPage = Page("Result", panel.transform)).transform);
        v.callPage.SetActive(false);
        v.endPage.SetActive(false);
        MakeManField(v, reg, (v.fieldPage = Page("Battlefield", root.transform)).transform);
        v.fieldPage.SetActive(false);
        v.callout = PCallout(root.transform);
        return root;
    }

    // ---------------------------------------------------------------- sign-up

    static void MakeManSign(SamudraManthanView v, Transform page)
    {
        const float P = 24f, leftW = 850f, rightW = 480f, gap = 20f;
        var ink = ParchmentKit.Ink;
        var soft = ParchmentKit.InkSoft;
        var left = SideColumn(page, "Battles", ManSea, 0f, 0f, P, P + leftW).transform;
        v.signTitle = ManText(left, "Title", "Two battles this weekend", 40, Color.white, TextAlignmentOptions.Left, PFont.Title, 26, 12, 26, 50);
        v.signSub = ManText(left, "Sub", "One hour each. Vote for the time you prefer; your leader sets it.", 25, ManFoam, TextAlignmentOptions.Left, PFont.Black, 26, 60, 26, 36);
        v.battles = new SamudraManthanView.Battle[2];
        for (int i = 0; i < 2; i++)
        {
            var box = ManBox(left, "Battle" + (i + 1), ManDeep, 24f, true);
            TopStrip(box.rectTransform, 24, 104 + i * 350, 24, 338);
            var b = v.battles[i] = new SamudraManthanView.Battle { root = box.gameObject, select = PTap(box.gameObject, box, null, 1f), slots = new SamudraManthanView.Slot[3] };
            b.day = ManText(box.transform, "Day", "Saturday, 26 Dec", 36, Color.white, TextAlignmentOptions.Left, PFont.Title, 24, 12, 330, 48);
            b.note = ManText(box.transform, "Note", "The time is set", 25, ManGold, TextAlignmentOptions.Right, PFont.Black, 440, 16, 24, 40);
            for (int k = 0; k < 3; k++)
            {
                var ring = ManBox(box.transform, "Time" + (k + 1), Color.clear, 20f, true);
                var rt = ring.rectTransform;
                rt.anchorMin = new Vector2(k / 3f, 1f);
                rt.anchorMax = new Vector2((k + 1) / 3f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.offsetMin = new Vector2(k == 0 ? 20f : 6f, -252f);
                rt.offsetMax = new Vector2(k == 2 ? -20f : -6f, -68f);
                var back = ManBox(ring.transform, "Back", ParchmentKit.Card, 16f);
                Stretch(back.rectTransform, 5, 5, 5, 5);
                var s = b.slots[k] = new SamudraManthanView.Slot { ring = ring, back = back, button = PTap(ring.gameObject, back, null, 1.01f) };
                s.time = ManText(back.transform, "Clock", "18:30", 36, ink, TextAlignmentOptions.Center, PFont.Black, 8, 2, 8, 46);
                s.bar = PBar(back.transform, "Votes", "Bar_Fill_Blue", 0f);
                s.bar.GetComponent<Image>().sprite = ParchmentKit.S("Bar_Track_Light");
                TopStrip((RectTransform)s.bar.transform, 20, 52, 20, 16);
                s.votes = ManText(back.transform, "Count", "11 votes", 23, soft, TextAlignmentOptions.Center, PFont.Black, 8, 72, 8, 32);
                s.tagBack = PImage(back.transform, "Tag", "Card", BC, new Vector2(0f, 14f), new Vector2(210f, 44f));
                CornerRadius(s.tagBack, 22f);
                s.tag = Fit(PText(s.tagBack.transform, "Text", "Set by Meera", 21, Color.white, TextAlignmentOptions.Center, PFont.Black), 14f);
                Stretch(s.tag.rectTransform, 10, 0, 10, 2);
                (s.set, _) = PButton(back.transform, "Set", "Button_Gold", "Set this time", 23, BC, new Vector2(0f, 8f), new Vector2(214f, 58f));
            }
            b.joined = Fit(PText(box.transform, "Joined", "18 of 30 have joined, 3 are needed", 26, Color.white, TextAlignmentOptions.Left, PFont.Black), 18f);
            BottomStrip(b.joined.rectTransform, 24, 14, 290, 58);
            (b.action, b.actionLabel) = PButton(box.transform, "Action", "Button_Gold", "Join", 32, BR, new Vector2(-20f, 8f), new Vector2(250f, 72f));
            b.actionBack = (Image)b.action.targetGraphic;
        }
        var strip = ManBox(left, "Closes", ManGold, 20f);
        BottomStrip(strip.rectTransform, 24, 18, 24, 62);
        v.closes = Fit(PText(strip.transform, "Text", "Sign-up closes in 1d 06h", 27, ink, TextAlignmentOptions.Left, PFont.Black), 18f);
        Stretch(v.closes.rectTransform, 22, 0, 400, 3);
        v.closesHint = Fit(PText(strip.transform, "Hint", "No time set by then: most votes win", 23, ParchmentKit.Hex("6B4300"), TextAlignmentOptions.Right, PFont.Black), 16f);
        Stretch(v.closesHint.rectTransform, 390, 0, 22, 3);

        var mid = NewUI("Team", page);
        var mrt = (RectTransform)mid.transform;
        mrt.anchorMin = Vector2.zero;
        mrt.anchorMax = Vector2.one;
        mrt.offsetMin = new Vector2(P + leftW + gap, P);
        mrt.offsetMax = new Vector2(-(P + rightW + gap), -P);
        v.teamTitle = ManText(mid.transform, "Title", "Saturday team", 38, ink, TextAlignmentOptions.Left, PFont.Title, 4, 4, 190, 50);
        v.teamPower = ManText(mid.transform, "Power", "Power 164,300", 24, soft, TextAlignmentOptions.Right, PFont.Black, 200, 12, 4, 38);
        var list = VerticalScroll(mid.transform, "Members", 0, 62, 0, 76, out _);
        var vl = list.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 10f;
        vl.childControlHeight = false;
        vl.childControlWidth = true;
        vl.childForceExpandHeight = false;
        var row = ManBox(list, "Member", ParchmentKit.Card, 20f);
        row.rectTransform.sizeDelta = new Vector2(0f, 86f);
        v.memberRow = row.gameObject.AddComponent<ManthanMemberView>();
        v.memberRow.face = BrawlFace(row.transform, "Face", ML, new Vector2(14f, 0f), 66f);
        v.memberRow.who = Fit(PText(row.transform, "Name", "Meera, leader", 28, ink, TextAlignmentOptions.Left, PFont.Black), 18f);
        Stretch(v.memberRow.who.rectTransform, 96, 0, 190, 3);
        v.memberRow.power = PText(row.transform, "Power", "Power 9,040", 24, soft, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-18f, 0f), new Vector2(180f, 50f));
        v.teamNote = PText(mid.transform, "Note", "The 30 strongest play. Up to 5 more wait as substitutes.", 23, soft, TextAlignmentOptions.Left, PFont.Black);
        v.teamNote.textWrappingMode = TextWrappingModes.Normal;
        BottomStrip(Fit((TextMeshProUGUI)v.teamNote, 17f).rectTransform, 4, 0, 4, 68);

        var right = SideColumn(page, "Rewards", ManSand, 1f, 1f, -(P + rightW), -P).transform;
        ManText(right, "Title", "Rewards for each battle", 38, ink, TextAlignmentOptions.Left, PFont.Title, 24, 12, 24, 50);
        RectTransform Prize(int i, string name, string hint)
        {
            var box = ManBox(right, "Reward" + (i + 1), ParchmentKit.Card, 22f);
            TopStrip(box.rectTransform, 20, 70 + i * 174, 20, 164);
            ManText(box.transform, "Name", name, 28, ink, TextAlignmentOptions.Left, PFont.Black, 20, 8, 160, 40);
            ManText(box.transform, "Hint", hint, 21, soft, TextAlignmentOptions.Right, PFont.Black, 270, 12, 20, 34);
            var tiles = TileRow(box.transform, "Tiles");
            TopStrip(tiles, 20, 52, 16, 100);
            return tiles;
        }
        v.winTiles = Prize(0, "You win", "");
        v.loseTiles = Prize(1, "You lose", "");
        v.bestTiles = Prize(2, "Best three of each side", "on top");
        v.tookTiles = Prize(3, "Under 100 points", "for coming");
        (v.how, _) = PButton(right, "How", "Button_Teal", "How it works", 34, BL, Vector2.zero, new Vector2(300f, 92f));
        BottomStrip((RectTransform)v.how.transform, 20, 18, 20, 92);
    }

    // ---------------------------------------------------------------- the call

    static void MakeManCall(SamudraManthanView v, UiScreens reg, Transform page)
    {
        const float P = 24f, midW = 600f;
        SamudraManthanView.Side Side(string name, bool mine)
        {
            var box = ManBox(page, name, mine ? ManBlue : ManRed, 30f);
            var rt = box.rectTransform;
            rt.anchorMin = new Vector2(mine ? 0f : 0.5f, 0f);
            rt.anchorMax = new Vector2(mine ? 0.5f : 1f, 1f);
            rt.offsetMin = new Vector2(mine ? P : midW / 2f, P);
            rt.offsetMax = new Vector2(mine ? -midW / 2f : -P, -P);
            var pale = ParchmentKit.Hex(mine ? "D6E6F7" : "F7DAD5");
            var s = new SamudraManthanView.Side { faces = new AvatarIconView[5] };
            var e = NestItem(reg.emblem, box.transform, "Emblem");
            Pin((RectTransform)e.transform, MC, new Vector2(0f, 250f), new Vector2(150f, 168f));
            s.emblem = e.GetComponent<EmblemView>();
            s.name = Fit(PText(box.transform, "Name", "Lotus Guard", 54, Color.white, TextAlignmentOptions.Center, PFont.Title, MC, new Vector2(0f, 112f), new Vector2(560f, 70f)), 30f);
            s.tag = PText(box.transform, "Tag", "Your alliance [LG]", 27, pale, TextAlignmentOptions.Center, PFont.Black, MC, new Vector2(0f, 54f), new Vector2(560f, 40f));
            TMP_Text Pill(string n, float x, string text)
            {
                var pill = ManBox(box.transform, n, new Color(0f, 0f, 0f, 0.28f), 24f);
                Pin(pill.rectTransform, MC, new Vector2(x, -8f), new Vector2(240f, 50f));
                var t = PText(pill.transform, "Text", text, 25, Color.white, TextAlignmentOptions.Center, PFont.Black);
                Stretch(t.rectTransform, 8, 0, 8, 3);
                return t;
            }
            s.power = Pill("Power", -128f, "Power 164,300");
            s.players = Pill("Players", 128f, "18 players");
            for (int i = 0; i < 5; i++) s.faces[i] = BrawlFace(box.transform, "Face" + (i + 1), MC, new Vector2((i - 2) * 112f, -118f), 102f);
            s.best = PText(box.transform, "Best", "Best squads: Meera, Rohan, you", 26, pale, TextAlignmentOptions.Center, PFont.Black, MC, new Vector2(0f, -208f), new Vector2(560f, 44f));
            Fit((TextMeshProUGUI)s.best, 18f);
            return s;
        }
        v.mine = Side("Mine", true);
        v.foe = Side("Foe", false);
        v.callLabel = PText(page, "Label", "The battle starts in", 32, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, MC, new Vector2(0f, 236f), new Vector2(540f, 50f));
        v.callClock = Fit(PText(page, "Clock", "04:12", 132, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title, MC, new Vector2(0f, 124f), new Vector2(550f, 160f)), 60f);
        (v.enter, _) = PButton(page, "Enter", "Button_Gold", "Enter the battlefield", 46, MC, new Vector2(0f, -36f), new Vector2(556f, 126f));
        v.here = Fit(PText(page, "Here", "13 of your 18 are here", 28, ManGreen, TextAlignmentOptions.Center, PFont.Black, MC, new Vector2(0f, -132f), new Vector2(550f, 44f)), 18f);
        var hint = ManBox(page, "Hint", ManSand, 22f);
        Pin(hint.rectTransform, MC, new Vector2(0f, -224f), new Vector2(470f, 104f));
        var ht = PText(hint.transform, "Text", "Who is missing after 10 minutes\nis replaced by a substitute.", 25, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
        Stretch(ht.rectTransform, 12, 4, 12, 6);
    }

    // ---------------------------------------------------------------- the result

    static void MakeManEnd(SamudraManthanView v, Transform page)
    {
        const float P = 24f, rightW = 640f, gap = 20f;
        var ink = ParchmentKit.Ink;
        var area = NewUI("Left", page);
        var art = (RectTransform)area.transform;
        art.anchorMin = Vector2.zero;
        art.anchorMax = Vector2.one;
        art.offsetMin = new Vector2(P, P);
        art.offsetMax = new Vector2(-(P + rightW + gap), -P);
        var banner = ManBox(area.transform, "Banner", ManSea, 28f);
        TopStrip(banner.rectTransform, 0, 0, 0, 180);
        PIcon(banner.transform, "Pot", GameIcon("Research_Kubera"), ML, new Vector2(28f, 0f), 144f, Color.white);
        v.endHead = ManText(banner.transform, "Head", "Your alliance won!", 68, ManGold, TextAlignmentOptions.Left, PFont.Title, 200, 24, 24, 84);
        v.endScore = ManText(banner.transform, "Score", "12,460 to 10,980 points", 31, Color.white, TextAlignmentOptions.Left, PFont.Black, 200, 110, 24, 44);
        SamudraManthanView.Row[] Team(string name, bool mine, out TMP_Text who, out TMP_Text score)
        {
            var box = ManBox(area.transform, name, mine ? ManBlue : ManRed, 28f);
            var rt = box.rectTransform;
            rt.anchorMin = new Vector2(mine ? 0f : 0.5f, 0f);
            rt.anchorMax = new Vector2(mine ? 0.5f : 1f, 1f);
            rt.offsetMin = new Vector2(mine ? 0f : 9f, 0f);
            rt.offsetMax = new Vector2(mine ? -9f : 0f, -198f);
            who = ManText(box.transform, "Name", "Lotus Guard", 36, Color.white, TextAlignmentOptions.Left, PFont.Title, 24, 16, 200, 54);
            score = ManText(box.transform, "Score", "12,460", 46, Color.white, TextAlignmentOptions.Right, PFont.Title, 280, 12, 24, 60);
            var rows = new SamudraManthanView.Row[6];
            for (int i = 0; i < rows.Length; i++)
            {
                var b = ManBox(box.transform, "Player" + (i + 1), ParchmentKit.Card, 20f);
                TopStrip(b.rectTransform, 20, 84 + i * 98, 20, 88);
                var r = rows[i] = new SamudraManthanView.Row { root = b.gameObject, back = b };
                r.rank = PText(b.transform, "Rank", (i + 1).ToString(), 29, ink, TextAlignmentOptions.Center, PFont.Black, ML, new Vector2(8f, 0f), new Vector2(52f, 50f));
                r.face = BrawlFace(b.transform, "Face", ML, new Vector2(64f, 0f), 68f);
                r.name = Fit(PText(b.transform, "Name", "Meera", 28, ink, TextAlignmentOptions.Left, PFont.Black), 18f);
                Stretch(r.name.rectTransform, 146, 0, 130, 3);
                r.value = PText(b.transform, "Points", "1,340", 28, ink, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-20f, 0f), new Vector2(120f, 50f));
            }
            return rows;
        }
        v.mineRows = Team("Mine", true, out v.mineName, out v.mineScore);
        v.foeRows = Team("Foe", false, out v.foeName, out v.foeScore);

        var right = SideColumn(page, "Reward", ManSand, 1f, 1f, -(P + rightW), -P).transform;
        ManText(right, "Title", "What you did", 38, ink, TextAlignmentOptions.Left, PFont.Title, 26, 12, 26, 50);
        v.did = new TMP_Text[4];
        string[] what = { "buildings", "squads beaten", "depots", "Amrit pots" };
        for (int i = 0; i < 4; i++)
        {
            var b = ManBox(right, "Did" + (i + 1), ParchmentKit.Card, 20f);
            var rt = b.rectTransform;
            rt.anchorMin = new Vector2(i / 4f, 1f);
            rt.anchorMax = new Vector2((i + 1) / 4f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(i == 0 ? 22f : 6f, -186f);
            rt.offsetMax = new Vector2(i == 3 ? -22f : -6f, -72f);
            v.did[i] = ManText(b.transform, "Count", "3", 42, ink, TextAlignmentOptions.Center, PFont.Title, 6, 8, 6, 52);
            ManText(b.transform, "What", what[i], 21, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, 6, 64, 6, 36, 14f);
        }
        ManText(right, "RewardTitle", "Your reward", 38, ink, TextAlignmentOptions.Left, PFont.Title, 26, 200, 26, 50);
        var box2 = ManBox(right, "Tiles", ParchmentKit.Card, 24f);
        TopStrip(box2.rectTransform, 22, 256, 22, 186);
        v.endTiles = LabItems(box2.transform, TextAnchor.MiddleCenter);
        Stretch(v.endTiles, 12, 18, 12, 8);
        var best = ManBox(right, "Best", ManGold, 22f);
        TopStrip(best.rectTransform, 22, 458, 22, 78);
        v.bestBox = best.gameObject;
        v.bestText = Fit(PText(best.transform, "Text", "Second best player of your side: 60 gems on top", 26, ink, TextAlignmentOptions.Left, PFont.Black), 17f);
        Stretch(v.bestText.rectTransform, 22, 4, 22, 6);
        v.xp = ManText(right, "Xp", "Your alliance got 500 alliance XP.", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, 26, 550, 26, 40);
        (v.take, v.takeLabel) = PButton(right, "Take", "Button_Gold", "Take the reward", 46, BL, Vector2.zero, new Vector2(300f, 118f));
        BottomStrip((RectTransform)v.take.transform, 22, 70, 22, 118);
        v.next = Fit(PText(right, "Next", "Next battle: Sunday, 22:30", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black), 17f);
        BottomStrip(v.next.rectTransform, 22, 18, 22, 42);
    }

    // ---------------------------------------------------------------- the battlefield

    static void MakeManField(SamudraManthanView v, UiScreens reg, Transform page)
    {
        const float P = 24f;
        var ink = ParchmentKit.Ink;
        var sea = PSolid(page, "Sea", ManSea);
        Stretch(sea.rectTransform, 0, 0, 0, 0);
        sea.raycastTarget = true;   // drags the map
        v.scroll = sea.gameObject.AddComponent<ScrollRect>();
        v.scroll.movementType = ScrollRect.MovementType.Clamped;
        v.map = (RectTransform)NewUI("Map", sea.transform).transform;
        v.map.anchorMin = v.map.anchorMax = v.map.pivot = new Vector2(0f, 1f);
        v.map.sizeDelta = new Vector2(2400f, 1080f);
        v.scroll.content = v.map;
        v.scroll.viewport = sea.rectTransform;
        RectTransform Layer(string name) { var l = (RectTransform)NewUI(name, v.map).transform; Stretch(l, 0, 0, 0, 0); return l; }
        v.ways = Layer("Ways");
        v.places = Layer("Places");
        v.squadsLayer = Layer("Squads");

        void Corner(RectTransform rt, Vector2 pivot) { rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = pivot; }
        v.road = PSolid(v.ways, "Road", new Color(1f, 1f, 1f, 0.16f));
        Corner(v.road.rectTransform, new Vector2(0f, 0.5f));
        v.road.rectTransform.sizeDelta = new Vector2(300f, 15f);
        v.road.raycastTarget = false;

        ManthanSiteView Site(string name, Vector2 land, Color color, string icon, float art, float raise)
        {
            var hit = PSolid(v.places, name, new Color(0f, 0f, 0f, 0.001f));
            Corner(hit.rectTransform, new Vector2(0.5f, 0.5f));
            hit.rectTransform.sizeDelta = new Vector2(Mathf.Max(land.x, 150f), Mathf.Max(land.y, 130f) + 50f);
            hit.raycastTarget = true;
            var s = hit.gameObject.AddComponent<ManthanSiteView>();
            ManIsland(hit.transform, "Shore", land + new Vector2(30f, 24f), ParchmentKit.Hex("2C7C99"), -12f);
            s.land = ManIsland(hit.transform, "Land", land, color);
            s.ring = ManIsland(hit.transform, "Picked", land + new Vector2(-16f, -12f), new Color(1f, 0.85f, 0.45f, 0.75f)).gameObject;
            s.ring.SetActive(false);
            if (icon != null) { s.art = PIcon(hit.transform, "Art", GameIcon(icon), MC, new Vector2(0f, raise), art, Color.white); s.art.raycastTarget = false; }
            s.button = PTap(hit.gameObject, (Graphic)s.art ?? s.land, null, 1.03f);
            if (icon == null)
            {
                s.label = PText(hit.transform, "Label", "Our base", 34, ink, TextAlignmentOptions.Center, PFont.Title, MC, Vector2.zero, new Vector2(240f, 50f));
                return s;
            }
            if (name != "Depot")
            {
                s.labelBack = PImage(hit.transform, "LabelBack", "Card", MC, new Vector2(0f, -land.y / 2f - 6f), new Vector2(230f, 42f));
                CornerRadius(s.labelBack, 20f);
                s.label = Fit(PText(s.labelBack.transform, "Label", "Airavata Gate", 23, Color.white, TextAlignmentOptions.Center, PFont.Black), 15f);
                Stretch(s.label.rectTransform, 10, 0, 10, 2);
            }
            s.sub = PText(hit.transform, "Sub", "Meera +2", 23, Color.white, TextAlignmentOptions.Center, PFont.Black, MC, new Vector2(0f, -land.y / 2f - (name == "Depot" ? 16f : 44f)), new Vector2(280f, 34f));
            return s;
        }
        v.baseSite = Site("Base", new Vector2(288f, 150f), ParchmentKit.Hex("A9C6E6"), null, 0f, 0f);
        v.building = Site("Building", new Vector2(198f, 96f), ParchmentKit.Hex("8FB56A"), "Research_TabDevelopment", 130f, 38f);
        v.temple = Site("Temple", new Vector2(276f, 138f), ParchmentKit.Hex("EBD9A8"), "Tile_Temples", 190f, 58f);
        v.depot = Site("Depot", new Vector2(114f, 60f), ParchmentKit.Hex("E3CB97"), "CoinPouch", 76f, 24f);
        var pot = PIcon(v.squadsLayer, "Pot", GameIcon("Research_Kubera"), TL, Vector2.zero, 84f, Color.white);
        Corner(pot.rectTransform, new Vector2(0.5f, 0.5f));
        pot.raycastTarget = true;
        v.pot = PTap(pot.gameObject, pot, null, 1.08f);

        var sq = PImage(v.squadsLayer, "Squad", "Circle", true);
        sq.type = Image.Type.Simple;
        sq.color = ManBlue;
        Corner(sq.rectTransform, new Vector2(0.5f, 0.5f));
        sq.rectTransform.sizeDelta = new Vector2(82f, 82f);
        v.squad = sq.gameObject.AddComponent<ManthanSquadView>();
        v.squad.ring = sq;
        v.squad.button = PTap(sq.gameObject, sq, null, 1.06f);
        v.squad.face = BrawlFace(sq.transform, "Face", MC, Vector2.zero, 62f);
        v.squad.who = PText(sq.transform, "Name", "Kabir", 22, Color.white, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, -32f), new Vector2(200f, 32f));
        v.squad.pot = PIcon(sq.transform, "Pot", GameIcon("Research_Kubera"), TR, new Vector2(16f, 16f), 46f, Color.white).gameObject;
        v.squad.way = PImage(v.ways, "Way", "Circle");
        v.squad.way.type = Image.Type.Tiled;
        v.squad.way.pixelsPerUnitMultiplier = v.squad.way.sprite.rect.width / 10f * (100f / v.squad.way.sprite.pixelsPerUnit);   // dots of 10
        Corner(v.squad.way.rectTransform, new Vector2(0f, 0.5f));
        v.squad.way.rectTransform.sizeDelta = new Vector2(200f, 10f);

        // ---- the top
        v.fieldBack = PHeader(page, "").back;
        var pts = ManBox(page, "Points", ManDark, 26f);
        Pin(pts.rectTransform, TL, new Vector2(150f, -20f), new Vector2(190f, 100f));
        ManText(pts.transform, "Label", "My points", 23, ManFoam, TextAlignmentOptions.Center, PFont.Black, 10, 8, 10, 34);
        v.points = ManText(pts.transform, "Count", "320", 42, ManGold, TextAlignmentOptions.Center, PFont.Title, 10, 40, 10, 52);
        var top = ManBox(page, "Scores", ManDark, 32f);
        Pin(top.rectTransform, TC, new Vector2(-10f, -16f), new Vector2(980f, 118f));
        (EmblemView, TMP_Text, TMP_Text) FieldSide(string n, bool mine)
        {
            var e = NestItem(reg.emblem, top.transform, n + "Emblem");
            Pin((RectTransform)e.transform, mine ? ML : MR, new Vector2(mine ? 22f : -22f, 0f), new Vector2(80f, 90f));
            var align = mine ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
            var who = ManText(top.transform, n + "Name", mine ? "Lotus Guard" : "River Kings", 25, ParchmentKit.Hex(mine ? "D6E6F7" : "F7DAD5"), align, PFont.Black, mine ? 116 : 620, 10, mine ? 620 : 116, 36);
            var sc = ManText(top.transform, n + "Score", "4,820", 50, Color.white, align, PFont.Title, mine ? 116 : 620, 44, mine ? 620 : 116, 62);
            return (e.GetComponent<EmblemView>(), who, sc);
        }
        (v.fieldMine, v.fieldMineName, v.fieldMineScore) = FieldSide("Mine", true);
        (v.fieldFoe, v.fieldFoeName, v.fieldFoeScore) = FieldSide("Foe", false);
        v.clock = ManText(top.transform, "Clock", "27:41", 54, ManGold, TextAlignmentOptions.Center, PFont.Title, 370, 8, 370, 64);
        v.phase = ManText(top.transform, "Phase", "Main fight", 23, Color.white, TextAlignmentOptions.Center, PFont.Black, 370, 72, 370, 34);
        var feed = ManBox(page, "News", ManDark, 26f);
        Pin(feed.rectTransform, TR, new Vector2(-20f, -16f), new Vector2(440f, 128f));
        v.news = new SamudraManthanView.News[3];
        for (int i = 0; i < 3; i++)
        {
            var line = NewUI("Line" + (i + 1), feed.transform);
            TopStrip((RectTransform)line.transform, 16, 8 + i * 37, 14, 36);
            var dot = PImage(line.transform, "Dot", "Circle", ML, Vector2.zero, new Vector2(15f, 15f));
            dot.type = Image.Type.Simple;
            var t = Fit(PText(line.transform, "Text", "Isha beat Tara: +20", 23, Color.white, TextAlignmentOptions.Left, PFont.Black), 14f);
            Stretch(t.rectTransform, 26, 0, 0, 2);
            v.news[i] = new SamudraManthanView.News { root = line, dot = dot, text = t };
        }

        // ---- the squads and the small map
        var bar = ManBox(page, "Squads", ManDark, 32f, true);
        BottomStrip(bar.rectTransform, 24, 18, 330, 142);
        v.bar = bar.gameObject;
        var hl = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.padding = new RectOffset(14, 14, 14, 14);
        hl.spacing = 12f;
        hl.childControlWidth = hl.childControlHeight = hl.childForceExpandWidth = hl.childForceExpandHeight = true;
        v.squads = new SamudraManthanView.Squad[4];
        for (int i = 0; i < 4; i++)
        {
            var b = ManBox(bar.transform, "Squad" + (i + 1), ParchmentKit.Card, 22f);
            b.gameObject.AddComponent<LayoutElement>().minWidth = 100f;
            var s = v.squads[i] = new SamudraManthanView.Squad { root = b.gameObject };
            var tap = PSolid(b.transform, "Edit", new Color(0f, 0f, 0f, 0.001f));
            Pin(tap.rectTransform, ML, new Vector2(10f, 0f), new Vector2(82f, 82f));
            tap.raycastTarget = true;
            s.edit = PTap(tap.gameObject, tap, null, 1.05f);
            s.face = BrawlFace(tap.transform, "Face", MC, Vector2.zero, 82f);
            s.title = Fit(PText(b.transform, "Title", "Squad " + (i + 1), 27, ink, TextAlignmentOptions.Left, PFont.Black), 16f);
            TopStrip(s.title.rectTransform, 102, 12, 136, 38);
            s.status = Fit(PText(b.transform, "Status", "On the way, 0:18", 22, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black), 14f);
            s.status.textWrappingMode = TextWrappingModes.Normal;
            TopStrip(s.status.rectTransform, 102, 48, 136, 58);
            (s.action, s.label) = PButton(b.transform, "Action", "Button_Gold", "Send", 25, MR, new Vector2(-10f, 0f), new Vector2(122f, 68f));
            s.actionBack = (Image)s.action.targetGraphic;
        }
        var small = ManBox(page, "SmallMap", ManDeep, 24f);
        Pin(small.rectTransform, BR, new Vector2(-20f, 18f), new Vector2(294f, 142f));
        v.small = small.gameObject;
        v.smallMap = (RectTransform)NewUI("Places", small.transform).transform;
        Stretch(v.smallMap, 12, 8, 12, 8);
        v.smallDot = PImage(v.smallMap, "Dot", "Circle");
        v.smallDot.type = Image.Type.Simple;
        v.smallView = PImage(v.smallMap, "View", "Outline").rectTransform;

        // ---- a place's card
        var card = PImage(page, "Card", "Card_Outlined", true);
        CornerRadius(card, 30f);
        card.color = ParchmentKit.Parchment;
        card.rectTransform.anchorMin = new Vector2(1f, 0f);
        card.rectTransform.anchorMax = Vector2.one;
        card.rectTransform.offsetMin = new Vector2(-(930f + P), 18f);
        card.rectTransform.offsetMax = new Vector2(-P, -154f);
        v.card = card.gameObject;
        v.cardArt = PIcon(card.transform, "Art", GameIcon("Research_TabDevelopment"), TL, new Vector2(24f, -12f), 112f, Color.white);
        v.cardTitle = ManText(card.transform, "Title", "Moon Terrace", 45, ink, TextAlignmentOptions.Left, PFont.Title, 152, 14, 120, 56);
        v.cardOwnerBack = PImage(card.transform, "Owner", "Card", TL, new Vector2(152f, -74f), new Vector2(380f, 44f));
        CornerRadius(v.cardOwnerBack, 22f);
        v.cardOwner = Fit(PText(v.cardOwnerBack.transform, "Text", "Held by River Kings", 24, Color.white, TextAlignmentOptions.Center, PFont.Black), 16f);
        Stretch(v.cardOwner.rectTransform, 14, 0, 14, 2);
        (v.cardClose, _) = PButton(card.transform, "Close", "Button_Red", "X", 38, TR, new Vector2(-20f, -20f), new Vector2(80f, 80f));
        TMP_Text Box(string n, float a, float l, float r, string label, out TMP_Text labelText)
        {
            var b = ManBox(card.transform, n, ManSand, 20f);
            b.rectTransform.anchorMin = new Vector2(a, 1f);
            b.rectTransform.anchorMax = new Vector2(a + 0.5f, 1f);
            b.rectTransform.offsetMin = new Vector2(l, -218f);
            b.rectTransform.offsetMax = new Vector2(r, -134f);
            labelText = ManText(b.transform, "Label", label, 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, 20, 6, 20, 30);
            return ManText(b.transform, "Value", "+100 points", 29, ink, TextAlignmentOptions.Left, PFont.Black, 20, 36, 20, 42);
        }
        v.boxAValue = Box("BoxA", 0f, 26f, -8f, "Take it", out v.boxA);
        v.boxBValue = Box("BoxB", 0.5f, 8f, -26f, "Hold it", out v.boxB);
        v.inside = ManText(card.transform, "Inside", "Inside: 2 squads", 34, ink, TextAlignmentOptions.Left, PFont.Title, 28, 226, 28, 46);
        v.insideRows = new SamudraManthanView.Row[5];
        for (int i = 0; i < 5; i++)
        {
            var b = ManBox(card.transform, "Squad" + (i + 1), ParchmentKit.Card, 18f);
            TopStrip(b.rectTransform, 26, 274 + i * 70, 26, 64);
            var r = v.insideRows[i] = new SamudraManthanView.Row { root = b.gameObject, back = b };
            r.face = BrawlFace(b.transform, "Face", ML, new Vector2(12f, 0f), 54f);
            r.name = Fit(PText(b.transform, "Name", "Isha", 26, ink, TextAlignmentOptions.Left, PFont.Black), 17f);
            Stretch(r.name.rectTransform, 80, 0, 520, 3);
            r.bar = PBar(b.transform, "Health", "Bar_Fill_Green", 0f);
            Pin((RectTransform)r.bar.transform, MR, new Vector2(-250f, 0f), new Vector2(240f, 22f));
            r.value = PText(b.transform, "Power", "Power 8,300", 25, ink, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-20f, 0f), new Vector2(210f, 46f));
        }
        var send = Fit(PText(card.transform, "SendTitle", "Send a squad", 34, ink, TextAlignmentOptions.Left, PFont.Title), 22f);
        BottomStrip(send.rectTransform, 28, 238, 28, 46);
        v.picks = new SamudraManthanView.Pick[4];
        for (int i = 0; i < 4; i++)
        {
            var b = ManBox(card.transform, "Pick" + (i + 1), ParchmentKit.Card, 20f, true);
            Pin(b.rectTransform, BL, new Vector2(26f + i * 222f, 136f), new Vector2(212f, 100f));
            var p = v.picks[i] = new SamudraManthanView.Pick { root = b.gameObject, back = b, button = PTap(b.gameObject, b, null, 1.02f), fade = b.gameObject.AddComponent<CanvasGroup>() };
            p.face = BrawlFace(b.transform, "Face", ML, new Vector2(10f, 0f), 70f);
            p.title = Fit(PText(b.transform, "Title", "Squad " + (i + 1), 24, ink, TextAlignmentOptions.Left, PFont.Black), 15f);
            TopStrip(p.title.rectTransform, 88, 14, 8, 34);
            p.status = Fit(PText(b.transform, "Status", "Power 6,900", 20, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black), 13f);
            p.status.textWrappingMode = TextWrappingModes.Normal;
            TopStrip(p.status.rectTransform, 88, 46, 8, 48);
        }
        (v.march, v.marchLabel) = PButton(card.transform, "March", "Button_Gold", "March: 0:34", 42, BL, new Vector2(26f, 22f), new Vector2(580f, 102f));
        v.marchBack = (Image)v.march.targetGraphic;
        (v.call, _) = PButton(card.transform, "Call", "Button_Teal", "Call allies", 34, BR, new Vector2(-26f, 22f), new Vector2(280f, 102f));
        v.card.SetActive(false);
    }
}
