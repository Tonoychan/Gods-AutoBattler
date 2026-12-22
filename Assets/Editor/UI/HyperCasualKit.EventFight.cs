using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The screen of the events that are one fight (Boss Rush, Tandava), in Power Surge's look. Prefab: Screens/EventFight.</summary>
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

    static GameObject MakeEventFight(RewardTileView tile)
    {
        const float head = 116f, side = 20f, P = 24f, leftW = 560f, rightW = 600f, gap = 20f;
        var root = PRoot("EventFight");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<EventFightView>();
        v.tilePrefab = tile;
        var header = PHeader(root.transform, "Asura Boss Rush");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(900f, 76f);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-28f, -30f), new Vector2(430f, 58f));
        v.timer = PText(timer.transform, "Text", "New boss in 09:41:20", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        Image Column(string name, Color color, float ax0, float ax1, float l, float r)
        {
            var c = PImage(panel.transform, name, "Card");
            CornerRadius(c, 26f);
            c.color = color;
            c.rectTransform.anchorMin = new Vector2(ax0, 0f);
            c.rectTransform.anchorMax = new Vector2(ax1, 1f);
            c.rectTransform.offsetMin = new Vector2(l, P);
            c.rectTransform.offsetMax = new Vector2(r, -P);
            return c;
        }
        Image Art(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var a = AddImage(NewUI(name, parent), null, false);
            a.preserveAspect = true;
            a.raycastTarget = false;
            Pin(a.rectTransform, TC, pos, size);
            return a;
        }

        // ---------------------------------------------------------------- the enemy
        v.tint = Column("Enemy", ParchmentKit.Hex("9A2F2F"), 0f, 0f, P, P + leftW);
        var left = v.tint.transform;
        var clip = PClip(left, "Clip", 0f, 26f);
        var rays = NewUI("Rays", clip);
        Pin((RectTransform)rays.transform, TC, new Vector2(0f, 250f), new Vector2(1100f, 1100f));
        var ri = AddImage(rays, ParchmentKit.S("Rays"), false);
        ri.color = new Color(1f, 1f, 1f, 0.16f);
        ri.raycastTarget = false;
        v.boss = Art(clip, "Boss", new Vector2(0f, -30f), new Vector2(500f, 480f));
        v.foes = new[]
        {
            Art(clip, "Foe1", new Vector2(-170f, -40f), new Vector2(230f, 250f)), Art(clip, "Foe2", new Vector2(170f, -40f), new Vector2(230f, 250f)),
            Art(clip, "Foe3", new Vector2(0f, -60f), new Vector2(240f, 260f)), Art(clip, "Foe4", new Vector2(-105f, -240f), new Vector2(250f, 270f)),
            Art(clip, "Foe5", new Vector2(105f, -240f), new Vector2(250f, 270f)),
        };
        v.foeName = PText(left, "Name", "Kumbhakarna", 44, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        TopStrip(v.foeName.rectTransform, 16, 522, 16, 58);
        v.foeName.enableAutoSizing = true;
        v.foeName.fontSizeMin = 28f;
        v.foeName.fontSizeMax = 44f;
        v.foeLevel = PText(left, "Level", "Level 40", 27, Color.white, TextAlignmentOptions.Center, PFont.Black);
        TopStrip(v.foeLevel.rectTransform, 16, 578, 16, 36);
        var rule = PImage(left, "Rule", "Card");
        CornerRadius(rule, 18f);
        rule.color = ParchmentKit.Hex("FFD877");
        TopStrip(rule.rectTransform, 28, 626, 28, 64);
        v.ruleBox = rule.gameObject;
        v.rule = PText(rule.transform, "Text", "Takes 30% more magical damage", 26, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.rule.rectTransform, 12, 2, 12, 4);
        v.rule.enableAutoSizing = true;
        v.rule.fontSizeMin = 18f;
        v.rule.fontSizeMax = 26f;
        v.about = PText(left, "About", "It can't be beaten: deal as much damage as you can in 20 rounds.", 25, Color.white, TextAlignmentOptions.Top, PFont.Black);
        TopStrip(v.about.rectTransform, 30, 704, 30, 104);
        v.about.textWrappingMode = TextWrappingModes.Normal;
        v.next = PText(left, "Next", "Tomorrow: Surtr", 25, Color.white, TextAlignmentOptions.Center, PFont.Black);
        BottomStrip(v.next.rectTransform, 20, 18, 20, 38);

        // ---------------------------------------------------------------- the result and Fight
        var mid = Column("Result", ParchmentKit.Card, 0f, 1f, P + leftW + gap, -(P + rightW + gap)).transform;
        v.best = PText(mid, "Best", "Best today: 4,986 damage", 40, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.best.rectTransform, 28, 18, 28, 56);
        v.best.enableAutoSizing = true;
        v.best.fontSizeMin = 24f;
        v.best.fontSizeMax = 40f;
        v.toNext = PText(mid, "ToNext", "Next chest: 6,000", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.toNext.rectTransform, 28, 76, 28, 36);
        v.bar = PBar(mid, "Bar", "Bar_Fill_Gold", 5f);
        TopStrip((RectTransform)v.bar.transform, 28, 130, 28, 42);
        v.chestArt = new[] { GameIcon("Chest_Common"), GameIcon("Chest_Common"), GameIcon("Chest_Rare"), GameIcon("Chest_Epic"), GameIcon("Chest_Divine") };
        v.openChest = GameIcon("Chest_Common_Open");
        v.chests = ChestRow(mid, v.chestArt);
        var box = PImage(mid, "Inside", "Card");
        CornerRadius(box, 20f);
        box.color = ParchmentKit.Parchment;
        BottomStrip(box.rectTransform, 24, 192, 24, 166);
        v.insideLabel = PText(box.transform, "Label", "Inside the chest for 6,000", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.insideLabel.rectTransform, 20, 10, 20, 34);
        v.inside = TileRow(box.transform, "Tiles");
        Stretch(v.inside, 20, 54, 20, 16);
        v.last = PText(mid, "Last", "4,986 damage. Your best today!", 27, ParchmentKit.Hex("2C7A45"), TextAlignmentOptions.Center, PFont.Black);
        BottomStrip(v.last.rectTransform, 20, 142, 20, 40);
        (v.team, _) = PButton(mid, "Team", "Button_Teal", "Team", 34, BL, new Vector2(24f, 24f), new Vector2(190f, 104f));
        Button fight;
        (fight, v.fightLabel) = PButton(mid, "Fight", "Button_Gold", "Fight (3 left)", 40, BR, new Vector2(-24f, 24f), new Vector2(300f, 104f));
        v.fight = fight;
        var frt = (RectTransform)fight.transform;   // the rest of the width
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = new Vector2(1f, 0f);
        frt.offsetMin = new Vector2(230f, 24f);
        frt.offsetMax = new Vector2(-24f, 128f);

        // ---------------------------------------------------------------- the board
        var right = Column("Board", ParchmentKit.Hex("E6D3B4"), 1f, 1f, -(P + rightW), -P).transform;
        v.boardTitle = PText(right, "Title", "Best players", 36, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
        TopStrip(v.boardTitle.rectTransform, 18, 18, 18, 60);
        v.rows = VerticalScroll(right, "Rows", 18, 98, 18, 208, out _);
        var vl = v.rows.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 8f;
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        v.rowTemplate = MakeBoardRow(v.rows);
        v.mine = MakeBoardRow(right);
        foreach (var r in new[] { v.rowTemplate, v.mine })   // "3 rounds, 96.6% HP" needs room
        {
            r.score.rectTransform.sizeDelta = new Vector2(270f, 48f);
            r.score.fontSize = 24f;
            r.title.rectTransform.offsetMax = new Vector2(-296f, r.title.rectTransform.offsetMax.y);
        }
        v.rowTemplate.gameObject.SetActive(false);
        v.emptyBoard = PText(right, "Empty", "Nobody is on the board yet.\nBe the first!", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.emptyBoard.rectTransform, 18, 98, 18, 208);
        BottomStrip((RectTransform)v.mine.transform, 18, 114, 18, 72);
        (v.rankRewards, _) = PButton(right, "RankRewards", "Button_Teal", "Rank rewards", 32, BC, new Vector2(0f, 18f), new Vector2(564f, 84f));

        v.callout = PCallout(root.transform);
        return root;
    }
}
