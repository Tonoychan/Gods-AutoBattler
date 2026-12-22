using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Asura Invasion screen and its banner on the World Map (phase 3 design board). Prefab: Screens/AsuraInvasion.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Asura Invasion", priority = 46)]
    public static void RebuildAsuraInvasion()
    {
        var reg = Screens();
        BuildAsuraInvasion(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildAsuraInvasion(UiScreens reg, bool overwrite) =>
        reg.asuraInvasion = SavePrefab<AsuraInvasionView>(MakeAsuraInvasion(), ScreenDir, "AsuraInvasion", overwrite);

    static readonly Color DemonPurple = ParchmentKit.Hex("6B2A5B");

    /// <summary>On the map: the banner under the coordinates, and the alliance's best three left of the side buttons.</summary>
    static InvasionBannerView MakeInvasionBanner(Transform root)
    {
        var go = NewUI("Invasion", root);
        Stretch((RectTransform)go.transform, 0, 0, 0, 0);
        var v = go.AddComponent<InvasionBannerView>();
        var box = PImage(go.transform, "Banner", "Card", TC, new Vector2(0f, -88f), new Vector2(820f, 100f));
        CornerRadius(box, 24f);
        box.color = DemonPurple;
        v.title = Fit(PText(box.transform, "Title", "9 of 15 camps cleared", 30, Color.white, TextAlignmentOptions.Left, PFont.Black), 20f);
        TopStrip(v.title.rectTransform, 28, 8, 420, 42);
        v.clock = Fit(PText(box.transform, "Clock", "Demon Lord: 6 more in 38:20", 27, ParchmentKit.Hex("FFD877"), TextAlignmentOptions.Right, PFont.Black), 18f);
        TopStrip(v.clock.rectTransform, 400, 8, 28, 42);
        v.bar = PBar(box.transform, "Bar", "Bar_Fill_Gold", 4f);
        BottomStrip((RectTransform)v.bar.transform, 24, 14, 24, 30);
        var top = PImage(go.transform, "Top", "Pill_DarkSolid", TR, new Vector2(-168f, -110f), new Vector2(330f, 250f));
        CornerRadius(top, 24f);
        v.topBox = top.gameObject;
        TopStrip(PText(top.transform, "Title", "Your alliance now", 25, ParchmentKit.Hex("FFD877"), TextAlignmentOptions.Left, PFont.Black).rectTransform, 22, 10, 16, 38);
        v.rows = new GameObject[3];
        v.faces = new AvatarIconView[3];
        v.names = new TMP_Text[3];
        v.scores = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            var row = NewUI("Row" + (i + 1), top.transform);
            TopStrip((RectTransform)row.transform, 18, 52 + i * 62, 18, 58);
            v.rows[i] = row;
            var icon = NestItem(AvatarIconPrefab(), row.transform, "Face");
            Pin((RectTransform)icon.transform, ML, Vector2.zero, new Vector2(54f, 54f));
            v.faces[i] = icon.GetComponent<AvatarIconView>();
            v.names[i] = PText(row.transform, "Name", "Meera", 26, Color.white, TextAlignmentOptions.Left, PFont.Black);
            Stretch(v.names[i].rectTransform, 66, 0, 84, 2);
            v.names[i].overflowMode = TextOverflowModes.Ellipsis;
            v.scores[i] = PText(row.transform, "Score", "140", 27, Color.white, TextAlignmentOptions.Right, PFont.Black, MR, Vector2.zero, new Vector2(84f, 50f));
        }
        foreach (var g in go.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;   // the map under it stays tappable
        go.SetActive(false);
        return v;
    }

    static GameObject MakeAsuraInvasion()
    {
        const float head = 116f, side = 20f, P = 24f, leftW = 600f, rightW = 520f, gap = 20f;
        var root = PRoot("AsuraInvasion");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<AsuraInvasionView>();
        var header = PHeader(root.transform, "Asura Invasion");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(760f, 76f);
        (v.tokens, v.tokensText) = TokenPill(root.transform);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-378f, -30f), new Vector2(340f, 58f));
        v.timer = PText(timer.transform, "Text", "Twice a week", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ---------------------------------------------------------------- what happens
        var left = SideColumn(panel.transform, "Story", DemonPurple, 0f, 0f, P, P + leftW).transform;
        var clip = PClip(left, "Clip", 0f, 26f);
        SunRays(clip, new Vector2(0f, 200f), 1200f);
        v.demons = new[]
        {
            ArtImage(clip, "Left", new Vector2(-180f, -70f), new Vector2(280f, 320f)), ArtImage(clip, "Right", new Vector2(180f, -70f), new Vector2(280f, 320f)),
            ArtImage(clip, "Front", new Vector2(0f, -20f), new Vector2(400f, 420f)),
        };
        BottomStrip(PText(left, "Title", "Two hours of demons", 44, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined).rectTransform, 16, 342, 16, 60);
        v.steps = new TMP_Text[3];
        v.stepSubs = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            float y = 232f - i * 102f;
            var dot = PImage(left, "Step" + (i + 1), "Card", BL, new Vector2(28f, y + 14f), new Vector2(62f, 62f));
            CornerRadius(dot, 31f);
            dot.color = ParchmentKit.Hex("FFD877");
            Stretch(PText(dot.transform, "Number", (i + 1).ToString(), 34, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title).rectTransform, 0, 0, 0, 2);
            v.steps[i] = Fit(PText(left, "Text" + (i + 1), "25 camps rise around your castles", 27, Color.white, TextAlignmentOptions.Left, PFont.Black), 18f);
            BottomStrip(v.steps[i].rectTransform, 108, y + 42f, 20, 40);
            v.stepSubs[i] = Fit(PText(left, "Sub" + (i + 1), "20 small ones, 5 big ones for rallies", 23, ParchmentKit.Hex("F3DDF0"), TextAlignmentOptions.Left, PFont.Black), 16f);
            BottomStrip(v.stepSubs[i].rectTransform, 108, y + 10f, 20, 34);
        }

        // ---------------------------------------------------------------- when
        var mid = SideColumn(panel.transform, "Time", ParchmentKit.Card, 0f, 1f, P + leftW + gap, -(P + rightW + gap)).transform;
        v.dayOn = v.slotOn = ParchmentKit.Hex("FFC95C");
        v.dayOff = ParchmentKit.Parchment;
        v.midTitle = PText(mid, "Title", "Choose when it starts", 44, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.midTitle.rectTransform, 28, 16, 28, 56);
        v.midSub = Fit(PText(mid, "Sub", "The leader and officers choose, at least one hour ahead.", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black), 18f);
        TopStrip(v.midSub.rectTransform, 28, 74, 28, 36);
        AsuraInvasionView.Slot Box(Transform parent, string name, Color color, float size, bool sub)
        {
            var b = PImage(parent, name, "Card", MC, Vector2.zero, new Vector2(100f, 60f), true);
            CornerRadius(b, 18f);
            b.color = color;
            var t = PText(b.transform, "Text", "21:00", size, ParchmentKit.Ink, TextAlignmentOptions.Center, sub ? PFont.Black : PFont.Title);
            Stretch(t.rectTransform, 4, sub ? 8 : 0, 4, sub ? 44 : 3);
            TextMeshProUGUI st = null;
            if (sub)
            {
                st = PText(b.transform, "Sub", "not chosen yet", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
                BottomStrip(st.rectTransform, 4, 10, 4, 34);
            }
            return new AsuraInvasionView.Slot { button = PTap(b.gameObject, b, t, 1.02f), back = b, text = t, sub = st };
        }
        var days = NewUI("Days", mid);
        TopStrip((RectTransform)days.transform, 28, 124, 28, 96);
        v.days = new AsuraInvasionView.Slot[2];
        for (int i = 0; i < 2; i++)
        {
            v.days[i] = Box(days.transform, "Day" + (i + 1), v.dayOff, 29f, true);
            var rt = (RectTransform)v.days[i].button.transform;
            rt.anchorMin = new Vector2(i / 2f, 0f);
            rt.anchorMax = new Vector2((i + 1) / 2f, 1f);
            rt.offsetMin = new Vector2(i == 0 ? 0f : 8f, 0f);
            rt.offsetMax = new Vector2(i == 0 ? -8f : 0f, 0f);
        }
        v.times = NewUI("Times", mid);
        TopStrip((RectTransform)v.times.transform, 28, 240, 28, 326);
        v.slots = new AsuraInvasionView.Slot[24];
        for (int i = 0; i < 24; i++)   // 6 a row, every hour of a day
        {
            v.slots[i] = Box(v.times.transform, "Time" + (i + 1), v.dayOff, 30f, false);
            v.slotOff = v.dayOff;
            var rt = (RectTransform)v.slots[i].button.transform;
            int col = i % 6, row = i / 6;
            rt.anchorMin = new Vector2(col / 6f, 1f - (row + 1) / 4f);
            rt.anchorMax = new Vector2((col + 1) / 6f, 1f - row / 4f);
            rt.offsetMin = new Vector2(5f, 5f);
            rt.offsetMax = new Vector2(-5f, -5f);
        }
        v.big = Fit(PText(mid, "Big", "21:00 today", 72, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title), 40f);
        TopStrip(v.big.rectTransform, 28, 300, 28, 100);
        v.bigSub = PText(mid, "BigSub", "Starts in 05:41:20", 34, DemonPurple, TextAlignmentOptions.Center, PFont.Black);
        TopStrip(v.bigSub.rectTransform, 28, 400, 28, 50);
        v.ownTime = PText(mid, "OwnTime", "Your own time: 21:00 to 23:00, today.", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.ownTime.rectTransform, 30, 574, 28, 38);
        var note = PImage(mid, "Note", "Card");
        CornerRadius(note, 18f);
        note.color = ParchmentKit.Hex("FFD877");
        BottomStrip(note.rectTransform, 24, 190, 24, 76);
        v.noteBox = note.gameObject;
        v.note = Fit(PText(note.transform, "Text", "You took part with [AAA] Lotus Guard this week.", 24, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 16f);
        v.note.textWrappingMode = TextWrappingModes.Normal;
        Stretch(v.note.rectTransform, 18, 6, 18, 8);
        (v.start, v.startLabel) = PButton(mid, "Start", "Button_Gold", "Start at 21:00 today", 44, BL, Vector2.zero, new Vector2(300f, 110f));
        BottomStrip((RectTransform)v.start.transform, 24, 66, 24, 110);
        v.footer = Fit(PText(mid, "Footer", "Everyone gets a Mail now and when it starts. The time can't be changed after.", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black), 16f);
        BottomStrip(v.footer.rectTransform, 20, 20, 20, 36);

        // ---------------------------------------------------------------- chests, the week
        var right = SideColumn(panel.transform, "Board", ParchmentKit.Hex("E6D3B4"), 1f, 1f, -(P + rightW), -P).transform;
        TopStrip(PText(right, "ChestTitle", "Your chests", 36, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 22, 12, 22, 48);
        v.score = PText(right, "Score", "Your points today: 120", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.score.rectTransform, 22, 58, 22, 34);
        v.chestArt = new[] { GameIcon("Chest_Common"), GameIcon("Chest_Rare"), GameIcon("Chest_Divine") };
        v.openChest = GameIcon("Chest_Common_Open");
        v.chests = ChestRow(right, v.chestArt, 98f, 104f);
        TopStrip(PText(right, "BoardTitle", "Alliances this week", 34, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 22, 344, 22, 46);
        v.rows = VerticalScroll(right, "Rows", 18, 396, 18, 198, out _);
        var vl = v.rows.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 8f;
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        v.rowTemplate = MakeBoardRow(v.rows);
        v.rowTemplate.gameObject.SetActive(false);
        v.emptyBoard = PText(right, "Empty", "No alliance has points yet.\nBe the first!", 27, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.emptyBoard.rectTransform, 18, 396, 18, 198);
        v.mine = MakeBoardRow(right);
        BottomStrip((RectTransform)v.mine.transform, 18, 114, 18, 72);
        (v.rankRewards, _) = PButton(right, "RankRewards", "Button_Teal", "Rank rewards", 32, BC, new Vector2(0f, 18f), new Vector2(rightW - 36f, 84f));

        v.callout = PCallout(root.transform);
        return root;
    }
}
