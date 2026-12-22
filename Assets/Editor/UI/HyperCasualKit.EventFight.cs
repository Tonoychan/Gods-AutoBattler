using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The screen of the events that are one fight (phase 2 design board "Asura Boss Rush" and "Shiva's Tandava"), and what the
/// tower shares with it: the team strip and the Fight button. Prefab: Screens/EventFight.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Event Fight", priority = 46)]
    public static void RebuildEventFight()
    {
        var reg = Screens();
        BuildEventFight(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildEventFight(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.eventFight = SavePrefab<EventFightView>(MakeEventFight(reg.rewardTile), ScreenDir, "EventFight", overwrite);
    }

    /// <summary>"Your team", five faces and Change, 150 px over the bottom of a card; the Fight button under it.</summary>
    static (TeamStripView, Button, TextMeshProUGUI) TeamAndFight(Transform mid, string fightText)
    {
        var strip = NewUI("Team", mid);
        BottomStrip((RectTransform)strip.transform, 24, 146, 24, 84);
        var v = strip.AddComponent<TeamStripView>();
        var label = PText(strip.transform, "Label", "Your\nteam", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(0f, 0f), new Vector2(72f, 70f));
        label.lineSpacing = -18f;
        v.faces = new AvatarIconView[5];
        for (int i = 0; i < 5; i++)
        {
            var icon = NestItem(AvatarIconPrefab(), strip.transform, "Hero" + (i + 1));
            Pin((RectTransform)icon.transform, ML, new Vector2(70f + i * 76f, 0f), new Vector2(72f, 72f));
            v.faces[i] = icon.GetComponent<AvatarIconView>();
        }
        (v.change, _) = PButton(strip.transform, "Change", "Button_Teal", "Change", 28, MR, Vector2.zero, new Vector2(136f, 74f));
        var (fight, text) = PButton(mid, "Fight", "Button_Gold", fightText, 44, BL, Vector2.zero, new Vector2(300f, 110f));
        BottomStrip((RectTransform)fight.transform, 24, 22, 24, 110);
        return (v, fight, text);
    }

    static Image SunRays(Transform clip, Vector2 pos, float size)
    {
        var rays = NewUI("Rays", clip);
        Pin((RectTransform)rays.transform, TC, pos, new Vector2(size, size));
        var ri = AddImage(rays, ParchmentKit.S("Rays"), false);
        ri.color = new Color(1f, 1f, 1f, 0.16f);
        ri.raycastTarget = false;
        return ri;
    }

    static Image ArtImage(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        var a = AddImage(NewUI(name, parent), null, false);
        a.preserveAspect = true;
        a.raycastTarget = false;
        Pin(a.rectTransform, TC, pos, size);
        return a;
    }

    /// <summary>One line that gets smaller before it is cut.</summary>
    static TextMeshProUGUI Fit(TextMeshProUGUI t, float min)
    {
        t.enableAutoSizing = true;
        t.fontSizeMax = t.fontSize;
        t.fontSizeMin = min;
        return t;
    }

    static GameObject MakeEventFight(RewardTileView tile)
    {
        const float head = 116f, side = 20f, P = 24f, leftW = 580f, rightW = 520f, gap = 20f;
        var root = PRoot("EventFight");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<EventFightView>();
        v.tilePrefab = tile;
        var header = PHeader(root.transform, "Asura Boss Rush");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(760f, 76f);
        (v.tokens, v.tokensText) = TokenPill(root.transform);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-378f, -30f), new Vector2(400f, 58f));
        v.timer = PText(timer.transform, "Text", "New boss in 09:41:20", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ---------------------------------------------------------------- the enemy
        v.tint = SideColumn(panel.transform, "Enemy", ParchmentKit.Hex("9A2F2F"), 0f, 0f, P, P + leftW);
        var left = v.tint.transform;
        var clip = PClip(left, "Clip", 0f, 26f);
        SunRays(clip, new Vector2(0f, 200f), 1200f);
        v.boss = ArtImage(clip, "Boss", new Vector2(0f, -24f), new Vector2(520f, 460f));
        v.foes = new[]
        {
            ArtImage(clip, "Foe1", new Vector2(-185f, -30f), new Vector2(230f, 250f)), ArtImage(clip, "Foe2", new Vector2(185f, -30f), new Vector2(230f, 250f)),
            ArtImage(clip, "Foe3", new Vector2(0f, -20f), new Vector2(240f, 260f)), ArtImage(clip, "Foe4", new Vector2(-115f, -236f), new Vector2(260f, 270f)),
            ArtImage(clip, "Foe5", new Vector2(115f, -236f), new Vector2(260f, 270f)),
        };
        v.foeName = Fit(PText(left, "Name", "Hiranyakashipu", 52, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined), 30f);
        TopStrip(v.foeName.rectTransform, 16, 512, 16, 66);
        var rule = PImage(left, "Rule", "Card");
        CornerRadius(rule, 29f);
        rule.color = ParchmentKit.Hex("FFD877");
        TopStrip(rule.rectTransform, 44, 588, 44, 58);
        v.ruleBox = rule.gameObject;
        v.rule = Fit(PText(rule.transform, "Text", "Takes 30% more physical damage", 27, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black), 18f);
        Stretch(v.rule.rectTransform, 16, 2, 16, 4);
        v.about = PText(left, "About", "It can't be beaten. Deal all the damage you can in 20 rounds.", 25, Color.white, TextAlignmentOptions.Top, PFont.Black);
        TopStrip(v.about.rectTransform, 30, 660, 30, 100);
        v.about.textWrappingMode = TextWrappingModes.Normal;
        v.next = PText(left, "Next", "New enemies every Monday", 25, Color.white, TextAlignmentOptions.Center, PFont.Black);
        BottomStrip(v.next.rectTransform, 20, 26, 20, 38);
        v.coming = NewUI("Coming", left);
        BottomStrip((RectTransform)v.coming.transform, 24, 16, 24, 110);
        PText(v.coming.transform, "Label", "Next", 25, Color.white, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(4f, -20f), new Vector2(76f, 38f));
        v.comingFaces = new AvatarIconView[5];
        v.comingDays = new TMP_Text[5];
        for (int i = 0; i < 5; i++)
        {
            var icon = NestItem(AvatarIconPrefab(), v.coming.transform, "Boss" + (i + 1));
            Pin((RectTransform)icon.transform, TL, new Vector2(84f + i * 90f, 0f), new Vector2(76f, 76f));
            v.comingFaces[i] = icon.GetComponent<AvatarIconView>();
            v.comingDays[i] = PText(icon.transform, "Day", "Wed", 22, Color.white, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, -32f), new Vector2(90f, 30f));
            v.comingDays[i].maskable = false;   // under the icon's rounded mask
        }

        // ---------------------------------------------------------------- the tries / the best win
        var mid = SideColumn(panel.transform, "Result", ParchmentKit.Card, 0f, 1f, P + leftW + gap, -(P + rightW + gap)).transform;
        v.tryBox = NewUI("Tries", mid);
        TopStrip((RectTransform)v.tryBox.transform, 28, 14, 28, 150);
        PText(v.tryBox.transform, "Title", "Your tries today", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, Vector2.zero, new Vector2(400f, 50f));
        PText(v.tryBox.transform, "Hint", "The best one counts", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(0f, -8f), new Vector2(300f, 38f));
        v.tryBest = ParchmentKit.Hex("FFE3A0");
        v.tryBestLine = ParchmentKit.Hex("F2A623");
        v.tryUsed = ParchmentKit.Parchment;
        v.tryFree = Color.white;
        v.tryLine = ParchmentKit.Line;
        v.tryLines = new Image[3];
        v.tryBacks = new Image[3];
        v.tryNames = new TMP_Text[3];
        v.tryValues = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            var line = PImage(v.tryBox.transform, "Try" + (i + 1), "Card");
            CornerRadius(line, 20f);
            var rt = line.rectTransform;
            rt.anchorMin = new Vector2(i / 3f, 0f);
            rt.anchorMax = new Vector2((i + 1) / 3f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(i == 0 ? 0f : 6f, 0f);
            rt.offsetMax = new Vector2(i == 2 ? 0f : -6f, 92f);
            var fill = PImage(line.transform, "Fill", "Card");
            CornerRadius(fill, 16f);
            Stretch(fill.rectTransform, 4, 4, 4, 4);
            v.tryLines[i] = line;
            v.tryBacks[i] = fill;
            v.tryNames[i] = PText(fill.transform, "Name", $"Try {i + 1}", 21, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
            TopStrip(v.tryNames[i].rectTransform, 16, 6, 8, 30);
            v.tryValues[i] = Fit(PText(fill.transform, "Damage", "5,789", 34, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title), 22f);
            TopStrip(v.tryValues[i].rectTransform, 16, 34, 8, 44);
        }
        v.roundBox = NewUI("BestWin", mid);
        TopStrip((RectTransform)v.roundBox.transform, 28, 14, 28, 150);
        var ring = AddImage(NewUI("Ring", v.roundBox.transform), ParchmentKit.S("Circle"), false);
        Pin(ring.rectTransform, ML, Vector2.zero, new Vector2(146f, 146f));
        ring.color = ParchmentKit.Hex("FFD877");
        var disc = AddImage(NewUI("Disc", ring.transform), ParchmentKit.S("Circle"), false);
        Stretch(disc.rectTransform, 8, 8, 8, 8);
        disc.color = ParchmentKit.Hex("2B4C8C");
        v.rounds = PText(disc.transform, "Rounds", "13", 62, Color.white, TextAlignmentOptions.Center, PFont.Title, MC, new Vector2(0f, 12f), new Vector2(120f, 70f));
        PText(disc.transform, "Word", "rounds", 21, Color.white, TextAlignmentOptions.Center, PFont.Black, MC, new Vector2(0f, -34f), new Vector2(110f, 28f));
        v.best = PText(v.roundBox.transform, "Best", "Your best win", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.best.rectTransform, 172, 28, 0, 50);
        v.sub = Fit(PText(v.roundBox.transform, "Sub", "24% HP left, tried 6 times", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black), 18f);
        TopStrip(v.sub.rectTransform, 172, 80, 0, 38);

        // ---------------------------------------------------------------- the chests
        v.toNext = Fit(PText(mid, "ToNext", "Damage chests: 211 more for the next one", 26, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 18f);
        TopStrip(v.toNext.rectTransform, 28, 172, 28, 36);
        v.bar = PBar(mid, "Bar", "Bar_Fill_Gold", 5f);
        TopStrip((RectTransform)v.bar.transform, 28, 210, 28, 36);
        v.chestArt = new[] { GameIcon("Chest_Common"), GameIcon("Chest_Common"), GameIcon("Chest_Rare"), GameIcon("Chest_Epic"), GameIcon("Chest_Divine") };
        v.openChest = GameIcon("Chest_Common_Open");
        v.chests = ChestRow(mid, v.chestArt, 254f, 108f);
        var box = PImage(mid, "Inside", "Card");
        CornerRadius(box, 20f);
        box.color = ParchmentKit.Parchment;
        TopStrip(box.rectTransform, 24, 496, 24, 100);
        v.insideLabel = PText(box.transform, "Label", "In the 6,000 chest", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(20f, 0f), new Vector2(168f, 80f));
        v.insideLabel.textWrappingMode = TextWrappingModes.Normal;
        v.inside = TileRow(box.transform, "Tiles");
        Stretch(v.inside, 196, 8, 16, 8);
        v.last = Fit(PText(mid, "Last", "4,986 damage. Your best today!", 27, ParchmentKit.Hex("2C7A45"), TextAlignmentOptions.Center, PFont.Black), 18f);
        TopStrip(v.last.rectTransform, 20, 606, 20, 40);
        (v.team, v.fight, v.fightLabel) = TeamAndFight(mid, "Fight (3 left)");

        // ---------------------------------------------------------------- the board
        var right = SideColumn(panel.transform, "Board", ParchmentKit.Hex("E6D3B4"), 1f, 1f, -(P + rightW), -P).transform;
        v.boardTitle = PText(right, "Title", "This week", 38, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
        TopStrip(v.boardTitle.rectTransform, 18, 14, 18, 52);
        v.boardSub = PText(right, "Sub", "Best try of each day, added up", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        TopStrip(v.boardSub.rectTransform, 18, 64, 18, 32);
        v.rows = VerticalScroll(right, "Rows", 18, 108, 18, 208, out _);
        var vl = v.rows.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 8f;
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        v.rowTemplate = MakeBoardRow(v.rows);
        v.rowTemplate.gameObject.SetActive(false);
        v.emptyBoard = PText(right, "Empty", "Nobody is on the board yet.\nBe the first!", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.emptyBoard.rectTransform, 18, 108, 18, 208);
        v.mine = MakeBoardRow(right);
        BottomStrip((RectTransform)v.mine.transform, 18, 114, 18, 72);
        (v.rankRewards, _) = PButton(right, "RankRewards", "Button_Teal", "Rank rewards", 32, BC, new Vector2(0f, 18f), new Vector2(rightW - 36f, 84f));

        v.callout = PCallout(root.transform);
        return root;
    }

    /// <summary>A card the height of the panel, between two anchors.</summary>
    static Image SideColumn(Transform panel, string name, Color color, float ax0, float ax1, float l, float r)
    {
        const float P = 24f;
        var c = PImage(panel, name, "Card");
        CornerRadius(c, 26f);
        c.color = color;
        c.rectTransform.anchorMin = new Vector2(ax0, 0f);
        c.rectTransform.anchorMax = new Vector2(ax1, 1f);
        c.rectTransform.offsetMin = new Vector2(l, P);
        c.rectTransform.offsetMax = new Vector2(r, -P);
        return c;
    }
}
