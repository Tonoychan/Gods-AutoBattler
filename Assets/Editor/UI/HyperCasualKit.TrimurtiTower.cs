using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Trial of the Trimurti (phase 2 design board). Prefab: Screens/TrimurtiTower.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Trimurti Tower", priority = 46)]
    public static void RebuildTrimurtiTower()
    {
        var reg = Screens();
        BuildTrimurtiTower(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildTrimurtiTower(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.trimurtiTower = SavePrefab<TrimurtiTowerView>(MakeTrimurtiTower(reg.rewardTile), ScreenDir, "TrimurtiTower", overwrite);
    }

    static GameObject MakeTrimurtiTower(RewardTileView tile)
    {
        const float P = 24f, leftW = 580f, rightW = 560f, gap = 20f;
        var root = PRoot("TrimurtiTower");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<TrimurtiTowerView>();
        v.tilePrefab = tile;
        var header = PHeader(root.transform, "Trial of the Trimurti");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(900f, 76f);
        (v.tokens, v.tokensText) = TokenPill(root.transform);
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, 20, 116, 20, 20);

        // ---------------------------------------------------------------- the tower
        v.wonText = ParchmentKit.Hex("2C7A45");
        v.lostText = ParchmentKit.Hex("A8322A");
        v.nowBack = ParchmentKit.Hex("FFE3A0");
        v.nowLine = ParchmentKit.Hex("F2A623");
        v.wonBack = ParchmentKit.Hex("D3EBD5");
        v.otherBack = ParchmentKit.Card;
        v.otherLine = ParchmentKit.Line;
        v.bossLine = ParchmentKit.Hex("8A6A4C");
        var left = SideColumn(panel.transform, "Tower", ParchmentKit.Hex("C9A57C"), 0f, 0f, P, P + leftW).transform;
        v.floors = new TrimurtiTowerView.Floor[7];
        for (int i = 0; i < 7; i++)
        {
            var line = PImage(left, "Floor" + (i + 1), "Card");
            CornerRadius(line, 20f);
            var rt = line.rectTransform;   // seven equal rows, whatever the height
            rt.anchorMin = new Vector2(0f, 1f - (i + 1) / 7f);
            rt.anchorMax = new Vector2(1f, 1f - i / 7f);
            rt.offsetMin = new Vector2(16f, i == 6 ? 16f : 4f);
            rt.offsetMax = new Vector2(-16f, i == 0 ? -16f : -4f);
            var back = PImage(line.transform, "Fill", "Card");
            CornerRadius(back, 15f);
            Stretch(back.rectTransform, 5, 5, 5, 5);
            var f = new TrimurtiTowerView.Floor { root = line.gameObject, line = line, back = back };
            f.number = PText(back.transform, "Number", "17", 46, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(18f, 0f), new Vector2(66f, 60f));
            var star = PImage(back.transform, "Boss", "Star", ML, new Vector2(80f, 0f), new Vector2(40f, 40f));
            star.type = Image.Type.Simple;
            star.preserveAspect = true;
            f.boss = star.gameObject;
            f.you = PText(back.transform, "You", "You", 22, ParchmentKit.Hex("8A5200"), TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(76f, 0f), new Vector2(50f, 34f));
            f.foes = new AvatarIconView[5];
            for (int k = 0; k < 5; k++)
            {
                var icon = NestItem(AvatarIconPrefab(), back.transform, "Foe" + (k + 1));
                Pin((RectTransform)icon.transform, MR, new Vector2(-14f - (4 - k) * 78f, 0f), new Vector2(72f, 72f));
                f.foes[k] = icon.GetComponent<AvatarIconView>();
            }
            var won = PText(back.transform, "Won", "Won", 28, ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-24f, 0f), new Vector2(160f, 44f));
            f.won = won.gameObject;
            v.floors[i] = f;
        }

        // ---------------------------------------------------------------- the next floor
        var mid = SideColumn(panel.transform, "Next", ParchmentKit.Card, 0f, 1f, P + leftW + gap, -(P + rightW + gap)).transform;
        v.arena = PImage(mid, "Arena", "Card");
        CornerRadius(v.arena, 22f);
        v.arena.color = ParchmentKit.Hex("6A4FA0");
        TopStrip(v.arena.rectTransform, 24, 22, 24, 356);
        var clip = PClip(v.arena.transform, "Clip", 0f, 22f);
        SunRays(clip, new Vector2(0f, 500f), 1300f);
        v.foes = new Image[5];
        var row = TileRow(clip, "Foes");
        Stretch(row, 12, 74, 12, 44);
        var hl = row.GetComponent<HorizontalLayoutGroup>();
        hl.childAlignment = TextAnchor.LowerCenter;
        hl.spacing = 6f;
        hl.childControlWidth = hl.childControlHeight = true;
        for (int i = 0; i < 5; i++)
        {
            var art = AddImage(NewUI("Foe" + (i + 1), row), null, false);
            art.preserveAspect = true;
            art.raycastTarget = false;
            var le = art.gameObject.AddComponent<LayoutElement>();   // five fit the narrowest screen, fewer keep their size
            le.preferredWidth = 190f;
            le.preferredHeight = 238f;
            v.foes[i] = art;
        }
        v.floorTitle = Fit(PText(v.arena.transform, "Title", "Floor 17", 50, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined), 26f);
        TopStrip(v.floorTitle.rectTransform, 24, 10, 456, 62);
        var pill = PImage(v.arena.transform, "Twist", "Card", TR, new Vector2(-16f, -14f), new Vector2(430f, 54f));
        CornerRadius(pill, 25f);
        pill.color = ParchmentKit.Hex("FFD877");
        v.twist = Fit(PText(pill.transform, "Text", "Brahma: one more enemy", 25, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black), 16f);
        Stretch(v.twist.rectTransform, 12, 0, 12, 3);
        v.level = PText(v.arena.transform, "Level", "Level 24", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        BottomStrip(v.level.rectTransform, 20, 8, 20, 36);

        PText(mid, "FirstWin", "First win", 28, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(28f, -410f), new Vector2(130f, 50f));
        v.firstWin = TileRow(mid, "FirstTiles");
        Pin(v.firstWin, TL, new Vector2(164f, -390f), new Vector2(330f, 92f));
        var free = PText(mid, "Free", "Tries are free, and you never fall back.", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(free.rectTransform, 490, 392, 20, 88);
        free.textWrappingMode = TextWrappingModes.Normal;
        Fit(free, 17f);
        var boss = PImage(mid, "Boss", "Card");
        CornerRadius(boss, 20f);
        boss.color = ParchmentKit.Parchment;
        TopStrip(boss.rectTransform, 24, 496, 24, 98);
        v.bossBox = boss.gameObject;
        var mark = PImage(boss.transform, "Star", "Star", ML, new Vector2(20f, 0f), new Vector2(44f, 44f));
        mark.type = Image.Type.Simple;
        mark.preserveAspect = true;
        v.bossText = Fit(PText(boss.transform, "Text", "Boss on floor 20", 28, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 18f);
        Stretch(v.bossText.rectTransform, 78, 0, 220, 2);
        v.bossWin = TileRow(boss.transform, "Tiles");
        v.bossWin.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
        Pin(v.bossWin, MR, new Vector2(-16f, 0f), new Vector2(200f, 84f));
        v.last = Fit(PText(mid, "Last", "Floor 16 is yours!", 27, ParchmentKit.Hex("2C7A45"), TextAlignmentOptions.Center, PFont.Black), 18f);
        TopStrip(v.last.rectTransform, 20, 604, 20, 40);
        (v.team, v.fight, v.fightLabel) = TeamAndFight(mid, "Fight floor 17");

        // ---------------------------------------------------------------- the three sections
        var right = SideColumn(panel.transform, "Side", Color.clear, 1f, 1f, -(P + rightW), -P);
        right.enabled = false;
        v.sections = new TrimurtiTowerView.Section[3];
        for (int i = 0; i < 3; i++)
        {
            var card = PImage(right.transform, "Section" + (i + 1), "Card");
            CornerRadius(card, 22f);
            card.color = ParchmentKit.Card;
            TopStrip(card.rectTransform, 0, i * 138f, 0, 126);
            var c = new TrimurtiTowerView.Section { root = card.gameObject };
            var icon = NestItem(AvatarIconPrefab(), card.transform, "God");
            Pin((RectTransform)icon.transform, ML, new Vector2(12f, 0f), new Vector2(102f, 102f));
            c.face = icon.GetComponent<AvatarIconView>();
            c.title = PText(card.transform, "Name", "Brahma", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(130f, -8f), new Vector2(220f, 42f));
            c.range = PText(card.transform, "Range", "1-30", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-20f, -12f), new Vector2(110f, 34f));
            var lockIcon = AddImage(NewUI("Lock", card.transform), UiTheme.Instance.lockIcon, false);
            Pin(lockIcon.rectTransform, TR, new Vector2(-112f, -14f), new Vector2(28f, 30f));
            lockIcon.raycastTarget = false;
            lockIcon.color = ParchmentKit.InkSoft;
            c.lockIcon = lockIcon;
            c.locked = lockIcon.gameObject;
            c.text = Fit(PText(card.transform, "Text", "One more enemy on every floor", 23, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 16f);
            TopStrip(c.text.rectTransform, 130, 50, 18, 32);
            c.bar = PBar(card.transform, "Bar", "Bar_Fill_Green", 4f);
            BottomStrip((RectTransform)c.bar.transform, 130, 12, 20, 28);
            c.count = PText(c.bar.transform, "Count", "16 / 30", 20, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
            Stretch(c.count.rectTransform, 0, 0, 0, 2);
            v.sections[i] = c;
        }

        // ---------------------------------------------------------------- the week
        var week = PImage(right.transform, "Week", "Card");
        CornerRadius(week, 26f);
        week.color = ParchmentKit.Hex("E6D3B4");
        Stretch(week.rectTransform, 0, 418, 0, 0);
        PText(week.transform, "Title", "This week", 36, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(24f, -16f), new Vector2(260f, 50f));
        var timer = PImage(week.transform, "Reset", "Pill_Dark", TR, new Vector2(-20f, -18f), new Vector2(190f, 48f));
        v.reset = PText(timer.transform, "Text", "5d 10h", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.reset.rectTransform, 6, 0, 6, 3);
        v.climbed = PText(week.transform, "Climbed", "7 floors climbed. Resets on Monday; your floor stays.", 24, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black);
        TopStrip(v.climbed.rectTransform, 24, 76, 20, 64);
        v.climbed.textWrappingMode = TextWrappingModes.Normal;
        v.bar = PBar(week.transform, "Bar", "Bar_Fill_Gold", 5f);
        TopStrip((RectTransform)v.bar.transform, 24, 146, 24, 36);
        v.barText = PText(v.bar.transform, "Text", "7 / 20", 23, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.barText.rectTransform, 0, 0, 0, 2);
        v.chests = new TrimurtiTowerView.Chest[3];
        string[] arts = { "Chest_Common", "Chest_Rare", "Chest_Divine" };
        for (int i = 0; i < 3; i++)
        {
            var cell = NewUI("Chest" + (i + 1), week.transform);
            var rt = (RectTransform)cell.transform;
            rt.anchorMin = new Vector2(i / 3f, 1f);
            rt.anchorMax = new Vector2((i + 1) / 3f, 1f);
            rt.offsetMin = new Vector2(8f, -458f);
            rt.offsetMax = new Vector2(-8f, -194f);
            var hit = cell.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0.001f);
            var c = new TrimurtiTowerView.Chest { root = cell, tap = PTap(cell, hit, null, 1.03f), closed = GameIcon(arts[i]), open = GameIcon(arts[i] + "_Open") };
            c.art = AddImage(NewUI("Art", cell.transform), c.closed, false);
            c.art.preserveAspect = true;
            c.art.raycastTarget = false;
            TopStrip(c.art.rectTransform, 4, 0, 4, 124);
            c.label = PText(cell.transform, "Label", $"{(i == 0 ? 3 : i * 10)} floors", 25, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
            TopStrip(c.label.rectTransform, 0, 126, 0, 38);
            c.state = PText(cell.transform, "State", "Claimed", 24, ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Center, PFont.Black);
            TopStrip(c.state.rectTransform, 0, 170, 0, 60);
            (c.claim, _) = PButton(cell.transform, "Claim", "Button_Gold", "Claim", 27, TC, new Vector2(0f, -168f), new Vector2(136f, 72f));
            v.chests[i] = c;
        }
        v.callout = PCallout(root.transform);
        return root;
    }
}
