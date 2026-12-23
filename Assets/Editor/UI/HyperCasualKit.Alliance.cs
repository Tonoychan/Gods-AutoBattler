using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Alliance: the screen (join, create, hub) and its 12 panels as prefabs with named parts (UiRefs), plus the shared
/// row, chat message, shop card and emblem items. AllianceScreen finds the parts by name and fills them in.
/// </summary>
public static partial class HyperCasualKit
{
    const string AllianceDir = ScreenDir + "/Alliance";

    [UnityEditor.MenuItem("Tools/UI/Parchment/Rebuild Alliance Screen", priority = 46)]
    public static void RebuildAlliance()
    {
        var reg = Screens();
        AvatarIconPrefab(true);   // the parchment avatar frame (shared with the Town HUD, Profile and hero tiles)
        BuildAlliance(reg, true);
        UnityEditor.EditorUtility.SetDirty(reg);
        UnityEditor.AssetDatabase.SaveAssets();
    }

    static void BuildAlliance(UiScreens reg, bool overwrite)
    {
        Directory.CreateDirectory(AllianceDir);
        reg.emblem = SavePrefab<EmblemView>(MakeEmblem(), ItemDir, "Emblem", overwrite);
        reg.allianceRow = SavePrefab<AllianceRowView>(MakeAllianceRow(reg), ItemDir, "AllianceRow", overwrite);
        reg.chatMessage = SavePrefab<ChatMessageView>(MakeChatMessage(), ItemDir, "ChatMessage", overwrite);
        reg.shopCard = SavePrefab<ShopCardView>(MakeShopCard(), ItemDir, "ShopCard", overwrite);
        reg.alliance = SavePrefab<AllianceView>(MakeAlliance(reg), ScreenDir, "Alliance", overwrite);
        reg.alliancePanel = SavePrefab<AlliancePanelView>(MakeAlliancePanel(), ScreenDir, "AlliancePanel", overwrite);

        var panels = new List<AlliancePanelView>();
        void P(string file, string title, Vector2 size, Action<RectTransform, UiRefs> fill) =>
            panels.Add(SavePrefab<AlliancePanelView>(AllianceWindow(title, size, fill), AllianceDir, file, overwrite));
        P("HelpPanel", "Help", Big, FillHelp);
        P("MembersPanel", "Members", Big, FillMembers);
        P("ChatPanel", "Chat", Big, FillChat);
        P("SettingsPanel", "Settings", Big, (w, r) => FillSettings(w, r, reg));
        P("MemberPanel", "Member", new Vector2(760f, 520f), FillMember);
        P("DonationsPanel", "Donations", Big, FillDonations);
        P("ShopPanel", "Alliance Shop", Big, FillShop);
        P("PickerPanel", "Choose", new Vector2(1000f, 820f), FillPicker);
        P("BossPanel", "Alliance Boss", Big, FillBoss);
        P("QuestsPanel", "Quests", Big, FillQuests);
        P("ResearchPanel", "Alliance Research", Big, FillAllianceResearch);
        P("WarsPanel", "Wars", Big, FillWars);
        reg.alliancePanels = panels.ToArray();
    }

    static readonly Vector2 Big = new Vector2(1300f, 860f);

    // ================================================================ small builders (parchment look)

    static readonly Color AInk = ParchmentKit.Ink;
    static readonly Color ASoft = ParchmentKit.InkSoft;
    static readonly Color AHead = ParchmentKit.Hex("9A5A12");

    static T Reg<T>(UiRefs r, string name, T obj) where T : UnityEngine.Object
    {
        r.Add(name, obj);
        return obj;
    }

    /// <summary>Parchment text on an existing object: Nunito (body), Nunito Black (small headings) or Lilita (big headings).</summary>
    static TextMeshProUGUI AText(GameObject go, string text, float size, bool title, TextAlignmentOptions align, Color color)
    {
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = !title ? ParchmentKit.BodyFont : size >= 30 ? ParchmentKit.TitleFont : BlackFont;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.richText = true;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        return tmp;
    }

    /// <summary>A parchment text child stretched over its parent.</summary>
    static TextMeshProUGUI AChild(GameObject parent, string name, string text, float size, bool title, TextAlignmentOptions align, Color color)
    {
        var go = NewUI(name, parent.transform);
        Stretch((RectTransform)go.transform, 0, 0, 0, 0);
        return AText(go, text, size, title, align, color);
    }

    static TextMeshProUGUI ALabel(Transform parent, string name, string text, float size, bool title, TextAlignmentOptions align, Color color,
                                  Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var t = AChild(parent.gameObject, name, text, size, title, align, color);
        Pin(t.rectTransform, anchor, pos, box);
        return t;
    }

    static TextMeshProUGUI RText(UiRefs r, string name, Transform parent, string text, float size, bool title, Color color,
                                 Vector2 anchor, Vector2 pos, Vector2 box, TextAlignmentOptions align = TextAlignmentOptions.Left)
    {
        var t = ALabel(parent, name, text, size, title, align, color, anchor, pos, box);
        t.textWrappingMode = TextWrappingModes.Normal;
        if (r != null) r.Add(name, t);
        return t;
    }

    /// <summary>The old kit colours as parchment buttons: orange = gold, green = teal, blue = brown, red = red.</summary>
    static (Button button, TMP_Text label) AButton(Transform parent, string kit, string name, string text, float fontSize,
                                                   Vector2 anchor, Vector2 pos, Vector2 size)
    {
        string sprite = kit switch
        {
            "Button_Orange" => "Button_Gold",
            "Button_Green" => "Button_Teal",
            "Button_Blue" => "Button_Brown",
            "Button_Red" => "Button_Red",
            _ => "Button_Gold",
        };
        var (b, label) = PButton(parent, name, sprite, text, fontSize + 4f, anchor, pos, size);
        label.enableAutoSizing = true;
        label.fontSizeMin = 14;
        label.fontSizeMax = fontSize + 4f;
        return (b, label);
    }

    static Button RButton(UiRefs r, string name, Transform parent, string kit, string text, float font, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var (b, label) = AButton(parent, kit, name, text, font, anchor, pos, size);
        r.Add(name, b);
        r.Add(name + "Label", label);
        return b;
    }

    /// <summary>A cream card with a soft outline (main and inset boxes look the same on parchment).</summary>
    static RectTransform PanelBox(Transform parent, string name, Vector2 pos, Vector2 size, bool main)
    {
        var img = PImage(parent, name, "Card_Outlined", TL, pos, size);
        CornerRadius(img, 22f);
        return img.rectTransform;
    }

    /// <summary>A toggle chip (cream, teal when picked) or, when the name starts with "tab", a folder tab.
    /// AllianceScreen.StyleChip swaps the look. Registers name and name+"Label".</summary>
    static void RChip(UiRefs r, string name, Transform parent, string text, float font, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        bool tab = name.StartsWith("tab");
        var img = PImage(parent, name, tab ? "Tab_Inactive" : "Button_Square", anchor, pos, size, true);
        var b = PTap(img.gameObject, img, null, 1.03f);
        var t = PText(img.transform, "Label", text, tab ? font + 8f : font + 2f, tab ? Color.white : AInk, TextAlignmentOptions.Center, tab ? PFont.Title : PFont.Black);
        t.enableAutoSizing = true;
        t.fontSizeMin = 14;
        t.fontSizeMax = t.fontSize;
        Stretch(t.rectTransform, 10, 0, 10, tab ? 4 : 8);
        r.Add(name, b);
        r.Add(name + "Label", t);
    }

    /// <summary>Panel tabs centred along the window's top band, sitting on the parchment.</summary>
    static void RTabs(UiRefs r, string prefix, Transform win, string[] names, float y)
    {
        float w = 250f, total = names.Length * w + (names.Length - 1) * 12f;
        for (int i = 0; i < names.Length; i++)
            RChip(r, prefix + i, win, names[i], 20, TC, new Vector2(-total / 2f + w / 2f + i * (w + 12f), -28f), new Vector2(w, 68f));
    }

