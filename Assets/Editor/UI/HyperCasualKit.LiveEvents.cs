using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Events screen's Live tab (design board "Events: Live tab", a placeholder look the user may change): the
/// headline event large on the left, the others as rows. Built with Rebuild Events Screen.</summary>
public static partial class HyperCasualKit
{
    static LiveEventsView MakeLivePage(RectTransform page)
    {
        const float P = 24f, headW = 750f;
        var v = page.gameObject.AddComponent<LiveEventsView>();
        v.openButton = ParchmentKit.S("Button_Teal");
        v.soonButton = ParchmentKit.S("Button_Grey");

        v.headline = MakeHeadlineEvent(page);
        var hrt = (RectTransform)v.headline.transform;
        hrt.anchorMin = Vector2.zero;
        hrt.anchorMax = new Vector2(0f, 1f);
        hrt.pivot = new Vector2(0f, 0.5f);
        hrt.offsetMin = new Vector2(P, P);
        hrt.offsetMax = new Vector2(P + headW, -P);

        v.rows = VerticalScroll(page, "Rows", P + headW + 12f, 12f, 12f, 12f, out _);   // room for the badges inside the mask
        var vl = v.rows.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset(12, 12, 12, 12);
        vl.spacing = 20f;
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        v.rowTemplate = MakeEventRow(v.rows);
        v.rowTemplate.gameObject.SetActive(false);

        v.empty = PText(page, "Empty", "No events right now.", 38, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.empty.rectTransform, P, P, P, P);
        v.empty.textWrappingMode = TextWrappingModes.Normal;
        return v;
    }

