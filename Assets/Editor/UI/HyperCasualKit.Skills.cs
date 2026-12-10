using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Skills screen, skill popup and skill picker prefabs.</summary>
public static partial class HyperCasualKit
{
    // ================================================================ shared bits for these and later screens

    /// <summary>A kit button (Button_Orange etc.) placed with Pin; returns the button and its label.</summary>
    static (Button button, TMP_Text label) KitButton(Transform parent, string kit, string name, string text, float fontSize,
                                                    Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = Kit(kit, parent);
        go.name = name;
        Pin((RectTransform)go.transform, anchor, pos, size);
        var label = go.transform.Find("Label").GetComponent<TMP_Text>();
        label.text = text;
        label.fontSize = fontSize;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14;
        label.fontSizeMax = fontSize;
        return (go.GetComponent<Button>(), label);
    }

    /// <summary>A kit button inside a layout group (flexible width unless <paramref name="width"/> is set).</summary>
    static (Button button, TMP_Text label) LayoutButton(Transform parent, string kit, string name, string text, float fontSize, float width = -1f)
    {
        var (b, l) = KitButton(parent, kit, name, text, fontSize, MC, Vector2.zero, new Vector2(Mathf.Max(width, 100f), 80f));
        var le = b.gameObject.AddComponent<LayoutElement>();
        if (width > 0f) le.preferredWidth = width;
        else le.flexibleWidth = 1f;
        return (b, l);
    }

    static HorizontalLayoutGroup HRow(GameObject go, float spacing, TextAnchor align)
    {
        var h = go.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childAlignment = align;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        return h;
    }

    static VerticalLayoutGroup VList(GameObject go, float spacing, int pad = 0)
    {
        var v = go.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.padding = new RectOffset(pad, pad, pad, pad);
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        return v;
    }

