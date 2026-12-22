using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Mail screen (Design boards "Mail: system mail", "Mail: Alliance tab", "Mail: Reports tab" and the battle report
/// Details popup): System / Alliance / Reports tabs, the list on the left, the open mail on the right.
/// Tools > UI > Parchment > Rebuild Mail
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Mail", priority = 46)]
    public static void RebuildMail()
    {
        var reg = Screens();
        BuildMail(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildMail(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.mail = SavePrefab<MailView>(MakeMail(reg.rewardTile), ScreenDir, "Mail", overwrite);
    }

    static GameObject MakeMail(RewardTileView tile)
    {
        const float head = 116f, side = 20f, listW = 760f, P = 24f;
        var root = PRoot("Mail");
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<MailView>();
        v.tilePrefab = tile;
        v.goldButton = ParchmentKit.S("Button_Gold");
        v.greyButton = ParchmentKit.S("Button_Grey");
        v.iconMail = GameIcon("Nav_Mail");
        v.iconChest = GameIcon("Chest_Epic");
        v.iconArena = GameIcon("Tile_Rankings");

        var header = PHeader(root.transform, "Mail");
        v.back = header.back;
        header.title.rectTransform.sizeDelta = new Vector2(200f, 76f);

        // ---------------------------------------------------------------- tabs on the panel's top edge
        string[] names = { "System", "Alliance", "Reports" };
        v.tabs = new Button[3];
        v.tabImages = new Image[3];
        v.tabLabels = new TMP_Text[3];
        v.tabBadges = new GameObject[3];
        v.tabBadgeTexts = new TMP_Text[3];
        v.tabOn = ParchmentKit.S("Tab_Active");
        v.tabOff = ParchmentKit.S("Tab_Inactive");
        for (int i = 0; i < 3; i++)
        {
            var t = PImage(root.transform, names[i] + "Tab", i == 0 ? "Tab_Active" : "Tab_Inactive", TL, new Vector2(380f + i * 256f, -(head - 84f)), new Vector2(240f, 84f), true);
            v.tabImages[i] = t;
            v.tabLabels[i] = PText(t.transform, "Label", names[i], 34, i == 0 ? v.tabOnText : v.tabOffText, TextAlignmentOptions.Center, PFont.Title);
            Stretch(v.tabLabels[i].rectTransform, 6, 0, 6, 6);
            v.tabs[i] = PTap(t.gameObject, t, null, 1.03f);
            var dot = PDot(t.transform, TR, new Vector2(10f, 12f), 42f);
            v.tabBadgeTexts[i] = PText(dot.transform, "Count", "1", 22, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(v.tabBadgeTexts[i].rectTransform, 0, 0, 0, 3);
            v.tabBadges[i] = dot;
            dot.SetActive(false);
        }
        var keep = PImage(root.transform, "Keep", "Pill_Dark", TR, new Vector2(-28f, -30f), new Vector2(420f, 58f));
        var keepText = PText(keep.transform, "Text", $"Mail is kept for {PlayerMail.KeepDays} days", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(keepText.rectTransform, 10, 0, 10, 3);

        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ---------------------------------------------------------------- the list (left)
        var left = NewUI("Left", panel.transform);
        var lrt = (RectTransform)left.transform;
        lrt.anchorMin = new Vector2(0f, 0f);
        lrt.anchorMax = new Vector2(0f, 1f);
        lrt.pivot = new Vector2(0f, 0.5f);
        lrt.offsetMin = new Vector2(P, P);
        lrt.offsetMax = new Vector2(P + listW, -P);

        v.list = VerticalScroll(left.transform, "List", 0, 0, 0, 116, out v.scroll);
        var vl = v.list.GetComponent<VerticalLayoutGroup>();
        if (vl == null) vl = v.list.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 12f;
        vl.padding = new RectOffset(0, 0, 0, 12);
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        v.rowTemplate = MakeMailRow(v.list);
        v.rowTemplate.gameObject.SetActive(false);

        v.empty = PText(left.transform, "Empty", "No mail here", 32, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.empty.rectTransform, 0, 0, 0, 116);
        v.empty.textWrappingMode = TextWrappingModes.Normal;

        Button del, all;
        (del, _) = PButton(left.transform, "DeleteRead", "Button_Grey", "Delete read", 34, BL, new Vector2(0f, 0f), new Vector2(300f, 96f));
        v.deleteRead = del;
        TMP_Text allLabel;
        (all, allLabel) = PButton(left.transform, "ClaimAll", "Button_Gold", "Claim all", 36, BR, new Vector2(0f, 0f), new Vector2(440f, 96f));
        v.claimAll = all;
        v.claimAllLabel = allLabel;
        v.claimAllImage = all.GetComponent<Image>();

        // ---------------------------------------------------------------- the open mail (right)
        var card = PImage(panel.transform, "Open", "Card_Outlined");
        Stretch(card.rectTransform, P + listW + P, P, P, P);
        card.color = Color.white;

        // letter (System and Alliance)
        var letter = NewUI("Letter", card.transform);
        Stretch((RectTransform)letter.transform, 0, 0, 0, 0);
        v.letter = letter;
        var ib = PImage(letter.transform, "IconBack", "Card", TL, new Vector2(P, -P), new Vector2(96f, 96f));
        CornerRadius(ib, 22f);
        ib.color = ParchmentKit.Hex("D9862F");
        v.letterIcon = PImage(ib.transform, "Icon", "Card");
        v.letterIcon.type = Image.Type.Simple;
        v.letterIcon.preserveAspect = true;
        Stretch(v.letterIcon.rectTransform, 10, 10, 10, 10);
        v.letterTag = PText(ib.transform, "Tag", "WAR", 28, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.letterTag.rectTransform, 0, 0, 0, 3);
        v.letterTitle = PText(letter.transform, "Title", "Arena weekly rewards", 42, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.letterTitle.rectTransform, 140, 22, P, 62);
        v.letterTitle.overflowMode = TextOverflowModes.Ellipsis;
        v.letterSub = PText(letter.transform, "Sub", "System · today · expires in 30 days", 24, ParchmentKit.Hex("8A6A4C"), TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.letterSub.rectTransform, 140, 84, P, 36);
        v.letterBody = PText(letter.transform, "Body", "Text", 30, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black);
        Stretch(v.letterBody.rectTransform, P + 4, 148, P + 4, 400);
        v.letterBody.textWrappingMode = TextWrappingModes.Normal;
        v.letterBody.overflowMode = TextOverflowModes.Ellipsis;
        v.letterBody.lineSpacing = 8f;

        var att = PImage(letter.transform, "Attachments", "Card");
        CornerRadius(att, 20f);
        att.color = ParchmentKit.Parchment;
        BottomStrip(att.rectTransform, P, 144, P, 240);
        v.attachments = att.gameObject;
        v.attachmentsLabel = PText(att.transform, "Label", "ATTACHED", 24, ParchmentKit.Hex("8A6A4C"), TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(20f, -12f), new Vector2(400f, 36f));
        var arow = NewUI("Row", att.transform);
        v.attachmentRow = (RectTransform)arow.transform;
        Stretch(v.attachmentRow, 20, 54, 20, 16);
        var hl = arow.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 16f;
        hl.childAlignment = TextAnchor.MiddleLeft;
        hl.childControlWidth = hl.childControlHeight = false;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;

        TMP_Text claimLabel;
        (v.claim, claimLabel) = PButton(letter.transform, "Claim", "Button_Gold", "Claim", 40, BR, new Vector2(-P, P), new Vector2(320f, 100f));
        v.claimLabel = claimLabel;
        v.claimImage = v.claim.GetComponent<Image>();
        (v.delete, _) = PButton(letter.transform, "Delete", "Button_Grey", "Delete", 36, BR, new Vector2(-P - 340f, P), new Vector2(220f, 100f));

        // report (Reports tab)
        var rep = NewUI("Report", card.transform);
        Stretch((RectTransform)rep.transform, 0, 0, 0, 0);
        v.reportCard = rep;
        v.reportChip = PImage(rep.transform, "Chip", "Chip", TL, new Vector2(P, -P - 4f), new Vector2(250f, 50f));
        CornerRadius(v.reportChip, 14f);
        v.reportChipText = PText(v.reportChip.transform, "Text", "DEFENCE HELD", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.reportChipText.rectTransform, 4, 0, 4, 3);
        v.reportSub = PText(rep.transform, "Sub", "Arena · 1h ago", 24, ParchmentKit.Hex("8A6A4C"), TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(P + 270f, -P - 8f), new Vector2(520f, 40f));
        v.reportDelta = PText(rep.transform, "Delta", "+5", 48, ParchmentKit.Hex("3E9B4F"), TextAlignmentOptions.Right, PFont.Title, TR, new Vector2(-P, -P), new Vector2(300f, 60f));
        v.reportTitle = PText(rep.transform, "Title", "Tarak attacked you", 40, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.reportTitle.rectTransform, P, 96, P, 58);
        v.reportTitle.overflowMode = TextOverflowModes.Ellipsis;

        RectTransform SideCard(string name, float anchorX, Color tint, out TMP_Text who, out TMP_Text power, out AvatarIconView[] faces)
        {
            var c = PImage(rep.transform, name, "Card");
            CornerRadius(c, 20f);
            c.color = tint;
            var rt = c.rectTransform;
            rt.anchorMin = new Vector2(anchorX, 1f);
            rt.anchorMax = new Vector2(anchorX + 0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(anchorX == 0f ? P : 10f, -176f - 190f);
            rt.offsetMax = new Vector2(anchorX == 0f ? -10f : -P, -176f);
            who = PText(c.transform, "Name", "You", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(18f, -12f), new Vector2(300f, 44f));
            who.overflowMode = TextOverflowModes.Ellipsis;
            power = PText(c.transform, "Power", "Power 0", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-18f, -16f), new Vector2(200f, 40f));
            faces = new AvatarIconView[5];
            for (int i = 0; i < 5; i++) faces[i] = PvFace(c.transform, "Hero" + i, TL, new Vector2(18f + i * 92f, -80f), 84f);
            return rt;
        }
        SideCard("Mine", 0f, ParchmentKit.Hex("E3F1E2"), out v.mineName, out v.minePower, out v.mineFaces);
        SideCard("Theirs", 0.5f, ParchmentKit.Hex("F6E0DC"), out v.theirName, out v.theirPower, out v.theirFaces);
        v.reportNote = PText(rep.transform, "Note", "", 26, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black);
        Stretch(v.reportNote.rectTransform, P + 4, 390, P + 4, 150);
        v.reportNote.textWrappingMode = TextWrappingModes.Normal;
        v.reportLoot = MakeLootRow(rep.transform, "Lost in the raid", ParchmentKit.Hex("F6E0DC"));
        TopStrip((RectTransform)v.reportLoot.transform, P, 390, P, 110);
        var won = NewUI("Rewards", rep.transform);
        v.reportRewards = won;
        TopStrip((RectTransform)won.transform, P, 390, P, 176);
        PText(won.transform, "Label", "Rewards received", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(4f, 0f), new Vector2(500f, 36f));
        var wrow = NewUI("Row", won.transform);
        v.reportRewardRow = (RectTransform)wrow.transform;
        Stretch(v.reportRewardRow, 16, 56, 0, 0);
        var wl = wrow.AddComponent<HorizontalLayoutGroup>();
        wl.spacing = 36f;   // a tile's frame is drawn about 13 outside its box
        wl.childAlignment = TextAnchor.MiddleLeft;
        wl.childControlWidth = wl.childControlHeight = false;
        wl.childForceExpandWidth = wl.childForceExpandHeight = false;
        var squads = NewUI("RallySquads", rep.transform);
        v.rallySquads = (RectTransform)squads.transform;
        TopStrip(v.rallySquads, P, 602, P, 184);
        var grid = squads.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(440f, 82f);
        grid.spacing = new Vector2(14f, 10f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        var sq = PImage(squads.transform, "SquadTemplate", "Card");
        CornerRadius(sq, 16f);
        sq.color = ParchmentKit.Hex("F1E6D2");
        var sv = sq.gameObject.AddComponent<RallySquadView>();
        sv.faces = new[] { PvFace(sq.transform, "Avatar", ML, new Vector2(9f, 0f), 64f) };
        sv.title = PText(sq.transform, "Name", "Arjun99", 26, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
        Stretch(sv.title.rectTransform, 86, 6, 124, 40);
        sv.title.overflowMode = TextOverflowModes.Ellipsis;
        sv.info = PText(sq.transform, "Damage", "1,153 damage", 24, ParchmentKit.Hex("B5432E"), TextAlignmentOptions.Left, PFont.Black);
        Stretch(sv.info.rectTransform, 86, 40, 124, 6);
        (sv.play, _) = PButton(sq.transform, "Watch", "Button_Gold", "Watch", 25, MR, new Vector2(-8f, 0f), new Vector2(112f, 64f));
        v.rallySquadTemplate = sv;
        (v.details, _) = PButton(rep.transform, "Details", "Button_Teal", "Details", 40, BR, new Vector2(-P, P), new Vector2(320f, 100f));
        (v.reportDelete, _) = PButton(rep.transform, "Delete", "Button_Grey", "Delete", 36, BR, new Vector2(-P - 340f, P), new Vector2(220f, 100f));
        (v.watch, _) = PButton(rep.transform, "Watch", "Button_Gold", "Watch replay", 38, BL, new Vector2(P, P), new Vector2(360f, 100f));
        rep.SetActive(false);
        v.scoutCard = MakeScoutReport(card.transform, P);

        // ---------------------------------------------------------------- battle report popup
        var pop = NewUI("ReportPopup", root.transform);
        Stretch((RectTransform)pop.transform, 0, 0, 0, 0);
        v.popup = pop;
        v.popupRoot = (RectTransform)pop.transform;
        var dim = pop.AddComponent<Image>();
        dim.color = new Color(0.08f, 0.05f, 0.03f, 0.6f);
        var win = PImage(pop.transform, "Window", "Card_Outlined", MC, Vector2.zero, new Vector2(1660f, 940f));
        win.color = ParchmentKit.Parchment;
        var head2 = PImage(win.transform, "Header", "Card");
        CornerRadius(head2, 22f);
        TopStrip(head2.rectTransform, 10, 10, 10, 112);
        v.popupHeader = head2;
        v.popupTitle = PText(head2.transform, "Title", "Defence held", 48, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined, TL, new Vector2(28f, -8f), new Vector2(900f, 62f));
        v.popupSub = PText(head2.transform, "Sub", "Arena · 1h ago", 26, Color.white, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(30f, -70f), new Vector2(1200f, 36f));
        (v.popupClose, _) = PButton(head2.transform, "Close", "Button_Red", "X", 40, MR, new Vector2(-18f, 0f), new Vector2(76f, 76f));

        MailHeroRowView[] Column(string name, float anchorX, out TMP_Text who, out TMP_Text power)
        {
            var col = NewUI(name, win.transform);
            var rt = (RectTransform)col.transform;
            rt.anchorMin = new Vector2(anchorX, 0f);
            rt.anchorMax = new Vector2(anchorX + 0.5f, 1f);
            rt.offsetMin = new Vector2(anchorX == 0f ? 30f : 15f, 100f);
            rt.offsetMax = new Vector2(anchorX == 0f ? -15f : -30f, -136f);
            who = PText(col.transform, "Name", "You", 34, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, Vector2.zero, new Vector2(460f, 50f));
            who.overflowMode = TextOverflowModes.Ellipsis;
            power = PText(col.transform, "Power", "Power 0", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(0f, -6f), new Vector2(300f, 40f));
            var rows = new MailHeroRowView[5];
            for (int i = 0; i < 5; i++)
            {
                var r = PImage(col.transform, "Hero" + i, "Card");
                CornerRadius(r, 18f);
                r.color = ParchmentKit.Card;
                TopStrip(r.rectTransform, 0, 62 + i * 122, 0, 110);
                var h = r.gameObject.AddComponent<MailHeroRowView>();
                h.group = r.gameObject.AddComponent<CanvasGroup>();
                h.face = PvFace(r.transform, "Face", ML, new Vector2(10f, 0f), 92f);
                h.heroName = PText(r.transform, "Name", "Agni · Lv 12", 28, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(116f, -10f), new Vector2(360f, 40f));
                h.heroName.overflowMode = TextOverflowModes.Ellipsis;
                h.tags = PText(r.transform, "Tags", "MVP", 24, ParchmentKit.Hex("C07A1A"), TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-14f, -12f), new Vector2(240f, 36f));
                h.bar = PBar(r.transform, "Bar", "Bar_Fill_Red", 3f);
                var brt = (RectTransform)h.bar.transform;
                brt.anchorMin = new Vector2(0f, 0f);
                brt.anchorMax = new Vector2(1f, 0f);
                brt.pivot = new Vector2(0.5f, 0f);
                brt.offsetMin = new Vector2(116f, 20f);
                brt.offsetMax = new Vector2(-150f, 46f);
                h.damage = PText(r.transform, "Damage", "0", 28, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black, BR, new Vector2(-14f, 14f), new Vector2(130f, 40f));
                rows[i] = h;
            }
            return rows;
        }
        v.popupMine = Column("Mine", 0f, out v.popupMineName, out v.popupMinePower);
        v.popupTheirs = Column("Theirs", 0.5f, out v.popupTheirName, out v.popupTheirPower);
        v.popupDelta = PText(win.transform, "Delta", "+5 pts", 44, ParchmentKit.Hex("3E9B4F"), TextAlignmentOptions.Left, PFont.Title, BL, new Vector2(30f, 22f), new Vector2(360f, 64f));
        v.popupNote = PText(win.transform, "Note", "", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, BL, new Vector2(400f, 30f), new Vector2(1220f, 50f));
        v.popupNote.overflowMode = TextOverflowModes.Ellipsis;
        pop.SetActive(false);

        v.callout = PCallout(root.transform);
        return root;
    }

    /// <summary>A mail in the list: icon box (an alliance tag, or the opponent's face on reports), title, sender and age.</summary>
    static MailRowView MakeMailRow(Transform parent)
    {
        var go = NewUI("MailRow", parent);
        Size(go, 760f, 108f);
        go.AddComponent<LayoutElement>().preferredHeight = 108f;
        var v = go.AddComponent<MailRowView>();
        v.background = AddImage(go, ParchmentKit.S("Card_Outlined"), true);
        v.group = go.AddComponent<CanvasGroup>();
        v.button = PTap(go, v.background, null, 1.01f);

        v.iconBack = PImage(go.transform, "IconBack", "Card", ML, new Vector2(14f, 0f), new Vector2(80f, 80f));
        CornerRadius(v.iconBack, 18f);
        v.icon = PImage(v.iconBack.transform, "Icon", "Card");
        v.icon.type = Image.Type.Simple;
        v.icon.preserveAspect = true;
        Stretch(v.icon.rectTransform, 8, 8, 8, 8);
        v.iconTag = PText(v.iconBack.transform, "Tag", "WAR", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.iconTag.rectTransform, 0, 0, 0, 3);
        v.face = PvFace(go.transform, "Face", ML, new Vector2(14f, 0f), 80f);

        v.title = PText(go.transform, "Title", "Arena weekly rewards", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.title.rectTransform, 110, 14, 206, 44);   // stops before the delta (right 44..194)
        v.title.overflowMode = TextOverflowModes.Ellipsis;
        v.sub = PText(go.transform, "Sub", "System · today", 22, ParchmentKit.Hex("8A6A4C"), TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.sub.rectTransform, 110, 60, 150, 34);
        v.sub.overflowMode = TextOverflowModes.Ellipsis;
        v.delta = PText(go.transform, "Delta", "+5", 28, ParchmentKit.Hex("3E9B4F"), TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-44f, 0f), new Vector2(150f, 44f));
        v.delta.enableAutoSizing = true;   // "+5 defence points" shrinks to fit instead of running into the title
        v.delta.fontSizeMin = 16f;
        v.delta.fontSizeMax = 28f;
        v.delta.textWrappingMode = TextWrappingModes.NoWrap;

        v.loot = MakeLoot(go.transform, 2, new Vector2(102f, 36f), 2f, 28f, 20f);
        Pin((RectTransform)v.loot.transform, MR, new Vector2(-28f, 0f), new Vector2(206f, 74f));

        var coin = NewUI("Reward", go.transform);
        Pin((RectTransform)coin.transform, MR, new Vector2(-48f, 0f), new Vector2(44f, 44f));
        var ci = AddImage(coin, GameIcon("Chest_Rare"), false);
        ci.preserveAspect = true;
        ci.raycastTarget = false;
        v.reward = coin;
        var fresh = PImage(go.transform, "New", "Chip", TL, new Vector2(4f, -4f), new Vector2(70f, 32f));   // on the picture's corner
        CornerRadius(fresh, 12f);
        fresh.color = ParchmentKit.Hex("E0453A");
        fresh.raycastTarget = false;
        var freshText = PText(fresh.transform, "Text", "NEW", 20, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(freshText.rectTransform, 0, 0, 0, 2);
        v.unread = fresh.gameObject;
        return v;
    }

    /// <summary>Up to four icon + number chips, in rows of <paramref name="cols"/>.</summary>
    static LootView MakeLoot(Transform parent, int cols, Vector2 chip, float gap, float icon, float font)
    {
        var go = NewUI("Loot", parent);
        var v = go.AddComponent<LootView>();
        v.chips = new GameObject[4];
        v.icons = new Image[4];
        v.amounts = new TMP_Text[4];
        for (int i = 0; i < 4; i++)
        {
            var c = NewUI("Chip" + i, go.transform);
            Pin((RectTransform)c.transform, TL, new Vector2((i % cols) * (chip.x + gap), -(i / cols) * (chip.y + gap)), chip);
            float pad = (chip.y - icon) / 2f;
            var ic = NewUI("Icon", c.transform);
            Pin((RectTransform)ic.transform, ML, new Vector2(pad, 0f), new Vector2(icon, icon));
            v.icons[i] = AddImage(ic, GameIcon("Coin"), false);
            v.icons[i].preserveAspect = true;
            v.icons[i].raycastTarget = false;
            v.amounts[i] = PText(c.transform, "Amount", "-50K", font, ParchmentKit.Hex("C0392B"), TextAlignmentOptions.MidlineLeft, PFont.Black);
            Stretch(v.amounts[i].rectTransform, icon + pad * 2f, 0, 0, 2);
            v.amounts[i].enableAutoSizing = true;
            v.amounts[i].fontSizeMin = 14f;
            v.amounts[i].fontSizeMax = font;
            v.amounts[i].textWrappingMode = TextWrappingModes.NoWrap;
            v.chips[i] = c;
        }
        go.SetActive(false);
        return v;
    }

    /// <summary>A label over one row of four loot chips.</summary>
    static LootView MakeLootRow(Transform parent, string label, Color chip)
    {
        var v = MakeLoot(parent, 4, new Vector2(190f, 64f), 12f, 46f, 30f);
        PText(v.transform, "Label", label, 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(4f, 0f), new Vector2(500f, 36f));
        foreach (var c in v.chips)
        {
            ((RectTransform)c.transform).anchoredPosition += new Vector2(0f, -44f);   // under the label
            var back = AddImage(c, ParchmentKit.S("Card"), false);
            back.color = chip;
            back.preserveAspect = false;
            back.type = Image.Type.Sliced;
            CornerRadius(back, 16f);
        }
        return v;
    }

    /// <summary>The scout report in the open-mail card: Hamsa header, lineup tabs (buildings), power/info/HP, the 4x4
    /// formation with faces and levels, the heroes' rows, and Go to / Attack / Delete. Laid out from the approved design.</summary>
    static ScoutReportView MakeScoutReport(Transform card, float P)
    {
        var go = NewUI("Scout", card);
        Stretch((RectTransform)go.transform, 0, 0, 0, 0);
        var v = go.AddComponent<ScoutReportView>();
        var t = go.transform;
        v.face = PvFace(t, "Hamsa", TL, new Vector2(P, -P), 96f);
        v.title = PText(t, "Title", "Scout report", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.title.rectTransform, P + 116, P, P, 54);
        v.title.overflowMode = TextOverflowModes.Ellipsis;
        v.sub = PText(t, "Sub", "Castle Defence · scouted now", 22, ParchmentKit.Hex("8A6A4C"), TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.sub.rectTransform, P + 116, P + 58, P, 34);
        v.sub.overflowMode = TextOverflowModes.Ellipsis;

        // a building's 5 lineups
        var tabs = NewUI("Tabs", t);
        TopStrip((RectTransform)tabs.transform, P, 140, P, 64);
        v.tabsRoot = tabs;
        v.tabs = new Button[5];
        v.tabImages = new Image[5];
        v.tabTexts = new TMP_Text[5];
        for (int i = 0; i < 5; i++)
        {
            var b = PImage(tabs.transform, "Tab" + (i + 1), "Card", true);
            CornerRadius(b, 14f);
            var rt = b.rectTransform;
            rt.anchorMin = new Vector2(i / 5f, 0f);
            rt.anchorMax = new Vector2((i + 1) / 5f, 1f);
            rt.offsetMin = new Vector2(i == 0 ? 0f : 4f, 0f);
            rt.offsetMax = new Vector2(i == 4 ? 0f : -4f, 0f);
            var l = PText(b.transform, "Text", "Lineup", 20, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
            Stretch(l.rectTransform, 4, 2, 4, 2);
            l.lineSpacing = -20f;
            v.tabs[i] = PTap(b.gameObject, b, l, 1.03f);
            v.tabImages[i] = b;
            v.tabTexts[i] = l;
        }

        // everything under the header (and tabs): power, info, HP, formation, hero rows
        var body = NewUI("Body", t);
        v.body = (RectTransform)body.transform;
        Stretch(v.body, P, 140, P, 140);
        var bt = body.transform;
        var pw = PImage(bt, "Power", "Pill_Dark", TL, Vector2.zero, new Vector2(250f, 48f));
        pw.color = ParchmentKit.Hex("6E5A48");
        var bolt = NewUI("Icon", pw.transform);
        Pin((RectTransform)bolt.transform, ML, new Vector2(14f, 1f), new Vector2(24f, 26f));
        var boltImg = AddImage(bolt, HudIcon("Bolt"), false);
        boltImg.color = ParchmentKit.Hex("9FE0FF");
        boltImg.preserveAspect = true;
        boltImg.raycastTarget = false;
        v.power = PText(pw.transform, "Value", "Power 0", 22, Color.white, TextAlignmentOptions.MidlineLeft, PFont.Black);
        Stretch(v.power.rectTransform, 46, 0, 10, 3);
        v.info = PText(bt, "Info", "5 heroes defending", 22, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black, TL, new Vector2(266f, 0f), new Vector2(330f, 48f));
        var hp = NewUI("Hp", bt);
        Pin((RectTransform)hp.transform, TR, new Vector2(0f, -6f), new Vector2(380f, 36f));
        v.hpRoot = hp;
        v.hpBar = PBar(hp.transform, "Bar", "Bar_Fill_Red", 4f);
        Stretch((RectTransform)v.hpBar.transform, 0, 0, 0, 0);
        v.hpText = PText(hp.transform, "Text", "HP", 18, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.hpText.rectTransform, 6, 0, 6, 2);

        PText(bt, "FormationLabel", "FORMATION · FRONT →", 16, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black, TL, new Vector2(0f, -60f), new Vector2(344f, 22f));
        const float cell = 80f, step = 86f;
        v.cells = new Image[16];
        v.cellFaces = new AvatarIconView[16];
        v.cellLevels = new TMP_Text[16];
        for (int i = 0; i < 16; i++)
        {
            int r = i / 4, c = i % 4;
            var bg = PImage(bt, "Cell" + i, "Card", TL, new Vector2(c * step, -88f - r * step), new Vector2(cell, cell));
            CornerRadius(bg, 12f);
            bg.color = new Color(0.23f, 0.16f, 0.12f, 0.12f);
            v.cells[i] = bg;
            v.cellFaces[i] = PvFace(bg.transform, "Face", MC, Vector2.zero, cell);
            v.cellFaces[i].gameObject.SetActive(false);
            v.cellLevels[i] = PText(bg.transform, "Lv", "", 15, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 2f), new Vector2(cell, 20f));
        }

        v.rows = new GameObject[5];
        v.rowFaces = new AvatarIconView[5];
        v.rowNames = new TMP_Text[5];
        v.rowSkills = new TMP_Text[5];
        v.rowPowers = new TMP_Text[5];
        for (int i = 0; i < 5; i++)
        {
            var row = PImage(bt, "Hero" + i, "Card");
            CornerRadius(row, 14f);
            row.color = ParchmentKit.Card;
            var rt = row.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(366f, -88f - i * 70f - 64f);
            rt.offsetMax = new Vector2(0f, -88f - i * 70f);
            v.rows[i] = row.gameObject;
            v.rowFaces[i] = PvFace(row.transform, "Face", ML, new Vector2(6f, 0f), 54f);
            v.rowNames[i] = PText(row.transform, "Name", "Hero", 22, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
            Stretch(v.rowNames[i].rectTransform, 70, 0, 120, 26);
            v.rowNames[i].overflowMode = TextOverflowModes.Ellipsis;
            v.rowSkills[i] = PText(row.transform, "Skills", "", 17, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
            Stretch(v.rowSkills[i].rectTransform, 70, 34, 120, 0);
            v.rowSkills[i].overflowMode = TextOverflowModes.Ellipsis;
            v.rowPowers[i] = PText(row.transform, "Power", "0", 20, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-12f, 0f), new Vector2(110f, 30f));
        }

        v.loot = MakeLootRow(bt, "Loot if you win", ParchmentKit.Hex("E3F1E2"));
        TopStrip((RectTransform)v.loot.transform, 0, 448, 0, 110);

        TMP_Text attackLabel, goLabel;
        (v.attack, attackLabel) = PButton(t, "Attack", "Button_Teal", "Attack", 36, BR, new Vector2(-P, P), new Vector2(260f, 96f));
        v.attackLabel = attackLabel;
        var gob = PImage(t, "GoTo", "Card_Outlined", BR, new Vector2(-P - 280f, P), new Vector2(320f, 96f), true);
        goLabel = PText(gob.transform, "Label", "Go to X 0 · Y 0", 24, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
        Stretch(goLabel.rectTransform, 10, 0, 10, 3);
        v.goTo = PTap(gob.gameObject, gob, goLabel, 1.03f);
        v.goToLabel = goLabel;
        (v.delete, _) = PButton(t, "Delete", "Button_Grey", "Delete", 32, BR, new Vector2(-P - 620f, P), new Vector2(200f, 96f));
        go.SetActive(false);
        return v;
    }
}