    static void EventBadge(EventCardView c, Vector2 pos)
    {
        c.badge = PDot(c.transform, TR, pos, 42f);
        c.badgeText = PText(c.badge.transform, "Count", "1", 22, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(c.badgeText.rectTransform, 0, 0, 0, 3);
    }

    static Image EventArt(Transform parent)
    {
        var art = AddImage(NewUI("Art", parent), null, false);
        art.preserveAspect = true;
        art.raycastTarget = false;
        return art;
    }

    static EventCardView MakeHeadlineEvent(Transform parent)
    {
        var go = NewUI("Headline", parent);
        var c = go.AddComponent<EventCardView>();
        c.tint = AddImage(go, ParchmentKit.S("Card"), true);
        CornerRadius(c.tint, 30f);
        var clip = PClip(go.transform, "Clip", 0f, 30f);
        var rays = NewUI("Rays", clip);
        Pin((RectTransform)rays.transform, BR, new Vector2(230f, -60f), new Vector2(900f, 900f));
        var ri = AddImage(rays, ParchmentKit.S("Rays"), false);
        ri.color = new Color(1f, 1f, 1f, 0.16f);
        ri.raycastTarget = false;
        c.art = EventArt(clip);
        Pin(c.art.rectTransform, BR, new Vector2(-16f, 190f), new Vector2(430f, 480f));

        var week = PImage(go.transform, "Tag", "Card", TL, new Vector2(32f, -32f), new Vector2(190f, 52f));
        CornerRadius(week, 26f);
        week.color = ParchmentKit.Hex("FFD877");
        Stretch(PText(week.transform, "Text", "THIS WEEK", 24, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black).rectTransform, 0, 0, 0, 2);
        var time = PImage(go.transform, "Timer", "Pill_Dark", TR, new Vector2(-32f, -32f), new Vector2(230f, 52f));
        c.timer = PText(time.transform, "Text", "09:41:20", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(c.timer.rectTransform, 8, 0, 8, 3);
        c.title = PText(go.transform, "Title", "Power Surge", 66, Color.white, TextAlignmentOptions.TopLeft, PFont.TitleOutlined);
        TopStrip(c.title.rectTransform, 32, 104, 32, 84);
        c.title.enableAutoSizing = true;
        c.title.fontSizeMin = 40f;
        c.title.fontSizeMax = 66f;
        c.sub = PText(go.transform, "Sub", "Each day another activity gives points.", 30, Color.white, TextAlignmentOptions.TopLeft, PFont.Black);
        TopStrip(c.sub.rectTransform, 34, 196, 32, 90);
        c.sub.textWrappingMode = TextWrappingModes.Normal;

        var box = PImage(go.transform, "Box", "Card");
        CornerRadius(box, 24f);
        box.color = new Color(0.12f, 0.06f, 0.2f, 0.62f);
        BottomStrip(box.rectTransform, 28, 28, 28, 164);
        c.status = PText(box.transform, "Status", "Ends in 09:41:20", 28, Color.white, TextAlignmentOptions.Left, PFont.Black, BL, new Vector2(24f, 30f), new Vector2(390f, 60f));
        c.bar = PBar(box.transform, "Bar", "Bar_Fill_Gold", 4f);
        TopStrip((RectTransform)c.bar.transform, 24, 18, 24, 34);
        c.barText = PText(c.bar.transform, "Text", "", 22, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(c.barText.rectTransform, 0, 0, 0, 2);
        TextMeshProUGUI label;
        (c.open, label) = PButton(box.transform, "Open", "Button_Teal", "Open", 36, BR, new Vector2(-20f, 16f), new Vector2(230f, 84f));
        c.openLabel = label;
        c.openImage = c.open.GetComponent<Image>();
        EventBadge(c, new Vector2(12f, 12f));
        return c;
    }

    static EventCardView MakeEventRow(Transform parent)
    {
        var go = NewUI("Event", parent);
        Size(go, 1080f, 205f);
        go.AddComponent<LayoutElement>().preferredHeight = 205f;
        var c = go.AddComponent<EventCardView>();
        AddImage(go, ParchmentKit.S("Card_Outlined"), true);
        c.tint = PImage(go.transform, "Tint", "Card");
        CornerRadius(c.tint, 20f);
        var trt = c.tint.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = new Vector2(0f, 1f);
        trt.pivot = new Vector2(0f, 0.5f);
        trt.offsetMin = new Vector2(6f, 6f);
        trt.offsetMax = new Vector2(204f, -6f);
        c.art = EventArt(c.tint.transform);
        Stretch(c.art.rectTransform, 12, 8, 12, 8);

        c.title = PText(go.transform, "Title", "Event", 38, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(c.title.rectTransform, 228, 16, 250, 52);
        c.title.overflowMode = TextOverflowModes.Ellipsis;
        c.sub = PText(go.transform, "Sub", "What it is about", 25, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(c.sub.rectTransform, 228, 68, 24, 36);
        c.sub.overflowMode = TextOverflowModes.Ellipsis;
        var time = PImage(go.transform, "Timer", "Card", TR, new Vector2(-22f, -18f), new Vector2(200f, 46f));
        CornerRadius(time, 23f);
        time.color = ParchmentKit.Hex("E6D3B4");
        c.timer = PText(time.transform, "Text", "2d 09h", 24, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
        Stretch(c.timer.rectTransform, 6, 0, 6, 2);
        c.status = PText(go.transform, "Status", "Ends in 2d 09h", 25, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
        BottomStrip(c.status.rectTransform, 228, 32, 250, 40);
        c.bar = PBar(go.transform, "Bar", "Bar_Fill_Green", 4f);
        BottomStrip((RectTransform)c.bar.transform, 228, 34, 250, 34);
        c.barText = PText(c.bar.transform, "Text", "", 22, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(c.barText.rectTransform, 0, 0, 0, 2);
        TextMeshProUGUI label;
        (c.open, label) = PButton(go.transform, "Open", "Button_Teal", "Open", 32, BR, new Vector2(-22f, 18f), new Vector2(200f, 76f));
        c.openLabel = label;
        c.openImage = c.open.GetComponent<Image>();
        EventBadge(c, new Vector2(10f, 10f));
        return c;
    }
}