    static TMP_InputField RField(UiRefs r, string name, Transform parent, Vector2 pos, Vector2 size, string placeholder, int limit, bool multi)
    {
        var bg = PImage(parent, name, "Input", TL, pos, size, true);
        CornerRadius(bg, Mathf.Min(20f, size.y * 0.5f));
        var box = bg.gameObject;
        var area = NewUI("TextArea", box.transform);
        Stretch((RectTransform)area.transform, 20, 10, 20, 10);
        area.AddComponent<RectMask2D>();
        var align = multi ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Left;
        var ph = AChild(area, "Placeholder", placeholder, 24, false, align, new Color(ASoft.r, ASoft.g, ASoft.b, 0.55f));
        var text = AChild(area, "Text", "", 24, true, align, AInk);
        var f = box.AddComponent<TMP_InputField>();
        f.targetGraphic = bg;
        f.textViewport = (RectTransform)area.transform;
        f.textComponent = text;
        f.placeholder = ph;
        f.characterLimit = limit;
        f.lineType = multi ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
        f.caretColor = AInk;
        f.customCaretColor = true;
        f.caretWidth = 3;
        f.selectionColor = new Color(ParchmentKit.Teal.r, ParchmentKit.Teal.g, ParchmentKit.Teal.b, 0.35f);
        r.Add(name, f);
        return f;
    }

    /// <summary>A scrolling vertical list; registers its content under name.</summary>
    static RectTransform RList(UiRefs r, string name, Transform parent, float l, float t, float rr, float b, float spacing)
    {
        var content = VerticalScroll(parent, name + "Scroll", l, t, rr, b, out var scroll);
        var v = VList(content.gameObject, spacing);
        v.padding = new RectOffset(4, 14, 4, 4);
        // soft fades over the edges (in the colour behind the list) instead of rows being cut by a hard line
        var behind = parent.GetComponent<Image>();
        var bg = behind != null && behind.sprite == ParchmentKit.S("Card_Outlined") ? ParchmentKit.Card : ParchmentKit.Parchment;
        var fades = scroll.gameObject.AddComponent<UiScrollFades>();
        fades.scroll = scroll;
        Image Fade(string n, bool atTop)
        {
            var f = PImage(scroll.transform, n, atTop ? "Fade" : "Fade_Up");   // own gradient each way: no flipped quad, no seam
            f.type = Image.Type.Simple;
            f.preserveAspect = false;   // stretch across the whole list (kept aspect drew a thin sliver in the middle)
            f.color = new Color(bg.r, bg.g, bg.b, 0f);
            var frt = f.rectTransform;
            frt.anchorMin = new Vector2(0f, atTop ? 1f : 0f);
            frt.anchorMax = new Vector2(1f, atTop ? 1f : 0f);
            frt.pivot = new Vector2(0.5f, atTop ? 1f : 0f);
            frt.sizeDelta = new Vector2(0f, 64f);
            frt.anchoredPosition = Vector2.zero;
            frt.localEulerAngles = Vector3.zero;
            return f;
        }
        fades.top = Fade("FadeTop", true);
        fades.bottom = Fade("FadeBottom", false);
        r.Add(name, content);
        r.Add(name + "Scroll", scroll);
        return content;
    }

    /// <summary>A fixed (non-scrolling) vertical list.</summary>
    static RectTransform RStack(UiRefs r, string name, Transform parent, Vector2 pos, Vector2 size, float spacing)
    {
        var box = Box(parent, name, TL, pos, size);
        var v = VList(box.gameObject, spacing);
        v.padding = new RectOffset(4, 14, 4, 4);
        r.Add(name, box);
        return box;
    }

    static AvatarIconView RAvatar(UiRefs r, string name, Transform parent, Vector2 anchor, Vector2 pos, float size)
    {
        var go = NestItem(AvatarIconPrefab(), parent, name);
        Pin((RectTransform)go.transform, anchor, pos, new Vector2(size, size));
        var v = go.GetComponent<AvatarIconView>();
        if (r != null) r.Add(name, v);
        return v;
    }

    /// <summary>A parchment progress bar (dark track, coloured fill).</summary>
    static GameObject ABar(Transform parent, string fill = "Bar_Fill_Green")
    {
        var bar = PBar(parent, "Bar", fill, 3f);
        return bar.gameObject;
    }

    /// <summary>A rect pinned to its parent's right edge, full height (width wide, margin from the edges).</summary>
    static RectTransform RightColumn(RectTransform rt, float width, float margin)
    {
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(1f, 0.5f);
        rt.offsetMin = new Vector2(-margin - width, margin);
        rt.offsetMax = new Vector2(-margin, -margin);
        return rt;
    }

    /// <summary>A cream card stretched over its parent (l, t, r, b insets).</summary>
    static RectTransform CardArea(Transform parent, string name, float l, float t, float r, float b)
    {
        var img = PImage(parent, name, "Card_Outlined");
        CornerRadius(img, 22f);
        Stretch(img.rectTransform, l, t, r, b);
        return img.rectTransform;
    }

    // ================================================================ items

    static GameObject MakeEmblem()
    {
        var go = NewUI("Emblem");
        Size(go, 104f, 117f);
        var v = go.AddComponent<EmblemView>();
        v.shield = AddImage(go, Baked("Fx_Shield", AllianceArt.Shield), false);
        v.shield.raycastTarget = false;
        v.shield.preserveAspect = false;
        var ic = NewUI("Icon", go.transform);
        var irt = (RectTransform)ic.transform;
        irt.anchorMin = new Vector2(0.25f, 0.27f);
        irt.anchorMax = new Vector2(0.75f, 0.71f);
        irt.offsetMin = irt.offsetMax = Vector2.zero;
        v.icon = AddImage(ic, Baked("Hud_Sun", HudIcons.Sun), false);
        v.icon.color = new Color(1f, 0.97f, 0.86f);
        v.icon.raycastTarget = false;
        return go;
    }

    static GameObject MakeAllianceRow(UiScreens reg)
    {
        var go = NewUI("AllianceRow");
        Size(go, 1200f, 92f);
        var v = go.AddComponent<AllianceRowView>();
        v.background = AddImage(go, ParchmentKit.S("Card_Outlined"), true);
        CornerRadius(v.background, 20f);
        v.background.color = Color.white;
        v.layout = go.AddComponent<LayoutElement>();
        v.layout.preferredHeight = v.layout.minHeight = 92f;
        v.rowButton = go.AddComponent<Button>();
        v.rowButton.targetGraphic = v.background;
        v.rowButton.transition = Selectable.Transition.None;
        var h = go.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(16, 16, 6, 6);
        h.spacing = 14;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;

        LayoutElement Fix(GameObject g, float w, float hh)
        {
            var le = g.GetComponent<LayoutElement>() ?? g.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = w;
            le.preferredHeight = le.minHeight = hh;
            return le;
        }
        TextMeshProUGUI Txt(string name, Transform parent, float size, bool title, Color c, TextAlignmentOptions align)
        {
            var g = NewUI(name, parent);
            var tx = AText(g, "", size, title, align, c);
            tx.overflowMode = TextOverflowModes.Ellipsis;
            return tx;
        }

        v.number = Txt("Number", go.transform, 26, true, AHead, TextAlignmentOptions.Center);
        Fix(v.number.gameObject, 44f, 40f);
        v.avatar = NestItem(AvatarIconPrefab(), go.transform, "Avatar").GetComponent<AvatarIconView>();
        Fix(v.avatar.gameObject, 64f, 64f);
        v.emblem = NestItem(reg.emblem, go.transform, "Emblem").GetComponent<EmblemView>();
        Fix(v.emblem.gameObject, 88f, 99f);
        var slot = PImage(go.transform, "IconSlot", "Chip");
        CornerRadius(slot, 14f);
        Fix(slot.gameObject, 64f, 64f);
        v.iconSlot = slot.gameObject;
        v.icon = Icon(slot.transform, "Icon", null, MC, Vector2.zero, 50f, Color.white);
        v.icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);

        var col = NewUI("Text", go.transform);
        var cle = col.AddComponent<LayoutElement>();
        cle.flexibleWidth = 1f;
        cle.flexibleHeight = 1f;
        cle.minWidth = 120f;
        var cv = col.AddComponent<VerticalLayoutGroup>();
        cv.spacing = 4;
        cv.childAlignment = TextAnchor.MiddleLeft;
        cv.childControlWidth = cv.childControlHeight = true;
        cv.childForceExpandWidth = cv.childForceExpandHeight = false;
        LayoutElement Line(Component c, float hh)
        {
            var le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = hh;
            le.flexibleWidth = 1f;
            return le;
        }
        v.title = Txt("Title", col.transform, 24, true, AInk, TextAlignmentOptions.Left);
        Line(v.title, 46f);
        v.sub = Txt("Sub", col.transform, 19, false, ASoft, TextAlignmentOptions.Left);
        Line(v.sub, 28f);
        var bar = ABar(col.transform);
        var ble = bar.AddComponent<LayoutElement>();
        ble.preferredHeight = ble.minHeight = 20f;
        ble.preferredWidth = 560f;
        v.bar = bar.GetComponent<UiProgressBar>();
        v.sub2 = Txt("Sub2", col.transform, 19, false, ASoft, TextAlignmentOptions.Left);
        Line(v.sub2, 28f);