    /// <summary>An area anchored to the parent's top edge: <paramref name="top"/> down, <paramref name="height"/> tall, inset left/right.</summary>
    static RectTransform TopBand(Transform parent, string name, float left, float right, float top, float height)
    {
        var go = NewUI(name, parent);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(left, -top - height);
        rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    /// <summary>A sliced surface (row, pill...) as a child, stretched with offsets.</summary>
    static GameObject Surface(Transform parent, string name, Sprite sprite, float l, float t, float r, float b)
    {
        var go = NewUI(name, parent);
        Stretch((RectTransform)go.transform, l, t, r, b);
        AddImage(go, sprite, true).raycastTarget = false;
        return go;
    }

    /// <summary>A Slot frame with an icon image inset inside it.</summary>
    static Image IconSlot(Transform parent, string name, Vector2 anchor, Vector2 pos, float size, float inset)
    {
        var slot = MakeSurface(UiTheme.Instance.slotSprite, new Vector2(size, size), false);
        slot.name = name;
        slot.transform.SetParent(parent, false);
        Pin((RectTransform)slot.transform, anchor, pos, new Vector2(size, size));
        var icon = NewUI("Icon", slot.transform);
        Stretch((RectTransform)icon.transform, inset, inset, inset, inset);
        var img = AddImage(icon, UiTheme.Instance.starIcon, false);
        img.raycastTarget = false;
        return img;
    }

    /// <summary>The "Skill effect" box: header strip and body text.</summary>
    static TextMeshProUGUI EffectBox(Transform parent, float l, float top, float r, float height, float textSize)
    {
        var box = TopBand(parent, "Effect", l, r, top, height);
        AddImage(box.gameObject, UiTheme.Instance.rowSprite, true).raycastTarget = false;
        var head = TopBand(box, "Header", 0, 0, 0, 48);
        Label(head, "Text", "SKILL EFFECT", 24, true, TextAlignmentOptions.Center, TitleInk, MC, new Vector2(0f, -4f), new Vector2(400f, 40f));
        var body = Child(box.gameObject, "Body", "", textSize, false, TextAlignmentOptions.TopLeft, Ink);
        Stretch(body.rectTransform, 22, 56, 22, 14);
        body.textWrappingMode = TextWrappingModes.Normal;
        body.lineSpacing = 6f;
        body.enableAutoSizing = true;
        body.fontSizeMin = 16;
        body.fontSizeMax = textSize;
        return body;
    }

    /// <summary>A full-screen dimmer (tap closes) with a centered Panel window; returns the window.</summary>
    static RectTransform Modal(GameObject root, Vector2 size, out Button dim)
    {
        var img = root.GetComponent<Image>() ?? root.AddComponent<Image>();
        img.sprite = null;
        img.color = new Color(0.01f, 0.07f, 0.09f, 0.78f);
        dim = root.AddComponent<Button>();
        dim.transition = Selectable.Transition.None;
        dim.targetGraphic = img;
        var win = Kit("Panel", root.transform);
        win.name = "Window";
        Pin((RectTransform)win.transform, MC, Vector2.zero, size);
        win.GetComponent<Image>().raycastTarget = true;   // taps inside the window don't reach the dimmer
        return (RectTransform)win.transform;
    }

    static Button CloseButton(Transform window)
    {
        var x = Kit("IconButton_Close", window);
        x.name = "Close";
        Pin((RectTransform)x.transform, TR, new Vector2(-22f, -22f), new Vector2(80f, 80f));
        return x.GetComponent<Button>();
    }

    static Button[] TypeTabs(Transform row, float fontSize, out TMP_Text[] labels)
    {
        string[] names = { "All", "Assault", "Active", "Passive", "Command" };
        var buttons = new Button[names.Length];
        labels = new TMP_Text[names.Length];
        for (int i = 0; i < names.Length; i++)
            (buttons[i], labels[i]) = LayoutButton(row, "Button_Blue", names[i], names[i], fontSize, i == 0 ? 120f : -1f);
        return buttons;
    }

    // ================================================================ build

    static void BuildSkills(UiScreens reg, bool overwrite)
    {
        reg.skillCard = SavePrefab<SkillCardView>(MakeSkillCard(), ItemDir, "SkillCard", overwrite);
        reg.chooserRow = SavePrefab<ChooserRowView>(MakeChooserRow(), ItemDir, "ChooserRow", overwrite);
        reg.pickerRow = SavePrefab<PickerRowView>(MakePickerRow(), ItemDir, "PickerRow", overwrite);
        reg.skills = SavePrefab<SkillsView>(MakeSkillsScreen(), ScreenDir, "Skills", overwrite);
        reg.skillPopup = SavePrefab<SkillPopupView>(MakeSkillPopup(), ScreenDir, "SkillPopup", overwrite);
        reg.skillPicker = SavePrefab<SkillPickerView>(MakeSkillPicker(), ScreenDir, "SkillPicker", overwrite);
    }

    // ---------------------------------------------------------------- items

    static GameObject MakeSkillCard()
    {
        var t = UiTheme.Instance;
        var go = MakeSurface(t.rowSprite, new Vector2(248f, 290f), true);
        var v = go.AddComponent<SkillCardView>();
        v.background = go.GetComponent<Image>();
        v.icon = IconSlot(go.transform, "IconSlot", TC, new Vector2(0f, -18f), 132f, 10f);
        v.skillName = Label(go.transform, "Name", "Skill", 26, true, TextAlignmentOptions.Center, Ink, TC, new Vector2(0f, -156f), new Vector2(232f, 38f));
        v.skillName.enableAutoSizing = true;
        v.skillName.fontSizeMin = 16;
        v.skillName.fontSizeMax = 26;
        v.type = Label(go.transform, "Type", "Assault", 20, false, TextAlignmentOptions.Center, HyperColors.Muted, TC, new Vector2(0f, -196f), new Vector2(232f, 30f));
        var pill = NewUI("Owner", go.transform);
        Pin((RectTransform)pill.transform, BC, new Vector2(0f, 14f), new Vector2(220f, 44f));
        v.ownerPill = AddImage(pill, Baked("Fx_Pill", SummonArt.SoftPill), true);
        v.ownerPill.pixelsPerUnitMultiplier = 1.1f;
        v.ownerPill.raycastTarget = false;
        v.ownerPill.color = new Color(0f, 0f, 0f, 0.3f);
        v.ownerText = Child(pill, "Text", "Not equipped", 18, false, TextAlignmentOptions.Center, Ink);
        Stretch(v.ownerText.rectTransform, 6, 0, 6, 3);
        v.ownerText.enableAutoSizing = true;
        v.ownerText.fontSizeMin = 12;
        v.ownerText.fontSizeMax = 18;
        v.selection = Highlight(go.transform, "Selection");
        v.selection.SetActive(false);
        v.button = AddButton(go, v.background, null);
        go.GetComponent<UiButtonFx>().HoverScale = 1.03f;
        return go;
    }

    static GameObject MakeChooserRow()
    {
        var t = UiTheme.Instance;
        var go = MakeSurface(t.rowSprite, new Vector2(1000f, 112f), false);
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = 112f;
        var v = go.AddComponent<ChooserRowView>();
        v.face = IconSlot(go.transform, "Face", ML, new Vector2(12f, 0f), 92f, 6f);
        v.face.preserveAspect = true;
        v.heroName = Label(go.transform, "Name", "Hero", 30, true, TextAlignmentOptions.Left, Ink, ML, new Vector2(122f, 14f), new Vector2(300f, 42f));
        v.inTeam = Tag(go.transform, "InTeam", t.orangeSprite, "IN TEAM", ML, new Vector2(122f, -26f), new Vector2(104f, 32f));
        v.slots = new Button[2];
        v.slotLabels = new TMP_Text[2];
        v.slotHere = new GameObject[2];
        for (int i = 0; i < 2; i++)
        {
            (v.slots[i], v.slotLabels[i]) = KitButton(go.transform, "Button_Blue", "Slot" + (i + 2), "Slot " + (i + 2) + "\nEmpty", 24,
                                                      MR, new Vector2(-14f - (1 - i) * 316f, 0f), new Vector2(300f, 88f));
            v.slotLabels[i].fontSizeMin = 14;
            v.slotHere[i] = Highlight(v.slots[i].transform, "Here");
            v.slotHere[i].SetActive(false);
        }
        return go;
    }

    static GameObject MakePickerRow()
    {
        var t = UiTheme.Instance;
        var go = MakeSurface(t.rowSprite, new Vector2(500f, 84f), true);
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = 84f;
        var v = go.AddComponent<PickerRowView>();
        v.background = go.GetComponent<Image>();
        var bar = NewUI("Type", go.transform);
        var br = (RectTransform)bar.transform;
        br.anchorMin = Vector2.zero;
        br.anchorMax = new Vector2(0f, 1f);
        br.pivot = new Vector2(0f, 0.5f);
        br.offsetMin = new Vector2(12f, 16f);
        br.offsetMax = new Vector2(20f, -16f);
        v.typeBar = AddImage(bar, null, false);
        v.typeBar.raycastTarget = false;
        var icon = NewUI("Icon", go.transform);
        Pin((RectTransform)icon.transform, ML, new Vector2(30f, 0f), new Vector2(62f, 62f));
        v.icon = AddImage(icon, t.starIcon, false);
        v.icon.raycastTarget = false;
        v.label = Child(go, "Label", "Skill", 24, true, TextAlignmentOptions.MidlineLeft, Ink);
        Stretch(v.label.rectTransform, 106, 4, 14, 8);
        v.label.overflowMode = TextOverflowModes.Ellipsis;
        v.label.enableAutoSizing = true;
        v.label.fontSizeMin = 16;
        v.label.fontSizeMax = 24;
        v.button = AddButton(go, v.background, null);
        go.GetComponent<UiButtonFx>().HoverScale = 1.015f;
        return go;
    }

    // ---------------------------------------------------------------- Skills screen

    static GameObject MakeSkillsScreen()
    {
        var root = ScreenRoot("Skills", new Color(0.3f, 0.75f, 0.78f, 0.35f));
        var v = root.AddComponent<SkillsView>();
        (v.back, _) = Header(root.transform, "SKILLS");
        v.count = Label(root.transform, "Count", "0 / 0 unlocked", 28, true, TextAlignmentOptions.Left, Ink, TL, new Vector2(440f, -54f), new Vector2(400f, 44f));

        var filters = NewUI("Filters", root.transform);
        Pin((RectTransform)filters.transform, TR, new Vector2(-36f, -34f), new Vector2(860f, 70f));
        HRow(filters, 10f, TextAnchor.MiddleRight).childForceExpandWidth = true;
        v.filters = TypeTabs(filters.transform, 26, out _);

        // grid (left)
        var grid = Kit("Panel", root.transform);
        grid.name = "Grid";
        var g = (RectTransform)grid.transform;
        g.anchorMin = Vector2.zero;
        g.anchorMax = Vector2.one;
        g.offsetMin = new Vector2(36f, 36f);
        g.offsetMax = new Vector2(-760f, -130f);
        v.gridContent = VerticalScroll(grid.transform, "Cards", 18, 18, 18, 18, out v.gridScroll);
        var gl = v.gridContent.gameObject.AddComponent<GridLayoutGroup>();
        gl.cellSize = new Vector2(248f, 290f);
        gl.spacing = new Vector2(18f, 18f);
        gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        gl.constraintCount = 4;
        gl.padding = new RectOffset(14, 14, 14, 14);
        gl.childAlignment = TextAnchor.UpperCenter;

        // detail (right)
        var panel = Kit("Panel", root.transform);
        panel.name = "Detail";
        var p = (RectTransform)panel.transform;
        p.anchorMin = new Vector2(1f, 0f);
        p.anchorMax = Vector2.one;
        p.pivot = new Vector2(1f, 0.5f);
        p.offsetMin = new Vector2(-740f, 36f);
        p.offsetMax = new Vector2(-36f, -130f);
        v.emptyHint = Child(panel, "Empty", "No skills yet.\nSummon at the Summon Shrine in the Town.", 28, false, TextAlignmentOptions.Center, HyperColors.Muted).gameObject;
        Stretch((RectTransform)v.emptyHint.transform, 40, 40, 40, 40);

        var d = Area(panel.transform, "Content", 0, 0, 0, 0);
        v.detailRoot = d.gameObject;
        v.detailIcon = IconSlot(d, "IconSlot", TL, new Vector2(32f, -32f), 196f, 14f);
        v.detailName = Label(d, "Name", "Skill", 42, true, TextAlignmentOptions.TopLeft, TitleInk, TL, new Vector2(252f, -36f), new Vector2(440f, 96f));
        v.detailName.textWrappingMode = TextWrappingModes.Normal;
        v.detailName.enableAutoSizing = true;
        v.detailName.fontSizeMin = 26;
        v.detailName.fontSizeMax = 42;
        v.detailInfo = Label(d, "Info", "", 22, false, TextAlignmentOptions.TopLeft, Ink, TL, new Vector2(252f, -132f), new Vector2(440f, 110f));
        v.detailInfo.textWrappingMode = TextWrappingModes.Normal;
        v.detailInfo.lineSpacing = 6f;
        v.detailInfo.enableAutoSizing = true;
        v.detailInfo.fontSizeMin = 15;
        v.detailInfo.fontSizeMax = 22;
        v.detailEffect = EffectBox(d, 30, 254, 30, 250, 24);

        var owner = TopBand(d, "Owner", 30, 30, 522, 64);
        AddImage(owner.gameObject, UiTheme.Instance.pillSprite, true).raycastTarget = false;
        v.ownerText = Child(owner.gameObject, "Text", "Equipped on", 24, false, TextAlignmentOptions.Left, Ink);
        Stretch(v.ownerText.rectTransform, 24, 0, 20, 5);
        var rule = Label(d, "Rule", "Each skill can be equipped on one hero at a time. Equipping it on another hero moves it.",
                         18, false, TextAlignmentOptions.TopLeft, HyperColors.Muted, TL, new Vector2(34f, -602f), new Vector2(636f, 56f));
        rule.textWrappingMode = TextWrappingModes.Normal;

        var actions = NewUI("Actions", d);
        var a = (RectTransform)actions.transform;
        a.anchorMin = Vector2.zero;
        a.anchorMax = new Vector2(1f, 0f);
        a.pivot = new Vector2(0.5f, 0f);
        a.offsetMin = new Vector2(30f, 30f);
        a.offsetMax = new Vector2(-30f, 120f);
        HRow(actions, 14f, TextAnchor.MiddleCenter).childForceExpandWidth = true;
        (v.equip, v.equipLabel) = LayoutButton(actions.transform, "Button_Blue", "Equip", "EQUIP ON HERO", 26);
        (v.unequip, _) = LayoutButton(actions.transform, "Button_Purple", "Unequip", "UNEQUIP", 26);
        (v.upgrade, v.upgradeLabel) = LayoutButton(actions.transform, "Button_Orange", "Upgrade", "UPGRADE", 26);

        v.message = Label(root.transform, "Message", "", 28, true, TextAlignmentOptions.Center, TitleInk, BC, new Vector2(0f, 2f), new Vector2(1200f, 36f));

        // hero chooser
        var chooser = NewUI("HeroChooser", root.transform);
        Stretch((RectTransform)chooser.transform, 0, 0, 0, 0);
        var win = Modal(chooser, new Vector2(1120f, 880f), out v.chooserDim);
        v.chooser = chooser;
        v.chooserTitle = Label(win, "Title", "Equip on…", 40, true, TextAlignmentOptions.Center, TitleInk, TC, new Vector2(0f, -28f), new Vector2(880f, 56f));
        Label(win, "Sub", "Tap the slot to put it in. Whatever was there goes back to your skills.", 22, false, TextAlignmentOptions.Center,
              HyperColors.Muted, TC, new Vector2(0f, -88f), new Vector2(960f, 34f));
        v.chooserClose = CloseButton(win);
        v.chooserContent = VerticalScroll(win, "List", 34, 140, 34, 34, out v.chooserScroll);
        VList(v.chooserContent.gameObject, 12f);
        return root;
    }

    // ---------------------------------------------------------------- Skill popup

    static GameObject MakeSkillPopup()
    {
        var root = NewUI("SkillPopup");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<SkillPopupView>();
        var win = Modal(root, new Vector2(1200f, 640f), out v.dim);
        v.close = CloseButton(win);
        v.title = Label(win, "Title", "Skill", 48, true, TextAlignmentOptions.Center, TitleInk, TC, new Vector2(0f, -28f), new Vector2(900f, 60f));
        v.icon = IconSlot(win, "IconSlot", TL, new Vector2(44f, -116f), 256f, 18f);
        v.cardName = Label(win, "CardName", "Skill", 26, true, TextAlignmentOptions.Center, Ink, TL, new Vector2(44f, -384f), new Vector2(256f, 70f));
        v.cardName.textWrappingMode = TextWrappingModes.Normal;
        v.cardName.enableAutoSizing = true;
        v.cardName.fontSizeMin = 16;
        v.cardName.fontSizeMax = 26;
        v.info = Label(win, "Info", "", 24, false, TextAlignmentOptions.TopLeft, Ink, TL, new Vector2(340f, -112f), new Vector2(810f, 120f));
        v.info.lineSpacing = 8f;
        v.info.enableAutoSizing = true;
        v.info.fontSizeMin = 16;
        v.info.fontSizeMax = 24;
        v.effect = EffectBox(win, 340, 240, 46, 240, 24);

        var buttons = NewUI("Buttons", win);
        Pin((RectTransform)buttons.transform, BC, new Vector2(0f, 32f), new Vector2(1100f, 92f));
        HRow(buttons, 18f, TextAnchor.MiddleCenter);
        (v.change, _) = LayoutButton(buttons.transform, "Button_Blue", "Change", "CHANGE SKILL", 28, 300f);
        (v.unequip, _) = LayoutButton(buttons.transform, "Button_Purple", "Unequip", "UNEQUIP", 28, 240f);
        (v.upgrade, v.upgradeLabel) = LayoutButton(buttons.transform, "Button_Orange", "Upgrade", "UPGRADE", 28, 420f);
        return root;
    }

    // ---------------------------------------------------------------- Skill picker

    static GameObject MakeSkillPicker()
    {
        var root = NewUI("SkillPicker");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<SkillPickerView>();
        var win = Modal(root, new Vector2(1660f, 980f), out v.dim);
        v.close = CloseButton(win);
        v.title = Label(win, "Title", "Choose a skill", 44, true, TextAlignmentOptions.Left, TitleInk, TL, new Vector2(44f, -30f), new Vector2(1300f, 56f));
        v.subtitle = Label(win, "Subtitle", "", 22, false, TextAlignmentOptions.Left, HyperColors.Muted, TL, new Vector2(44f, -88f), new Vector2(1300f, 32f));

        var tabs = TopBand(win, "Tabs", 40, 40, 134, 72);
        HRow(tabs.gameObject, 10f, TextAnchor.MiddleCenter).childForceExpandWidth = true;
        v.tabs = TypeTabs(tabs, 26, out _);

        var list = NewUI("List", win);
        var lr = (RectTransform)list.transform;
        lr.anchorMin = Vector2.zero;
        lr.anchorMax = new Vector2(0f, 1f);
        lr.pivot = new Vector2(0f, 0.5f);
        lr.offsetMin = new Vector2(40f, 40f);
        lr.offsetMax = new Vector2(600f, -222f);
        AddImage(list, Baked("Fx_Pill", SummonArt.SoftPill), true).color = new Color(0f, 0.08f, 0.1f, 0.35f);
        v.listContent = VerticalScroll(list.transform, "Rows", 10, 10, 10, 10, out v.listScroll);
        VList(v.listContent.gameObject, 8f, 4);

        var detail = NewUI("Detail", win);
        var dr = (RectTransform)detail.transform;
        dr.anchorMin = Vector2.zero;
        dr.anchorMax = Vector2.one;
        dr.offsetMin = new Vector2(624f, 40f);
        dr.offsetMax = new Vector2(-40f, -222f);
        AddImage(detail, UiTheme.Instance.rowSprite, true).raycastTarget = false;
        v.emptyHint = Child(detail, "Empty", "Pick a skill on the left to see what it does.", 28, false, TextAlignmentOptions.Center, HyperColors.Muted).gameObject;
        Stretch((RectTransform)v.emptyHint.transform, 40, 40, 40, 40);

        var d = Area(detail.transform, "Content", 0, 0, 0, 0);
        v.detailRoot = d.gameObject;
        v.detailIcon = IconSlot(d, "IconSlot", TL, new Vector2(30f, -28f), 128f, 10f);
        v.detailName = Label(d, "Name", "Skill", 52, true, TextAlignmentOptions.Left, TitleInk, TL, new Vector2(186f, -34f), new Vector2(780f, 64f));
        v.detailName.enableAutoSizing = true;
        v.detailName.fontSizeMin = 30;
        v.detailName.fontSizeMax = 52;
        v.detailType = Label(d, "Type", "ASSAULT", 22, false, TextAlignmentOptions.Left, Ink, TL, new Vector2(188f, -104f), new Vector2(700f, 32f));
        v.detailType.characterSpacing = 4f;
        v.detailDesc = Label(d, "Description", "", 28, false, TextAlignmentOptions.TopLeft, Ink, TL, new Vector2(32f, -178f), new Vector2(930f, 170f));
        v.detailDesc.textWrappingMode = TextWrappingModes.Normal;
        v.detailDesc.lineSpacing = 6f;
        v.detailDesc.enableAutoSizing = true;
        v.detailDesc.fontSizeMin = 18;
        v.detailDesc.fontSizeMax = 28;
        Label(d, "HowHeader", "HOW IT WORKS", 22, true, TextAlignmentOptions.Left, TitleInk, TL, new Vector2(32f, -362f), new Vector2(400f, 32f));
        v.detailHow = Label(d, "How", "", 22, false, TextAlignmentOptions.TopLeft, HyperColors.Muted, TL, new Vector2(32f, -400f), new Vector2(930f, 150f));
        v.detailHow.textWrappingMode = TextWrappingModes.Normal;
        v.detailHow.lineSpacing = 6f;
        v.detailHow.enableAutoSizing = true;
        v.detailHow.fontSizeMin = 14;
        v.detailHow.fontSizeMax = 22;
        v.detailOwner = Label(d, "Owner", "", 22, false, TextAlignmentOptions.Left, Ink, BL, new Vector2(32f, 120f), new Vector2(930f, 34f));
        v.detailOwner.enableAutoSizing = true;
        v.detailOwner.fontSizeMin = 14;
        v.detailOwner.fontSizeMax = 22;
        (v.remove, _) = KitButton(d, "Button_Purple", "Unequip", "UNEQUIP", 28, BL, new Vector2(30f, 24f), new Vector2(240f, 88f));
        (v.equip, v.equipLabel) = KitButton(d, "Button_Orange", "Equip", "EQUIP", 30, BR, new Vector2(-30f, 24f), new Vector2(680f, 88f));
        return root;
    }
}
