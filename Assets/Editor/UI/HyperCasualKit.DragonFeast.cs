using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Dragon Feast screen, the page after an attack and the banner on the World Map (phase 6 design board). Prefabs: Screens/DragonFeast,
/// Screens/DragonResult.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Dragon Feast", priority = 46)]
    public static void RebuildDragonFeast()
    {
        var reg = Screens();
        BuildDragonFeast(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildDragonFeast(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.dragonFeast = SavePrefab<DragonFeastView>(MakeDragonFeast(reg.rewardTile), ScreenDir, "DragonFeast", overwrite);
        reg.dragonResult = SavePrefab<DragonResultView>(MakeDragonResult(reg.rewardTile), ScreenDir, "DragonResult", overwrite);
    }

    static readonly Color DragonNight = ParchmentKit.Hex("23304F"), DragonDeep = ParchmentKit.Hex("18223A"), DragonPale = ParchmentKit.Hex("CFD9F0"), DragonGold = ParchmentKit.Hex("FFD877");

    static DragonBannerView MakeDragonBanner(Transform root)
    {
        var box = PImage(root, "Dragon", "Card", TC, new Vector2(0f, -88f), new Vector2(880f, 100f));
        CornerRadius(box, 24f);
        box.color = DragonNight;
        var v = box.gameObject.AddComponent<DragonBannerView>();
        v.title = Fit(PText(box.transform, "Title", "Vritra is here!", 32, Color.white, TextAlignmentOptions.Left, PFont.Title), 20f);
        TopStrip(v.title.rectTransform, 28, 8, 480, 44);
        v.clock = Fit(PText(box.transform, "Clock", "Flies away in 41:20", 27, DragonGold, TextAlignmentOptions.Right, PFont.Black), 18f);
        TopStrip(v.clock.rectTransform, 410, 8, 196, 44);
        v.left = Fit(PText(box.transform, "Left", "2 of 5 attacks left, your best: 4,562", 24, Color.white, TextAlignmentOptions.Left, PFont.Black), 16f);
        BottomStrip(v.left.rectTransform, 28, 10, 196, 36);
        foreach (var g in box.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;   // the map under it stays tappable, but for the button
        (v.go, _) = PButton(box.transform, "Go", "Button_Gold", "Go to it", 28, MR, new Vector2(-14f, 0f), new Vector2(166f, 74f));
        box.gameObject.SetActive(false);
        return v;
    }

    static GameObject MakeDragonFeast(RewardTileView tile)
    {
        const float head = 116f, side = 20f, P = 24f, leftW = 640f, rightW = 520f, gap = 20f;
        var root = PRoot("DragonFeast");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<DragonFeastView>();
        v.tilePrefab = tile;
        var header = PHeader(root.transform, "Dragon Feast");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(760f, 76f);
        (v.tokens, v.tokensText) = TokenPill(root.transform);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-378f, -30f), new Vector2(360f, 58f));
        v.timer = Fit(PText(timer.transform, "Text", "Flies away in 41:20", 26, Color.white, TextAlignmentOptions.Center, PFont.Black), 18f);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ---------------------------------------------------------------- the dragon
        var left = SideColumn(panel.transform, "Dragon", DragonNight, 0f, 0f, P, P + leftW).transform;
        var clip = PClip(left, "Clip", 0f, 26f);
        PIcon(clip, "Glow", Baked("Fx_Glow", SummonArt.Glow), MC, new Vector2(0f, 130f), 820f, new Color(0.45f, 0.65f, 1f, 0.6f)).raycastTarget = false;
        v.dragon = AddImage(NewUI("Art", clip), null, false);
        v.dragon.preserveAspect = true;
        v.dragon.raycastTarget = false;
        Pin(v.dragon.rectTransform, TC, new Vector2(0f, -20f), new Vector2(580f, 480f));
        v.dragon.enabled = false;   // no white box until the server has said which dragon
        v.dragonName = Fit(PText(left, "Name", "Vritra", 48, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined), 30f);
        BottomStrip(v.dragonName.rectTransform, 24, 302, 24, 62);
        var box = PImage(left, "Skill", "Card");
        CornerRadius(box, 20f);
        box.color = DragonDeep;
        BottomStrip(box.rectTransform, 22, 150, 22, 144);
        v.skill = Fit(PText(box.transform, "Text", "Drought Coil: 30% chance each round.", 24, DragonPale, TextAlignmentOptions.Left, PFont.Black), 15f);
        v.skill.textWrappingMode = TextWrappingModes.Normal;
        Stretch(v.skill.rectTransform, 22, 8, 22, 10);
        (v.go, v.goLabel) = PButton(left, "Go", "Button_Gold", "Go to the dragon", 44, BL, Vector2.zero, new Vector2(300f, 110f));
        BottomStrip((RectTransform)v.go.transform, 24, 22, 24, 110);

        // ---------------------------------------------------------------- the attacks, the chests
        var midGo = NewUI("Middle", panel.transform);
        Stretch((RectTransform)midGo.transform, P + leftW + gap, P, P + rightW + gap, P);
        var mid = midGo.transform;
        TopStrip(PText(mid, "Title", "Your attacks", 40, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 6, 0, 200, 50);
        v.left = PText(mid, "Left", "2 left", 28, ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Right, PFont.Black);
        TopStrip(v.left.rectTransform, 300, 4, 6, 44);
        v.attackOff = ParchmentKit.Card;
        v.attackBest = DragonGold;
        v.attacks = new DragonFeastView.Attack[5];
        for (int i = 0; i < 5; i++)
        {
            var b = PImage(mid, "Attack" + (i + 1), "Card", TL, Vector2.zero, new Vector2(100f, 170f));
            CornerRadius(b, 20f);
            b.color = v.attackOff;
            var rt = b.rectTransform;
            rt.anchorMin = new Vector2(i / 5f, 1f);
            rt.anchorMax = new Vector2((i + 1) / 5f, 1f);
            rt.offsetMin = new Vector2(5f, -230f);
            rt.offsetMax = new Vector2(-5f, -58f);
            var face = BrawlFace(b.transform, "Face", TC, new Vector2(0f, -12f), 84f);
            var dmg = Fit(PText(b.transform, "Damage", "4,562", 27, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black), 15f);
            BottomStrip(dmg.rectTransform, 4, 34, 4, 36);
            var best = PText(b.transform, "Best", "Best", 20, ParchmentKit.Hex("6B4300"), TextAlignmentOptions.Center, PFont.Black);
            BottomStrip(best.rectTransform, 4, 8, 4, 28);
            var empty = PText(b.transform, "Empty", (i + 1).ToString(), 54, ParchmentKit.Hex("CDB48E"), TextAlignmentOptions.Center, PFont.Title);
            Stretch(empty.rectTransform, 0, 0, 0, 4);
            v.attacks[i] = new DragonFeastView.Attack { root = b.gameObject, empty = empty.gameObject, back = b, face = face, damage = dmg, best = best };
        }
        var hint = Fit(PText(mid, "Hint", "Only your best attack counts. Try another team or other skills each time.", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black), 14f);
        TopStrip(hint.rectTransform, 6, 238, 6, 34);
        TopStrip(PText(mid, "ChestTitle", "Chests for your best attack", 36, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 6, 282, 6, 46);
        v.chestOff = ParchmentKit.Card;
        v.chestReached = ParchmentKit.Hex("D3EBD9");
        var list = NewUI("Chests", mid);
        Stretch((RectTransform)list.transform, 0, 336, 0, 0);
        var vl = list.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 9f;
        vl.childControlWidth = vl.childControlHeight = vl.childForceExpandWidth = vl.childForceExpandHeight = true;
        v.chests = new DragonFeastView.ChestRow[5];
        for (int i = 0; i < 5; i++)
        {
            var row = PImage(list.transform, "Chest" + (i + 1), "Card");
            CornerRadius(row, 20f);
            row.color = v.chestOff;
            var need = Fit(PText(row.transform, "Need", "10,000", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(22f, 0f), new Vector2(170f, 50f)), 18f);
            var tiles = TileRow(row.transform, "Tiles");
            Stretch(tiles, 200, 4, 140, 4);
            var state = PText(row.transform, "State", "Reached", 25, ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-22f, 0f), new Vector2(150f, 46f));
            v.chests[i] = new DragonFeastView.ChestRow { root = row.gameObject, back = row, need = need, state = state, tiles = tiles };
        }

        // ---------------------------------------------------------------- the kingdom
        var right = SideColumn(panel.transform, "Board", ParchmentKit.Hex("E6D3B4"), 1f, 1f, -(P + rightW), -P).transform;
        TopStrip(PText(right, "Title", "Kingdom board", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 22, 12, 180, 50);
        TopStrip(PText(right, "Unit", "best attack", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black).rectTransform, 300, 16, 22, 44);
        v.rows = VerticalScroll(right, "Rows", 18, 72, 18, 238, out _);
        var bl = v.rows.gameObject.AddComponent<VerticalLayoutGroup>();
        bl.spacing = 8f;
        bl.childControlWidth = bl.childControlHeight = true;
        bl.childForceExpandWidth = true;
        bl.childForceExpandHeight = false;
        v.rowTemplate = MakeBoardRow(v.rows);
        v.rowTemplate.gameObject.SetActive(false);
        v.emptyBoard = PText(right, "Empty", "Nobody has attacked it yet.\nBe the first!", 27, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.emptyBoard.rectTransform, 18, 72, 18, 238);
        v.mine = MakeBoardRow(right);
        BottomStrip((RectTransform)v.mine.transform, 18, 154, 18, 72);
        BottomStrip(Fit(PText(right, "Note", "Chests and prizes come by Mail when it is gone.", 21, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black), 14f).rectTransform, 18, 112, 18, 34);
        (v.rankRewards, _) = PButton(right, "RankRewards", "Button_Teal", "Rank rewards", 32, BC, new Vector2(0f, 18f), new Vector2(rightW - 36f, 84f));
        v.callout = PCallout(root.transform);
        return root;
    }

    static GameObject MakeDragonResult(RewardTileView tile)
    {
        var root = PRoot("DragonResult");
        root.GetComponent<Image>().color = DragonNight;
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<DragonResultView>();
        v.tilePrefab = tile;
        var stage = NewUI("Stage", root.transform);
        var srt = (RectTransform)stage.transform;
        srt.anchorMin = Vector2.zero;
        srt.anchorMax = new Vector2(0.48f, 1f);
        srt.offsetMin = srt.offsetMax = Vector2.zero;
        PIcon(stage.transform, "Glow", Baked("Fx_Glow", SummonArt.Glow), MC, new Vector2(0f, 60f), 1000f, new Color(0.45f, 0.65f, 1f, 0.6f)).raycastTarget = false;
        v.dragon = AddImage(NewUI("Dragon", stage.transform), null, false);
        v.dragon.preserveAspect = true;
        v.dragon.raycastTarget = false;
        Pin(v.dragon.rectTransform, MC, new Vector2(0f, 90f), new Vector2(800f, 640f));
        var badge = PImage(stage.transform, "Best", "Button_Gold", TC, new Vector2(0f, -40f), new Vector2(560f, 96f));
        Stretch(PText(badge.transform, "Text", "New best attack!", 46, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined).rectTransform, 10, 0, 10, 12);
        v.bestBadge = badge.gameObject;
        v.damage = Fit(PText(stage.transform, "Damage", "4,562", 132, DragonGold, TextAlignmentOptions.Center, PFont.TitleOutlined), 60f);
        BottomStrip(v.damage.rectTransform, 20, 130, 20, 150);
        v.damageSub = PText(stage.transform, "Sub", "damage in 20 rounds", 34, Color.white, TextAlignmentOptions.Center, PFont.Black);
        BottomStrip(v.damageSub.rectTransform, 20, 84, 20, 48);

        var card = PImage(root.transform, "Card", "Card");
        CornerRadius(card, 32f);
        card.color = ParchmentKit.Parchment;
        card.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        card.rectTransform.anchorMax = Vector2.one;
        card.rectTransform.offsetMin = new Vector2(0f, 50f);
        card.rectTransform.offsetMax = new Vector2(-60f, -50f);
        var c = card.transform;
        TopStrip(PText(c, "Title", "Your team", 44, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 34, 22, 420, 56);
        v.before = Fit(PText(c, "Before", "Before: 4,120", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black), 18f);
        TopStrip(v.before.rectTransform, 420, 28, 34, 46);
        v.heroes = new GameObject[5];
        v.faces = new AvatarIconView[5];
        v.names = new TMP_Text[5];
        v.amounts = new TMP_Text[5];
        v.bars = new UiProgressBar[5];
        for (int i = 0; i < 5; i++)
        {
            var row = NewUI("Hero" + (i + 1), c);
            TopStrip((RectTransform)row.transform, 34, 92 + i * 98, 34, 90);
            v.heroes[i] = row;
            v.faces[i] = BrawlFace(row.transform, "Face", ML, Vector2.zero, 82f);
            v.names[i] = PText(row.transform, "Name", "Shiva", 29, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
            TopStrip(v.names[i].rectTransform, 104, 4, 200, 42);
            v.amounts[i] = PText(row.transform, "Amount", "1,240", 29, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black);
            TopStrip(v.amounts[i].rectTransform, 400, 4, 0, 42);
            v.bars[i] = PBar(row.transform, "Bar", "Bar_Fill_Gold", 4f);
            BottomStrip((RectTransform)v.bars[i].transform, 104, 10, 0, 28);
        }
        var board = PImage(c, "Board", "Card");
        CornerRadius(board, 22f);
        board.color = ParchmentKit.Card;
        BottomStrip(board.rectTransform, 34, 252, 34, 88);
        PText(board.transform, "Label", "Kingdom", 28, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(24f, 0f), new Vector2(140f, 50f));
        v.rank = Fit(PText(board.transform, "Rank", "#7", 44, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(164f, 0f), new Vector2(110f, 60f)), 24f);
        v.rankNote = Fit(PText(board.transform, "Note", "Up 5 places. 120 more to pass Nikhil", 26, ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Right, PFont.Black), 15f);
        Stretch(v.rankNote.rectTransform, 280, 0, 24, 3);
        var chest = PImage(c, "Chest", "Card");
        CornerRadius(chest, 22f);
        chest.color = ParchmentKit.Hex("E6D3B4");
        BottomStrip(chest.rectTransform, 34, 150, 34, 92);
        v.chestBox = chest.gameObject;
        v.chestText = Fit(PText(chest.transform, "Text", "Next chest at 5,000", 29, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black), 18f);
        Stretch(v.chestText.rectTransform, 24, 0, 260, 3);
        v.chestTiles = TileRow(chest.transform, "Tiles", TextAnchor.MiddleRight);
        var hl = v.chestTiles.GetComponent<HorizontalLayoutGroup>();
        hl.childControlWidth = hl.childControlHeight = false;
        Stretch(v.chestTiles, 400, 4, 20, 4);
        var buttons = NewUI("Buttons", c);
        BottomStrip((RectTransform)buttons.transform, 34, 26, 34, 104);
        (v.watch, _) = PButton(buttons.transform, "Watch", "Button_Teal", "Watch it", 32, ML, Vector2.zero, new Vector2(200f, 104f));
        (v.done, _) = PButton(buttons.transform, "Done", "Button_Teal", "Done", 32, ML, new Vector2(214f, 0f), new Vector2(170f, 104f));
        (v.again, v.againLabel) = PButton(buttons.transform, "Again", "Button_Gold", "Attack again: 2 left", 34, ML, Vector2.zero, new Vector2(300f, 104f));
        Stretch((RectTransform)v.again.transform, 398, 0, 0, 0);
        v.againLabel = Fit((TextMeshProUGUI)v.againLabel, 20f);
        root.SetActive(false);
        return root;
    }
}
