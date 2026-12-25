using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Moksha Patam screen (phase 3 design board). Prefab: Screens/MokshaPatam.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Moksha Patam", priority = 46)]
    public static void RebuildMokshaPatam()
    {
        var reg = Screens();
        BuildMokshaPatam(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildMokshaPatam(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.mokshaPatam = SavePrefab<MokshaPatamView>(MakeMokshaPatam(reg.rewardTile), ScreenDir, "MokshaPatam", overwrite);
    }

    static GameObject MakeMokshaPatam(RewardTileView tile)
    {
        const float head = 116f, side = 20f, P = 24f, rightW = 500f, gap = 20f, cell = 149f;
        const int cols = 11, rows = 6;
        var ink = ParchmentKit.Ink;
        var gold = ParchmentKit.Hex("FFD877");
        var root = PRoot("MokshaPatam");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<MokshaPatamView>();
        v.tilePrefab = tile;
        var header = PHeader(root.transform, "Moksha Patam");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(760f, 76f);
        (v.tokens, v.tokensText) = TokenPill(root.transform);
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-378f, -30f), new Vector2(340f, 58f));
        v.timer = PText(timer.transform, "Text", "9d 10h left", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);
        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ---------------------------------------------------------------- the board
        v.specialColor = ParchmentKit.Hex("FFE3A0");
        v.plainColor = ParchmentKit.Card;
        v.virtueColor = ParchmentKit.Hex("D3EBD5");
        v.viceColor = ParchmentKit.Hex("F6D9D2");
        v.hereColor = ParchmentKit.Hex("FFC95C");
        v.virtueInk = ParchmentKit.Hex("2F7D43");
        v.viceInk = ParchmentKit.Hex("B03A2E");
        v.coinBand = ParchmentKit.Hex("F2A623");
        v.resourceBand = ParchmentKit.Hex("8A6A4C");
        v.gemBand = ParchmentKit.Hex("2F86C8");
        v.tokenBand = ParchmentKit.Hex("D9688F");
        v.shardBand = ParchmentKit.Hex("8E5BC0");
        v.coins = GameIcon("Coin");
        v.gems = GameIcon("GemPile");
        v.heroShard = GameIcon("HeroShard");
        v.skillShard = tile.skillShard;
        v.chests = tile.chests;
        var room = NewUI("Room", panel.transform);
        v.room = (RectTransform)room.transform;
        Stretch(v.room, P, P, P + rightW + gap, P);
        var board = PImage(room.transform, "Board", "Card", MC, Vector2.zero, new Vector2(cols * cell, rows * cell));
        CornerRadius(board, 14f);
        board.color = ink;
        v.board = board.rectTransform;
        var middle = PImage(board.transform, "Middle", "Card", TL, new Vector2(cell, -cell), new Vector2((cols - 2) * cell, (rows - 2) * cell));
        CornerRadius(middle, 8f);
        middle.color = ParchmentKit.Hex("7A2E4F");
        var clip = PClip(middle.transform, "Clip", 0f, 8f);
        SunRays(clip, Vector2.zero, 1500f);

        v.squares = new MokshaPatamView.Square[2 * (cols + rows) - 4];
        for (int i = 0; i < v.squares.Length; i++)
        {
            // Start is bottom right; from there left, up, right and down again
            int c, r;
            if (i < cols) (c, r) = (cols - 1 - i, rows - 1);
            else if (i < cols + rows - 1) (c, r) = (0, rows - 1 - (i - cols + 1));
            else if (i < 2 * cols + rows - 2) (c, r) = (i - (cols + rows - 2), 0);
            else (c, r) = (cols - 1, i - (2 * cols + rows - 3));
            var q = PImage(board.transform, "Square" + i, "Card", TL, Vector2.zero, new Vector2(cell - 5f, cell - 5f), true);
            CornerRadius(q, 10f);
            q.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            q.rectTransform.anchoredPosition = new Vector2((c + 0.5f) * cell, -(r + 0.5f) * cell);
            var band = PImage(q.transform, "Band", "Card");
            CornerRadius(band, 10f);
            TopStrip(band.rectTransform, 0, 0, 0, 24);
            var icon = PImage(q.transform, "Icon", "Card", MC, new Vector2(0f, 4f), new Vector2(74f, 74f));
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            var arrow = PImage(q.transform, "Arrow", "Card", MC, new Vector2(0f, 0f), new Vector2(46f, 46f));
            arrow.sprite = HudIcon("Up");
            arrow.type = Image.Type.Simple;
            arrow.preserveAspect = true;
            var t = Fit(PText(q.transform, "Title", "Generosity", 27, ink, TextAlignmentOptions.Center, PFont.Black), 17f);
            TopStrip(t.rectTransform, 4, 10, 4, 38);
            var a = Fit(PText(q.transform, "Amount", "3K", 27, ink, TextAlignmentOptions.Center, PFont.Black), 17f);
            BottomStrip(a.rectTransform, 4, 6, 4, 34);
            v.squares[i] = new MokshaPatamView.Square { root = q.rectTransform, tap = PTap(q.gameObject, q, t, 1.02f), back = q, band = band, icon = icon, arrow = arrow, title = t, amount = a };
        }

        // the dice in the middle
        var die = PImage(middle.transform, "Die", "Card", MC, new Vector2(-300f, 120f), new Vector2(180f, 180f));
        CornerRadius(die, 36f);
        die.color = ink;
        v.die = die.rectTransform;
        var face = PImage(die.transform, "Face", "Card");
        CornerRadius(face, 28f);
        face.color = Color.white;
        Stretch(face.rectTransform, 9, 9, 9, 9);
        v.pips = new GameObject[7];
        var spots = new[] { new Vector2(-46, 46), new Vector2(46, 46), new Vector2(-46, 0), Vector2.zero, new Vector2(46, 0), new Vector2(-46, -46), new Vector2(46, -46) };
        for (int i = 0; i < 7; i++)
        {
            var pip = PImage(face.transform, "Pip" + (i + 1), "Card", MC, spots[i], new Vector2(32f, 32f));
            CornerRadius(pip, 16f);
            pip.color = ParchmentKit.Hex("C0392B");
            v.pips[i] = pip.gameObject;
        }
        TextMeshProUGUI Line(string name, string text, float size, Color color, PFont font, float y, float h) =>
            Fit(PText(middle.transform, name, text, size, color, TextAlignmentOptions.Left, font, MC, new Vector2(170f, y), new Vector2(720f, h)), 20f);
        v.head = Line("Head", "You rolled 4", 56, Color.white, PFont.Title, 172f, 70f);
        v.sub = Line("Sub", "Lap 2, 22 squares to the lap chest", 29, Color.white, PFont.Black, 116f, 42f);
        v.gain = Line("Gain", "+3,000 coins", 35, gold, PFont.Black, 66f, 50f);
        (v.roll, v.rollLabel) = PButton(middle.transform, "Roll", "Button_Gold", "Roll  (6 dice)", 52, MC, new Vector2(0f, -58f), new Vector2(640f, 124f));
        v.hold = v.roll.gameObject.AddComponent<HoldButton>();
        v.hold.button = v.roll;
        TextMeshProUGUI Hint(string name, string text, Color color, float y) => PText(middle.transform, name, text, 25, color, TextAlignmentOptions.Center, PFont.Black, MC, new Vector2(0f, y), new Vector2(1200f, 36f));
        Hint("Hold", "Hold to roll until a chest", Color.white, -150f);
        Hint("Odds", "Each side of the dice has the same chance: 1 in 6", gold, -188f);
        Hint("Vices", "Red squares send you back but leave a small gift", Color.white, -226f);

        var piece = NewUI("Piece", board.transform);
        v.piece = (RectTransform)piece.transform;
        v.piece.anchorMin = v.piece.anchorMax = new Vector2(0f, 1f);
        v.piece.sizeDelta = new Vector2(84f, 84f);
        var icon2 = NestItem(AvatarIconPrefab(), piece.transform, "Avatar");
        Pin((RectTransform)icon2.transform, MC, new Vector2(0f, 6f), new Vector2(84f, 84f));
        v.avatar = icon2.GetComponent<AvatarIconView>();
        foreach (var g in piece.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;   // the square under it stays tappable

        // ---------------------------------------------------------------- dice and lap chests
        var side1 = SideColumn(panel.transform, "GetDice", ParchmentKit.Hex("E6D3B4"), 1f, 1f, -(P + rightW), -P);
        side1.rectTransform.anchorMin = new Vector2(1f, 1f);
        side1.rectTransform.offsetMin = new Vector2(-(P + rightW), -(P + 436f));
        TopStrip(PText(side1.transform, "Title", "Get more dice", 37, ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 10, 24, 50);
        MokshaPatamView.DiceRow Row(string name, string text, int i, Sprite price)
        {
            // a row with a price is a buy: a gold button, not an info card like the rows above it
            var b = PImage(side1.transform, name, price != null ? "Button_Gold" : "Card", true);
            if (price == null) { CornerRadius(b, 18f); b.color = ParchmentKit.Card; }
            TopStrip(b.rectTransform, 20, 66 + i * 78, 20, 70);
            var t = Fit(PText(b.transform, "Text", text, 27, ink, TextAlignmentOptions.Left, PFont.Black), 18f);
            Stretch(t.rectTransform, 20, 0, 150, 3);
            var a = PText(b.transform, "Amount", "2 / 3", 29, price != null ? ink : ParchmentKit.Hex("1F6135"), TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-20f, 0f), new Vector2(140f, 50f));
            if (price != null)
            {
                var ic = PImage(b.transform, "Price", "Card", MR, new Vector2(-84f, 1f), new Vector2(46f, 46f));
                ic.sprite = price;
                ic.type = Image.Type.Simple;
                ic.preserveAspect = true;
            }
            return new MokshaPatamView.DiceRow { button = PTap(b.gameObject, b, t, 1.02f), text = t, amount = a };
        }
        v.quests = Row("Quests", "Daily quests, 3 a day", 0, null);
        v.eventChests = Row("EventChests", "Event chests", 1, null);
        v.withTokens = Row("Tokens", "Buy 1 die", 2, UiTheme.Instance.eventTokenIcon);
        v.withGems = Row("Gems", "Buy 1 die", 3, GameIcon("GemPile"));
        v.leftovers = Fit(PText(side1.transform, "Leftovers", "Each one left at the end becomes 20 event tokens.", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black), 15f);
        BottomStrip(v.leftovers.rectTransform, 24, 12, 20, 36);

        var side2 = SideColumn(panel.transform, "Laps", ParchmentKit.Card, 1f, 1f, -(P + rightW), -P);
        side2.rectTransform.offsetMax = new Vector2(-P, -(P + 436f + 16f));
        TopStrip(PText(side2.transform, "Title", "Lap chests", 37, ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 24, 10, 24, 50);
        v.lapNow = ParchmentKit.Hex("FFE3A0");
        v.lapLater = ParchmentKit.Parchment;
        v.laps = new MokshaPatamView.LapRow[3];
        for (int i = 0; i < 3; i++)
        {
            var b = PImage(side2.transform, "Lap" + (i + 1), "Card");
            CornerRadius(b, 18f);
            TopStrip(b.rectTransform, 20, 66 + i * 106, 20, 98);
            var l = PText(b.transform, "Label", "Lap 2", 28, ink, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(18f, 0f), new Vector2(120f, 50f));
            var tiles = TileRow(b.transform, "Tiles");
            Stretch(tiles, 140, 11, 10, 11);
            v.laps[i] = new MokshaPatamView.LapRow { root = b.gameObject, back = b, label = l, tiles = tiles };
        }
        BottomStrip(PText(side2.transform, "Note", "Paid each time you pass Start.", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black).rectTransform, 24, 12, 20, 36);

        v.callout = PCallout(root.transform);
        return root;
    }
}
