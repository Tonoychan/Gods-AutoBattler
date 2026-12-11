using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Chat screen (Design board "Chat"): brown frame, World / Alliance / Private tabs on the header, the messages on
/// the parchment with a text box under them, and a side column (who is online, or the private conversations).
/// Tools > UI > Parchment > Rebuild Chat Screen
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Chat Screen", priority = 47)]
    public static void RebuildChat()
    {
        var reg = Screens();
        BuildChat(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildChat(UiScreens reg, bool overwrite)
    {
        var line = SavePrefab<ChatLineView>(MakeChatLine(), ItemDir, "ChatLine", overwrite);
        var person = SavePrefab<ChatPersonView>(MakeChatPerson(), ItemDir, "ChatPerson", overwrite);
        reg.chat = SavePrefab<ChatView>(MakeChatScreen(line, person), ScreenDir, "Chat", overwrite);
    }

    const float ChatSide = 460f, ChatInputH = 108f;

    // ---------------------------------------------------------------- one line

    static GameObject MakeChatLine()
    {
        var go = NewUI("ChatLine");
        Size(go, 1300f, 100f);
        var v = go.AddComponent<ChatLineView>();
        var vl = go.AddComponent<VerticalLayoutGroup>();
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;

        // time stamp: a small tan pill in the middle
        var stamp = NewUI("Stamp", go.transform);
        var sh = stamp.AddComponent<HorizontalLayoutGroup>();
        sh.childAlignment = TextAnchor.MiddleCenter;
        sh.childControlWidth = sh.childControlHeight = true;
        sh.childForceExpandWidth = sh.childForceExpandHeight = false;
        sh.padding = new RectOffset(0, 0, 6, 2);
        var pill = PImage(stamp.transform, "Pill", "Chip");
        CornerRadius(pill, 18f);
        pill.color = ParchmentKit.Hex("C2AB8C");
        var ple = pill.gameObject.AddComponent<LayoutElement>();
        ple.preferredWidth = 150f;
        ple.preferredHeight = 40f;
        v.stampText = PText(pill.transform, "Text", "11:28", 22, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.stampText.rectTransform, 6, 0, 6, 2);
        v.stamp = stamp;

        // message: face (rank tag on its corner), then the name over the bubble
        var msg = NewUI("Message", go.transform);
        v.message = msg;
        v.messageLayout = msg.AddComponent<HorizontalLayoutGroup>();
        v.messageLayout.spacing = 16;
        v.messageLayout.childAlignment = TextAnchor.UpperLeft;
        v.messageLayout.childControlWidth = v.messageLayout.childControlHeight = true;
        v.messageLayout.childForceExpandWidth = v.messageLayout.childForceExpandHeight = false;

        var holder = NewUI("Face", msg.transform);
        var hle = holder.AddComponent<LayoutElement>();
        hle.preferredWidth = hle.minWidth = hle.preferredHeight = hle.minHeight = 96f;
        var hit = AddImage(holder, null, false);
        hit.color = new Color(0f, 0f, 0f, 0.001f);
        var av = NestItem(AvatarIconPrefab(), holder.transform, "Avatar");
        Stretch((RectTransform)av.transform, 0, 0, 0, 0);
        v.avatar = av.GetComponent<AvatarIconView>();
        v.avatarButton = PTap(holder, hit, null, 1.04f);
        var tag = PImage(holder.transform, "Rank", "Chip", TR, new Vector2(8f, 8f), new Vector2(52f, 32f));
        CornerRadius(tag, 10f);
        tag.color = ParchmentKit.Hex("4A3526");
        v.rankTagImage = tag;
        v.rankTagText = PText(tag.transform, "Text", "R4", 19, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.rankTagText.rectTransform, 2, 0, 2, 2);
        v.rankTag = tag.gameObject;

        var col = NewUI("Column", msg.transform);
        var colLe = col.AddComponent<LayoutElement>();
        colLe.preferredWidth = 600f;
        colLe.flexibleWidth = 0f;   // hug the bubble, don't stretch across the row
        v.column = col.AddComponent<VerticalLayoutGroup>();
        v.column.spacing = 4;
        v.column.childAlignment = TextAnchor.UpperLeft;
        v.column.childControlWidth = v.column.childControlHeight = true;
        v.column.childForceExpandWidth = v.column.childForceExpandHeight = false;
        v.who = PText(col.transform, "Who", "[GRD] Name", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        v.who.textWrappingMode = TextWrappingModes.NoWrap;
        v.who.overflowMode = TextOverflowModes.Ellipsis;
        v.who.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;   // Nunito 22 px needs ~30.1 px; Ellipsis hides the whole line if it doesn't fit

        var bubble = PImage(col.transform, "Bubble", "Card_Outlined");
        CornerRadius(bubble, 20f);
        bubble.color = Color.white;
        v.bubble = bubble;
        v.bubbleSize = bubble.gameObject.AddComponent<LayoutElement>();
        v.bubbleSize.preferredWidth = 600f;
        v.bubbleSize.flexibleWidth = 0f;
        var bv = bubble.gameObject.AddComponent<VerticalLayoutGroup>();
        bv.padding = new RectOffset(20, 20, 12, 16);
        bv.childControlWidth = bv.childControlHeight = true;
        bv.childForceExpandWidth = true;
        bv.childForceExpandHeight = false;
        v.text = PText(bubble.transform, "Text", "Message", 26, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Body);
        v.text.textWrappingMode = TextWrappingModes.Normal;
        v.bubblePadding = 40f;
        v.maxBubble = 860f;

        // system line: centred, soft
        v.systemText = PText(go.transform, "System", "Someone joined the alliance", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        v.systemText.textWrappingMode = TextWrappingModes.Normal;
        v.system = v.systemText.gameObject;

        // rally card: an alliance event with a Go button (lined up with the bubbles)
        var rally = NewUI("Rally", go.transform);
        var rh = rally.AddComponent<HorizontalLayoutGroup>();
        rh.childAlignment = TextAnchor.MiddleLeft;
        rh.padding = new RectOffset(112, 0, 4, 4);
        rh.childControlWidth = rh.childControlHeight = true;
        rh.childForceExpandWidth = rh.childForceExpandHeight = false;
        var card = PImage(rally.transform, "Card", "Button_Gold");
        var cle = card.gameObject.AddComponent<LayoutElement>();
        cle.preferredWidth = 760f;
        cle.preferredHeight = 124f;
        v.rallyIcon = PImage(card.transform, "Icon", null, ML, new Vector2(18f, 4f), new Vector2(88f, 88f));
        v.rallyIcon.preserveAspect = true;
        v.rallyTitle = PText(card.transform, "Title", "Alliance Boss", 30, Color.white, TextAlignmentOptions.TopLeft, PFont.TitleOutlined);
        Stretch(v.rallyTitle.rectTransform, 124, 14, 200, 64);
        v.rallyText = PText(card.transform, "Text", "A new boss appears!", 21, Color.white, TextAlignmentOptions.TopLeft, PFont.Black);
        Stretch(v.rallyText.rectTransform, 124, 58, 200, 18);
        v.rallyText.overflowMode = TextOverflowModes.Ellipsis;
        var go2 = PImage(card.transform, "Go", "Button_Teal", MR, new Vector2(-20f, 4f), new Vector2(150f, 76f), true);
        var goLabel = PText(go2.transform, "Label", "Go", 32, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(goLabel.rectTransform, 4, 0, 4, 8);
        v.rallyGo = PTap(go2.gameObject, go2, null, 1.05f);
        v.rally = rally;

        stamp.SetActive(false);
        v.system.SetActive(false);
        rally.SetActive(false);
        return go;
    }

    // ---------------------------------------------------------------- side row

    static GameObject MakeChatPerson()
    {
        var bg = PImage(null, "ChatPerson", "Card", true);
        CornerRadius(bg, 18f);
        bg.color = ParchmentKit.Hex("FBF6EC");
        var go = bg.gameObject;
        Size(go, 420f, 96f);
        go.AddComponent<LayoutElement>().preferredHeight = 96f;
        var v = go.AddComponent<ChatPersonView>();
        v.background = bg;
        v.button = PTap(go, bg, null, 1.02f);
        v.avatar = RAvatar(null, "Avatar", go.transform, ML, new Vector2(12f, 0f), 72f);
        v.title = PText(go.transform, "Title", "Name", 25, ParchmentKit.Ink, TextAlignmentOptions.BottomLeft, PFont.Black);
        Stretch(v.title.rectTransform, 98, 10, 92, 46);
        v.title.textWrappingMode = TextWrappingModes.NoWrap;
        v.title.overflowMode = TextOverflowModes.Ellipsis;
        v.sub = PText(go.transform, "Sub", "Online", 19, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Body);
        Stretch(v.sub.rectTransform, 98, 52, 40, 8);
        v.sub.textWrappingMode = TextWrappingModes.NoWrap;
        v.sub.overflowMode = TextOverflowModes.Ellipsis;
        v.rank = PText(go.transform, "Rank", "R4", 20, ParchmentKit.Hex("8A6A4C"), TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(-40f, -14f), new Vector2(80f, 32f));
        var dot = PImage(go.transform, "Online", "Circle", TR, new Vector2(-14f, -22f), new Vector2(18f, 18f));
        dot.color = ParchmentKit.Hex("3FBF6A");
        v.onlineDot = dot;
        var unread = PDot(go.transform, BR, new Vector2(-12f, 12f), 38f);
        v.unreadText = PText(unread.transform, "Count", "1", 20, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.unreadText.rectTransform, 0, 0, 0, 3);
        v.unread = unread;
        unread.SetActive(false);
        return go;
    }

    // ---------------------------------------------------------------- the screen

    static GameObject MakeChatScreen(ChatLineView linePrefab, ChatPersonView personPrefab)
    {
        const float head = 116f, side = 20f;
        var root = NewUI("Chat");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        root.AddComponent<Image>().color = ParchmentKit.Frame;
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<ChatView>();
        var r = root.AddComponent<UiRefs>();
        v.linePrefab = linePrefab;
        v.personPrefab = personPrefab;

        // header: back, title, tabs on the panel's top edge
        var header = PHeader(root.transform, "Chat");
        v.back = header.back;
        header.title.rectTransform.sizeDelta = new Vector2(160f, 76f);
        string[] names = { "World", "Alliance", "Private" };
        v.tabs = new Button[3];
        v.tabImages = new Image[3];
        v.tabLabels = new TMP_Text[3];
        v.tabBadges = new GameObject[3];
        v.tabBadgeTexts = new TMP_Text[3];
        v.tabOn = ParchmentKit.S("Tab_Active");
        v.tabOff = ParchmentKit.S("Tab_Inactive");
        for (int i = 0; i < 3; i++)
        {
            var tab = PImage(root.transform, names[i] + "Tab", i == 1 ? "Tab_Active" : "Tab_Inactive", TL, new Vector2(350f + i * 256f, -(head - 84f)), new Vector2(240f, 84f), true);
            v.tabImages[i] = tab;
            v.tabLabels[i] = PText(tab.transform, "Label", names[i], 34, i == 1 ? v.tabOnText : v.tabOffText, TextAlignmentOptions.Center, PFont.Title);
            Stretch(v.tabLabels[i].rectTransform, 6, 0, 6, 6);
            v.tabs[i] = PTap(tab.gameObject, tab, null, 1.03f);
            var dot = PDot(tab.transform, TR, new Vector2(10f, 12f), 42f);
            v.tabBadgeTexts[i] = PText(dot.transform, "Count", "1", 22, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(v.tabBadgeTexts[i].rectTransform, 0, 0, 0, 3);
            v.tabBadges[i] = dot;
            dot.SetActive(false);
        }

        var panel = PImage(root.transform, "Panel", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side, head, side, side);

        // ---------------------------------------------------------------- messages (left)
        var main = NewUI("Main", panel.transform);
        Stretch((RectTransform)main.transform, 0, 0, ChatSide, 0);

        // private conversation bar: back to the list + who you're talking to
        var bar = NewUI("ChannelBar", main.transform);
        TopStrip((RectTransform)bar.transform, 16, 12, 16, 70);
        var cb = PImage(bar.transform, "Back", "Button_Brown", ML, Vector2.zero, new Vector2(70f, 62f), true);
        var arrow = PText(cb.transform, "Arrow", "<", 34, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(arrow.rectTransform, 0, 0, 0, 6);
        v.channelBack = PTap(cb.gameObject, cb, null, 1.05f);
        v.channelTitle = PText(bar.transform, "Title", "Name", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        Stretch(v.channelTitle.rectTransform, 88, 0, 0, 4);
        var barLine = PSolid(bar.transform, "Line", ParchmentKit.Line);
        BottomStrip(barLine.rectTransform, 0, -6, 0, 3);
        bar.SetActive(false);

        v.list = RList(r, "lines", main.transform, 16f, 16f, 16f, ChatInputH + 6f, 16f);
        v.scroll = v.list.GetComponentInParent<ScrollRect>(true);
        var vl = v.list.GetComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset(10, 24, 14, 14);

        var empty = NewUI("Empty", main.transform);
        Stretch((RectTransform)empty.transform, 40, 120, 40, ChatInputH + 40);
        v.emptyText = PText(empty.transform, "Text", "No messages yet. Say hello!", 30, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.emptyText.rectTransform, 0, 0, 0, 0);
        v.empty = empty;
        empty.SetActive(false);

        // alliance notice page (the Chat | Notice switch)
        var notice = PImage(main.transform, "Notice", "Card_Outlined");
        CornerRadius(notice, 22f);
        Stretch(notice.rectTransform, 24, 24, 24, 24);
        var nh = PText(notice.transform, "Head", "ALLIANCE NOTICE", 24, ParchmentKit.Hex("9A5A12"), TextAlignmentOptions.TopLeft, PFont.Black);
        var nrt = nh.rectTransform;   // a 40 px strip, 30 px below the card's top
        nrt.anchorMin = new Vector2(0f, 1f);
        nrt.anchorMax = new Vector2(1f, 1f);
        nrt.pivot = new Vector2(0.5f, 1f);
        nrt.offsetMin = new Vector2(36f, -70f);
        nrt.offsetMax = new Vector2(-36f, -30f);
        v.noticeText = PText(notice.transform, "Text", "Notice", 30, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Body);
        Stretch(v.noticeText.rectTransform, 36, 84, 36, 30);
        v.noticeText.textWrappingMode = TextWrappingModes.Normal;
        v.noticePage = notice.gameObject;
        notice.gameObject.SetActive(false);

        // the text box
        var input = NewUI("Input", main.transform);
        BottomStrip((RectTransform)input.transform, 0, 0, 0, ChatInputH);
        var inLine = PSolid(input.transform, "Line", ParchmentKit.Line);
        TopStrip(inLine.rectTransform, 16, 0, 16, 3);
        v.field = RField(r, "field", input.transform, Vector2.zero, new Vector2(100f, 72f), "[World] Tap to type", 140, false);
        var frt = (RectTransform)v.field.transform;
        frt.anchorMin = new Vector2(0f, 0.5f);
        frt.anchorMax = new Vector2(1f, 0.5f);
        frt.pivot = new Vector2(0.5f, 0.5f);
        frt.offsetMin = new Vector2(24f, -36f);
        frt.offsetMax = new Vector2(-250f, 36f);
        v.field.textComponent.fontSize = 28;
        v.placeholder = (TMP_Text)v.field.placeholder;
        v.placeholder.fontSize = 28;
        var send = PImage(input.transform, "Send", "Button_Teal", MR, new Vector2(-20f, 2f), new Vector2(206f, 80f), true);
        var sendLabel = PText(send.transform, "Label", "Send", 36, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(sendLabel.rectTransform, 4, 0, 4, 8);
        v.send = PTap(send.gameObject, send, null, 1.05f);
        v.inputBar = input;

        // ---------------------------------------------------------------- side column
        var sideCol = NewUI("Side", panel.transform);
        RightColumn((RectTransform)sideCol.transform, ChatSide, 0f);
        var divider = PSolid(sideCol.transform, "Divider", ParchmentKit.Line);
        var drt = divider.rectTransform;
        drt.anchorMin = Vector2.zero;
        drt.anchorMax = new Vector2(0f, 1f);
        drt.pivot = new Vector2(0f, 0.5f);
        drt.offsetMin = new Vector2(0f, 20f);
        drt.offsetMax = new Vector2(3f, -20f);

        // Chat | Notice (alliance tab)
        var sw = PImage(sideCol.transform, "Switch", "Chip", TL, new Vector2(20f, -18f), new Vector2(ChatSide - 40f, 66f));
        CornerRadius(sw, 16f);
        sw.color = ParchmentKit.Hex("D8C4A4");
        Image Seg(string n, string label, float x, out Button b, out TMP_Text t)
        {
            var seg = PImage(sw.transform, n, "Chip", TL, new Vector2(x, -5f), new Vector2((ChatSide - 40f) / 2f - 8f, 56f), true);
            CornerRadius(seg, 13f);
            t = PText(seg.transform, "Label", label, 26, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
            Stretch(t.rectTransform, 4, 0, 4, 3);
            b = PTap(seg.gameObject, seg, null, 1.02f);
            return seg;
        }
        v.chatToggleImage = Seg("Chat", "Chat", 5f, out v.chatToggle, out v.chatToggleLabel);
        v.noticeToggleImage = Seg("Notice", "Notice", (ChatSide - 40f) / 2f + 3f, out v.noticeToggle, out v.noticeToggleLabel);
        v.noticeSwitch = sw.gameObject;

        v.sideTitle = PText(sideCol.transform, "Title", "Online · 18", 26, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(28f, -100f), new Vector2(ChatSide - 56f, 40f));
        v.sideList = RList(r, "side", sideCol.transform, 14f, 148f, 6f, 14f, 10f);
        v.sideScroll = v.sideList.GetComponentInParent<ScrollRect>(true);
        v.sideEmpty = PText(sideCol.transform, "Empty", "", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Top, PFont.Body, TC, new Vector2(0f, -160f), new Vector2(ChatSide - 60f, 300f));
        v.sideEmpty.textWrappingMode = TextWrappingModes.Normal;

        // ---------------------------------------------------------------- look
        v.theirBubble = Color.white;
        v.myBubble = ParchmentKit.Hex("D6F0C8");
        v.nameColor = ParchmentKit.InkSoft;
        v.myNameColor = ParchmentKit.InkSoft;
        v.tagColor = ParchmentKit.Hex("C07A1A");
        v.online = ParchmentKit.Hex("3FBF6A");
        v.offline = ParchmentKit.Hex("B5A38E");
        // R1..R5
        v.rankColors = new[] { ParchmentKit.Hex("8A6A4C"), ParchmentKit.Hex("6B5240"), ParchmentKit.Hex("4A3526"), ParchmentKit.Hex("E0862A"), ParchmentKit.Hex("B8730A") };
        v.rallyActions = new[] { "boss", "wars", "temples", "expedition" };
        v.rallyIcons = new[] { Baked("Hud_Swords", HudIcons.Swords), GameIcon("Tile_War"), GameIcon("Tile_Temples"), GameIcon("Tile_Expedition") };
        return root;
    }
}
