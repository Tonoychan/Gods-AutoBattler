using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Divine Path pass (phase 2 design board "Divine Path" and "buying the Divine row"). Prefab: Screens/DivinePath.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Divine Path", priority = 46)]
    public static void RebuildDivinePath()
    {
        var reg = Screens();
        BuildDivinePath(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildDivinePath(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.divinePath = SavePrefab<DivinePathView>(MakeDivinePath(reg.rewardTile), ScreenDir, "DivinePath", overwrite);
    }

    const float PassCell = 238f, PassLine = 70f, PassGap = 14f, PassWidth = 168f;

    static DivinePathLevelView.Cell PassReward(Transform parent, string name, bool divine, out Image lk)
    {
        var line = PImage(parent, name, "Card");
        CornerRadius(line, 22f);
        if (divine) BottomStrip(line.rectTransform, 5, 0, 5, PassCell); else TopStrip(line.rectTransform, 5, 0, 5, PassCell);
        var back = PImage(line.transform, "Fill", "Card");
        CornerRadius(back, 18f);
        Stretch(back.rectTransform, 4, 4, 4, 4);
        var c = new DivinePathLevelView.Cell { line = line, back = back };
        c.tile = TileRow(back.transform, "Tile");
        c.tile.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
        TopStrip(c.tile, 0, 14, 0, 130);
        c.group = c.tile.gameObject.AddComponent<CanvasGroup>();
        (c.claim, _) = PButton(back.transform, "Claim", "Button_Gold", "Claim", 26, BC, new Vector2(0f, 8f), new Vector2(136f, 68f));
        c.claimed = PText(back.transform, "Claimed", "Claimed", 22, ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, 14f), new Vector2(140f, 40f)).gameObject;
        lk = AddImage(NewUI("Lock", back.transform), UiTheme.Instance.lockIcon, false);   // HudIcons.Lock when it runs
        Pin(lk.rectTransform, BC, new Vector2(0f, 20f), new Vector2(40f, 42f));
        lk.color = ParchmentKit.Hex("7A4A08");
        lk.raycastTarget = false;
        c.locked = lk.gameObject;
        return c;
    }

    static DivinePathLevelView MakePassLevel(Transform parent)
    {
        var go = NewUI("Level", parent);
        var le = go.AddComponent<LayoutElement>();
        le.preferredWidth = PassWidth;
        var v = go.AddComponent<DivinePathLevelView>();
        v.reached = ParchmentKit.Hex("F2A623");
        v.notReached = ParchmentKit.Hex("5B4636");
        v.discReached = ParchmentKit.Hex("FFD877");
        v.discNot = ParchmentKit.Card;
        v.freeBack = ParchmentKit.Card;
        v.freeReady = ParchmentKit.Hex("FFE3A0");
        v.freeDone = ParchmentKit.Hex("D3EBD5");
        v.freeLine = ParchmentKit.Line;
        v.readyLine = ParchmentKit.Hex("F2A623");
        v.divineBack = ParchmentKit.Hex("F3DC9A");
        v.divineLine = ParchmentKit.Hex("C99A3A");
        v.free = PassReward(go.transform, "Free", false, out _);
        v.divine = PassReward(go.transform, "Divine", true, out v.lockIcon);
        Image Half(string name, float x0, float x1)
        {
            var half = PSolid(go.transform, name, v.notReached);
            var rt = half.rectTransform;
            rt.anchorMin = new Vector2(x0, 0.5f);
            rt.anchorMax = new Vector2(x1, 0.5f);
            rt.offsetMin = new Vector2(0f, -10f);
            rt.offsetMax = new Vector2(0f, 10f);
            half.raycastTarget = false;
            return half;
        }
        v.lineLeft = Half("LineLeft", 0f, 0.5f);
        v.lineRight = Half("LineRight", 0.5f, 1f);
        v.ring = AddImage(NewUI("Ring", go.transform), ParchmentKit.S("Circle"), false);
        Pin(v.ring.rectTransform, MC, Vector2.zero, new Vector2(68f, 68f));
        v.ring.raycastTarget = false;
        v.disc = AddImage(NewUI("Disc", v.ring.transform), ParchmentKit.S("Circle"), false);
        Stretch(v.disc.rectTransform, 6, 6, 6, 6);
        v.disc.raycastTarget = false;
        v.number = PText(v.disc.transform, "Number", "14", 30, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
        Stretch(v.number.rectTransform, 0, 0, 0, 2);
        return v;
    }

    /// <summary>A window inside the screen, dark around it; hidden.</summary>
    static (GameObject panel, RectTransform body, Button close) PassWindow(Transform root, string name, string title, Vector2 size)
    {
        var go = NewUI(name, root);
        Stretch((RectTransform)go.transform, 0, 0, 0, 0);
        var body = PModal(go, size, title, out _, out var close, out _);
        go.SetActive(false);
        return (go, body, close);
    }

    static GameObject MakeDivinePath(RewardTileView tile)
    {
        const float P = 24f, nameW = 190f, bigW = 260f, trackH = PassCell * 2f + PassLine + PassGap * 2f, trackTop = 150f;
        var gold = ParchmentKit.Hex("8A5410");
        var root = PRoot("DivinePath");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<DivinePathView>();
        v.tilePrefab = tile;
        var header = PHeader(root.transform, "Divine Path");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(600f, 76f);
        var season = PImage(root.transform, "Season", "Card", TR, new Vector2(-28f, -28f), new Vector2(400f, 62f));
        CornerRadius(season, 31f);
        season.color = gold;
        v.season = Fit(PText(season.transform, "Text", "Path of the Lotus", 28, Color.white, TextAlignmentOptions.Center, PFont.Black), 18f);
        Stretch(v.season.rectTransform, 16, 0, 16, 3);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-446f, -30f), new Vector2(400f, 58f));
        v.timer = PText(timer.transform, "Text", "Season ends in 19d 04h", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, 20, 116, 20, 20);
        var pt = panel.transform;

        // ---------------------------------------------------------------- the level
        var badge = PImage(pt, "Badge", "Card", TL, new Vector2(P, -P), new Vector2(112f, 112f));
        CornerRadius(badge, 30f);
        badge.color = ParchmentKit.Hex("FFD877");
        var inner = PImage(badge.transform, "Fill", "Card");
        CornerRadius(inner, 24f);
        inner.color = gold;
        Stretch(inner.rectTransform, 7, 7, 7, 7);
        v.level = PText(inner.transform, "Level", "14", 54, Color.white, TextAlignmentOptions.Center, PFont.Title);
        Stretch(v.level.rectTransform, 0, 0, 0, 3);
        v.levelText = PText(pt, "LevelText", "Level 14 of 40", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.levelText.rectTransform, P + 132f, 28, 700, 52);
        v.toNext = PText(pt, "ToNext", "40 points to level 15", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-(P + 290f), -34f), new Vector2(420f, 42f));
        v.bar = PBar(pt, "Bar", "Bar_Fill_Gold", 5f);
        TopStrip((RectTransform)v.bar.transform, P + 132f, 86, P + 290f, 44);
        v.barText = PText(v.bar.transform, "Text", "60 / 100", 26, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.barText.rectTransform, 0, 0, 0, 2);
        (v.claimAll, _) = PButton(pt, "ClaimAll", "Button_Gold", "Claim all", 38, TR, new Vector2(-P, -30f), new Vector2(270f, 100f));

        // ---------------------------------------------------------------- the two rows
        void Name(string name, string sub, Color color, float top)
        {
            var b = PImage(pt, name, "Card", TL, new Vector2(P, -top), new Vector2(nameW, PassCell));
            CornerRadius(b, 24f);
            b.color = color;
            PText(b.transform, "Name", name, 38, Color.white, TextAlignmentOptions.Center, PFont.Title, MC, new Vector2(0f, 18f), new Vector2(nameW - 12f, 50f));
            PText(b.transform, "Sub", sub, 23, Color.white, TextAlignmentOptions.Center, PFont.Black, MC, new Vector2(0f, -24f), new Vector2(nameW - 8f, 34f));
        }
        Name("Free", "for everyone", ParchmentKit.Hex("5B4636"), trackTop + 10f);
        Name("Divine", "one purchase", gold, trackTop + 10f + PassCell + PassLine + PassGap * 2f);
        var track = NewUI("Track", pt);
        TopStrip((RectTransform)track.transform, P + nameW + 12f, trackTop + 10f, P + bigW + 16f, trackH);
        v.row = HorizontalScroll(track.transform, "Levels", 0f);
        v.scroll = v.row.GetComponentInParent<ScrollRect>(true);
        v.levelTemplate = MakePassLevel(v.row);

        // ---------------------------------------------------------------- the two big rewards
        (Transform, TextMeshProUGUI) Big(string name, string at, string text, float top)
        {
            float h = (trackH - 14f) / 2f;
            var line = PImage(pt, name, "Card", TR, new Vector2(-P, -top), new Vector2(bigW, h));
            CornerRadius(line, 24f);
            line.color = ParchmentKit.Hex("C99A3A");
            var back = PImage(line.transform, "Fill", "Card");
            CornerRadius(back, 20f);
            back.color = ParchmentKit.Hex("F3DC9A");
            Stretch(back.rectTransform, 4, 4, 4, 4);
            TopStrip(PText(back.transform, "Level", at, 23, ParchmentKit.Hex("6B4300"), TextAlignmentOptions.Center, PFont.Black).rectTransform, 6, 6, 6, 32);
            var t = PText(back.transform, "Text", text, 30, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            BottomStrip(t.rectTransform, 6, 10, 6, 42);
            return (back.transform, t);
        }
        var (hero, _) = Big("BigHero", "Level 30, Divine row", "Choose a hero", trackTop + 10f);
        v.choiceArt = ArtImage(hero, "Art", new Vector2(0f, -38f), new Vector2(230f, 188f));
        var (frame, _) = Big("BigFrame", "Level 40, Divine row", "Golden frame", trackTop + 10f + (trackH + 14f) / 2f);
        var face = NestItem(AvatarIconPrefab(), frame, "Face");
        Pin((RectTransform)face.transform, TC, new Vector2(0f, -52f), new Vector2(156f, 156f));
        v.frameFace = face.GetComponent<AvatarIconView>();

        // ---------------------------------------------------------------- where points come from
        var foot = NewUI("Foot", pt);
        BottomStrip((RectTransform)foot.transform, P, P, P, 104);
        var label = PText(foot.transform, "Label", "Points\ncome from", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, ML, Vector2.zero, new Vector2(130f, 74f));
        label.lineSpacing = -16f;
        TMP_Text Source(string text, float x, float w)
        {
            var b = PImage(foot.transform, text, "Card", ML, new Vector2(x, 0f), new Vector2(w, 80f));
            CornerRadius(b, 20f);
            b.color = ParchmentKit.Card;
            PText(b.transform, "Text", text, 25, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(18f, 0f), new Vector2(w - 100f, 40f));
            return PText(b.transform, "Points", "+100", 34, ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Right, PFont.Title, MR, new Vector2(-18f, 0f), new Vector2(110f, 46f));
        }
        v.questDaily = Source("Daily quest", 138f, 250f);
        v.questWeekly = Source("Weekly quest", 400f, 290f);
        v.eventChest = Source("Event chest", 702f, 255f);
        var after = PText(foot.transform, "After", "After level 40: a chest for every 100 points", 23, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
        Stretch(after.rectTransform, 976, 8, 500, 8);
        after.textWrappingMode = TextWrappingModes.Normal;
        Fit(after, 16f);
        (v.unlock, _) = PButton(foot.transform, "Unlock", "Button_Teal", "Unlock the Divine row", 36, MR, Vector2.zero, new Vector2(480f, 100f));
        var owned = PText(foot.transform, "Owned", "The Divine row is yours", 30, gold, TextAlignmentOptions.Right, PFont.Title, MR, new Vector2(-8f, 0f), new Vector2(460f, 60f));
        v.owned = owned.gameObject;

        // ---------------------------------------------------------------- buying the row
        RectTransform buy, choice;
        (v.buyPanel, buy, v.buyClose) = PassWindow(root.transform, "Buy", "The Divine row", new Vector2(1640f, 960f));
        var side = PImage(buy, "Hero", "Card");
        CornerRadius(side, 26f);
        side.color = ParchmentKit.Hex("B9781C");
        side.rectTransform.anchorMin = Vector2.zero;
        side.rectTransform.anchorMax = new Vector2(0f, 1f);
        side.rectTransform.offsetMin = new Vector2(24f, 24f);
        side.rectTransform.offsetMax = new Vector2(574f, -24f);
        var clip = PClip(side.transform, "Clip", 0f, 26f);
        SunRays(clip, new Vector2(0f, 200f), 1200f);
        v.buyArt = ArtImage(clip, "Art", new Vector2(0f, -40f), new Vector2(500f, 560f));
        BottomStrip(PText(side.transform, "Choose", "Choose your hero", 46, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined).rectTransform, 16, 82, 16, 60);
        var strip = PImage(side.transform, "Strip", "Card");
        CornerRadius(strip, 18f);
        strip.color = ParchmentKit.Hex("5B3A12");
        BottomStrip(strip.rectTransform, 24, 22, 24, 54);
        Stretch(PText(strip.transform, "Text", "at level 30: any one of three", 26, Color.white, TextAlignmentOptions.Center, PFont.Black).rectTransform, 8, 0, 8, 3);
        var info = NewUI("Info", buy);
        Stretch((RectTransform)info.transform, 604, 24, 32, 24);
        v.buyIntro = PText(info.transform, "Intro", "A second reward on every level, until the season ends in 19 days.", 28, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black);
        TopStrip(v.buyIntro.rectTransform, 4, 4, 0, 78);
        v.buyIntro.textWrappingMode = TextWrappingModes.Normal;
        var nowBox = PImage(info.transform, "Now", "Card");
        CornerRadius(nowBox, 24f);
        nowBox.color = ParchmentKit.Hex("D3EBD5");
        TopStrip(nowBox.rectTransform, 0, 92, 0, 206);
        v.nowTitle = PText(nowBox.transform, "Title", "Yours at once: levels 1 to 14", 34, ParchmentKit.Hex("1F4D2C"), TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.nowTitle.rectTransform, 24, 14, 24, 48);
        v.nowTiles = TileRow(nowBox.transform, "Tiles");
        TopStrip(v.nowTiles, 24, 78, 24, 110);
        v.laterTitle = PText(info.transform, "LaterTitle", "Still to come: levels 15 to 40", 34, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.laterTitle.rectTransform, 4, 318, 0, 48);
        v.laterTiles = TileRow(info.transform, "LaterTiles");
        TopStrip(v.laterTiles, 4, 378, 0, 110);
        (v.buy, v.buyLabel) = PButton(info.transform, "Buy", "Button_Gold", "₹399", 54, BC, new Vector2(0f, 60f), new Vector2(620f, 124f));
        BottomStrip(PText(info.transform, "Once", "One payment for this season. It does not renew.", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black).rectTransform, 0, 8, 0, 40);

        // ---------------------------------------------------------------- choosing the hero
        (v.choicePanel, choice, v.choiceClose) = PassWindow(root.transform, "Choice", "Choose your hero", new Vector2(1400f, 780f));
        v.heroes = new Button[3];
        v.heroArt = new Image[3];
        v.heroNames = new TMP_Text[3];
        v.heroOwned = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            var card = PImage(choice, "Hero" + (i + 1), "Card", true);
            CornerRadius(card, 26f);
            card.color = ParchmentKit.Hex("F3DC9A");
            var rt = card.rectTransform;
            rt.anchorMin = new Vector2(i / 3f, 0f);
            rt.anchorMax = new Vector2((i + 1) / 3f, 1f);
            rt.offsetMin = new Vector2(i == 0 ? 28f : 12f, 28f);
            rt.offsetMax = new Vector2(i == 2 ? -28f : -12f, -28f);
            v.heroes[i] = PTap(card.gameObject, card, null, 1.02f);
            v.heroArt[i] = ArtImage(card.transform, "Art", new Vector2(0f, -20f), new Vector2(360f, 420f));
            v.heroNames[i] = PText(card.transform, "Name", "Durga", 44, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            BottomStrip(v.heroNames[i].rectTransform, 12, 64, 12, 58);
            v.heroOwned[i] = Fit(PText(card.transform, "Owned", "New hero", 24, ParchmentKit.Hex("6B4300"), TextAlignmentOptions.Center, PFont.Black), 16f);
            BottomStrip(v.heroOwned[i].rectTransform, 12, 24, 12, 38);
        }
        v.callout = PCallout(root.transform);
        return root;
    }
}
