using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Gurukul (approved boards "Gurukul: training slots" and "Gurukul: choose a hero and time"): the slots page (the
/// Gurukul card and four slot cards: training / ready / empty / locked) and the Train-a-hero page (owned heroes grid,
/// the picked hero with its XP preview, 1h / 4h / 8h, the Food cost and Start training).
/// Tools > UI > Parchment > Rebuild Gurukul
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Gurukul", priority = 55)]
    public static void RebuildGurukul()
    {
        var reg = Screens();
        reg.gurukul = SavePrefab<GurukulView>(MakeGurukul(), ScreenDir, "Gurukul", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    /// <summary>The building card on the left of a new building's screen (Market, Gurukul...): level pill, picture,
    /// description, label / value rows and a green "next level" line.</summary>
    static Image BuildingInfoCard(Transform parent, float width, string description, string[] rows,
                                  out TMP_Text level, out Image picture, out TMP_Text[] values, out TMP_Text next)
    {
        var info = MCard(parent, "Building", CardWarm);
        var irt = info.rectTransform;
        irt.anchorMin = Vector2.zero; irt.anchorMax = new Vector2(0f, 1f); irt.pivot = new Vector2(0f, 0.5f);
        irt.offsetMin = Vector2.zero; irt.offsetMax = new Vector2(width, 0f);
        var pill = PImage(info.transform, "Level", "Card", TL, new Vector2(28f, -26f), new Vector2(170f, 50f));
        CornerRadius(pill, 14f);
        pill.color = ParchmentKit.Hex("1F7A6E");
        level = PText(pill.transform, "Text", "Level I", 28, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(level.rectTransform, 6, 0, 6, 2);
        picture = MIcon(info.transform, "Picture", null, TL, new Vector2(28f, -90f), new Vector2(width - 56f, 360f));
        var desc = PText(info.transform, "Description", description, 27, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black);
        TopStrip(desc.rectTransform, 28, 462, 28, 80);
        desc.textWrappingMode = TextWrappingModes.Normal;
        float top = 64f + 44f * rows.Length;
        var line = PSolid(info.transform, "Line", ParchmentKit.Line);
        BottomStrip(line.rectTransform, 28, top + 6f, 28, 4);
        values = new TMP_Text[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            float bottom = top - 44f * (i + 1);
            var l = PText(info.transform, rows[i], rows[i], 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
            BottomStrip(l.rectTransform, 28, bottom, 28, 40);
            values[i] = PText(info.transform, rows[i] + "Value", "0", 28, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black);
            BottomStrip(values[i].rectTransform, 28, bottom, 28, 40);
        }
        next = PText(info.transform, "Next", "Level II", 25, MGreen, TextAlignmentOptions.Left, PFont.Black);
        BottomStrip(next.rectTransform, 28, 20, 28, 38);
        next.enableAutoSizing = true; next.fontSizeMin = 16; next.fontSizeMax = 25;
        return info;
    }

    /// <summary>A rounded box that clips a hero: the rarity card behind and the portrait over it.</summary>
    static RectTransform HeroBox(Transform parent, string name, out Image frame, out Image face)
    {
        var box = PImage(parent, name, "Card");
        CornerRadius(box, 22f);
        box.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        frame = PImage(box.transform, "Frame", "Card");
        frame.type = Image.Type.Simple;
        Stretch(frame.rectTransform, 0, 0, 0, 0);
        face = PImage(box.transform, "Face", "Card");
        face.type = Image.Type.Simple;
        face.preserveAspect = true;
        Stretch(face.rectTransform, 0, 0, 0, 0);
        return box.rectTransform;
    }

    static GameObject MakeGurukul()
    {
        const float head = 116f, side = 24f, P = 24f, cardW = 472f;
        EnsureResourceIcons();
        var theme = UiTheme.Instance;
        var root = PRoot("Gurukul");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<GurukulView>();
        v.goldSprite = ParchmentKit.S("Button_Gold");
        v.tealSprite = ParchmentKit.S("Button_Teal");
        v.disabledSprite = ParchmentKit.S("Button_Disabled");
        v.pickOn = ParchmentKit.Hex("FFE9B0");
        v.pickOff = PickBack;
        v.pickEdgeOn = ParchmentKit.Hex("E08A12");
        v.pickEdgeOff = ParchmentKit.Line;
        v.readyBack = ParchmentKit.Hex("FFF3CF");
        v.readyEdge = ParchmentKit.Hex("F0B03C");
        v.lockedBack = ParchmentKit.Hex("EADCC2");
        v.cardColor = ParchmentKit.Card;
        v.inkColor = ParchmentKit.Ink;
        v.mutedInk = ParchmentKit.InkSoft;
        v.greenInk = MGreen;
        v.badInk = ParchmentKit.Hex("D1453B");
        v.goldFill = ParchmentKit.S("Bar_Fill_Gold");
        v.greenFill = ParchmentKit.S("Bar_Fill_Green");

        var header = PHeader(root.transform, "Gurukul");
        v.back = header.back;
        v.title = header.title;
        v.stone = ResourcePill(root.transform, "Stone", theme.stoneIcon, -24f);
        v.wood = ResourcePill(root.transform, "Wood", theme.woodIcon, -250f);
        v.food = ResourcePill(root.transform, "Food", theme.foodIcon, -476f);

        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 30f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ================================================================ slots page
        var slots = NewUI("Slots", panel.transform);
        Stretch((RectTransform)slots.transform, P, P, P, P);
        v.slotsPage = slots;
        BuildingInfoCard(slots.transform, cardW, "Heroes train here while you are away. They can still fight.",
            new[] { "Training slots", "XP bonus" }, out v.levelPill, out v.picture, out var vals, out v.next);
        v.slotCount = vals[0];
        v.bonus = vals[1];

        var row = NewUI("Cards", slots.transform);
        Stretch((RectTransform)row.transform, cardW + 24f, 0, 0, 0);
        v.slots = new GurukulSlotView[PlayerGurukul.MaxSlots];
        for (int i = 0; i < v.slots.Length; i++)
        {
            var col = DealColumn(row.transform, "Slot" + i, i, v.slots.Length, 20f);
            var sv = col.gameObject.AddComponent<GurukulSlotView>();
            sv.edge = PImage(col, "Edge", "Card");
            CornerRadius(sv.edge, 26f);
            Stretch(sv.edge.rectTransform, 0, 0, 0, 0);
            sv.edge.color = ParchmentKit.Line;
            sv.background = PImage(col, "Back", "Card");
            CornerRadius(sv.background, 23f);
            Stretch(sv.background.rectTransform, 4, 4, 4, 4);
            sv.background.color = ParchmentKit.Card;

            var hero = HeroBox(col, "Hero", out sv.frame, out sv.face);
            TopStrip(hero, 20, 20, 20, 380);
            sv.heroBox = hero.gameObject;

            var plus = PImage(col, "Plus", "Card", true);
            CornerRadius(plus, 22f);
            plus.color = PickBack;
            TopStrip(plus.rectTransform, 20, 20, 20, 380);
            var pl = PText(plus.transform, "Sign", "+", 150, ParchmentKit.Hex("8F6A48"), TextAlignmentOptions.Center, PFont.Title);
            Stretch(pl.rectTransform, 0, 0, 0, 20);
            sv.plus = PTap(plus.gameObject, plus, null, 1.03f);
            sv.plusBox = plus.gameObject;

            var lockBox = PImage(col, "Lock", "Card");
            CornerRadius(lockBox, 22f);
            lockBox.color = ParchmentKit.Hex("E0D0B3");
            TopStrip(lockBox.rectTransform, 20, 20, 20, 380);
            MIcon(lockBox.transform, "Icon", Baked("Hud_Lock", HudIcons.Lock), MC, Vector2.zero, new Vector2(100f, 100f)).color = ParchmentKit.Hex("85765F");
            sv.lockBox = lockBox.gameObject;

            sv.heading = PText(col, "Heading", "Rama", 40, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
            TopStrip(sv.heading.rectTransform, 24, 412, 24, 52);
            sv.heading.enableAutoSizing = true; sv.heading.fontSizeMin = 24; sv.heading.fontSizeMax = 40;
            sv.level = PText(col, "Level", "Lv.24", 28, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black);
            TopStrip(sv.level.rectTransform, 24, 418, 24, 44);
            sv.line = PText(col, "Line", "+425 XP when done", 28, MGreen, TextAlignmentOptions.TopLeft, PFont.Black);
            TopStrip(sv.line.rectTransform, 24, 470, 24, 90);
            sv.line.textWrappingMode = TextWrappingModes.Normal;

            var barRow = NewUI("BarRow", col);
            BottomStrip((RectTransform)barRow.transform, 20, 140, 20, 40);
            sv.barRow = barRow;
            sv.bar = PBar(barRow.transform, "Bar", "Bar_Fill_Gold", 4f);
            Stretch((RectTransform)sv.bar.transform, 0, 0, 0, 0);
            sv.barFill = sv.bar.transform.Find("Fill").GetComponent<Image>();

            sv.timeBig = PText(col, "Time", "2h 07m", 40, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            BottomStrip(sv.timeBig.rectTransform, 20, 60, 20, 52);
            sv.timeSmall = PText(col, "Of", "left of 4h", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
            BottomStrip(sv.timeSmall.rectTransform, 20, 22, 20, 38);

            var (b, label) = PButton(col, "Button", "Button_Gold", "Claim", 44, BC, Vector2.zero, new Vector2(100f, 104f));
            BottomStrip((RectTransform)b.transform, 20, 20, 20, 104);
            sv.button = b;
            sv.buttonImage = b.GetComponent<Image>();
            sv.buttonLabel = label;
            v.slots[i] = sv;
        }

        // ================================================================ train page
        const float detailW = 680f;
        var pick = NewUI("Train", panel.transform);
        Stretch((RectTransform)pick.transform, P, P, P, P);
        v.pickPage = pick;
        var gridArea = NewUI("Heroes", pick.transform);
        Stretch((RectTransform)gridArea.transform, 0, 0, detailW + 24f, 0);
        v.grid = VerticalScroll(gridArea.transform, "Grid", 0, 0, 0, 0, out _);
        var grid = v.grid.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(CardW, CardH);
        grid.spacing = new Vector2(20f, 20f);
        grid.childAlignment = TextAnchor.UpperLeft;
        grid.padding = new RectOffset(8, 0, 8, 24);

        var card = MCard(pick.transform, "Hero", ParchmentKit.Card);
        var crt = card.rectTransform;
        crt.anchorMin = new Vector2(1f, 0f); crt.anchorMax = Vector2.one; crt.pivot = new Vector2(1f, 0.5f);
        crt.offsetMin = new Vector2(-detailW, 0f); crt.offsetMax = Vector2.zero;
        var sel = HeroBox(card.transform, "Face", out v.selFrame, out v.selFace);
        Pin(sel, TL, new Vector2(32f, -28f), new Vector2(144f, 144f));
        v.selName = PText(card.transform, "Name", "Hanuman", 48, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(200f, -40f), new Vector2(detailW - 232f, 60f));
        v.selCap = PText(card.transform, "Cap", "Level cap 50 at 5 stars", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(200f, -104f), new Vector2(detailW - 232f, 40f));
        v.selLevel = PText(card.transform, "Level", "Lv.36", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(32f, -200f), new Vector2(360f, 48f));
        v.selXp = PText(card.transform, "Xp", "+0 XP", 40, MGreen, TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(-32f, -196f), new Vector2(300f, 52f));
        var track = PImage(card.transform, "Bar", "Bar_Track", TL, new Vector2(32f, -256f), new Vector2(detailW - 64f, 40f));
        FillPart(track.transform, "Now", "Bar_Fill_Gold", out v.barNow);
        FillPart(track.transform, "Add", "Bar_Fill_Green", out v.barAdd);
        PText(card.transform, "TimeLabel", "Training time", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(32f, -326f), new Vector2(400f, 40f));
        var times = NewUI("Times", card.transform);
        TopStrip((RectTransform)times.transform, 32, 374, 32, 100);
        v.times = new Button[3]; v.timeEdges = new Image[3]; v.timeBacks = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            var col = DealColumn(times.transform, "Time" + i, i, 3, 16f);
            v.timeEdges[i] = PImage(col, "Edge", "Card", true);
            CornerRadius(v.timeEdges[i], 20f);
            Stretch(v.timeEdges[i].rectTransform, 0, 0, 0, 0);
            v.timeBacks[i] = PImage(col, "Back", "Card");
            CornerRadius(v.timeBacks[i], 15f);
            Stretch(v.timeBacks[i].rectTransform, 6, 6, 6, 6);
            var t = PText(col, "Label", PlayerGurukul.Hours[i] + "h", 40, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            Stretch(t.rectTransform, 0, 0, 0, 4);
            v.times[i] = PTap(col.gameObject, v.timeEdges[i], null, 1.03f);
        }
        var costRow = PImage(card.transform, "Cost", "Card");
        CornerRadius(costRow, 22f);
        costRow.color = PickBack;
        TopStrip(costRow.rectTransform, 32, 500, 32, 84);
        PText(costRow.transform, "Label", "Cost", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(24f, 0f), new Vector2(200f, 40f));
        v.cost = PText(costRow.transform, "Value", "900", 44, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, MR, new Vector2(-24f, 0f), new Vector2(300f, 60f));
        MIcon(costRow.transform, "Food", theme.foodIcon, MR, new Vector2(-340f, 0f), new Vector2(64f, 64f));
        var (sb, _) = PButton(card.transform, "Start", "Button_Gold", "Start training", 46, BC, Vector2.zero, new Vector2(100f, 120f));
        BottomStrip((RectTransform)sb.transform, 32, 28, 32, 120);
        v.start = sb;
        v.startImage = sb.GetComponent<Image>();
        pick.SetActive(false);

        v.callout = PCallout(root.transform);
        return root;
    }
}
