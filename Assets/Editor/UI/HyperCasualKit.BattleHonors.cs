using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Battle Honors screen (phase 3 design board). Prefab: Screens/BattleHonors.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Battle Honors", priority = 46)]
    public static void RebuildBattleHonors()
    {
        var reg = Screens();
        BuildBattleHonors(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildBattleHonors(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.battleHonors = SavePrefab<BattleHonorsView>(MakeBattleHonors(reg.rewardTile), ScreenDir, "BattleHonors", overwrite);
    }

    static GameObject MakeBattleHonors(RewardTileView tile)
    {
        const float head = 116f, side = 20f, P = 24f, leftW = 600f, rightW = 520f, gap = 20f;
        var red = ParchmentKit.Hex("B4532A");
        var green = ParchmentKit.Hex("1F6135");
        var root = PRoot("BattleHonors");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<BattleHonorsView>();
        v.tilePrefab = tile;
        var header = PHeader(root.transform, "Battle Honors");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(760f, 76f);
        (v.tokens, v.tokensText) = TokenPill(root.transform);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-378f, -30f), new Vector2(340f, 58f));
        v.timer = PText(timer.transform, "Text", "Ends in 1d 14h", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ---------------------------------------------------------------- what gives points
        var left = SideColumn(panel.transform, "Items", red, 0f, 0f, P, P + leftW).transform;
        TopStrip(PText(left, "Title", "Win fights on the map", 40, Color.white, TextAlignmentOptions.Center, PFont.Title).rectTransform, 20, 18, 20, 54);
        v.items = new BattleHonorsView.ItemRow[5];
        for (int i = 0; i < v.items.Length; i++)
        {
            var row = PImage(left, "Item" + (i + 1), "Card");
            CornerRadius(row, 20f);
            row.color = ParchmentKit.Card;
            TopStrip(row.rectTransform, 20, 86 + i * 130, 20, 118);
            var icon = PImage(row.transform, "Icon", "Card", ML, new Vector2(18f, 0f), new Vector2(84f, 84f));
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            var text = Fit(PText(row.transform, "Text", "Castle attack won", 29, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 20f);
            TopStrip(text.rectTransform, 120, 20, 150, 42);
            var sub = PText(row.transform, "Sub", "Any castle", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
            TopStrip(sub.rectTransform, 120, 62, 150, 34);
            var pts = PText(row.transform, "Points", "+100", 44, green, TextAlignmentOptions.Right, PFont.Title, MR, new Vector2(-22f, 0f), new Vector2(140f, 70f));
            v.items[i] = new BattleHonorsView.ItemRow { root = row.gameObject, icon = icon, text = text, sub = sub, points = pts };
        }
        v.icons = ActivityIcons();
        var weak = PImage(left, "Weak", "Card");
        CornerRadius(weak, 18f);
        weak.color = ParchmentKit.Hex("FFD877");
        BottomStrip(weak.rectTransform, 20, 20, 20, 116);
        v.weak = Fit(PText(weak.transform, "Text", "Attacks on much weaker castles (under 70% of your power) give 25% of the points.", 24, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 18f);
        v.weak.textWrappingMode = TextWrappingModes.Normal;
        Stretch(v.weak.rectTransform, 20, 8, 20, 10);

        // ---------------------------------------------------------------- the points
        var mid = SideColumn(panel.transform, "Chests", ParchmentKit.Card, 0f, 1f, P + leftW + gap, -(P + rightW + gap)).transform;
        v.points = PText(mid, "Points", "640 points", 52, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.points.rectTransform, 28, 16, 290, 62);
        v.toNext = PText(mid, "ToNext", "360 to the next chest", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.toNext.rectTransform, 28, 76, 28, 36);
        var place = PImage(mid, "Place", "Card", TR, new Vector2(-28f, -28f), new Vector2(250f, 60f));
        CornerRadius(place, 30f);
        place.color = ParchmentKit.Hex("E6D3B4");
        v.place = Fit(PText(place.transform, "Text", "Your place: #14", 27, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black), 18f);
        Stretch(v.place.rectTransform, 14, 0, 14, 3);
        v.bar = PBar(mid, "Bar", "Bar_Fill_Gold", 5f);
        TopStrip((RectTransform)v.bar.transform, 28, 122, 28, 40);
        v.chestArt = new[] { GameIcon("Chest_Common"), GameIcon("Chest_Common"), GameIcon("Chest_Rare"), GameIcon("Chest_Epic"), GameIcon("Chest_Divine") };
        v.openChest = GameIcon("Chest_Common_Open");
        v.chests = ChestRow(mid, v.chestArt, 172f, 130f);
        var box = PImage(mid, "Inside", "Card");
        CornerRadius(box, 20f);
        box.color = ParchmentKit.Parchment;
        BottomStrip(box.rectTransform, 24, 296, 24, 124);
        v.insideLabel = PText(box.transform, "Label", "In the 1,000 chest", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(20f, 0f), new Vector2(170f, 90f));
        v.insideLabel.textWrappingMode = TextWrappingModes.Normal;
        v.inside = TileRow(box.transform, "Tiles");
        Stretch(v.inside, 200, 8, 16, 8);
        var log = PImage(mid, "Fights", "Card");
        CornerRadius(log, 20f);
        log.color = ParchmentKit.Parchment;
        BottomStrip(log.rectTransform, 24, 148, 24, 134);
        TopStrip(PText(log.transform, "Title", "Your last fights", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black).rectTransform, 20, 8, 20, 34);
        v.fights = new TMP_Text[2];
        v.fightPoints = new TMP_Text[2];
        for (int i = 0; i < 2; i++)
        {
            v.fights[i] = Fit(PText(log.transform, "Fight" + (i + 1), "Isha's castle, much weaker", 26, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 18f);
            TopStrip(v.fights[i].rectTransform, 20, 44 + i * 40, 140, 38);
            v.fightPoints[i] = PText(log.transform, "Points" + (i + 1), "+25", 27, green, TextAlignmentOptions.Right, PFont.Black);
            TopStrip(v.fightPoints[i].rectTransform, 400, 44 + i * 40, 20, 38);
        }
        v.noFights = PText(log.transform, "None", "Your last fights show here.", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.noFights.rectTransform, 20, 44, 20, 8);
        (v.toMap, _) = PButton(mid, "ToMap", "Button_Gold", "Go to the map", 44, BL, Vector2.zero, new Vector2(300f, 110f));
        BottomStrip((RectTransform)v.toMap.transform, 24, 22, 24, 110);

        // ---------------------------------------------------------------- the boards
        var right = SideColumn(panel.transform, "Board", ParchmentKit.Hex("E6D3B4"), 1f, 1f, -(P + rightW), -P).transform;
        v.tabOn = red;
        v.tabOff = ParchmentKit.Card;
        v.tabOffText = ParchmentKit.Ink;
        (Button, Image, TMP_Text) BoardTab(string name, float x)
        {
            var b = PImage(right, name + "Tab", "Card", TL, new Vector2(x, -18f), new Vector2(236f, 68f), true);
            CornerRadius(b, 18f);
            var l = PText(b.transform, "Label", name, 29, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            Stretch(l.rectTransform, 6, 0, 6, 3);
            return (PTap(b.gameObject, b, l, 1.02f), b, l);
        }
        (v.playersTab, v.playersBack, v.playersLabel) = BoardTab("Players", 18f);
        (v.alliancesTab, v.alliancesBack, v.alliancesLabel) = BoardTab("Alliances", 266f);
        v.rows = VerticalScroll(right, "Rows", 18, 98, 18, 218, out _);
        var vl = v.rows.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 8f;
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        v.rowTemplate = MakeBoardRow(v.rows);
        v.rowTemplate.gameObject.SetActive(false);
        v.emptyBoard = PText(right, "Empty", "Nobody has points yet.\nBe the first!", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.emptyBoard.rectTransform, 18, 98, 18, 218);
        v.mine = MakeBoardRow(right);
        BottomStrip((RectTransform)v.mine.transform, 18, 114, 18, 72);
        var note = PImage(right, "Note", "Card");
        CornerRadius(note, 18f);
        note.color = ParchmentKit.Hex("FFD877");
        BottomStrip(note.rectTransform, 18, 114, 18, 96);
        v.noteBox = note.gameObject;
        v.note = Fit(PText(note.transform, "Text", "You took part with [AAA] Lotus Guard. Your points only count while you are with them.", 23, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 16f);
        v.note.textWrappingMode = TextWrappingModes.Normal;
        Stretch(v.note.rectTransform, 16, 6, 16, 8);
        (v.rankRewards, _) = PButton(right, "RankRewards", "Button_Teal", "Rank rewards", 32, BC, new Vector2(0f, 18f), new Vector2(rightW - 36f, 84f));

        v.callout = PCallout(root.transform);
        return root;
    }
}
