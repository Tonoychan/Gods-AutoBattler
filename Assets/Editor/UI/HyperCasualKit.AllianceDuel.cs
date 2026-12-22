using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Alliance Duel screen (phase 3 design board). Prefab: Screens/AllianceDuel.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Alliance Duel", priority = 46)]
    public static void RebuildAllianceDuel()
    {
        var reg = Screens();
        BuildAllianceDuel(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildAllianceDuel(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.allianceDuel = SavePrefab<AllianceDuelView>(MakeAllianceDuel(reg), ScreenDir, "AllianceDuel", overwrite);
    }

    static GameObject MakeAllianceDuel(UiScreens reg)
    {
        const float head = 116f, side = 20f, P = 24f, leftW = 640f, rightW = 520f, gap = 20f, topH = 208f, daysH = 92f;
        var gold = ParchmentKit.Hex("FFD877");
        var green = ParchmentKit.Hex("1F6135");
        var root = PRoot("AllianceDuel");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<AllianceDuelView>();
        v.tilePrefab = reg.rewardTile;
        var header = PHeader(root.transform, "Alliance Duel");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(760f, 76f);
        (v.tokens, v.tokensText) = TokenPill(root.transform);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-378f, -30f), new Vector2(340f, 58f));
        v.timer = PText(timer.transform, "Text", "Day ends in 09:41:20", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ---------------------------------------------------------------- the two alliances
        var top = PImage(panel.transform, "Alliances", "Card");
        CornerRadius(top, 26f);
        top.color = ParchmentKit.Hex("3E3A78");
        TopStrip(top.rectTransform, P, P, P, topH);
        AllianceDuelView.Side MakeSide(string name, bool left)
        {
            var box = NewUI(name, top.transform);
            var rt = (RectTransform)box.transform;
            rt.anchorMin = new Vector2(left ? 0f : 0.5f, 0f);
            rt.anchorMax = new Vector2(left ? 0.5f : 1f, 1f);
            rt.offsetMin = new Vector2(left ? 26f : 150f, 60f);
            rt.offsetMax = new Vector2(left ? -150f : -26f, -14f);
            var e = NestItem(reg.emblem, box.transform, "Emblem");
            Pin((RectTransform)e.transform, left ? ML : MR, Vector2.zero, new Vector2(108f, 121f));
            var align = left ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
            var n = Fit(PText(box.transform, "Name", "[LG] Lotus Guard", 38, Color.white, align, PFont.Title), 22f);
            TopStrip(n.rectTransform, left ? 130 : 0, 6, left ? 0 : 130, 52);
            var sc = PText(box.transform, "Score", "24,860", 58, gold, align, PFont.Title);
            TopStrip(sc.rectTransform, left ? 130 : 0, 58, left ? 0 : 130, 70);
            return new AllianceDuelView.Side { emblem = e.GetComponent<EmblemView>(), name = n, score = sc };
        }
        v.mine = MakeSide("Mine", true);
        v.foe = MakeSide("Foe", false);
        v.daysWon = PText(top.transform, "DaysWon", "2 : 1", 62, Color.white, TextAlignmentOptions.Center, PFont.Title, TC, new Vector2(0f, -18f), new Vector2(280f, 72f));
        v.daysWonLabel = Fit(PText(top.transform, "Label", "days won", 25, Color.white, TextAlignmentOptions.Center, PFont.Black, TC, new Vector2(0f, -92f), new Vector2(290f, 38f)), 18f);
        v.share = PBar(top.transform, "Share", "Bar_Fill_Blue", 0f);
        BottomStrip((RectTransform)v.share.transform, 26, 16, 26, 36);
        v.share.GetComponent<Image>().sprite = ParchmentKit.S("Bar_Fill_Red");   // what isn't ours is theirs

        // ---------------------------------------------------------------- the days
        v.wonColor = ParchmentKit.Hex("BBD8F2");
        v.lostColor = ParchmentKit.Hex("F0C4BC");
        v.todayColor = ParchmentKit.Hex("FFE3A0");
        v.otherColor = ParchmentKit.Hex("E6D3B4");
        var days = NewUI("Days", panel.transform);
        TopStrip((RectTransform)days.transform, P, P + topH + 14f, P, daysH);
        v.days = new AllianceDuelView.Day[7];
        for (int i = 0; i < 7; i++)
        {
            var b = PImage(days.transform, "Day" + (i + 1), "Card", MC, Vector2.zero, new Vector2(100f, daysH), true);
            CornerRadius(b, 18f);
            var rt = b.rectTransform;
            rt.anchorMin = new Vector2(i / 7f, 0f);
            rt.anchorMax = new Vector2((i + 1) / 7f, 1f);
            rt.offsetMin = new Vector2(i == 0 ? 0f : 6f, 0f);
            rt.offsetMax = new Vector2(i == 6 ? 0f : -6f, 0f);
            var line = PImage(b.transform, "Today", "Card");
            CornerRadius(line, 4f);
            line.color = ParchmentKit.Hex("F2A623");
            line.raycastTarget = false;
            BottomStrip(line.rectTransform, 24, 6, 24, 8);
            var w = PText(b.transform, "Weekday", "Mon", 29, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
            TopStrip(w.rectTransform, 4, 8, 4, 38);
            var t = PText(b.transform, "Text", "Won", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
            TopStrip(t.rectTransform, 4, 44, 4, 34);
            v.days[i] = new AllianceDuelView.Day { button = PTap(b.gameObject, b, w, 1.02f), back = b, today = line.gameObject, weekday = w, text = t };
        }

        // the three columns fill what is left
        const float under = P + topH + 14f + daysH + 14f;
        Transform Column(string name, Color color, float ax0, float ax1, float l, float r)
        {
            var c = SideColumn(panel.transform, name, color, ax0, ax1, l, r);
            c.rectTransform.offsetMax = new Vector2(r, -under);
            return c.transform;
        }

        // ---------------------------------------------------------------- what scores today
        var left = Column("Theme", ParchmentKit.Card, 0f, 0f, P, P + leftW);
        v.theme = Fit(PText(left, "Title", "Today: Campaign and beasts", 37, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title), 24f);
        TopStrip(v.theme.rectTransform, 24, 12, 24, 50);
        v.items = new BattleHonorsView.ItemRow[6];
        for (int i = 0; i < v.items.Length; i++)
        {
            var row = PImage(left, "Item" + (i + 1), "Card");
            CornerRadius(row, 16f);
            row.color = ParchmentKit.Parchment;
            TopStrip(row.rectTransform, 20, 66 + i * 70, 20, 64);
            var icon = PImage(row.transform, "Icon", "Card", ML, new Vector2(12f, 0f), new Vector2(52f, 52f));
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            var text = Fit(PText(row.transform, "Text", "Each beast beaten", 27, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 18f);
            Stretch(text.rectTransform, 78, 0, 130, 3);
            var pts = PText(row.transform, "Points", "+100", 36, green, TextAlignmentOptions.Right, PFont.Title, MR, new Vector2(-18f, 0f), new Vector2(120f, 56f));
            v.items[i] = new BattleHonorsView.ItemRow { root = row.gameObject, icon = icon, text = text, points = pts };
        }
        v.icons = ActivityIcons();
        v.yesterday = Fit(PText(left, "Yesterday", "Yesterday: won, 24,860 to 21,430", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black), 17f);
        BottomStrip(v.yesterday.rectTransform, 24, 14, 24, 40);

        // ---------------------------------------------------------------- the player's part
        var mid = Column("Part", ParchmentKit.Card, 0f, 1f, P + leftW + gap, -(P + rightW + gap));
        v.part = PText(mid, "Title", "Your part: 1,240", 42, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.part.rectTransform, 28, 12, 28, 54);
        v.cap = PText(mid, "Cap", "at most 5,000 a day", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.cap.rectTransform, 28, 64, 28, 36);
        v.bar = PBar(mid, "Bar", "Bar_Fill_Gold", 5f);
        TopStrip((RectTransform)v.bar.transform, 28, 108, 28, 40);
        v.chestArt = new[] { GameIcon("Chest_Common"), GameIcon("Chest_Rare"), GameIcon("Chest_Epic") };
        v.openChest = GameIcon("Chest_Common_Open");
        v.chests = ChestRow(mid, v.chestArt, 158f, 124f);
        var note = PImage(mid, "Note", "Card");
        CornerRadius(note, 18f);
        note.color = gold;
        BottomStrip(note.rectTransform, 24, 16, 24, 80);
        v.noteBox = note.gameObject;
        v.note = Fit(PText(note.transform, "Text", "You joined today: your points count from tomorrow.", 24, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 16f);
        v.note.textWrappingMode = TextWrappingModes.Normal;
        Stretch(v.note.rectTransform, 18, 6, 18, 8);

        // ---------------------------------------------------------------- rewards
        var right = Column("Rewards", ParchmentKit.Hex("E6D3B4"), 1f, 1f, -(P + rightW), -P);
        TopStrip(PText(right, "Title", "Rewards", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 12, 24, 50);
        RectTransform Prize(string name, string label, float y)
        {
            var l = PText(right, name + "Label", label, 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
            l.textWrappingMode = TextWrappingModes.Normal;
            TopStrip(l.rectTransform, 24, y, rightW - 180, 110);
            var tiles = TileRow(right, name);
            TopStrip(tiles, 180, y, 16, 110);
            return tiles;
        }
        v.dayTiles = Prize("DayWon", "Each day you win", 78f);
        v.wonTiles = Prize("WeekWon", "The week won", 220f);
        v.lostTiles = Prize("WeekLost", "The week lost", 362f);

        v.callout = PCallout(root.transform);
        return root;
    }
}
