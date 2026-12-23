using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Power Surge screen (design board "Power Surge"): seven days along the top, what scores today, the five chests
/// under one bar, and the boards. Prefab: Screens/PowerSurge.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Power Surge", priority = 46)]
    public static void RebuildPowerSurge()
    {
        var reg = Screens();
        BuildPowerSurge(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildPowerSurge(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.powerSurge = SavePrefab<PowerSurgeView>(MakePowerSurge(reg.rewardTile), ScreenDir, "PowerSurge", overwrite);
    }

    static GameObject MakePowerSurge(RewardTileView tile)
    {
        const float head = 116f, side = 20f, P = 24f, dayH = 92f, leftW = 640f, rightW = 600f, gap = 20f;
        var purple = ParchmentKit.Hex("7A4FC8");
        var root = PRoot("PowerSurge");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<PowerSurgeView>();
        v.tilePrefab = tile;

        var header = PHeader(root.transform, "Power Surge");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(700f, 76f);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-28f, -30f), new Vector2(430f, 58f));
        v.timer = PText(timer.transform, "Text", "Day ends in 09:41:20", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);

        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);
        var pt = panel.transform;

        // ---------------------------------------------------------------- the week
        v.dayDone = ParchmentKit.Hex("D3E8D2");
        v.dayNow = purple;
        v.dayLater = ParchmentKit.Card;
        v.dayText = ParchmentKit.Ink;
        var week = NewUI("Days", pt);
        TopStrip((RectTransform)week.transform, P, P, P, dayH);
        v.days = new PowerSurgeView.DayTab[7];
        for (int i = 0; i < 7; i++)
        {
            var b = PImage(week.transform, "Day" + (i + 1), "Card");
            CornerRadius(b, 20f);
            var rt = b.rectTransform;
            rt.anchorMin = new Vector2(i / 7f, 0f);
            rt.anchorMax = new Vector2((i + 1) / 7f, 1f);
            rt.offsetMin = new Vector2(i == 0 ? 0f : 6f, 0f);
            rt.offsetMax = new Vector2(i == 6 ? 0f : -6f, 0f);
            var t = PText(b.transform, "Title", "Build", 30, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            TopStrip(t.rectTransform, 6, 10, 6, 42);
            var sub = PText(b.transform, "Sub", "2,000 points", 22, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
            TopStrip(sub.rectTransform, 6, 50, 6, 32);
            v.days[i] = new PowerSurgeView.DayTab { back = b, title = t, sub = sub };
        }

        float top = P + dayH + gap;
        Image Column(string name, Color color, float ax0, float ax1, float l, float r)
        {
            var c = PImage(pt, name, "Card");
            CornerRadius(c, 26f);
            c.color = color;
            var rt = c.rectTransform;
            rt.anchorMin = new Vector2(ax0, 0f);
            rt.anchorMax = new Vector2(ax1, 1f);
            rt.offsetMin = new Vector2(l, P);
            rt.offsetMax = new Vector2(r, -top);
            return c;
        }

        // ---------------------------------------------------------------- what scores today
        var left = Column("Today", ParchmentKit.Hex("E0D0F5"), 0f, 0f, P, P + leftW).transform;
        v.theme = PText(left, "Theme", "Today: Summons and heroes", 34, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.theme.rectTransform, 24, 18, 24, 48);
        v.theme.enableAutoSizing = true;
        v.theme.fontSizeMin = 24f;
        v.theme.fontSizeMax = 34f;
        TopStrip(PText(left, "Hint", "What gives points", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black).rectTransform, 24, 66, 24, 34);
        v.items = new PowerSurgeView.ItemRow[6];
        for (int i = 0; i < v.items.Length; i++)
        {
            var row = PImage(left, "Item" + (i + 1), "Card");
            CornerRadius(row, 20f);
            row.color = ParchmentKit.Card;
            TopStrip(row.rectTransform, 18, 108 + i * 92, 18, 84);
            var icon = PImage(row.transform, "Icon", "Card", ML, new Vector2(14f, 0f), new Vector2(64f, 64f));
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            var text = PText(row.transform, "Text", "Each summon", 25, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
            Stretch(text.rectTransform, 88, 4, 226, 4);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true;
            text.fontSizeMin = 18f;
            text.fontSizeMax = 25f;
            var pts = PText(row.transform, "Points", "+50", 30, ParchmentKit.Hex("2C7A45"), TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-122f, 0f), new Vector2(150f, 76f));
            pts.lineSpacing = -20f;
            var (go, _) = PButton(row.transform, "Go", "Button_Teal", "Go", 28, MR, new Vector2(-12f, 0f), new Vector2(100f, 64f));
            v.items[i] = new PowerSurgeView.ItemRow { root = row.gameObject, icon = icon, text = text, points = pts, go = go };
        }
        v.icons = ActivityIcons();
        var tomorrow = PImage(left, "Tomorrow", "Card");
        CornerRadius(tomorrow, 20f);
        tomorrow.color = ParchmentKit.Card;
        BottomStrip(tomorrow.rectTransform, 18, 18, 18, 70);
        v.nextTheme = PText(tomorrow.transform, "Text", "Tomorrow: Gurukul and Tirtha", 25, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.nextTheme.rectTransform, 20, 0, 16, 3);

        // ---------------------------------------------------------------- the chests
        var mid = Column("Chests", ParchmentKit.Card, 0f, 1f, P + leftW + gap, -(P + rightW + gap)).transform;
        v.points = PText(mid, "Points", "1,240 points today", 42, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.points.rectTransform, 28, 20, 28, 56);
        v.toNext = PText(mid, "ToNext", "760 to the next chest", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.toNext.rectTransform, 28, 76, 28, 36);
        v.bar = PBar(mid, "Bar", "Bar_Fill_Gold", 5f);
        TopStrip((RectTransform)v.bar.transform, 28, 130, 28, 42);
        v.chestArt = new[] { GameIcon("Chest_Common"), GameIcon("Chest_Common"), GameIcon("Chest_Rare"), GameIcon("Chest_Epic"), GameIcon("Chest_Divine") };
        v.openChest = GameIcon("Chest_Common_Open");
        v.chests = ChestRow(mid, v.chestArt);
        var box = PImage(mid, "Inside", "Card");
        CornerRadius(box, 20f);
        box.color = ParchmentKit.Parchment;
        BottomStrip(box.rectTransform, 24, 24, 24, 176);
        v.insideLabel = PText(box.transform, "Label", "Inside the 1,000 point chest", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.insideLabel.rectTransform, 20, 10, 20, 34);
        var inside = NewUI("Tiles", box.transform);
        v.inside = (RectTransform)inside.transform;
        Stretch(v.inside, 20, 54, 20, 16);
        var hl = inside.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 16f;
        hl.childAlignment = TextAnchor.MiddleLeft;
        hl.childControlWidth = hl.childControlHeight = false;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;

        // ---------------------------------------------------------------- the boards
        var right = Column("Board", ParchmentKit.Hex("E6D3B4"), 1f, 1f, -(P + rightW), -P).transform;
        v.tabOn = purple;
        v.tabOff = ParchmentKit.Card;
        v.tabOffText = ParchmentKit.Ink;
        (Button, Image, TMP_Text) BoardTab(string name, string text, float x)
        {
            var b = PImage(right, name, "Card", TL, new Vector2(x, -18f), new Vector2(276f, 68f), true);
            CornerRadius(b, 18f);
            var l = PText(b.transform, "Label", text, 29, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            Stretch(l.rectTransform, 6, 0, 6, 3);
            return (PTap(b.gameObject, b, l, 1.02f), b, l);
        }
        (v.todayTab, v.todayBack, v.todayLabel) = BoardTab("TodayTab", "Today", 18f);
        (v.totalTab, v.totalBack, v.totalLabel) = BoardTab("TotalTab", "Whole week", 306f);
        v.rows = VerticalScroll(right, "Rows", 18, 98, 18, 208, out _);
        var vl = v.rows.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 8f;
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        v.rowTemplate = MakeBoardRow(v.rows);
        v.rowTemplate.gameObject.SetActive(false);
        v.emptyBoard = PText(right, "Empty", "Nobody has points yet.\nBe the first!", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.emptyBoard.rectTransform, 18, 98, 18, 208);
        v.mine = MakeBoardRow(right);
        BottomStrip((RectTransform)v.mine.transform, 18, 114, 18, 72);
        Button ranks;
        (ranks, _) = PButton(right, "RankRewards", "Button_Teal", "Rank rewards", 32, BC, new Vector2(0f, 18f), new Vector2(564f, 84f));
        v.rankRewards = ranks;

        v.callout = PCallout(root.transform);
        return root;

    }

    /// <summary>A chest for each picture, five under a bar (186 from the top): art, points, Claim. Power Surge and the event fights.</summary>
    static PowerSurgeView.Chest[] ChestRow(Transform mid, Sprite[] chestArt, float top = 186f, float artH = 150f)
    {
        var row5 = NewUI("Row", mid);
        TopStrip((RectTransform)row5.transform, 28, top, 28, artH + 150f);
        int count = chestArt.Length;
        var chests = new PowerSurgeView.Chest[count];
        for (int i = 0; i < count; i++)
        {
            var cell = NewUI("Chest" + (i + 1), row5.transform);
            var rt = (RectTransform)cell.transform;
            rt.anchorMin = new Vector2(i / (float)count, 0f);
            rt.anchorMax = new Vector2((i + 1) / (float)count, 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var hit = cell.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0.001f);
            var tap = PTap(cell, hit, null, 1.03f);
            var art = PImage(cell.transform, "Art", "Card");
            art.sprite = chestArt[i];
            art.type = Image.Type.Simple;
            art.preserveAspect = true;
            TopStrip(art.rectTransform, 4, 0, 4, artH);
            var need = PText(cell.transform, "Points", "200", 28, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
            TopStrip(need.rectTransform, 0, artH + 2f, 0, 40);
            var st = PText(cell.transform, "State", "Claimed", 24, ParchmentKit.Hex("2C6B3E"), TextAlignmentOptions.Center, PFont.Black);
            TopStrip(st.rectTransform, 0, artH + 50f, 0, 66);
            var (claim, _) = PButton(cell.transform, "Claim", "Button_Gold", "Claim", 27, TC, new Vector2(0f, -(artH + 48f)), new Vector2(136f, 72f));
            if (count >= 5)   // as wide as its chest: five of 136 overlap on a 16:9 screen
            {
                var crt = (RectTransform)claim.transform;
                crt.anchorMin = new Vector2(0.03f, 1f); crt.anchorMax = new Vector2(0.97f, 1f); crt.sizeDelta = new Vector2(0f, 72f);
            }
            chests[i] = new PowerSurgeView.Chest { root = cell, tap = tap, art = art, points = need, state = st, claim = claim };
        }
        return chests;
    }

    static BoardRowView MakeBoardRow(Transform parent)
    {
        var go = NewUI("Row", parent);
        Size(go, 560f, 68f);
        go.AddComponent<LayoutElement>().preferredHeight = 68f;
        var r = go.AddComponent<BoardRowView>();
        r.back = AddImage(go, ParchmentKit.S("Card"), true);
        CornerRadius(r.back, 18f);
        r.normal = ParchmentKit.Card;
        r.mine = ParchmentKit.Hex("FFE9B0");
        r.rankColors = new[] { ParchmentKit.Hex("A86400"), ParchmentKit.Hex("5F6B78"), ParchmentKit.Hex("8A4F22"), ParchmentKit.Ink };
        r.rank = PText(go.transform, "Rank", "#1", 29, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(20f, 1f), new Vector2(90f, 48f));
        r.title = PText(go.transform, "Name", "Player", 26, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
        Stretch(r.title.rectTransform, 108, 0, 150, 2);
        r.title.overflowMode = TextOverflowModes.Ellipsis;
        r.score = PText(go.transform, "Score", "1,240", 27, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-20f, 1f), new Vector2(150f, 48f));
        return r;
    }
}
