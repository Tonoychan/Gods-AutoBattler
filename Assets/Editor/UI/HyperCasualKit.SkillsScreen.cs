using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Skills screen in the parchment look, styled like the Heroes screen: header with type filter chips, a grid of
/// skill tiles (icon edge to edge, type chip, carrier's face), the picked skill's details, and the hero chooser popup.
///   Tools > UI > Parchment > Rebuild Skills Screen
/// Writes Items/SkillCard, Items/ChooserRow and Screens/Skills (overwriting them). The skill popup and picker
/// (Heroes / Lineup) are built in HyperCasualKit.Skills.cs.
/// </summary>
public static partial class HyperCasualKit
{
    const float SkillTileW = 236f, SkillTileH = 318f;   // as wide as the hero cards (canvas: 18% bigger)

    [MenuItem("Tools/UI/Parchment/Rebuild Skills Screen", priority = 48)]
    public static void RebuildSkillsScreen()
    {
        var reg = Screens();
        reg.skillCard = SavePrefab<SkillCardView>(MakeSkillCard(), ItemDir, "SkillCard", true);
        reg.chooserRow = SavePrefab<ChooserRowView>(MakeChooserRow(), ItemDir, "ChooserRow", true);
        reg.skills = SavePrefab<SkillsView>(MakeSkillsScreen(), ScreenDir, "Skills", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Skills screen rebuilt (parchment).");
    }

    /// <summary>An icon that fills a rounded square, with a thin frame over its edge (returns the icon image).</summary>
    static Image PIconSquare(Transform parent, string name, float radius, out RectTransform holder)
    {
        var h = PImage(parent, name, "Card");
        CornerRadius(h, radius);
        h.color = ParchmentKit.Hex("E2B981");
        h.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        holder = h.rectTransform;
        var icon = NewUI("Icon", h.transform);
        Stretch((RectTransform)icon.transform, 0, 0, 0, 0);
        var img = AddImage(icon, UiTheme.Instance.starIcon, false);
        img.preserveAspect = false;
        img.raycastTarget = false;
        var rim = PImage(h.transform, "Frame", "Outline");
        Stretch(rim.rectTransform, 0, 0, 0, 0);
        CornerRadius(rim, radius);
        return img;
    }

    static (Image chip, TextMeshProUGUI text) PChip(Transform parent, string name, string text, float size, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var chip = PImage(parent, name, "Chip", anchor, pos, box);
        CornerRadius(chip, box.y * 0.3f);
        var t = PText(chip.transform, "Text", text, size, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(t.rectTransform, 4, 0, 4, 2);
        t.enableAutoSizing = true;
        t.fontSizeMin = 12;
        t.fontSizeMax = size;
        return (chip, t);
    }

    // ================================================================ items

    static GameObject MakeSkillCard()
    {
        var go = NewUI("SkillCard");
        Size(go, SkillTileW, SkillTileH);
        var v = go.AddComponent<SkillCardView>();
        v.background = AddImage(go, ParchmentKit.S("Card_Outlined"), true);

        v.icon = PIconSquare(go.transform, "IconHolder", 16f, out var holder);
        TopStrip(holder, 8, 8, 8, SkillTileW - 16f);

        var typeChip = PChip(go.transform, "Type", "Assault", 21, TL, new Vector2(14f, -14f), new Vector2(128f, 38f));
        v.typeChip = typeChip.chip;
        v.type = typeChip.text;

        var owner = NestItem(AvatarIconPrefab(), go.transform, "Owner");
        Pin((RectTransform)owner.transform, TR, new Vector2(-12f, -(8f + SkillTileW - 16f - 66f)), new Vector2(62f, 62f));
        v.owner = owner.GetComponent<AvatarIconView>();

        var up = PImage(go.transform, "UpBadge", "Badge_Up", TR, new Vector2(-14f, -14f), new Vector2(46f, 46f));
        PArrow(up.transform, "Arrow", Color.white, -90f, MC, Vector2.zero, new Vector2(30f, 22f));
        v.upBadge = up.gameObject;

        var locked = PImage(go.transform, "Locked", "Pill_Dark", TC, new Vector2(0f, -78f), new Vector2(150f, 42f));
        locked.enabled = false;   // outlined text alone: a dark pill was lost on dark skill art
        PText(locked.transform, "Text", "Locked", 26, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined).rectTransform.Fill();
        v.locked = locked.gameObject;

        v.skillName = PText(go.transform, "Name", "Skill", 28, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
        TopStrip(v.skillName.rectTransform, 8, SkillTileW - 2f, 8, 40);
        v.skillName.enableAutoSizing = true;
        v.skillName.fontSizeMin = 15;
        v.skillName.fontSizeMax = 28;
        v.sub = PText(go.transform, "Sub", "Lv 1", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        TopStrip(v.sub.rectTransform, 8, SkillTileW + 38f, 8, 32);

        // selected: the gold-edged highlight card, a little larger, under the icon and text
        var sel = PImage(go.transform, "Selection", "Card_Highlight");
        Stretch(sel.rectTransform, -6, -6, -6, -6);
        sel.transform.SetAsFirstSibling();
        v.selection = sel.gameObject;
        sel.gameObject.SetActive(false);

        v.button = PTap(go, v.background, null, 1.03f);
        return go;
    }

    static GameObject MakeChooserRow()
    {
        var go = NewUI("ChooserRow");
        Size(go, 1160f, 124f);
        var v = go.AddComponent<ChooserRowView>();
        AddImage(go, ParchmentKit.S("Card_Outlined"), true).raycastTarget = false;
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = 124f;
        v.slotEmpty = ParchmentKit.S("Bar_Track_Light");
        v.slotUsed = ParchmentKit.S("Bar_Track_Light");   // a tan box, so the slot reads as a button on the white row
        v.slotThis = ParchmentKit.S("Card_Highlight");

        var face = NestItem(AvatarIconPrefab(), go.transform, "Face");
        Pin((RectTransform)face.transform, ML, new Vector2(14f, 0f), new Vector2(98f, 98f));
        v.face = face.GetComponent<AvatarIconView>();
        v.heroName = PText(go.transform, "Name", "Hero", 34, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(132f, 18f), new Vector2(380f, 48f));
        var team = PImage(go.transform, "InTeam", "Role_Badge", ML, new Vector2(132f, -26f), new Vector2(96f, 34f));
        PText(team.transform, "Text", "TEAM", 18, Color.white, TextAlignmentOptions.Center, PFont.Black).rectTransform.Fill();
        v.inTeam = team.gameObject;

        const float slotW = 300f, slotH = 96f;
        v.slots = new Button[2];
        v.slotImages = new Image[2];
        v.slotIcons = new Image[2];
        v.slotLabels = new TMP_Text[2];
        v.slotHere = new GameObject[2];
        for (int i = 0; i < 2; i++)
        {
            float x = -14f - (1 - i) * (slotW + 14f);
            var slot = PImage(go.transform, "Slot" + (i + 2), "Card", MR, new Vector2(x, 0f), new Vector2(slotW, slotH), true);
            CornerRadius(slot, 18f);
            v.slotImages[i] = slot;
            v.slotIcons[i] = PIconSquare(slot.transform, "IconHolder", 12f, out var ih);
            Pin(ih, ML, new Vector2(12f, 0f), new Vector2(70f, 70f));
            v.slotLabels[i] = PText(slot.transform, "Label", "Slot 2\nEmpty", 22, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
            Stretch(v.slotLabels[i].rectTransform, 96, 6, 12, 6);
            v.slotLabels[i].textWrappingMode = TextWrappingModes.Normal;
            v.slotLabels[i].overflowMode = TextOverflowModes.Ellipsis;
            v.slotLabels[i].enableAutoSizing = true;   // long names ("Executioner's Edge") shrink to one line
            v.slotLabels[i].fontSizeMin = 15;
            v.slotLabels[i].fontSizeMax = 22;
            var here = PImage(slot.transform, "Here", "Star", TR, new Vector2(-8f, -8f), new Vector2(30f, 30f));
            here.preserveAspect = true;
            v.slotHere[i] = here.gameObject;
            v.slots[i] = PTap(slot.gameObject, slot, null, 1.03f);
        }
        return go;
    }

    // ================================================================ screen

    static GameObject MakeSkillsScreen()
    {
        var root = PRoot("Skills");
        var v = root.AddComponent<SkillsView>();
        v.chipOn = ParchmentKit.S("Card_Highlight");
        v.chipOff = ParchmentKit.S("Bar_Track");
        v.upgradeOn = ParchmentKit.S("Button_Gold");
        v.upgradeOff = ParchmentKit.S("Button_Grey");

        (v.back, _) = PHeader(root.transform, "Skills");
        v.count = PText(root.transform, "Count", "0 / 0 unlocked", 28, PCream, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(330f, -36f), new Vector2(420f, 48f));

        // type filter chips (top right)
        var chips = NewUI("Filters", root.transform);
        Pin((RectTransform)chips.transform, TR, new Vector2(-28f, -26f), new Vector2(900f, 64f));
        var ch = HRow(chips, 12f, TextAnchor.MiddleRight);
        ch.childControlWidth = ch.childControlHeight = false;
        string[] names = { "All", "Assault", "Active", "Passive", "Command" };
        v.filters = new Button[names.Length];
        v.filterImages = new Image[names.Length];
        v.filterLabels = new TMP_Text[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            var chip = PImage(chips.transform, names[i], i == 0 ? "Card_Highlight" : "Bar_Track", true);
            chip.rectTransform.sizeDelta = new Vector2(i == 0 ? 110f : 170f, 64f);
            var label = PText(chip.transform, "Label", names[i], 26, i == 0 ? ParchmentKit.Ink : PCream, TextAlignmentOptions.Center, PFont.Black);
            label.rectTransform.Fill();
            v.filterImages[i] = chip;
            v.filterLabels[i] = label;
            v.filters[i] = PTap(chip.gameObject, chip);
        }

        // ---------------------------------------------------------------- grid (left)
        const float detailW = 720f;
        var panel = PImage(root.transform, "Panel", "Panel");
        Stretch(panel.rectTransform, 24, 116, 24 + detailW + 20, 24);
        v.gridContent = VerticalScroll(panel.transform, "Cards", 28, 28, 28, 20, out v.gridScroll);
        var grid = v.gridContent.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(SkillTileW, SkillTileH);
        grid.spacing = new Vector2(18f, 18f);
        grid.childAlignment = TextAnchor.UpperCenter;
        grid.padding = new RectOffset(0, 0, 4, 24);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 5;

        // ---------------------------------------------------------------- details (right)
        var info = PImage(root.transform, "Detail", "Panel");
        var irt = info.rectTransform;
        irt.anchorMin = new Vector2(1f, 0f);
        irt.anchorMax = Vector2.one;
        irt.pivot = new Vector2(1f, 0.5f);
        irt.offsetMin = new Vector2(-24f - detailW, 24f);
        irt.offsetMax = new Vector2(-24f, -116f);

        var content = NewUI("Content", irt);
        Stretch((RectTransform)content.transform, 0, 0, 0, 0);
        v.detailRoot = content;
        var c = content.transform;

        v.detailIcon = PIconSquare(c, "IconHolder", 24f, out var bigHolder);
        Pin(bigHolder, TL, new Vector2(32f, -32f), new Vector2(180f, 180f));
        v.detailName = PText(c, "Name", "Skill", 44, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(236f, -30f), new Vector2(detailW - 268f, 60f));
        v.detailName.enableAutoSizing = true;
        v.detailName.fontSizeMin = 28;
        v.detailName.fontSizeMax = 44;
        var chipParts = PChip(c, "Type", "Assault", 22, TL, new Vector2(236f, -98f), new Vector2(150f, 40f));
        v.typeChip = chipParts.chip;
        v.typeText = chipParts.text;
        v.trigger = PText(c, "Trigger", "30% chance after a normal attack", 23, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black, TL, new Vector2(236f, -150f), new Vector2(detailW - 268f, 64f));
        v.trigger.textWrappingMode = TextWrappingModes.Normal;

        v.levelText = PText(c, "Level", "Level 1 / 11", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.levelText.rectTransform, 32, 236, 32, 42);
        v.bonusText = PText(c, "Bonus", "No level bonus yet", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black);
        TopStrip(v.bonusText.rectTransform, 260, 242, 32, 36);
        v.levelBar = PBar(c, "LevelBar", "Bar_Fill_Gold", 5f);
        TopStrip((RectTransform)v.levelBar.transform, 32, 284, 32, 36);

        TopStrip(PText(c, "EffectTitle", "Effect", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 32, 340, 32, 42);
        var effect = PImage(c, "EffectBox", "Card_Outlined");
        TopStrip(effect.rectTransform, 32, 388, 32, 210);
        v.detailEffect = PText(effect.transform, "Text", "Effect", 27, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Body);
        Stretch(v.detailEffect.rectTransform, 24, 18, 24, 18);
        v.detailEffect.textWrappingMode = TextWrappingModes.Normal;
        v.detailEffect.enableAutoSizing = true;
        v.detailEffect.fontSizeMin = 18;
        v.detailEffect.fontSizeMax = 27;
        v.detailEffect.lineSpacing = 4f;

        // who carries it
        var ownerRow = PImage(c, "Owner", "Card_Outlined");
        TopStrip(ownerRow.rectTransform, 32, 618, 32, 100);
        var face = NestItem(AvatarIconPrefab(), ownerRow.transform, "Face");
        Pin((RectTransform)face.transform, ML, new Vector2(14f, 0f), new Vector2(76f, 76f));
        v.ownerFace = face.GetComponent<AvatarIconView>();
        var none = PImage(ownerRow.transform, "NoHero", "Tile", ML, new Vector2(14f, 0f), new Vector2(76f, 76f));
        CornerRadius(none, 16f);
        none.color = ParchmentKit.Line;
        PText(none.transform, "Text", "?", 40, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined).rectTransform.Fill();
        v.ownerNone = none.gameObject;
        v.ownerText = PText(ownerRow.transform, "Text", "Equipped on Radha", 27, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.ownerText.rectTransform, 108, 0, 18, 2);
        v.ownerText.textWrappingMode = TextWrappingModes.Normal;

        // buttons: Equip / Move (teal), Unequip (brown), Upgrade with its coin cost (gold)
        const float by = 28f, bh = 108f;
        var equip = PButton(c, "Equip", "Button_Teal", "Equip", 36, BL, new Vector2(32f, by), new Vector2(250f, bh));
        v.equip = equip.button;
        v.equipLabel = equip.label;
        (v.unequip, _) = PButton(c, "Unequip", "Button_Brown", "Unequip", 30, BL, new Vector2(32f + 250f + 14f, by), new Vector2(150f, bh));
        v.upgrade = PUpgradeButton(c, BR, new Vector2(-32f, by), new Vector2(240f, bh), out v.upgradeImage, out var upLabel, out v.upgradeCoin, out _);
        v.upgradeLabel = upLabel;

        var empty = PText(irt, "Empty", "No skills of this type yet.", 30, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(empty.rectTransform, 40, 40, 40, 80);
        empty.textWrappingMode = TextWrappingModes.Normal;
        v.emptyHint = empty.gameObject;

        // ---------------------------------------------------------------- hero chooser popup
        var chooser = NewUI("Chooser", root.transform);
        Stretch((RectTransform)chooser.transform, 0, 0, 0, 0);
        var cp = PModal(chooser, new Vector2(1240f, 900f), "Equip on…", out _, out v.chooserClose, out var title);
        v.chooserTitle = title;
        title.enableAutoSizing = true;
        title.fontSizeMin = 28;
        title.fontSizeMax = 46;
        v.chooserContent = VerticalScroll(cp, "Heroes", 20, 20, 20, 20, out v.chooserScroll);
        var list = VList(v.chooserContent.gameObject, 12f);
        list.padding = new RectOffset(0, 0, 0, 12);
        v.chooser = chooser;
        chooser.SetActive(false);

        v.callout = PCallout(root.transform);
        return root;
    }
}