        var pill = PImage(go.transform, "Pill", "Chip");
        CornerRadius(pill, 22f);
        Fix(pill.gameObject, 150f, 44f);
        v.pill = pill;
        v.pillText = AChild(pill.gameObject, "Text", "Member", 19, true, TextAlignmentOptions.Center, AInk);
        Stretch(v.pillText.rectTransform, 4, 0, 4, 2);

        var stars = NewUI("Stars", go.transform);
        Fix(stars, 122f, 36f);
        var sh = stars.AddComponent<HorizontalLayoutGroup>();
        sh.spacing = 6;
        sh.childAlignment = TextAnchor.MiddleCenter;
        sh.childControlWidth = sh.childControlHeight = false;
        sh.childForceExpandWidth = sh.childForceExpandHeight = false;   // on by default: the group took the row's spare width and spread the stars
        v.stars = stars;
        v.starImages = new Image[6];   // wars show 3; a hero's rarity up to 6 (AllianceRowView.ShowStars)
        for (int i = 0; i < 6; i++)
        {
            var s = PImage(stars.transform, "Star" + i, "Star");
            s.type = Image.Type.Simple;
            s.preserveAspect = true;
            s.rectTransform.sizeDelta = new Vector2(34f, 34f);
            v.starImages[i] = s;
        }

