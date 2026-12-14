using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The skill popup (tap a skill in a hero's details) and the skill picker (choose a skill for an equip slot, from
/// Heroes or Lineup), in the parchment look of the Skills screen.
///   Tools > UI > Parchment > Rebuild Skill Popup + Picker
/// Writes Items/PickerRow, Screens/SkillPopup and Screens/SkillPicker (overwriting them).
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Skill Popup + Picker", priority = 49)]
    public static void RebuildSkillPopups()
    {
        var reg = Screens();
        reg.pickerRow = SavePrefab<PickerRowView>(MakePickerRow(), ItemDir, "PickerRow", true);
        reg.skillPopup = SavePrefab<SkillPopupView>(MakeSkillPopup(), ScreenDir, "SkillPopup", true);
        reg.skillPicker = SavePrefab<SkillPickerView>(MakeSkillPicker(), ScreenDir, "SkillPicker", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Skill popup + picker rebuilt (parchment).");
    }

    /// <summary>The gold Upgrade button with a coin and its cost under the label (Skills screen, skill popup).</summary>
    static Button PUpgradeButton(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size,
                                 out Image image, out TextMeshProUGUI label, out GameObject costRow, out TextMeshProUGUI costText)
    {
        image = PImage(parent, "Upgrade", "Button_Gold", anchor, pos, size, true);
        float shadow = image.sprite != null ? image.sprite.border.y - image.sprite.border.w : 0f;
        var stack = NewUI("Stack", image.transform);
        Stretch((RectTransform)stack.transform, 10, 4, 10, shadow + 6);
        var sv = stack.AddComponent<VerticalLayoutGroup>();
        sv.childAlignment = TextAnchor.MiddleCenter;
        sv.childControlWidth = sv.childControlHeight = true;
        sv.childForceExpandWidth = true;
        sv.childForceExpandHeight = false;
        sv.spacing = -2f;
        label = PText(stack.transform, "Label", "Upgrade", 34, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        label.gameObject.AddComponent<LayoutElement>().preferredHeight = 42f;
        costRow = NewUI("Cost", stack.transform);
        costRow.AddComponent<LayoutElement>().preferredHeight = 34f;
        var cr = HRow(costRow, 6f, TextAnchor.MiddleCenter);
        cr.childForceExpandHeight = false;
        var coin = NewUI("Coin", costRow.transform);
        var coinLe = coin.AddComponent<LayoutElement>();
        coinLe.preferredWidth = coinLe.preferredHeight = 32f;
        var coinImg = AddImage(coin, UiTheme.Instance.coinIcon, false);
        coinImg.preserveAspect = true;
        coinImg.raycastTarget = false;
        costText = PText(costRow.transform, "Text", "100", 28, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined);
        costText.gameObject.AddComponent<LayoutElement>();
        return PTap(image.gameObject, image, label);
    }

    /// <summary>A section heading and a white box with wrapping text under it (returns the text).</summary>
    static TextMeshProUGUI PTextBox(Transform parent, string name, string heading, float top, float height, float left, float right, float textSize)
    {
        TopStrip(PText(parent, name + "Title", heading, 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, left, top, right, 40);
        var box = PImage(parent, name + "Box", "Card_Outlined");
        TopStrip(box.rectTransform, left, top + 44, right, height);
        var t = PText(box.transform, "Text", "", textSize, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Body);
        Stretch(t.rectTransform, 22, 14, 22, 14);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.enableAutoSizing = true;
        t.fontSizeMin = 16;
        t.fontSizeMax = textSize;
        t.lineSpacing = 4f;
        return t;
    }

    // ================================================================ skill popup

    static GameObject MakeSkillPopup()
    {
        var root = NewUI("SkillPopup");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<SkillPopupView>();
        var p = PModal(root, new Vector2(1180f, 830f), "Skill", out v.dim, out v.close, out var title);
        v.title = title;
        v.title.enableAutoSizing = true;
        v.title.fontSizeMin = 28;
        v.title.fontSizeMax = 46;
        v.upgradeOn = ParchmentKit.S("Button_Gold");
        v.upgradeOff = ParchmentKit.S("Button_Grey");

        v.icon = PIconSquare(p, "IconHolder", 24f, out var holder);
        Pin(holder, TL, new Vector2(28f, -28f), new Vector2(200f, 200f));
        var chip = PChip(p, "Type", "Assault", 22, TL, new Vector2(256f, -32f), new Vector2(150f, 40f));
        v.typeChip = chip.chip;
        v.typeText = chip.text;
        v.trigger = PText(p, "Trigger", "30% chance after a normal attack", 25, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black, TL, new Vector2(256f, -88f), new Vector2(864f, 70f));
        v.trigger.textWrappingMode = TextWrappingModes.Normal;
        v.slotText = PText(p, "Slot", "Equip slot 2 on Agni", 28, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(256f, -176f), new Vector2(864f, 44f));

        // level (equip skills) or the signature note
        var level = NewUI("Level", p);
        TopStrip((RectTransform)level.transform, 28, 252, 28, 90);   // inset like the rest (the callout keeps inside this span)
        v.levelRoot = level;
        v.levelText = PText(level.transform, "Text", "Level 1 / 11", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.levelText.rectTransform, 0, 0, 0, 42);
        v.bonusText = PText(level.transform, "Bonus", "No level bonus yet", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Right, PFont.Black);
        TopStrip(v.bonusText.rectTransform, 272, 4, 0, 36);
        v.levelBar = PBar(level.transform, "LevelBar", "Bar_Fill_Gold", 5f);
        TopStrip((RectTransform)v.levelBar.transform, 0, 48, 0, 36);
        v.signatureNote = PText(p, "Signature", "Signature skill: always on this hero. It gains a level every 6 hero levels, up to 11.", 26, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black);
        TopStrip(v.signatureNote.rectTransform, 28, 262, 28, 70);
        v.signatureNote.textWrappingMode = TextWrappingModes.Normal;

        v.effect = PTextBox(p, "Effect", "Effect", 356, 170, 28, 28, 27);

        const float by = 24f, bh = 108f;
        var change = PButton(p, "Change", "Button_Teal", "Change", 36, BL, new Vector2(28f, by), new Vector2(300f, bh));
        v.change = change.button;
        (v.unequip, _) = PButton(p, "Unequip", "Button_Brown", "Unequip", 30, BL, new Vector2(28f + 300f + 14f, by), new Vector2(190f, bh));
        v.upgrade = PUpgradeButton(p, BR, new Vector2(-28f, by), new Vector2(270f, bh), out v.upgradeImage, out var upLabel, out v.upgradeCoin, out var cost);
        v.upgradeLabel = upLabel;
        v.upgradeCost = cost;

        v.callout = PCallout(root.transform);
        return root;
    }

    // ================================================================ skill picker

    static GameObject MakePickerRow()
    {
        var go = NewUI("PickerRow");
        Size(go, 580f, 104f);
        var v = go.AddComponent<PickerRowView>();
        v.normal = ParchmentKit.S("Card_Outlined");
        v.selected = ParchmentKit.S("Card_Highlight");
        v.background = AddImage(go, v.normal, true);
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = 104f;

        v.icon = PIconSquare(go.transform, "IconHolder", 14f, out var holder);
        Pin(holder, ML, new Vector2(14f, 0f), new Vector2(78f, 78f));
        v.label = PText(go.transform, "Name", "Skill", 28, ParchmentKit.Ink, TextAlignmentOptions.BottomLeft, PFont.Title);
        Stretch(v.label.rectTransform, 108, 10, 16, 50);
        v.label.overflowMode = TextOverflowModes.Ellipsis;
        v.label.enableAutoSizing = true;
        v.label.fontSizeMin = 18;
        v.label.fontSizeMax = 28;
        v.note = PText(go.transform, "Note", "Assault", 20, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black);
        Stretch(v.note.rectTransform, 108, 56, 16, 8);
        v.note.overflowMode = TextOverflowModes.Ellipsis;
        v.button = PTap(go, v.background, null, 1.015f);
        return go;
    }

    static GameObject MakeSkillPicker()
    {
        var root = NewUI("SkillPicker");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<SkillPickerView>();
        var p = PModal(root, new Vector2(1700f, 990f), "Choose a skill", out v.dim, out v.close, out var title);
        v.title = title;
        v.title.enableAutoSizing = true;
        v.title.fontSizeMin = 28;
        v.title.fontSizeMax = 46;
        v.chipOn = ParchmentKit.S("Card_Highlight");
        v.chipOff = ParchmentKit.S("Bar_Track");

        v.subtitle = PText(p, "Subtitle", "", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.subtitle.rectTransform, 30, 14, 30, 36);

        // type filter chips
        var chips = NewUI("Filters", p);
        TopStrip((RectTransform)chips.transform, 28, 60, 28, 64);
        var ch = HRow(chips, 12f, TextAnchor.MiddleLeft);
        ch.childControlWidth = ch.childControlHeight = false;
        string[] names = { "All", "Assault", "Active", "Passive", "Command" };
        v.tabs = new Button[names.Length];
        v.tabImages = new Image[names.Length];
        v.tabLabels = new TMP_Text[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            var chip = PImage(chips.transform, names[i], i == 0 ? "Card_Highlight" : "Bar_Track", true);
            chip.rectTransform.sizeDelta = new Vector2(i == 0 ? 150f : 220f, 64f);
            var label = PText(chip.transform, "Label", names[i], 26, i == 0 ? ParchmentKit.Ink : PCream, TextAlignmentOptions.Center, PFont.Black);
            label.rectTransform.Fill();
            v.tabImages[i] = chip;
            v.tabLabels[i] = label;
            v.tabs[i] = PTap(chip.gameObject, chip);
        }

        // skill cards (left)
        const float listW = 600f, top = 146f;
        var list = NewUI("List", p);
        var lr = (RectTransform)list.transform;
        lr.anchorMin = Vector2.zero;
        lr.anchorMax = new Vector2(0f, 1f);
        lr.pivot = new Vector2(0f, 0.5f);
        lr.offsetMin = new Vector2(28f, 24f);
        lr.offsetMax = new Vector2(28f + listW, -top);
        v.listContent = VerticalScroll(list.transform, "Rows", 0, 0, 0, 0, out v.listScroll);
        var vl = VList(v.listContent.gameObject, 12f);
        vl.padding = new RectOffset(6, 10, 6, 12);

        // details (right)
        var detail = PImage(p, "Detail", "Card_Outlined");
        var dr = detail.rectTransform;
        dr.anchorMin = Vector2.zero;
        dr.anchorMax = Vector2.one;
        dr.offsetMin = new Vector2(28f + listW + 22f, 24f);
        dr.offsetMax = new Vector2(-28f, -top - 6f);
        var empty = PText(dr, "Empty", "No skills of this type yet.\nSummon skills at the Summon Shrine.", 30, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(empty.rectTransform, 40, 40, 40, 40);
        empty.textWrappingMode = TextWrappingModes.Normal;
        v.emptyHint = empty.gameObject;

        var content = NewUI("Content", dr);
        Stretch((RectTransform)content.transform, 0, 0, 0, 0);
        v.detailRoot = content;
        var c = content.transform;
        v.detailIcon = PIconSquare(c, "IconHolder", 22f, out var bigHolder);
        Pin(bigHolder, TL, new Vector2(26f, -26f), new Vector2(150f, 150f));
        v.detailName = PText(c, "Name", "Skill", 44, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(200f, -26f), new Vector2(770f, 58f));
        v.detailName.enableAutoSizing = true;
        v.detailName.fontSizeMin = 28;
        v.detailName.fontSizeMax = 44;
        var dchip = PChip(c, "Type", "Assault", 22, TL, new Vector2(200f, -92f), new Vector2(150f, 40f));
        v.typeChip = dchip.chip;
        v.typeText = dchip.text;
        v.trigger = PText(c, "Trigger", "30% chance after a normal attack", 24, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black, TL, new Vector2(366f, -96f), new Vector2(604f, 64f));
        v.trigger.textWrappingMode = TextWrappingModes.Normal;

        v.detailDesc = PTextBox(c, "Effect", "Effect", 196, 120, 26, 26, 26);
        TopStrip(PText(c, "HowTitle", "How it works", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title).rectTransform, 26, 380, 26, 40);
        v.detailHow = PText(c, "How", "", 23, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Body);
        TopStrip(v.detailHow.rectTransform, 28, 424, 28, 100);
        v.detailHow.textWrappingMode = TextWrappingModes.Normal;
        v.detailHow.enableAutoSizing = true;
        v.detailHow.fontSizeMin = 15;
        v.detailHow.fontSizeMax = 23;
        v.detailHow.lineSpacing = 4f;

        v.detailOwner = PText(c, "Owner", "Free to equip", 25, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black);
        BottomStrip(v.detailOwner.rectTransform, 28, 140, 28, 40);
        v.detailOwner.overflowMode = TextOverflowModes.Ellipsis;

        const float by = 22f, bh = 104f;
        (v.remove, _) = PButton(c, "Unequip", "Button_Brown", "Unequip", 30, BL, new Vector2(24f, by), new Vector2(200f, bh));
        var equip = PButton(c, "Equip", "Button_Teal", "Equip", 38, BR, new Vector2(-24f, by), new Vector2(480f, bh));
        v.equip = equip.button;
        v.equipLabel = equip.label;

        return root;
    }
}
