using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Barbarian Siege screen and its banner on the World Map (phase 6 design board). Prefab: Screens/BarbarianSiege.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Barbarian Siege", priority = 46)]
    public static void RebuildBarbarianSiege()
    {
        var reg = Screens();
        BuildBarbarianSiege(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildBarbarianSiege(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.barbarianSiege = SavePrefab<BarbarianSiegeView>(MakeBarbarianSiege(reg.rewardTile), ScreenDir, "BarbarianSiege", overwrite);
    }

    static readonly Color SiegeRed = ParchmentKit.Hex("6B2F1E"), SiegeDark = ParchmentKit.Hex("4A1F14"), SiegePale = ParchmentKit.Hex("F3D3C4"), SiegeGold = ParchmentKit.Hex("FFD877");

    /// <summary>On the map: under the coordinates.</summary>
    static SiegeBannerView MakeSiegeBanner(Transform root)
    {
        var box = PImage(root, "Siege", "Card", TC, new Vector2(0f, -88f), new Vector2(980f, 136f));
        CornerRadius(box, 24f);
        box.color = SiegeRed;
        var v = box.gameObject.AddComponent<SiegeBannerView>();
        v.title = Fit(PText(box.transform, "Title", "Wave 23 of 60", 34, Color.white, TextAlignmentOptions.Left, PFont.Title), 22f);
        TopStrip(v.title.rectTransform, 26, 8, 560, 44);
        v.clock = Fit(PText(box.transform, "Clock", "Next wave 0:34", 29, SiegeGold, TextAlignmentOptions.Right, PFont.Black), 18f);
        TopStrip(v.clock.rectTransform, 400, 8, 240, 44);
        v.bar = PBar(box.transform, "Bar", "Bar_Fill_Gold", 4f);
        TopStrip((RectTransform)v.bar.transform, 24, 56, 240, 26);
        v.left = Fit(PText(box.transform, "Left", "18 of 24 still stand", 24, Color.white, TextAlignmentOptions.Left, PFont.Black), 16f);
        BottomStrip(v.left.rectTransform, 26, 10, 560, 36);
        v.right = Fit(PText(box.transform, "Right", "You held 23", 24, SiegeGold, TextAlignmentOptions.Right, PFont.Black), 16f);
        BottomStrip(v.right.rectTransform, 400, 10, 240, 36);
        foreach (var g in box.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;   // the map under it stays tappable, but for the buttons
        (v.who, _) = PButton(box.transform, "Who", "Button_Teal", "Who stands", 25, TR, new Vector2(-14f, -8f), new Vector2(206f, 58f));
        (v.defence, _) = PButton(box.transform, "Defence", "Button_Gold", "My defence", 25, BR, new Vector2(-14f, 8f), new Vector2(206f, 58f));
        box.gameObject.SetActive(false);
        return v;
    }

    static GameObject MakeBarbarianSiege(RewardTileView tile)
    {
        const float head = 116f, side = 20f, P = 24f;
        var root = PRoot("BarbarianSiege");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<BarbarianSiegeView>();
        v.tilePrefab = tile;
        var header = PHeader(root.transform, "Barbarian Siege");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(620f, 76f);
        (v.tokens, v.tokensText) = TokenPill(root.transform);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-378f, -30f), new Vector2(300f, 58f));
        v.timer = Fit(PText(timer.transform, "Text", "Ends in 09:41:20", 26, Color.white, TextAlignmentOptions.Center, PFont.Black), 18f);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);
        (v.switchPage, v.switchLabel) = PButton(root.transform, "Switch", "Button_Teal", "Chests", 28, TR, new Vector2(-694f, -24f), new Vector2(220f, 72f));
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);
        GameObject Page(string name) { var p = NewUI(name, panel.transform); Stretch((RectTransform)p.transform, 0, 0, 0, 0); return p; }
        v.mainPage = Page("Main");
        v.livePage = Page("Live");
        MakeSiegeMain(v, v.mainPage.transform, P);
        MakeSiegeLive(v, v.livePage.transform, P);
        v.livePage.SetActive(false);
        v.callout = PCallout(root.transform);
        return root;
    }

    static void MakeSiegeMain(BarbarianSiegeView v, Transform page, float P)
    {
        const float leftW = 640f, rightW = 520f, gap = 20f;
        // ---------------------------------------------------------------- when
        var left = SideColumn(page, "When", SiegeRed, 0f, 0f, P, P + leftW).transform;
        v.whenTitle = Fit(PText(left, "Title", "When do they come?", 42, Color.white, TextAlignmentOptions.Left, PFont.Title), 28f);
        TopStrip(v.whenTitle.rectTransform, 26, 14, 26, 54);
        v.whenSub = Fit(PText(left, "Sub", "The leader and officers choose the time.", 24, SiegePale, TextAlignmentOptions.Left, PFont.Black), 16f);
        TopStrip(v.whenSub.rectTransform, 26, 68, 26, 36);
        v.slotOff = ParchmentKit.Card;
        v.slotOn = ParchmentKit.Hex("FFC95C");
        v.times = NewUI("Times", left);
        TopStrip((RectTransform)v.times.transform, 20, 112, 20, 232);
        v.slots = new BarbarianSiegeView.Slot[24];
        for (int i = 0; i < 24; i++)   // 6 a row, every hour of a day
        {
            var b = PImage(v.times.transform, "Time" + (i + 1), "Card", MC, Vector2.zero, new Vector2(90f, 50f), true);
            CornerRadius(b, 16f);
            b.color = v.slotOff;
            var t = PText(b.transform, "Text", "20:00", 27, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            Stretch(t.rectTransform, 2, 0, 2, 3);
            v.slots[i] = new BarbarianSiegeView.Slot { button = PTap(b.gameObject, b, t, 1.02f), back = b, text = t };
            int col = i % 6, row = i / 6;
            b.rectTransform.anchorMin = new Vector2(col / 6f, 1f - (row + 1) / 4f);
            b.rectTransform.anchorMax = new Vector2((col + 1) / 6f, 1f - row / 4f);
            b.rectTransform.offsetMin = new Vector2(5f, 4f);
            b.rectTransform.offsetMax = new Vector2(-5f, -4f);
        }
        v.big = Fit(PText(left, "Big", "20:00 today", 70, Color.white, TextAlignmentOptions.Center, PFont.Title), 38f);
        TopStrip(v.big.rectTransform, 26, 170, 26, 100);
        v.bigSub = PText(left, "BigSub", "Starts in 05:41:20", 33, SiegeGold, TextAlignmentOptions.Center, PFont.Black);
        TopStrip(v.bigSub.rectTransform, 26, 274, 26, 50);
        (v.start, v.startLabel) = PButton(left, "Start", "Button_Gold", "Set 20:00 for everyone", 38, TL, Vector2.zero, new Vector2(300f, 96f));
        TopStrip((RectTransform)v.start.transform, 24, 352, 24, 96);
        var how = PImage(left, "How", "Card");
        CornerRadius(how, 22f);
        how.color = SiegeDark;
        Stretch(how.rectTransform, 20, 464, 20, 20);
        TopStrip(PText(how.transform, "Title", "How it goes", 32, SiegeGold, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 10, 24, 42);
        v.rules = new TMP_Text[5];
        for (int i = 0; i < 5; i++)
        {
            var row = NewUI("Rule" + (i + 1), how.transform).GetComponent<RectTransform>();
            TopStrip(row, 24, 58 + i * 68, 20, 62);
            var dot = PImage(row, "Dot", "Circle", ML, Vector2.zero, new Vector2(14f, 14f));
            dot.color = SiegeGold;
            v.rules[i] = Fit(PText(row, "Text", "Your Castle Defence fights by itself, also when you are away.", 24, Color.white, TextAlignmentOptions.Left, PFont.Black), 16f);
            v.rules[i].textWrappingMode = TextWrappingModes.Normal;
            Stretch(v.rules[i].rectTransform, 30, 0, 0, 0);
        }

        // ---------------------------------------------------------------- chests
        var midGo = NewUI("Chests", page);
        Stretch((RectTransform)midGo.transform, P + leftW + gap, P, P + rightW + gap, P);
        var mid = midGo.transform;
        TopStrip(PText(mid, "Title", "Your chests", 40, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 6, 0, 260, 50);
        v.chestsSub = PText(mid, "Sub", "Last siege: wave 23", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black);
        TopStrip(v.chestsSub.rectTransform, 280, 4, 6, 44);
        v.chestOff = ParchmentKit.Card;
        v.chestReached = ParchmentKit.Hex("D3EBD9");
        var list = NewUI("List", mid);
        Stretch((RectTransform)list.transform, 0, 58, 0, 92);
        var vl = list.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 9f;
        vl.childControlWidth = vl.childControlHeight = vl.childForceExpandWidth = vl.childForceExpandHeight = true;
        v.chests = new BarbarianSiegeView.ChestRow[7];
        for (int i = 0; i < 7; i++)
        {
            var row = PImage(list.transform, "Chest" + (i + 1), "Card");
            CornerRadius(row, 20f);
            row.color = v.chestOff;
            var wave = Fit(PText(row.transform, "Wave", "Wave 60", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(22f, 0f), new Vector2(136f, 50f)), 20f);
            var tiles = TileRow(row.transform, "Tiles");
            Stretch(tiles, 166, 4, 160, 4);
            var state = PText(row.transform, "State", "Claimed", 25, ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-22f, 0f), new Vector2(150f, 46f));
            var (claim, _) = PButton(row.transform, "Claim", "Button_Gold", "Claim", 28, MR, new Vector2(-12f, 0f), new Vector2(150f, 70f));
            v.chests[i] = new BarbarianSiegeView.ChestRow { root = row.gameObject, back = row, wave = wave, state = state, tiles = tiles, claim = claim };
        }
        var coins = PImage(mid, "Coins", "Card");
        CornerRadius(coins, 20f);
        coins.color = ParchmentKit.Hex("E6D3B4");
        BottomStrip(coins.rectTransform, 0, 0, 0, 80);
        v.coins = Fit(PText(coins.transform, "Text", "Every member gets 1 alliance coin for each wave anyone holds", 25, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black), 16f);
        v.coins.textWrappingMode = TextWrappingModes.Normal;
        Stretch(v.coins.rectTransform, 20, 4, 20, 6);

        // ---------------------------------------------------------------- the kingdom
        var right = SideColumn(page, "Board", ParchmentKit.Hex("E6D3B4"), 1f, 1f, -(P + rightW), -P).transform;
        TopStrip(PText(right, "Title", "Kingdom board", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 22, 12, 200, 50);
        TopStrip(PText(right, "Unit", "last wave held", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black).rectTransform, 270, 16, 22, 44);
        v.rows = VerticalScroll(right, "Rows", 18, 72, 18, 238, out _);
        var bl = v.rows.gameObject.AddComponent<VerticalLayoutGroup>();
        bl.spacing = 8f;
        bl.childControlWidth = bl.childControlHeight = true;
        bl.childForceExpandWidth = true;
        bl.childForceExpandHeight = false;
        v.rowTemplate = MakeBoardRow(v.rows);
        v.rowTemplate.gameObject.SetActive(false);
        v.emptyBoard = PText(right, "Empty", "No alliance has been besieged yet.", 27, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.emptyBoard.rectTransform, 18, 72, 18, 238);
        v.mine = MakeBoardRow(right);
        BottomStrip((RectTransform)v.mine.transform, 18, 154, 18, 72);
        BottomStrip(Fit(PText(right, "Note", "Same wave: who has more health left stands higher.", 21, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black), 14f).rectTransform, 18, 112, 18, 34);
        (v.rankRewards, _) = PButton(right, "RankRewards", "Button_Teal", "Rank rewards", 32, BC, new Vector2(0f, 18f), new Vector2(rightW - 36f, 84f));
    }

    static void MakeSiegeLive(BarbarianSiegeView v, Transform page, float P)
    {
        const float leftW = 700f, gap = 20f;
        var left = SideColumn(page, "Next", SiegeRed, 0f, 0f, P, P + leftW).transform;
        v.wave = PText(left, "Wave", "Wave 24", 66, Color.white, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.wave.rectTransform, 28, 12, 260, 80);
        v.clock = PText(left, "Clock", "0:34", 66, SiegeGold, TextAlignmentOptions.Right, PFont.Title);
        TopStrip(v.clock.rectTransform, 400, 12, 28, 80);
        v.bar = PBar(left, "Bar", "Bar_Fill_Gold", 4f);
        TopStrip((RectTransform)v.bar.transform, 26, 100, 26, 34);
        v.progress = PText(left, "Progress", "23 of 60 waves have hit", 25, SiegePale, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.progress.rectTransform, 28, 138, 28, 36);
        (AvatarIconView[], TMP_Text) Team(string name, string title, float top, float height, Color back, Color ink, Color power)
        {
            var box = PImage(left, name, "Card");
            CornerRadius(box, 22f);
            box.color = back;
            TopStrip(box.rectTransform, 22, top, 22, height);
            TopStrip(PText(box.transform, "Title", title, 32, ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 22, 8, 260, 44);
            var p = PText(box.transform, "Power", "Power 3,900", 28, power, TextAlignmentOptions.Right, PFont.Black);
            TopStrip(p.rectTransform, 320, 8, 22, 44);
            var faces = new AvatarIconView[5];
            for (int i = 0; i < 5; i++) faces[i] = BrawlFace(box.transform, "Hero" + (i + 1), TL, new Vector2(20f + i * 118f, -60f), 104f);
            return (faces, p);
        }
        (v.foes, v.foePower) = Team("Foes", "They come with", 188, 184, SiegeDark, Color.white, ParchmentKit.Hex("FFB3A8"));
        (v.team, v.teamPower) = Team("Mine", "Your defence", 388, 222, ParchmentKit.Card, ParchmentKit.Ink, ParchmentKit.Hex("1F6135"));
        v.last = Fit(PText(v.team[0].transform.parent, "Last", "Wave 23: held with 41% health left", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black), 16f);
        BottomStrip(v.last.rectTransform, 22, 10, 22, 36);
        (v.change, _) = PButton(left, "Change", "Button_Gold", "Change my defence", 42, BL, Vector2.zero, new Vector2(300f, 110f));
        BottomStrip((RectTransform)v.change.transform, 24, 24, 24, 110);
        v.fallen = Fit(PText(left, "Fallen", "Your castle fell at wave 24.", 32, SiegeGold, TextAlignmentOptions.Center, PFont.Title), 20f);
        v.fallen.textWrappingMode = TextWrappingModes.Normal;
        BottomStrip(v.fallen.rectTransform, 24, 30, 24, 110);

        var rightGo = PImage(page, "Members", "Card");
        CornerRadius(rightGo, 26f);
        rightGo.color = ParchmentKit.Hex("E6D3B4");
        Stretch(rightGo.rectTransform, P + leftW + gap, P, P, P);
        var right = rightGo.transform;
        TopStrip(PText(right, "Title", "Your alliance", 40, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 26, 14, 420, 52);
        v.standing = PText(right, "Standing", "18 of 24 still stand", 28, ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Right, PFont.Black);
        TopStrip(v.standing.rectTransform, 380, 16, 26, 48);
        v.members = VerticalScroll(right, "List", 22, 76, 22, 108, out _);
        var g = v.members.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(500f, 92f);
        g.spacing = new Vector2(12f, 10f);
        g.constraint = GridLayoutGroup.Constraint.Flexible;
        g.childAlignment = TextAnchor.UpperLeft;
        v.memberTemplate = MakeSiegeMember(v.members);
        v.memberTemplate.gameObject.SetActive(false);
        var sum = PImage(right, "Total", "Card");
        CornerRadius(sum, 20f);
        sum.color = SiegeGold;
        BottomStrip(sum.rectTransform, 22, 20, 22, 76);
        v.total = Fit(PText(sum.transform, "Text", "Waves held together: 412", 29, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 18f);
        Stretch(v.total.rectTransform, 22, 0, 420, 3);
        v.totalCoins = Fit(PText(sum.transform, "Coins", "412 each so far", 28, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black), 18f);
        Stretch(v.totalCoins.rectTransform, 420, 0, 22, 3);
        var coin = AddImage(NewUI("Icon", sum.transform), GameIcon("AllianceCoin"), false);
        coin.raycastTarget = false;
        Pin(coin.rectTransform, MR, new Vector2(-280f, 0f), new Vector2(48f, 48f));
    }

    static SiegeMemberView MakeSiegeMember(Transform parent)
    {
        var go = NewUI("Member", parent);
        var m = go.AddComponent<SiegeMemberView>();
        m.back = AddImage(go, ParchmentKit.S("Card"), true);
        CornerRadius(m.back, 20f);
        m.standing = ParchmentKit.Card;
        m.me = ParchmentKit.Hex("FFD877");
        m.fallen = ParchmentKit.Hex("D3BF9C");
        m.good = ParchmentKit.Hex("1F6135");
        m.bad = ParchmentKit.Hex("A8322A");
        m.face = BrawlFace(go.transform, "Face", ML, new Vector2(14f, 0f), 70f);
        m.faceFade = m.face.gameObject.AddComponent<CanvasGroup>();
        m.who = PText(go.transform, "Name", "Meera", 28, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(m.who.rectTransform, 100, 10, 90, 40);
        m.who.overflowMode = TextOverflowModes.Ellipsis;
        m.state = PText(go.transform, "State", "Still standing", 22, m.good, TextAlignmentOptions.Left, PFont.Black);
        BottomStrip(m.state.rectTransform, 100, 12, 90, 32);
        m.held = PText(go.transform, "Held", "23", 36, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-20f, 0f), new Vector2(80f, 60f));
        return m;
    }
}