        v.value = Txt("Value", go.transform, 24, true, AInk, TextAlignmentOptions.Right);
        Fix(v.value.gameObject, 200f, 36f);
        v.value2 = Txt("Value2", go.transform, 20, true, ParchmentKit.Hex("2E8B3E"), TextAlignmentOptions.Right);
        Fix(v.value2.gameObject, 140f, 32f);
        (v.button2, v.button2Label) = AButton(go.transform, "Button_Red", "Button2", "Reject", 18, MC, Vector2.zero, new Vector2(130f, 56f));
        Fix(v.button2.gameObject, 130f, 56f);
        (v.button, v.buttonLabel) = AButton(go.transform, "Button_Green", "Button", "Help", 20, MC, Vector2.zero, new Vector2(170f, 62f));
        Fix(v.button.gameObject, 170f, 62f);
        return go;
    }

    static GameObject MakeChatMessage()
    {
        var go = NewUI("ChatMessage");
        Size(go, 1200f, 80f);
        var v = go.AddComponent<ChatMessageView>();
        v.layout = go.AddComponent<HorizontalLayoutGroup>();
        v.layout.spacing = 12;
        v.layout.childAlignment = TextAnchor.UpperLeft;
        v.layout.childControlWidth = v.layout.childControlHeight = true;
        v.layout.childForceExpandWidth = v.layout.childForceExpandHeight = false;
        v.avatar = NestItem(AvatarIconPrefab(), go.transform, "Avatar").GetComponent<AvatarIconView>();
        var ale = v.avatar.gameObject.AddComponent<LayoutElement>();
        ale.preferredWidth = ale.minWidth = ale.preferredHeight = ale.minHeight = 80f;
        var bubble = NewUI("Bubble", go.transform);
        v.bubble = AddImage(bubble, ParchmentKit.S("Card_Outlined"), true);
        CornerRadius(v.bubble, 20f);
        v.bubble.color = Color.white;
        var ble = bubble.AddComponent<LayoutElement>();
        ble.preferredWidth = 900f;
        var bv = bubble.AddComponent<VerticalLayoutGroup>();
        bv.padding = new RectOffset(18, 18, 8, 12);
        bv.spacing = 2;
        bv.childControlWidth = bv.childControlHeight = true;
        bv.childForceExpandWidth = true;
        bv.childForceExpandHeight = false;
        var who = NewUI("Who", bubble.transform);
        v.who = AText(who, "Name", 19, true, TextAlignmentOptions.Left, AHead);
        var text = NewUI("Text", bubble.transform);
        v.text = AText(text, "Message", 22, false, TextAlignmentOptions.TopLeft, AInk);
        v.text.textWrappingMode = TextWrappingModes.Normal;
        var sys = NewUI("System", go.transform);
        v.system = AText(sys, "", 19, true, TextAlignmentOptions.Center, ASoft);
        var sle = sys.AddComponent<LayoutElement>();
        sle.flexibleWidth = 1f;
        sle.preferredHeight = 30f;
        sys.SetActive(false);
        return go;
    }

    static GameObject MakeShopCard()
    {
        var bg = PImage(null, "ShopCard", "Card_Outlined", true);
        CornerRadius(bg, 22f);
        var go = bg.gameObject;
        Size(go, 290f, 320f);
        var v = go.AddComponent<ShopCardView>();
        v.background = bg;
        var slot = PImage(go.transform, "Slot", "Chip", TC, new Vector2(0f, -16f), new Vector2(112f, 112f));
        CornerRadius(slot, 18f);
        // the picture fills the slot (skill art and faces edge to edge)
        v.icon = Icon(slot.transform, "Icon", null, MC, Vector2.zero, 112f, Color.white);
        v.icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.icon.preserveAspect = true;
        v.avatar = RAvatar(null, "Avatar", slot.transform, MC, Vector2.zero, 112f);
        ((RectTransform)v.avatar.transform).pivot = new Vector2(0.5f, 0.5f);
        v.itemName = ALabel(go.transform, "Name", "Item", 24, true, TextAlignmentOptions.Top, AInk, TC, new Vector2(0f, -138f), new Vector2(260f, 56f));
        v.itemName.textWrappingMode = TextWrappingModes.Normal;
        v.note = ALabel(go.transform, "Note", "", 18, false, TextAlignmentOptions.Top, ASoft, TC, new Vector2(0f, -190f), new Vector2(260f, 50f));
        v.note.textWrappingMode = TextWrappingModes.Normal;
        (v.button, v.buttonLabel) = AButton(go.transform, "Button_Orange", "Buy", "100 AC", 22, BC, new Vector2(0f, 16f), new Vector2(250f, 64f));
        return go;
    }

    // ================================================================ the screen: join, create, hub

    static GameObject MakeAlliance(UiScreens reg)
    {
        const float head = 116f, side = 20f;
        var root = NewUI("Alliance");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        root.AddComponent<Image>().color = ParchmentKit.Frame;
        var v = root.AddComponent<AllianceView>();
        var r = root.AddComponent<UiRefs>();

        // the look AllianceScreen swaps at runtime
        v.green = ParchmentKit.S("Button_Teal");
        v.orange = ParchmentKit.S("Button_Gold");
        v.blue = ParchmentKit.S("Button_Brown");
        v.red = ParchmentKit.S("Button_Red");
        v.grey = ParchmentKit.S("Button_Disabled");
        v.tabOn = ParchmentKit.S("Tab_Active");
        v.tabOff = ParchmentKit.S("Tab_Inactive");
        v.chipOn = ParchmentKit.S("Button_Teal");
        v.chipOff = ParchmentKit.S("Button_Square");
        v.ringOn = ParchmentKit.S("Card_Highlight");
        v.ringOff = ParchmentKit.S("Chip");
        v.barGold = ParchmentKit.S("Bar_Fill_Gold");
        v.barGreen = ParchmentKit.S("Bar_Fill_Green");
        v.tabOnText = AInk;
        v.tabOffText = Color.white;
        v.chipOnText = Color.white;
        v.chipOffText = AInk;
        v.coinIcon = UiTheme.Instance.coinIcon;
        v.allianceCoinIcon = GameIcon("AllianceCoin");
        v.skillShardIcon = GameIcon("SkillBook");
        v.heroShardIcon = GameIcon("HeroShard");
        v.stageDisc = Baked("Fx_Circle", SummonArt.Circle);
        v.stageTick = Baked("Hud_Check", HudIcons.Check);
        v.chestClosed = GameIcon("Chest_Epic");
        v.chestOpen = GameIcon("Chest_Epic_Open");
        v.bodyFont = ParchmentKit.BodyFont;
        v.titleFont = BlackFont;

        // header: back, title, subtitle, coins and alliance coins
        (v.back, _) = PHeader(root.transform, "Alliance");
        v.subtitle = PText(root.transform, "Subtitle", "", 24, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(900f, -30f), new Vector2(820f, 60f));   // right of the Join / Create tabs (canvas), one line
        v.subtitle.textWrappingMode = TextWrappingModes.Normal;
        v.subtitle.enableAutoSizing = true;
        v.subtitle.fontSizeMin = 16;
        v.subtitle.fontSizeMax = 24;
        v.subtitle.alignment = TextAlignmentOptions.MidlineLeft;
        v.coins = PCoins(root.transform);
        var ac = PImage(root.transform, "AllianceCoins", "Pill_Dark", TR, new Vector2(-372f, -28f), new Vector2(260f, 62f));
        var acIcon = NewUI("Icon", ac.transform);
        Pin((RectTransform)acIcon.transform, ML, new Vector2(10f, 0f), new Vector2(44f, 44f));
        var aci = AddImage(acIcon, GameIcon("AllianceCoin"), false);
        aci.preserveAspect = true;
        aci.raycastTarget = false;
        v.allianceCoins = PText(ac.transform, "Value", "0", 30, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.allianceCoins.rectTransform, 64, 0, 16, 3);

        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ---------------------------------------------------------------- outside: join / create
        v.outside = Area(panel.transform, "Outside", 0, 0, 0, 0);
        var o = v.outside;
        RChip(r, "joinTab", o, "Join", 28, TL, new Vector2(430f, 98f), new Vector2(200f, 66f));
        RChip(r, "createTab", o, "Create", 28, TL, new Vector2(644f, 98f), new Vector2(200f, 66f));

        var join = Area(o, "Join", 0, 0, 0, 0);
        r.Add("joinView", join.gameObject);
        var list = CardArea(join, "List", 20f, 20f, 640f, 20f);
        string[] filters = { "All", "Open to join", "Very active" };
        for (int i = 0; i < filters.Length; i++)
            RChip(r, "filter" + i, list, filters[i], 20, TL, new Vector2(24f + i * 224f, -22f), new Vector2(210f, 60f));
        var divider = PSolid(list, "Divider", ParchmentKit.Line);
        TopStrip(divider.rectTransform, 24f, 96f, 24f, 3f);
        RList(r, "joinList", list, 18f, 106f, 18f, 18f, 12f);
        var why = RightColumn(CardArea(join, "Why", 0, 0, 0, 0), 600f, 20f);
        ALabel(why, "Title", "Why join?", 44, true, TextAlignmentOptions.Left, AInk, TL, new Vector2(34f, -26f), new Vector2(520f, 56f));
        (string icon, string title, string text)[] perks =
        {
            ("UpgradeStone", "Faster upgrades", "Allies tap your help requests to cut build and research time."),
            ("HeroShard", "Shard donations", "Ask for shards of the hero you're collecting; allies send spares."),
            ("Tile_War", "Alliance boss", "Hit a giant boss with your Lineup every day for rewards."),
            ("Tile_Shop", "Alliance shop", "Spend alliance coins on hero and skill shards."),
            ("Nav_Mail", "Chat", "Plan, share tips and meet other gods."),
        };
        for (int i = 0; i < perks.Length; i++)
        {
            float y = -112f - i * 134f;
            var slot = PImage(why, "Perk" + i, "Chip", TL, new Vector2(30f, y), new Vector2(84f, 84f));
            CornerRadius(slot, 18f);
            var pi = Icon(slot.transform, "Icon", GameIcon(perks[i].icon), MC, Vector2.zero, 66f, Color.white);
            pi.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            pi.preserveAspect = true;
            ALabel(why, "PerkTitle" + i, perks[i].title, 26, true, TextAlignmentOptions.Left, AInk, TL, new Vector2(134f, y + 2f), new Vector2(430f, 34f));
            var px = ALabel(why, "PerkText" + i, perks[i].text, 20, false, TextAlignmentOptions.TopLeft, ASoft, TL, new Vector2(134f, y - 36f), new Vector2(430f, 80f));
            px.textWrappingMode = TextWrappingModes.Normal;
        }
        RText(r, "leaveNote", why, "", 18, false, ASoft, BL, new Vector2(34f, 24f), new Vector2(530f, 50f));

        var create = Area(o, "Create", 0, 0, 0, 0);
        r.Add("createView", create.gameObject);
        var form = CardArea(create, "Form", 20f, 20f, 640f, 20f);
        void FormLabel(Transform p, string text, Vector2 pos) => ALabel(p, "Label", text, 22, true, TextAlignmentOptions.Left, AHead, TL, pos, new Vector2(600f, 30f));
        FormLabel(form, "Alliance name", new Vector2(44f, -34f));
        RField(r, "nameField", form, new Vector2(44f, -72f), new Vector2(760f, 72f), "e.g. Riders of Garuda", 20, false);
        FormLabel(form, "Tag (3 letters)", new Vector2(840f, -34f));
        RField(r, "tagField", form, new Vector2(840f, -72f), new Vector2(240f, 72f), "RDG", 3, false);
        FormLabel(form, "Emblem", new Vector2(44f, -176f));
        EmblemPicker(r, reg, "emblem", form, new Vector2(44f, -214f), 96f, 112f, 64f);
        FormLabel(form, "Colour", new Vector2(44f, -340f));
        ColourPicker(r, "colour", form, new Vector2(44f, -378f), 72f, 92f);
        FormLabel(form, "Notice for members", new Vector2(44f, -484f));
        RField(r, "noticeField", form, new Vector2(44f, -522f), new Vector2(1100f, 120f), "Help every request and be kind in chat!", 140, true);
        FormLabel(form, "Who can join", new Vector2(44f, -680f));
        RChip(r, "anyoneChip", form, "Anyone can join", 20, TL, new Vector2(44f, -718f), new Vector2(268f, 64f));
        RChip(r, "approvalChip", form, "Approval needed", 20, TL, new Vector2(326f, -718f), new Vector2(268f, 64f));
        FormLabel(form, "Minimum power", new Vector2(660f, -680f));
        RField(r, "powerField", form, new Vector2(660f, -718f), new Vector2(260f, 64f), "0", 7, false);

        var pv = RightColumn(CardArea(create, "Preview", 0, 0, 0, 0), 600f, 20f);
        ALabel(pv, "Label", "PREVIEW", 20, true, TextAlignmentOptions.Left, AHead, TL, new Vector2(34f, -28f), new Vector2(300f, 28f)).characterSpacing = 6f;
        var pe = NestItem(reg.emblem, pv, "PreviewEmblem");
        Pin((RectTransform)pe.transform, TC, new Vector2(0f, -80f), new Vector2(220f, 247f));
        r.Add("preview", pe.GetComponent<EmblemView>());
        var pn = RText(r, "previewName", pv, "Your alliance", 44, true, AInk, TC, new Vector2(0f, -346f), new Vector2(540f, 58f), TextAlignmentOptions.Center);
        pn.enableAutoSizing = true;
        pn.fontSizeMin = 22;
        pn.fontSizeMax = 44;
        RText(r, "previewTag", pv, "", 24, true, ASoft, TC, new Vector2(0f, -410f), new Vector2(540f, 34f), TextAlignmentOptions.Center);
        RText(null, "Note", pv, "You become the Leader. Bot members join over the next few minutes (prototype).", 20, false, ASoft, BC, new Vector2(0f, 150f), new Vector2(520f, 64f), TextAlignmentOptions.Center);
        RButton(r, "createButton", pv, "Button_Orange", "Create", 28, BC, new Vector2(0f, 36f), new Vector2(526f, 96f));

        // ---------------------------------------------------------------- inside: the hub
        v.inside = Area(panel.transform, "Inside", 0, 0, 0, 0);
        var h = v.inside;

        // left: who we are (emblem, name, level, notice, who is online, check-in) and the Members / Defence / Settings hexes
        const float LW = 540f;
        var card = PImage(h, "Identity", "Card_Outlined");
        CornerRadius(card, 22f);
        var crt = card.rectTransform;
        crt.anchorMin = Vector2.zero;
        crt.anchorMax = new Vector2(0f, 1f);
        crt.pivot = new Vector2(0f, 0.5f);
        crt.offsetMin = new Vector2(20f, 20f);
        crt.offsetMax = new Vector2(20f + LW, -20f);
        var id = card.transform;
        var banner = NestItem(reg.emblem, id, "Banner");
        Pin((RectTransform)banner.transform, TC, new Vector2(0f, -20f), new Vector2(120f, 135f));
        r.Add("banner", banner.GetComponent<EmblemView>());
        var bn = RText(r, "bannerName", id, "Alliance", 44, true, AInk, TC, new Vector2(0f, -160f), new Vector2(500f, 56f), TextAlignmentOptions.Center);
        bn.textWrappingMode = TextWrappingModes.NoWrap;
        bn.enableAutoSizing = true;
        bn.fontSizeMin = 24;
        bn.fontSizeMax = 44;
        RText(r, "bannerLine", id, "", 24, true, AHead, TC, new Vector2(0f, -216f), new Vector2(500f, 32f), TextAlignmentOptions.Center);
        var xp = PBar(id, "Xp", "Bar_Fill_Gold", 4f);
        Pin(xp.GetComponent<RectTransform>(), TC, new Vector2(0f, -256f), new Vector2(440f, 30f));
        r.Add("xpBar", xp);
        RText(r, "online", id, "", 21, true, ASoft, TC, new Vector2(0f, -296f), new Vector2(500f, 30f), TextAlignmentOptions.Center);

        var nb = PImage(id, "Notice", "Card", TC, new Vector2(0f, -338f), new Vector2(480f, 176f));
        CornerRadius(nb, 18f);
        nb.color = ParchmentKit.Parchment;
        ALabel(nb.transform, "Label", "NOTICE", 18, true, TextAlignmentOptions.Left, AHead, TL, new Vector2(20f, -12f), new Vector2(200f, 26f)).characterSpacing = 5f;
        var notice = RText(r, "notice", nb.transform, "", 22, false, AInk, TL, new Vector2(20f, -42f), new Vector2(440f, 122f));
        notice.alignment = TextAlignmentOptions.TopLeft;
        notice.enableAutoSizing = true;
        notice.fontSizeMin = 15;
        notice.fontSizeMax = 22;

        var faces = NewUI("Faces", id);
        Pin((RectTransform)faces.transform, TC, new Vector2(0f, -526f), new Vector2(480f, 88f));
        var fh = faces.AddComponent<HorizontalLayoutGroup>();
        fh.spacing = 8;
        fh.childAlignment = TextAnchor.MiddleCenter;
        fh.childControlWidth = fh.childControlHeight = false;
        r.Add("onlineFaces", faces.transform);
        RButton(r, "checkIn", id, "Button_Green", "Check-in", 24, TC, new Vector2(0f, -620f), new Vector2(440f, 80f));

        (string id, string label, Sprite icon)[] hexes =
        {
            ("tile_members", "Members", Baked("Hud_Heroes", HudIcons.Heroes)),
            ("hexDefence", "Defence", Baked("Hud_Shield", HudIcons.Shield)),
            ("hexSettings", "Settings", UiTheme.Instance.settingsIcon),
        };
        for (int i = 0; i < hexes.Length; i++)
        {
            var hex = PImage(id, "Hex_" + hexes[i].label, "Hex", BC, new Vector2((i - 1) * 160f, 56f), new Vector2(124f, 112f), true);
            hex.type = Image.Type.Simple;
            hex.preserveAspect = true;
            r.Add(hexes[i].id, PTap(hex.gameObject, hex, null, 1.06f));
            var ic = Icon(hex.transform, "Icon", hexes[i].icon, MC, Vector2.zero, 58f, Color.white);
            ic.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            ic.preserveAspect = true;
            ALabel(id, "HexLabel_" + hexes[i].label, hexes[i].label, 22, true, TextAlignmentOptions.Center, AInk, BC, new Vector2((i - 1) * 160f, 18f), new Vector2(160f, 32f));
        }
        var ms = RText(r, "tileSub_members", id, "", 16, false, ASoft, BC, Vector2.zero, new Vector2(10f, 10f));
        ms.gameObject.SetActive(false);   // the hub shows members on the left; kept for AllianceScreen

        // right: the feature tiles, 3 x 4, stretching with the screen
        var grid = NewUI("Features", h);
        Stretch((RectTransform)grid.transform, 20f + LW + 20f, 20f, 20f, 20f);
        var gv = grid.AddComponent<VerticalLayoutGroup>();
        gv.spacing = 18;
        gv.childControlWidth = gv.childControlHeight = true;
        gv.childForceExpandWidth = gv.childForceExpandHeight = true;
        (string id, string title, string icon, string glyph, Color glyphBack)[][] rows =
        {
            new (string, string, string, string, Color)[] { ("help", "Help", null, "Up", ParchmentKit.Teal), ("boss", "Alliance Boss", null, "Swords", ParchmentKit.Hex("D9503F")), ("donations", "Donations", "HeroShard", null, default(Color)) },
            new (string, string, string, string, Color)[] { ("shop", "Shop", "Tile_Shop", null, default(Color)), ("quests", "Quests", "Tile_Quests", null, default), ("gifts", "Gift Chests", "Tile_Gifts", null, default) },
            new (string, string, string, string, Color)[] { ("expedition", "Expedition", "Tile_Expedition", null, default(Color)), ("research", "Research", "Tile_Research", null, default), ("wars", "War", "Tile_War", null, default) },
            new (string, string, string, string, Color)[] { ("temples", "Temples", "Tile_Temples", null, default(Color)), ("rankings", "Rankings", "Tile_Rankings", null, default), ("chat", "Chat", "Nav_Mail", null, default) },
        };
        for (int ri = 0; ri < rows.Length; ri++)
        {
            var row = NewUI("Row" + ri, grid.transform);
            var hg = row.AddComponent<HorizontalLayoutGroup>();
            hg.spacing = 18;
            hg.childControlWidth = hg.childControlHeight = true;
            hg.childForceExpandWidth = hg.childForceExpandHeight = true;
            foreach (var tile in rows[ri])
                FeatureTile(r, row.transform, tile.id, tile.title, tile.icon, tile.glyph, tile.glyphBack);
        }
        var chat2 = RText(r, "chat2", h, "", 16, false, ASoft, BL, Vector2.zero, new Vector2(10f, 10f));
        chat2.gameObject.SetActive(false);   // the chat tile shows the latest line only
        return root;
    }

    /// <summary>A hub tile: picture on the left, name and a live line on the right, a red count badge in the corner.
    /// Chat is the odd one: its button is chatButton and its line is chat1.</summary>
    static void FeatureTile(UiRefs r, Transform parent, string id, string title, string icon, string glyph, Color glyphBack)
    {
        var bg = PImage(parent, "Tile_" + id, "Tile", true);
        var b = PTap(bg.gameObject, bg, null, 1.03f);
        r.Add(id == "chat" ? "chatButton" : "tile_" + id, b);
        if (icon != null)
        {
            var pic = PImage(bg.transform, "Icon", "Card");
            pic.sprite = GameIcon(icon);
            pic.type = Image.Type.Simple;
            pic.preserveAspect = true;
            var prt = pic.rectTransform;
            prt.anchorMin = new Vector2(0f, 0.5f);
            prt.anchorMax = new Vector2(0f, 0.5f);
            prt.pivot = new Vector2(0f, 0.5f);
            prt.anchoredPosition = new Vector2(16f, 4f);
            prt.sizeDelta = new Vector2(132f, 132f);
        }
        else
        {
            var disc = PImage(bg.transform, "IconBack", "Circle");
            disc.type = Image.Type.Simple;
            disc.color = glyphBack;
            var drt = disc.rectTransform;
            drt.anchorMin = drt.anchorMax = new Vector2(0f, 0.5f);
            drt.pivot = new Vector2(0f, 0.5f);
            drt.anchoredPosition = new Vector2(22f, 4f);
            drt.sizeDelta = new Vector2(120f, 120f);
            var gi = Icon(disc.transform, "Icon", Baked("Hud_" + glyph, glyph == "Up" ? HudIcons.Up : HudIcons.Swords), MC, Vector2.zero, 70f, Color.white);
            gi.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            gi.preserveAspect = true;
        }
        var name = AChild(bg.gameObject, "Title", title, 36, true, TextAlignmentOptions.BottomLeft, AInk);
        var nrt = name.rectTransform;
        nrt.anchorMin = new Vector2(0f, 0.5f);
        nrt.anchorMax = new Vector2(1f, 0.5f);
        nrt.pivot = new Vector2(0f, 0f);
        nrt.offsetMin = new Vector2(166f, 2f);
        nrt.offsetMax = new Vector2(-16f, 48f);
        name.enableAutoSizing = true;
        name.fontSizeMin = 24;
        name.fontSizeMax = 36;
        var sub = AChild(bg.gameObject, "Sub", "", 21, false, TextAlignmentOptions.TopLeft, ASoft);
        var srt = sub.rectTransform;
        srt.anchorMin = new Vector2(0f, 0.5f);
        srt.anchorMax = new Vector2(1f, 0.5f);
        srt.pivot = new Vector2(0f, 1f);
        srt.offsetMin = new Vector2(166f, -60f);
        srt.offsetMax = new Vector2(-16f, -2f);
        sub.textWrappingMode = TextWrappingModes.Normal;
        sub.overflowMode = TextOverflowModes.Ellipsis;
        sub.enableAutoSizing = true;
        sub.fontSizeMin = 15;
        sub.fontSizeMax = 21;
        r.Add(id == "chat" ? "chat1" : "tileSub_" + id, sub);

        if (id is "help" or "gifts" or "quests" or "expedition")
        {
            var dot = PDot(bg.transform, TR, new Vector2(8f, 10f), 48f);
            var count = PText(dot.transform, "Count", "1", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(count.rectTransform, 0, 0, 0, 3);
            r.Add(id == "help" ? "helpBadge" : "badge_" + id, dot);
            r.Add(id == "help" ? "helpBadgeText" : "badgeText_" + id, count);
            dot.SetActive(false);
        }
    }

    static void EmblemPicker(UiRefs r, UiScreens reg, string prefix, Transform parent, Vector2 pos, float cell, float step, float emblemW)
    {
        for (int i = 0; i < AllianceArt.EmblemNames.Length; i++)
        {
            var img = PImage(parent, prefix + i, "Chip", TL, pos + new Vector2(i * step, 0f), new Vector2(cell, cell), true);
            CornerRadius(img, 16f);
            r.Add(prefix + i, PTap(img.gameObject, img, null, 1.05f));
            var e = NestItem(reg.emblem, img.transform, "Emblem");
            Pin((RectTransform)e.transform, MC, Vector2.zero, new Vector2(emblemW, emblemW * 1.125f));
            ((RectTransform)e.transform).pivot = new Vector2(0.5f, 0.5f);
            r.Add(prefix + "View" + i, e.GetComponent<EmblemView>());
        }
    }

    static void ColourPicker(UiRefs r, string prefix, Transform parent, Vector2 pos, float size, float step)
    {
        for (int i = 0; i < AllianceArt.ColorNames.Length; i++)
        {
            var go = NewUI(prefix + i, parent);
            Pin((RectTransform)go.transform, TL, pos + new Vector2(i * step, 0f), new Vector2(size, size));
            var ring = AddImage(go, Baked("Fx_Circle", SummonArt.Circle), false);
            r.Add(prefix + i, PTap(go, ring, null, 1.08f));
            var dot = Circle(go.transform, "Dot", size - 14f, AllianceArt.ColorOf(i), MC, Vector2.zero);
            dot.raycastTarget = false;
        }
    }

    // ================================================================ panels

    static GameObject AllianceWindow(string title, Vector2 size, Action<RectTransform, UiRefs> fill)
    {
        var root = MakeAlliancePanel();
        root.name = title;
        var v = root.GetComponent<AlliancePanelView>();
        v.window.sizeDelta = size;
        v.title.text = title;
        var r = root.AddComponent<UiRefs>();
        fill(v.window, r);
        v.close.transform.SetAsLastSibling();
        return root;
    }

    /// <summary>The panel shell: a dim backdrop (tap to close), a brown window with an outlined title and a red X,
    /// and a parchment sheet below the title band that the panel's parts sit on.</summary>
    static GameObject MakeAlliancePanel()
    {
        var root = NewUI("AlliancePanel");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<AlliancePanelView>();
        var dim = PImage(root.transform, "Dim", "Card", true);
        dim.type = Image.Type.Simple;
        dim.sprite = null;
        dim.color = new Color(0.08f, 0.05f, 0.03f, 0.74f);
        Stretch(dim.rectTransform, -400f, -400f, -400f, -400f);
        v.dim = dim.gameObject.AddComponent<Button>();
        v.dim.transition = Selectable.Transition.None;
        v.dim.targetGraphic = dim;
        var win = PImage(root.transform, "Window", "Card", MC, Vector2.zero, Big, true);   // a sibling of the dim: taps inside never reach it
        CornerRadius(win, 28f);
        win.color = ParchmentKit.Frame;
        win.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        win.rectTransform.anchoredPosition = Vector2.zero;
        v.window = win.rectTransform;
        var sheet = PImage(win.transform, "Sheet", "Card");
        CornerRadius(sheet, 22f);
        sheet.color = ParchmentKit.Parchment;
        Stretch(sheet.rectTransform, 16, 96, 16, 16);
        v.title = PText(win.transform, "Title", "Panel", 46, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined, TL, new Vector2(36f, -12f), new Vector2(700f, 70f));
        (v.close, _) = PButton(win.transform, "Close", "Button_Red", "X", 40, TR, new Vector2(-14f, -10f), new Vector2(76f, 76f));
        return root;
    }

    static void FillHelp(RectTransform w, UiRefs r)
    {
        ALabel(w, "MineLabel", "Your requests", 26, true, TextAlignmentOptions.Left, AHead, TL, new Vector2(40f, -110f), new Vector2(500f, 36f));
        RButton(r, "ask", w, "Button_Orange", "Ask for help", 22, TR, new Vector2(-40f, -108f), new Vector2(290f, 58f));
        RList(r, "mine", w, 40f, 168f, 40f, Big.y - 378f, 10f);   // scrolls above "Allies need help" (3+ requests overflowed it)
        ALabel(w, "AlliesLabel", "Allies need help", 26, true, TextAlignmentOptions.Left, AHead, TL, new Vector2(40f, -384f), new Vector2(500f, 36f));
        RButton(r, "helpAll", w, "Button_Green", "Help all", 22, TR, new Vector2(-40f, -374f), new Vector2(240f, 64f));
        RList(r, "allies", w, 40f, 446f, 40f, 70f, 10f);
        RText(r, "footer", w, "", 19, false, ASoft, BL, new Vector2(40f, 22f), new Vector2(1220f, 40f));
    }

    static void FillMembers(RectTransform w, UiRefs r)
    {
        RList(r, "list", w, 40f, 104f, 40f, 110f, 8f);
        RButton(r, "leave", w, "Button_Red", "Leave alliance", 22, BC, new Vector2(0f, 24f), new Vector2(420f, 70f));
        RButton(r, "settings", w, "Button_Blue", "Settings", 22, TR, new Vector2(-120f, -28f), new Vector2(230f, 64f));
    }

    static void FillChat(RectTransform w, UiRefs r)
    {
        RList(r, "list", w, 40f, 104f, 40f, 120f, 12f);
        RField(r, "field", w, new Vector2(40f, -742f), new Vector2(1040f, 76f), "Say something...", 120, false);
        RButton(r, "send", w, "Button_Orange", "Send", 24, TR, new Vector2(-40f, -742f), new Vector2(170f, 76f));
    }

    static void FillSettings(RectTransform w, UiRefs r, UiScreens reg)
    {
        RText(r, "rankNote", w, "", 20, true, ParchmentKit.Parchment, TL, new Vector2(360f, -46f), new Vector2(600f, 30f));
        var left = PanelBox(w, "Left", new Vector2(40f, -110f), new Vector2(620f, 710f), false);
        void L(string text, float y) => ALabel(left, "Label", text, 20, true, TextAlignmentOptions.Left, ASoft, TL, new Vector2(24f, y), new Vector2(560f, 30f));
        L("Notice", -20f);
        RField(r, "notice", left, new Vector2(24f, -56f), new Vector2(572f, 130f), "Welcome! Help each other and have fun.", 140, true);
        L("Emblem (leader)", -206f);
        EmblemPicker(r, reg, "emblem", left, new Vector2(24f, -242f), 62f, 70f, 44f);
        L("Colour (leader)", -322f);
        ColourPicker(r, "colour", left, new Vector2(24f, -358f), 56f, 70f);
        L("Who can join (leader)", -434f);
        RChip(r, "anyone", left, "Anyone", 20, TL, new Vector2(24f, -470f), new Vector2(270f, 56f));
        RChip(r, "approval", left, "Approval", 20, TL, new Vector2(310f, -470f), new Vector2(270f, 56f));
        L("Minimum power (leader)", -540f);
        RField(r, "power", left, new Vector2(24f, -576f), new Vector2(240f, 64f), "0", 7, false);
        RButton(r, "save", left, "Button_Orange", "Save", 24, TL, new Vector2(300f, -572f), new Vector2(296f, 72f));

        var right = PanelBox(w, "Right", new Vector2(680f, -110f), new Vector2(580f, 710f), false);
        ALabel(right, "Applicants", "APPLICANTS", 18, true, TextAlignmentOptions.Left, ASoft, TL, new Vector2(24f, -18f), new Vector2(400f, 28f));
        RStack(r, "applicants", right, new Vector2(20f, -54f), new Vector2(540f, 330f), 8f);
        ALabel(right, "Perks", "LEVEL PERKS", 18, true, TextAlignmentOptions.Left, ASoft, TL, new Vector2(24f, -400f), new Vector2(400f, 28f));
        RStack(r, "perks", right, new Vector2(20f, -436f), new Vector2(540f, 260f), 2f);
    }

    static void FillMember(RectTransform w, UiRefs r)
    {
        RAvatar(r, "face", w, TL, new Vector2(40f, -110f), 124f);
        RText(r, "name", w, "", 36, true, AInk, TL, new Vector2(186f, -112f), new Vector2(520f, 48f));
        RText(r, "info", w, "", 20, false, ASoft, TL, new Vector2(186f, -168f), new Vector2(520f, 76f));
        RButton(r, "promote", w, "Button_Green", "Promote", 22, TL, new Vector2(40f, -276f), new Vector2(330f, 74f));
        RButton(r, "demote", w, "Button_Blue", "Demote", 22, TL, new Vector2(390f, -276f), new Vector2(330f, 74f));
        RButton(r, "kick", w, "Button_Red", "Remove from alliance", 22, TL, new Vector2(40f, -366f), new Vector2(680f, 74f));
        RText(null, "Note", w, "Leader: promote, demote, remove anyone, hand over leadership.  Officers: remove Members, accept applicants, edit the notice.",
              17, false, ASoft, BL, new Vector2(40f, 20f), new Vector2(680f, 54f));
    }

    static void FillDonations(RectTransform w, UiRefs r)
    {
        RTabs(r, "tab", w, new[] { "Shards", "Lend a hero" }, -56f);
        var sv = Area(w, "Shards", 0, 0, 0, 0);
        r.Add("shardsView", sv.gameObject);
        ALabel(sv, "MineLabel", "Your request", 26, true, TextAlignmentOptions.Left, AHead, TL, new Vector2(40f, -120f), new Vector2(500f, 36f));
        RButton(r, "request", sv, "Button_Orange", "Request shards", 22, TR, new Vector2(-40f, -114f), new Vector2(310f, 64f));
        RStack(r, "mine", sv, new Vector2(40f, -190f), new Vector2(1220f, 100f), 0f);
        ALabel(sv, "AlliesLabel", "Allies need shards", 26, true, TextAlignmentOptions.Left, AHead, TL, new Vector2(40f, -300f), new Vector2(500f, 36f));
        RList(r, "shards", sv, 40f, 346f, 40f, 70f, 10f);
        RText(r, "shardFooter", sv, "", 19, false, ASoft, BL, new Vector2(40f, 22f), new Vector2(1220f, 40f));

        var lv = Area(w, "Lend", 0, 0, 0, 0);
        r.Add("lendView", lv.gameObject);
        var lbox = PanelBox(lv, "Loan", new Vector2(40f, -120f), new Vector2(420f, 680f), false);
        ALabel(lbox, "Label", "YOUR LOAN", 18, true, TextAlignmentOptions.Left, ASoft, TL, new Vector2(24f, -18f), new Vector2(370f, 28f));
        var lf = RAvatar(r, "lentFace", lbox, TC, new Vector2(0f, -60f), 170f);
        r.Add("lentFaceRoot", lf.gameObject);
        RText(r, "lendInfo", lbox, "", 21, true, AInk, TC, new Vector2(0f, -250f), new Vector2(370f, 170f), TextAlignmentOptions.Top);
        RButton(r, "chooseLend", lbox, "Button_Orange", "Choose hero to lend", 20, BC, new Vector2(0f, 30f), new Vector2(370f, 70f));
        ALabel(lv, "OffersLabel", "BORROW FOR YOUR NEXT CAMPAIGN BATTLE", 18, true, TextAlignmentOptions.Left, ASoft, TL, new Vector2(490f, -120f), new Vector2(770f, 28f));
        RList(r, "offers", lv, 490f, 160f, 40f, 96f, 10f);
        RText(r, "lendFooter", lv, "", 18, false, ASoft, BL, new Vector2(490f, 22f), new Vector2(770f, 64f));
    }

    static void FillShop(RectTransform w, UiRefs r)
    {
        RText(r, "head", w, "", 20, true, ASoft, TL, new Vector2(40f, -100f), new Vector2(1100f, 34f));
        var grid = Box(w, "Grid", TL, new Vector2(40f, -150f), new Vector2(1220f, 680f));
        var g = grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(290f, 320f);
        g.spacing = new Vector2(20f, 20f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 4;
        r.Add("grid", grid);
    }

    static void FillPicker(RectTransform w, UiRefs r)
    {
        r.Add("title", w.Find("Title").GetComponent<TMP_Text>());
        RText(r, "hint", w, "", 20, true, ASoft, TL, new Vector2(40f, -106f), new Vector2(900f, 34f));
        RList(r, "list", w, 40f, 146f, 40f, 30f, 8f);
    }

    static void FillBoss(RectTransform w, UiRefs r)
    {
        var left = PanelBox(w, "Left", new Vector2(40f, -110f), new Vector2(760f, 710f), false);
        var glow = Icon(left, "Glow", Baked("Fx_Glow", SummonArt.Glow), TC, new Vector2(0f, 10f), 420f, new Color(1f, 0.45f, 0.3f, 0.35f));
        glow.raycastTarget = false;
        RAvatar(r, "face", left, TC, new Vector2(0f, -40f), 250f);
        RText(r, "name", left, "Boss", 42, true, AHead, TC, new Vector2(0f, -304f), new Vector2(700f, 56f), TextAlignmentOptions.Center);
        var bar = ABar(left, "Bar_Fill_Red");
        bar.name = "Hp";
        Pin((RectTransform)bar.transform, TC, new Vector2(0f, -370f), new Vector2(680f, 30f));
        r.Add("hpBar", bar.GetComponent<UiProgressBar>());
        RText(r, "hp", left, "", 20, true, AInk, TL, new Vector2(40f, -410f), new Vector2(400f, 30f));
        RText(r, "ends", left, "", 20, true, ASoft, TR, new Vector2(-40f, -410f), new Vector2(320f, 30f), TextAlignmentOptions.Right);
        RText(r, "desc", left, "", 19, false, AInk, TC, new Vector2(0f, -456f), new Vector2(680f, 84f), TextAlignmentOptions.Center);
        RButton(r, "attack", left, "Button_Orange", "Attack", 28, BC, new Vector2(0f, 34f), new Vector2(440f, 88f));

        var right = PanelBox(w, "Right", new Vector2(820f, -110f), new Vector2(440f, 710f), false);
        ALabel(right, "Label", "DAMAGE THIS WEEK", 18, true, TextAlignmentOptions.Left, ASoft, TL, new Vector2(24f, -18f), new Vector2(380f, 28f));
        RList(r, "ranking", right, 14f, 54f, 14f, 200f, 6f);
        RText(r, "rewards", right, "", 16, false, ASoft, BL, new Vector2(24f, 18f), new Vector2(392f, 176f));
    }

    static void FillQuests(RectTransform w, UiRefs r)
    {
        RTabs(r, "tab", w, new[] { "Weekly quests", "Expedition", "Gifts" }, -56f);
        var qv = Area(w, "Quests", 0, 0, 0, 0);
        r.Add("questsView", qv.gameObject);
        RText(r, "questHead", qv, "", 20, true, ASoft, TL, new Vector2(40f, -118f), new Vector2(1220f, 34f));
        RList(r, "quests", qv, 40f, 160f, 40f, 40f, 12f);

        var ev = Area(w, "Expedition", 0, 0, 0, 0);
        r.Add("expeditionView", ev.gameObject);
        // the map: Mount Kailash art with the stages along a dotted trail (AllianceScreen draws the trail and stops)
        var map = PanelBox(ev, "Map", new Vector2(40f, -114f), new Vector2(1220f, 316f), false);
        var clip = PClip(map, "Clip", 6f, 18f);
        var art = NewUI("Art", clip);
        Stretch((RectTransform)art.transform, 0, 0, 0, 0);
        var artImg = AddImage(art, UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/MountKailash.png"), false);
        artImg.raycastTarget = false;
        var fit = art.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        if (artImg.sprite != null) fit.aspectRatio = artImg.sprite.rect.width / artImg.sprite.rect.height;
        var shade = PSolid(clip, "Shade", new Color(0.1f, 0.07f, 0.05f, 0.25f));
        Stretch(shade.rectTransform, 0, 0, 0, 0);
        var nodes = NewUI("Stages", clip);
        Stretch((RectTransform)nodes.transform, 0, 0, 0, 0);
        r.Add("map", nodes.transform);
        var title = PImage(clip, "Title", "Pill_Dark", TL, new Vector2(14f, -12f), new Vector2(330f, 50f));
        var titleText = PText(title.transform, "Text", "Alliance Expedition", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(titleText.rectTransform, 8, 0, 8, 3);

        // this stage: progress towards the alliance's wins, the rules and what it pays
        var stageCard = PanelBox(ev, "Stage", new Vector2(40f, -446f), new Vector2(760f, 236f), false);
        RText(r, "stageTitle", stageCard, "Stage 1 of 10", 36, true, AInk, TL, new Vector2(24f, -14f), new Vector2(420f, 46f));
        var wins = PBar(stageCard, "Wins", "Bar_Fill_Gold", 4f);
        Pin(wins.GetComponent<RectTransform>(), TL, new Vector2(24f, -68f), new Vector2(460f, 30f));
        r.Add("winsBar", wins);
        RText(r, "winsText", stageCard, "0 / 10 alliance wins", 22, true, AHead, TL, new Vector2(500f, -66f), new Vector2(240f, 34f));
        RText(r, "info", stageCard, "", 19, false, ASoft, TL, new Vector2(24f, -108f), new Vector2(712f, 60f));
        void Pay(string icon, string text, float x)
        {
            var ic = Icon(stageCard, "PayIcon", GameIcon(icon), BL, new Vector2(x, 16f), 44f, Color.white);
            ic.preserveAspect = true;
            ALabel(stageCard, "Pay", text, 20, true, TextAlignmentOptions.Left, AInk, BL, new Vector2(x + 52f, 20f), new Vector2(300f, 36f));
        }
        Pay("AllianceCoin", "+60 a win  ·  +20 a loss", 24f);
        Pay("Tile_Gifts", "Gift chest when a stage falls", 380f);

        // who you fight here
        var teamCard = PanelBox(ev, "Enemy", new Vector2(820f, -446f), new Vector2(440f, 236f), false);
        ALabel(teamCard, "TeamLabel", "ENEMY TEAM", 20, true, TextAlignmentOptions.Left, AHead, TL, new Vector2(22f, -16f), new Vector2(200f, 28f)).characterSpacing = 3f;
        RText(r, "teamPower", teamCard, "", 20, true, AInk, TR, new Vector2(-22f, -16f), new Vector2(200f, 28f), TextAlignmentOptions.Right);
        var team = Box(teamCard, "Team", TL, new Vector2(16f, -54f), new Vector2(410f, 120f));
        var th = team.gameObject.AddComponent<HorizontalLayoutGroup>();
        th.spacing = 6;
        th.childAlignment = TextAnchor.UpperCenter;
        th.childControlWidth = th.childControlHeight = false;
        r.Add("team", team);
        RText(r, "teamNote", teamCard, "", 18, true, ASoft, BL, new Vector2(22f, 14f), new Vector2(400f, 28f));
        RButton(r, "fight", ev, "Button_Orange", "Fight", 28, BC, new Vector2(0f, 30f), new Vector2(520f, 86f));

        var gv = Area(w, "Gifts", 0, 0, 0, 0);
        r.Add("giftsView", gv.gameObject);
        RText(r, "giftHead", gv, "", 20, true, ASoft, TL, new Vector2(40f, -110f), new Vector2(900f, 60f));
        RButton(r, "openAll", gv, "Button_Green", "Open all", 22, TR, new Vector2(-40f, -108f), new Vector2(240f, 64f));
        RList(r, "gifts", gv, 40f, 180f, 40f, 40f, 10f);
    }

    static void FillAllianceResearch(RectTransform w, UiRefs r)
    {
        RText(r, "head", w, "", 20, true, ASoft, TL, new Vector2(40f, -98f), new Vector2(1220f, 60f));
        RList(r, "list", w, 40f, 164f, 40f, 40f, 12f);
    }

    static void FillWars(RectTransform w, UiRefs r)
    {
        RTabs(r, "tab", w, new[] { "Alliance war", "Temples", "Rankings" }, -56f);
        var wv = Area(w, "War", 0, 0, 0, 0);
        r.Add("warView", wv.gameObject);
        var score = PanelBox(wv, "Score", new Vector2(40f, -116f), new Vector2(1220f, 124f), false);
        RText(r, "warHead", score, "", 26, true, AInk, TL, new Vector2(24f, -14f), new Vector2(800f, 36f));
        RText(r, "warPhase", score, "", 16, false, ASoft, TL, new Vector2(24f, -54f), new Vector2(900f, 60f));
        RText(r, "warScore", score, "", 40, true, AHead, TR, new Vector2(-24f, -20f), new Vector2(280f, 80f), TextAlignmentOptions.Right);
        ALabel(wv, "EnemiesLabel", "ENEMY DEFENCES  ·  your attacks earn the stars a defence hasn't lost yet", 17, true, TextAlignmentOptions.Left, ASoft, TL, new Vector2(40f, -250f), new Vector2(800f, 26f));
        RList(r, "warList", wv, 40f, 282f, 470f, 40f, 8f);
        var def = PanelBox(wv, "Defence", new Vector2(830f, -282f), new Vector2(430f, 538f), false);
        ALabel(def, "Label", "YOUR DEFENCE", 18, true, TextAlignmentOptions.Left, ASoft, TL, new Vector2(22f, -18f), new Vector2(380f, 28f));
        var faces = Box(def, "Faces", TL, new Vector2(22f, -58f), new Vector2(390f, 180f));
        var g = faces.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(86f, 86f);
        g.spacing = new Vector2(8f, 8f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 4;
        r.Add("defenceFaces", faces);
        RText(r, "defenceNote", def, "", 17, false, ASoft, TL, new Vector2(22f, -250f), new Vector2(390f, 170f));
        RButton(r, "saveDefence", def, "Button_Orange", "Save lineup as defence", 20, BC, new Vector2(0f, 24f), new Vector2(380f, 72f));

        var tv = Area(w, "Temples", 0, 0, 0, 0);
        r.Add("templeView", tv.gameObject);
        RText(r, "templeHead", tv, "", 20, true, ASoft, TL, new Vector2(40f, -116f), new Vector2(1220f, 60f));
        RList(r, "temples", tv, 40f, 182f, 40f, 40f, 14f);

        var rv = Area(w, "Rankings", 0, 0, 0, 0);
        r.Add("rankView", rv.gameObject);
        string[] rn = { "Power", "War wins", "Boss damage" };
        for (int i = 0; i < rn.Length; i++) RChip(r, "rank" + i, rv, rn[i], 18, TL, new Vector2(40f + i * 230f, -116f), new Vector2(214f, 56f));
        RText(r, "rankHead", rv, "", 18, true, ASoft, TR, new Vector2(-40f, -128f), new Vector2(480f, 30f), TextAlignmentOptions.Right);
        RList(r, "ranks", rv, 40f, 186f, 40f, 40f, 8f);
    }
}
