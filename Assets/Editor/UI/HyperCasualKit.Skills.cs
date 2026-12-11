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
    // MakePickerRow / MakeSkillPopup / MakeSkillPicker: HyperCasualKit.SkillPopups.cs (parchment)
}
