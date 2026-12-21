using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Battles tab of the Profile popup (design: https://claude.ai/artifact/NWHNL7g8ALTphTSBkriP8u).
/// Rebuilt with it: Tools > UI > Parchment > Rebuild Profile.</summary>
public static partial class HyperCasualKit
{
    static VerticalLayoutGroup BtColumn(GameObject go, float spacing)
    {
        var l = go.AddComponent<VerticalLayoutGroup>();
        l.spacing = spacing;
        l.childControlWidth = l.childControlHeight = l.childForceExpandWidth = true;
        l.childForceExpandHeight = false;
        return l;
    }

    /// <summary>Equal-width flat buttons in a row (filters, squads).</summary>
    static void BtChips(GameObject row, string[] names, float textSize, out Button[] buttons, out Image[] images, out TMP_Text[] labels)
    {
        var l = row.AddComponent<HorizontalLayoutGroup>();
        l.spacing = 10f;
        l.childControlWidth = l.childControlHeight = l.childForceExpandWidth = l.childForceExpandHeight = true;
        buttons = new Button[names.Length];
        images = new Image[names.Length];
        labels = new TMP_Text[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            images[i] = PImage(row.transform, names[i], "Card", true);
            CornerRadius(images[i], 16f);
            var le = images[i].gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 0f;
            le.flexibleWidth = 1f;
            labels[i] = PText(images[i].transform, "Label", names[i], textSize, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
            Stretch(labels[i].rectTransform, 6, 0, 6, 0);
            labels[i].overflowMode = TextOverflowModes.Ellipsis;
            buttons[i] = PTap(images[i].gameObject, images[i]);
        }
    }

    static (Image, TMP_Text) BtChip(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float textSize)
    {
        var chip = PImage(parent, "Chip", "Chip", anchor, pos, size);
        CornerRadius(chip, 14f);
        var text = PText(chip.transform, "Text", "WON", textSize, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(text.rectTransform, 4, 0, 4, 2);
        return (chip, text);
    }

    static BattlesView MakeBattles(RectTransform p, Transform root, float top)
    {
        var page = NewUI("BattlesPage", p);
        Stretch((RectTransform)page.transform, 0, top, 0, 0);
        var v = page.AddComponent<BattlesView>();
        v.modeIcons = new[] { GameIcon("Nav_Campaign"), GameIcon("Tile_Rankings"), GameIcon("Tile_War"), GameIcon("Tile_Expedition"), GameIcon("Nav_Alliance") };
        PText(page.transform, "Count", $"Last {BattleHistory.Keep} battles", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-32f, 74f), new Vector2(400f, 40f));

        // ---------------------------------------------------------------- list (left)
        const float listW = 700f;
        var filters = NewUI("Filters", page.transform);
        Pin((RectTransform)filters.transform, TL, new Vector2(28f, 0f), new Vector2(listW, 56f));
        BtChips(filters, new[] { "All", "Campaign", "Arena", "PvP", "World" }, 24f, out v.filters, out v.filterImages, out v.filterLabels);

        var listBox = NewUI("ListBox", page.transform);
        var lb = (RectTransform)listBox.transform;
        lb.anchorMin = Vector2.zero;
        lb.anchorMax = new Vector2(0f, 1f);
        lb.offsetMin = new Vector2(28f, 24f);
        lb.offsetMax = new Vector2(28f + listW, -70f);
        var list = VerticalScroll(listBox.transform, "List", 0, 0, 0, 0, out v.scroll);
        BtColumn(list.gameObject, 10f);
        v.rowTemplate = MakeBattleRow(list);

        v.empty = NewUI("Empty", listBox.transform);
        Stretch((RectTransform)v.empty.transform, 0, 0, 0, 0);
        PText(v.empty.transform, "Title", "No battles here yet", 38, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title, MC, new Vector2(0f, 40f), new Vector2(660f, 56f));
        var hint = PText(v.empty.transform, "Hint", "Your next fight shows up here with its replay and battle log.", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Top, PFont.Black, MC, new Vector2(0f, -40f), new Vector2(540f, 80f));
        hint.textWrappingMode = TextWrappingModes.Normal;

        // ---------------------------------------------------------------- the open fight (right)
        var card = PImage(page.transform, "Fight", "Card_Outlined");
        Stretch(card.rectTransform, 28f + listW + 24f, 0, 28, 24);
        v.detail = NewUI("Detail", card.transform);
        Stretch((RectTransform)v.detail.transform, 24, 20, 24, 20);
        BtColumn(v.detail, 12f);
        GameObject Block(string name, float height, float flex = 0f)
        {
            var b = NewUI(name, v.detail.transform);
            var le = b.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = height;
            le.flexibleHeight = flex;
            return b;
        }
        var head = Block("Head", 46f);
        (v.chip, v.chipText) = BtChip(head.transform, ML, Vector2.zero, new Vector2(206f, 46f), 24f);
        v.meta = PText(head.transform, "Meta", "World Map · 4m ago · Round 16 / 30", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.meta.rectTransform, 222, 0, 0, 2);
        v.meta.overflowMode = TextOverflowModes.Ellipsis;
        var name = Block("TitleRow", 50f);
        v.title = PText(name.transform, "Title", "You beat Naga", 36, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        Stretch(v.title.rectTransform, 0, 0, 220, 0);
        v.title.enableAutoSizing = true;
        v.title.fontSizeMin = 22;
        v.title.fontSizeMax = 36;
        v.title.overflowMode = TextOverflowModes.Ellipsis;
        v.delta = PText(name.transform, "Delta", "+8 ELO", 34, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, MR, Vector2.zero, new Vector2(210f, 50f));
        v.delta.enableAutoSizing = true;
        v.delta.fontSizeMin = 16;
        v.delta.fontSizeMax = 34;
        v.squadRow = Block("Squads", 48f);
        BtChips(v.squadRow, new[] { "Squad1", "Squad2", "Squad3", "Squad4", "Squad5" }, 20f, out v.squads, out v.squadImages, out v.squadLabels);

        v.sideNames = new TMP_Text[2];
        v.sidePowers = new TMP_Text[2];
        v.heroes = new BattleHeroView[10];
        for (int s = 0; s < 2; s++)
        {
            var side = Block(s == 0 ? "Mine" : "Theirs", 164f, 1f);
            var back = AddImage(side, ParchmentKit.S("Card"), true);
            back.raycastTarget = false;
            CornerRadius(back, 18f);
            back.color = ParchmentKit.Hex(s == 0 ? "E4EEDC" : "F6E0D8");
            // centred in the space it gets: a rally's squad row makes both sides smaller
            var body = NewUI("Body", side.transform);
            Pin((RectTransform)body.transform, MC, Vector2.zero, new Vector2(700f, 158f));
            v.sideNames[s] = PText(body.transform, "Name", "You", 27, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, Vector2.zero, new Vector2(480f, 40f));
            v.sideNames[s].overflowMode = TextOverflowModes.Ellipsis;
            v.sidePowers[s] = PText(body.transform, "Power", "Power 0", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, TR, Vector2.zero, new Vector2(210f, 40f));
            for (int i = 0; i < 5; i++)
            {
                var cell = NewUI("Hero" + i, body.transform);
                Pin((RectTransform)cell.transform, TL, new Vector2(i * 141f, -42f), new Vector2(136f, 116f));
                var h = cell.AddComponent<BattleHeroView>();
                h.face = PvFace(cell.transform, "Face", TC, Vector2.zero, 84f);
                h.face.SetPicked(false);
                var fell = PImage(h.face.transform, "Fell", "Card", BC, new Vector2(0f, 4f), new Vector2(74f, 24f));
                CornerRadius(fell, 10f);
                fell.color = ParchmentKit.Hex("A32C20");
                PText(fell.transform, "Text", "Fell", 18, Color.white, TextAlignmentOptions.Center, PFont.Black).rectTransform.Fill();
                h.fell = fell.gameObject;
                h.label = PText(cell.transform, "Label", "Agni <color=#A3372B>178</color>", 20, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black, BC, Vector2.zero, new Vector2(140f, 30f));
                h.label.enableAutoSizing = true;
                h.label.fontSizeMin = 13;
                h.label.fontSizeMax = 20;
                v.heroes[s * 5 + i] = h;
            }
        }

        var foot = Block("Foot", 92f);
        v.buttons = NewUI("Buttons", foot.transform);
        Stretch((RectTransform)v.buttons.transform, 0, 0, 0, 0);
        (v.log, _) = PButton(v.buttons.transform, "Log", "Button_Teal", "Battle log", 33, ML, Vector2.zero, new Vector2(286f, 92f));
        (v.watch, _) = PButton(v.buttons.transform, "Watch", "Button_Gold", "Watch replay", 38, MR, Vector2.zero, new Vector2(430f, 92f));
        var note = PImage(foot.transform, "Note", "Card");
        note.rectTransform.Fill();
        CornerRadius(note, 20f);
        note.color = ParchmentKit.Hex("E6D6BC");
        v.note = note.gameObject;
        v.noteText = PText(note.transform, "Text", "", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.noteText.rectTransform, 20, 0, 20, 0);
        v.noteText.textWrappingMode = TextWrappingModes.Normal;

        // ---------------------------------------------------------------- the battle log window
        v.logPopup = NewUI("BattleLog", root);
        Stretch((RectTransform)v.logPopup.transform, 0, 0, 0, 0);
        var lp = PModal(v.logPopup, new Vector2(1260f, 930f), "Battle log", out _, out v.logClose, out _);
        (v.logChip, v.logChipText) = BtChip(lp, TL, new Vector2(24f, -20f), new Vector2(206f, 44f), 24f);
        v.logTitle = PText(lp, "Title", "You beat Naga", 25, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(248f, -20f), new Vector2(560f, 44f));
        v.logTitle.overflowMode = TextOverflowModes.Ellipsis;
        PText(lp, "Legend", "<color=#23723A>Your team</color>   <color=#A3372B>Enemy</color>", 25, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-24f, -20f), new Vector2(380f, 44f));
        var box = PImage(lp, "Box", "Card");
        CornerRadius(box, 18f);
        box.color = ParchmentKit.Card;
        Stretch(box.rectTransform, 24, 80, 24, 20);
        var log = VerticalScroll(box.transform, "Lines", 22, 14, 22, 14, out v.logScroll);
        BtColumn(log.gameObject, 14f);
        var round = NewUI("Round", log);
        BtColumn(round, 6f);
        v.roundTemplate = round.AddComponent<BattleRoundView>();
        var rh = PImage(round.transform, "Head", "Card");
        CornerRadius(rh, 12f);
        rh.color = ParchmentKit.Hex("EAD9BE");
        rh.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;
        v.roundTemplate.head = PText(rh.transform, "Text", "Round 1", 28, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        Stretch(v.roundTemplate.head.rectTransform, 16, 0, 16, 0);
        v.roundTemplate.lines = PText(round.transform, "Lines", "", 24, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Black);
        v.roundTemplate.lines.textWrappingMode = TextWrappingModes.Normal;
        v.roundTemplate.lines.lineSpacing = 14f;
        v.roundTemplate.lines.margin = new Vector4(16f, 0f, 16f, 0f);
        round.SetActive(false);
        v.logPopup.SetActive(false);
        page.SetActive(false);
        return v;
    }

    static BattleRowView MakeBattleRow(Transform list)
    {
        var rim = PImage(list, "Row", "Card", true);
        CornerRadius(rim, 22f);
        var le = rim.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 112f;
        var v = rim.gameObject.AddComponent<BattleRowView>();
        v.rim = rim;
        v.background = PImage(rim.transform, "Back", "Card");
        CornerRadius(v.background, 18f);
        Stretch(v.background.rectTransform, 4, 4, 4, 4);
        v.face = PvFace(rim.transform, "Face", ML, new Vector2(14f, 0f), 88f);
        v.face.SetPicked(false);
        v.modeIcon = PIcon(rim.transform, "Mode", GameIcon("Nav_Campaign"), ML, new Vector2(72f, -26f), 46f, Color.white);
        v.title = PText(rim.transform, "Title", "Naga", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        Stretch(v.title.rectTransform, 130, 12, 190, 52);
        v.title.overflowMode = TextOverflowModes.Ellipsis;
        v.sub = PText(rim.transform, "Sub", "World Map", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.sub.rectTransform, 130, 60, 190, 14);
        v.sub.overflowMode = TextOverflowModes.Ellipsis;
        (v.chip, v.chipText) = BtChip(rim.transform, TR, new Vector2(-16f, -14f), new Vector2(158f, 42f), 23f);
        v.age = PText(rim.transform, "Age", "4m ago", 21, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, BR, new Vector2(-16f, 14f), new Vector2(158f, 34f));
        v.button = PTap(rim.gameObject, rim, null, 1.01f);
        rim.gameObject.SetActive(false);
        return v;
    }
}
