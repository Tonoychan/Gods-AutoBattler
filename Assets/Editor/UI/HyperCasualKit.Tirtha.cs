using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tirtha Hall (approved boards "Tirtha Hall: pilgrimages" and "Tirtha Hall: choose heroes"): the Hall card and the
/// day's pilgrimage cards (open / on the road / returned), and the choose-heroes page (hero slots, rewards, Send,
/// owned heroes grid). Any heroes may go (user decision 2026-12-17).
/// Tools > UI > Parchment > Rebuild Tirtha Hall
/// </summary>
public static partial class HyperCasualKit
{
    const int TirthaMaxOffers = 6, TirthaMaxHeroes = 3;

    [MenuItem("Tools/UI/Parchment/Rebuild Tirtha Hall", priority = 57)]
    public static void RebuildTirtha()
    {
        var reg = Screens();
        reg.tirtha = SavePrefab<TirthaView>(MakeTirtha(), ScreenDir, "TirthaHall", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    /// <summary>A row of up to three reward chips (icon + amount), left to right.</summary>
    static void RewardChips(Transform parent, float y, float h, out GameObject[] chips, out Image[] icons, out TMP_Text[] amounts, float width = 200f)
    {
        chips = new GameObject[3]; icons = new Image[3]; amounts = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            var c = NewUI("Reward" + i, parent);
            Pin((RectTransform)c.transform, BL, new Vector2(i * width, y), new Vector2(width - 12f, h));
            icons[i] = MIcon(c.transform, "Icon", null, ML, Vector2.zero, new Vector2(h, h));
            amounts[i] = PText(c.transform, "Amount", "9,000", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
            Stretch(amounts[i].rectTransform, h + 8f, 0, 0, 2);
            chips[i] = c;
        }
    }

    static GameObject MakeTirtha()
    {
        const float head = 116f, side = 24f, P = 24f, cardW = 472f;
        EnsureResourceIcons();
        var theme = UiTheme.Instance;
        var root = PRoot("TirthaHall");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<TirthaView>();
        v.goldSprite = ParchmentKit.S("Button_Gold");
        v.disabledSprite = ParchmentKit.S("Button_Disabled");
        v.coinIcon = GameIcon("Coin");
        v.shardIcon = GameIcon("HeroShard");
        v.cardColor = ParchmentKit.Card;
        v.readyBack = ParchmentKit.Hex("FFF3CF");
        v.readyEdge = ParchmentKit.Hex("F0B03C");
        v.edgeColor = ParchmentKit.Line;
        v.slotOn = ParchmentKit.Hex("FFE9B0");
        v.slotOnEdge = ParchmentKit.Hex("E08A12");
        v.slotEmpty = PickBack;
        v.slotEmptyEdge = ParchmentKit.Hex("B3946A");
        v.slotFullEdge = ParchmentKit.Hex("4B9A46");
        v.greenInk = MGreen;
        v.mutedInk = ParchmentKit.InkSoft;

        var header = PHeader(root.transform, "Tirtha Hall");
        v.back = header.back;
        v.title = header.title;
        v.stone = ResourcePill(root.transform, "Stone", theme.stoneIcon, -24f);
        v.wood = ResourcePill(root.transform, "Wood", theme.woodIcon, -250f);
        v.food = ResourcePill(root.transform, "Food", theme.foodIcon, -476f);

        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 30f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ================================================================ list page
        var list = NewUI("List", panel.transform);
        Stretch((RectTransform)list.transform, P, P, P, P);
        v.listPage = list;
        BuildingInfoCard(list.transform, cardW, "Send heroes to holy places for rewards. They can still fight.",
            new[] { "Pilgrimages a day", "New list in" }, out v.levelPill, out v.picture, out var vals, out v.next);
        v.perDay = vals[0];
        v.newList = vals[1];

        var area = NewUI("Offers", list.transform);
        Stretch((RectTransform)area.transform, cardW + 24f, 0, 0, 0);
        var content = VerticalScroll(area.transform, "Scroll", 0, 0, 0, 0, out _);
        v.offerGrid = content.gameObject.AddComponent<GridLayoutGroup>();
        v.offerGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        v.offerGrid.constraintCount = 2;
        v.offerGrid.spacing = new Vector2(20f, 20f);
        v.offerGrid.cellSize = new Vector2(690f, 430f);
        v.offers = new TirthaOfferView[TirthaMaxOffers];
        for (int i = 0; i < TirthaMaxOffers; i++)
        {
            var card = NewUI("Offer" + i, content);
            var ov = card.AddComponent<TirthaOfferView>();
            ov.edge = PImage(card.transform, "Edge", "Card");
            CornerRadius(ov.edge, 26f);
            Stretch(ov.edge.rectTransform, 0, 0, 0, 0);
            ov.background = PImage(card.transform, "Back", "Card");
            CornerRadius(ov.background, 23f);
            Stretch(ov.background.rectTransform, 4, 4, 4, 4);
            ov.title = PText(card.transform, "Title", "Kashi", 44, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
            TopStrip(ov.title.rectTransform, 28, 20, 140, 56);
            ov.hours = PText(card.transform, "Hours", "8h", 30, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black);
            TopStrip(ov.hours.rectTransform, 28, 26, 28, 44);

            var mid = NewUI("Middle", card.transform);
            Stretch((RectTransform)mid.transform, 28, 84, 28, 212);
            var chip = PImage(mid.transform, "Chip", "Card", ML, Vector2.zero, new Vector2(300f, 56f));
            CornerRadius(chip, 16f);
            chip.color = ParchmentKit.Hex("ECDCBF");
            ov.chipText = PText(chip.transform, "Text", "Any 3 heroes", 26, ParchmentKit.Hex("4F3A28"), TextAlignmentOptions.Center, PFont.Black);
            Stretch(ov.chipText.rectTransform, 12, 0, 12, 2);
            ov.chip = chip.gameObject;
            ov.faces = new GameObject[TirthaMaxHeroes]; ov.faceFrames = new Image[TirthaMaxHeroes]; ov.faceImages = new Image[TirthaMaxHeroes];
            for (int f = 0; f < TirthaMaxHeroes; f++)
            {
                var box = HeroBox(mid.transform, "Face" + f, out ov.faceFrames[f], out ov.faceImages[f]);
                Pin(box, ML, new Vector2(f * 104f, 0f), new Vector2(92f, 92f));
                ov.faces[f] = box.gameObject;
            }
            ov.status = PText(mid.transform, "Status", "On the road", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(330f, 0f), new Vector2(300f, 44f));

            var line = PSolid(card.transform, "Line", ParchmentKit.Hex("E4D3B5"));
            BottomStrip(line.rectTransform, 28, 196, 28, 4);
            var rewards = NewUI("Rewards", card.transform);
            BottomStrip((RectTransform)rewards.transform, 28, 124, 28, 60);
            RewardChips(rewards.transform, 0f, 56f, out ov.rewards, out ov.rewardIcons, out ov.rewardAmounts);

            var (cb, _) = PButton(card.transform, "Choose", "Button_Teal", "Choose heroes", 40, BC, Vector2.zero, new Vector2(100f, 92f));
            BottomStrip((RectTransform)cb.transform, 28, 20, 28, 92);
            ov.choose = cb;
            var (kb, _) = PButton(card.transform, "Claim", "Button_Gold", "Claim", 42, BC, Vector2.zero, new Vector2(100f, 92f));
            BottomStrip((RectTransform)kb.transform, 28, 20, 28, 92);
            ov.claim = kb;
            var barRow = NewUI("Road", card.transform);
            BottomStrip((RectTransform)barRow.transform, 28, 20, 28, 92);
            ov.barRow = barRow;
            ov.bar = PBar(barRow.transform, "Bar", "Bar_Fill_Gold", 4f);
            var brt = (RectTransform)ov.bar.transform;
            brt.anchorMin = new Vector2(0f, 0.5f); brt.anchorMax = new Vector2(1f, 0.5f);
            brt.offsetMin = new Vector2(0f, -20f); brt.offsetMax = new Vector2(-200f, 20f);
            ov.left = PText(barRow.transform, "Left", "2h 03m", 40, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, MR, Vector2.zero, new Vector2(190f, 56f));
            v.offers[i] = ov;
        }

        // ================================================================ send page
        const float leftW = 700f;
        var send = NewUI("Send", panel.transform);
        Stretch((RectTransform)send.transform, P, P, P, P);
        v.sendPage = send;
        var sc = MCard(send.transform, "Team", ParchmentKit.Card);
        var srt = sc.rectTransform;
        srt.anchorMin = Vector2.zero; srt.anchorMax = new Vector2(0f, 1f); srt.pivot = new Vector2(0f, 0.5f);
        srt.offsetMin = Vector2.zero; srt.offsetMax = new Vector2(leftW, 0f);
        PText(sc.transform, "TravelLabel", "Travel time", 30, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(32f, -28f), new Vector2(300f, 44f));
        v.travel = PText(sc.transform, "Travel", "8h", 44, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(-32f, -24f), new Vector2(200f, 52f));
        var slotRow = NewUI("Slots", sc.transform);
        TopStrip((RectTransform)slotRow.transform, 32, 96, 32, 320);
        v.slots = new GameObject[TirthaMaxHeroes]; v.slotEdges = new Image[TirthaMaxHeroes]; v.slotBacks = new Image[TirthaMaxHeroes];
        v.slotFrames = new Image[TirthaMaxHeroes]; v.slotFaces = new Image[TirthaMaxHeroes]; v.slotPlus = new GameObject[TirthaMaxHeroes];
        v.slotHeroes = new GameObject[TirthaMaxHeroes]; v.slotButtons = new Button[TirthaMaxHeroes]; v.slotWho = new TMP_Text[TirthaMaxHeroes];
        for (int i = 0; i < TirthaMaxHeroes; i++)
        {
            var col = DealColumn(slotRow.transform, "Slot" + i, i, TirthaMaxHeroes, 20f);
            v.slots[i] = col.gameObject;
            var box = NewUI("Box", col);
            TopStrip((RectTransform)box.transform, 0, 0, 0, 236);
            v.slotEdges[i] = PImage(box.transform, "Edge", "Card", true);
            CornerRadius(v.slotEdges[i], 24f);
            Stretch(v.slotEdges[i].rectTransform, 0, 0, 0, 0);
            v.slotBacks[i] = PImage(box.transform, "Back", "Card");
            CornerRadius(v.slotBacks[i], 19f);
            Stretch(v.slotBacks[i].rectTransform, 6, 6, 6, 6);
            var plus = PText(box.transform, "Plus", "+", 110, ParchmentKit.Hex("8F6A48"), TextAlignmentOptions.Center, PFont.Title);
            Stretch(plus.rectTransform, 0, 0, 0, 14);
            v.slotPlus[i] = plus.gameObject;
            var hb = HeroBox(box.transform, "Hero", out v.slotFrames[i], out v.slotFaces[i]);
            Stretch(hb, 6, 6, 6, 6);
            v.slotHeroes[i] = hb.gameObject;
            v.slotButtons[i] = PTap(box, v.slotEdges[i], null, 1.03f);
            var need = PText(col, "Need", "Any hero", 28, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
            TopStrip(need.rectTransform, 0, 244, 0, 36);
            v.slotWho[i] = PText(col, "Who", "Empty", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
            TopStrip(v.slotWho[i].rectTransform, 0, 280, 0, 36);
            v.slotWho[i].enableAutoSizing = true; v.slotWho[i].fontSizeMin = 16; v.slotWho[i].fontSizeMax = 26;
        }
        var rb = PImage(sc.transform, "Rewards", "Card");
        CornerRadius(rb, 22f);
        rb.color = PickBack;
        TopStrip(rb.rectTransform, 32, 436, 32, 140);
        PText(rb.transform, "Label", "Rewards", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(24f, -16f), new Vector2(300f, 40f));
        var rr = NewUI("Row", rb.transform);
        Stretch((RectTransform)rr.transform, 24, 64, 24, 16);
        RewardChips(rr.transform, 0f, 56f, out v.sendRewards, out v.sendRewardIcons, out v.sendRewardAmounts);
        v.hint = PText(sc.transform, "Hint", "Choose any hero for slot 1", 28, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        BottomStrip(v.hint.rectTransform, 32, 160, 32, 44);
        var (sb, _) = PButton(sc.transform, "SendButton", "Button_Gold", "Send", 48, BC, Vector2.zero, new Vector2(100f, 120f));
        BottomStrip((RectTransform)sb.transform, 32, 28, 32, 120);
        v.send = sb;
        v.sendImage = sb.GetComponent<Image>();

        var gridArea = NewUI("Heroes", send.transform);
        Stretch((RectTransform)gridArea.transform, leftW + 24f, 0, 0, 0);
        v.grid = VerticalScroll(gridArea.transform, "Grid", 0, 0, 0, 0, out _);
        var grid = v.grid.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(CardW, CardH);
        grid.spacing = new Vector2(20f, 20f);
        grid.childAlignment = TextAnchor.UpperLeft;
        grid.padding = new RectOffset(8, 0, 8, 24);
        send.SetActive(false);

        v.callout = PCallout(root.transform);
        return root;
    }
}
