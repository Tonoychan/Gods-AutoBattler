using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Events group of the Events screen (canvas "Events: tabs + calendar", approved 2026-12-24): a strip of
/// tabs beside the title, as on the PvP screen (Calendar, then one per event, scrolling sideways); the Calendar page
/// (the coming days, a bar per event) or the open event's card. Built with Rebuild Events Screen.</summary>
public static partial class HyperCasualKit
{
    static LiveEventsView MakeLivePage(RectTransform page)
    {
        const float P = 24f, nameW = 300f;
        var ink = ParchmentKit.Ink;
        var v = page.gameObject.AddComponent<LiveEventsView>();
        v.openButton = ParchmentKit.S("Button_Teal");
        v.soonButton = ParchmentKit.S("Button_Grey");
        v.tabOn = ParchmentKit.S("Tab_Active");
        v.tabOff = ParchmentKit.S("Tab_Inactive");

        // ---- the tab strip: above the panel, from beside the title to the token pill; it scrolls sideways
        var strip = NewUI("Tabs", page);
        var srt = (RectTransform)strip.transform;
        srt.anchorMin = new Vector2(0f, 1f);
        srt.anchorMax = Vector2.one;
        srt.pivot = new Vector2(0f, 0f);
        srt.offsetMin = new Vector2(380f, 0f);
        srt.offsetMax = new Vector2(-352f, 94f);
        strip.AddComponent<RectMask2D>();
        strip.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);   // drags anywhere on the strip
        var scroll = strip.AddComponent<ScrollRect>();
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45f;
        var content = NewUI("Content", strip.transform);
        var crt = (RectTransform)content.transform;
        crt.anchorMin = Vector2.zero;
        crt.anchorMax = new Vector2(0f, 1f);
        crt.pivot = new Vector2(0f, 0.5f);
        crt.sizeDelta = Vector2.zero;
        var h = content.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 12f;
        h.padding = new RectOffset(0, 84, 10, 0);   // room for the dots above, and for the arrow at the end
        h.childAlignment = TextAnchor.LowerLeft;
        h.childControlWidth = true;
        h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        content.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = srt;
        scroll.content = crt;
        v.tabScroll = scroll;
        v.tabContent = crt;
        var tab = PImage(content.transform, "Tab", "Tab_Inactive", true);
        tab.rectTransform.sizeDelta = new Vector2(200f, 84f);
        var tv = tab.gameObject.AddComponent<EventTabView>();
        tv.image = tab;
        tv.layout = tab.gameObject.AddComponent<LayoutElement>();
        tv.layout.preferredWidth = 200f;
        tv.label = PText(tab.transform, "Label", "Calendar", 34, Color.white, TextAlignmentOptions.Center, PFont.Title);
        Stretch(tv.label.rectTransform, 6, 0, 6, 6);
        tv.label.textWrappingMode = TextWrappingModes.NoWrap;
        tv.button = PTap(tab.gameObject, tab, null, 1.03f);
        tv.dot = PDot(tab.transform, TR, new Vector2(8f, 8f), 34f);
        tv.dotText = PText(tv.dot.transform, "Count", "1", 18, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(tv.dotText.rectTransform, 0, 0, 0, 2);
        v.tabTemplate = tv;
        // the strip's end: a gold arrow to the next tab
        var next = PImage(page, "NextTab", "Button_Gold", TR, new Vector2(-352f, 76f), new Vector2(60f, 60f), true);
        CornerRadius(next, 30f);
        var chev = PIcon(next.transform, "Chevron", Baked("Hud_Chevron", SummonArt.Chevron), MC, new Vector2(0f, 2f), 28f, ink);
        chev.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);
        v.nextTab = PTap(next.gameObject, next, null, 1.08f);

        // ---- Calendar page
        var cal = NewUI("Calendar", page);
        Stretch((RectTransform)cal.transform, 0, 0, 0, 0);
        v.calendar = cal;
        var c = cal.transform;
        PText(c, "Title", "Event calendar", 42, ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(P, -22f), new Vector2(900f, 52f));
        v.calendarSub = PText(c, "Sub", "", 20, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        TopStrip(v.calendarSub.rectTransform, P, 74, P + 330, 30);
        v.calendarSub.overflowMode = TextOverflowModes.Ellipsis;
        (string label, Color col)[] legend = { ("On now", ParchmentKit.Hex("2E7D4F")), ("Coming", ParchmentKit.Hex("B9781C")) };
        for (int i = 0; i < legend.Length; i++)
        {
            float x = -P - (legend.Length - 1 - i) * 160f - 130f;
            var sw = PImage(c, "Legend" + legend[i].label.Replace(" ", ""), "Card", TR, new Vector2(x - 34f, -30f), new Vector2(26f, 26f));
            CornerRadius(sw, 7f);
            sw.color = legend[i].col;
            PText(c, "LegendText" + i, legend[i].label, 19, ink, TextAlignmentOptions.Left, PFont.Black, TR, new Vector2(x + 100f, -26f), new Vector2(124f, 34f));
        }
        // the today column behind the rows, then the week labels and day headers over the bars' columns
        var columns = NewUI("Columns", c);
        Stretch((RectTransform)columns.transform, P + nameW, 126, P, P);
        var today = PImage(columns.transform, "Today", "Card");
        CornerRadius(today, 10f);
        today.color = new Color(0.18f, 0.71f, 0.75f, 0.18f);
        today.raycastTarget = false;
        var ol = today.gameObject.AddComponent<Outline>();
        ol.effectColor = ParchmentKit.Hex("2FB5BE");
        ol.effectDistance = new Vector2(2f, -2f);
        v.todayColumn = today.rectTransform;
        v.todayColumn.anchorMin = new Vector2(0f, 0f);
        v.todayColumn.anchorMax = new Vector2(1f / LiveEventsPage.Days, 1f);
        v.todayColumn.offsetMin = v.todayColumn.offsetMax = Vector2.zero;
        var weeks = NewUI("Weeks", c);
        v.weeks = (RectTransform)weeks.transform;
        TopStrip(v.weeks, P + nameW, 104, P, 22);
        v.weekTemplate = PText(weeks.transform, "Week", "THIS WEEK", 15, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        v.weekTemplate.rectTransform.anchorMin = Vector2.zero;
        v.weekTemplate.rectTransform.anchorMax = new Vector2(0.2f, 1f);
        v.weekTemplate.rectTransform.offsetMin = new Vector2(8f, 0f);
        v.weekTemplate.rectTransform.offsetMax = new Vector2(-4f, 0f);
        v.weekTemplate.characterSpacing = 6f;
        var days = NewUI("Days", c);
        v.days = (RectTransform)days.transform;
        TopStrip(v.days, P + nameW, 132, P, 46);
        v.dayTemplate = PText(days.transform, "Day", "Thu\n24 Dec", 17, ink, TextAlignmentOptions.Center, PFont.Black);
        v.dayTemplate.rectTransform.anchorMin = Vector2.zero;
        v.dayTemplate.rectTransform.anchorMax = new Vector2(0.2f, 1f);
        v.dayTemplate.rectTransform.offsetMin = v.dayTemplate.rectTransform.offsetMax = Vector2.zero;
        v.dayTemplate.lineSpacing = -12f;

        // the rows scroll: there can be more events than fit
        v.rows = VerticalScroll(c, "Rows", P, 184, P, P, out _);
        var rows = v.rows.gameObject;
        var vl = rows.AddComponent<VerticalLayoutGroup>();
        vl.childControlWidth = true;
        vl.childControlHeight = false;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        vl.childAlignment = TextAnchor.UpperLeft;
        var row = NewUI("Row", rows.transform);
        Size(row, 1000f, 74f);
        row.AddComponent<LayoutElement>().preferredHeight = 74f;
        var rv = row.AddComponent<CalendarRowView>();
        rv.stripe = AddImage(row, ParchmentKit.S("Card"), true);
        CornerRadius(rv.stripe, 12f);
        rv.stripe.color = new Color(1f, 1f, 1f, 0.24f);
        rv.stripe.raycastTarget = false;
        rv.tint = PImage(row.transform, "Tint", "Card", ML, new Vector2(6f, 0f), new Vector2(58f, 58f));
        CornerRadius(rv.tint, 10f);
        rv.art = EventArt(rv.tint.transform);
        Stretch(rv.art.rectTransform, 2, 1, 2, 1);
        rv.title = PText(row.transform, "Title", "Event", 26, ink, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(76f, 0f), new Vector2(nameW - 84f, 40f));
        rv.title.overflowMode = TextOverflowModes.Ellipsis;
        rv.title.textWrappingMode = TextWrappingModes.NoWrap;
        var track = NewUI("Track", row.transform);
        Stretch((RectTransform)track.transform, nameW, 0, 0, 0);
        var bar = PImage(track.transform, "Bar", "Card");
        CornerRadius(bar, 16f);
        bar.raycastTarget = true;
        var bo = bar.gameObject.AddComponent<Outline>();
        bo.effectColor = new Color(0.23f, 0.16f, 0.12f, 0.55f);
        bo.effectDistance = new Vector2(2f, -2f);
        rv.bar = bar.rectTransform;
        rv.bar.anchorMin = Vector2.zero;
        rv.bar.anchorMax = new Vector2(0.3f, 1f);
        rv.bar.offsetMin = new Vector2(3f, 14f);
        rv.bar.offsetMax = new Vector2(-3f, -14f);
        rv.barImage = bar;
        rv.barText = PText(bar.transform, "Text", "7 days", 20, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(rv.barText.rectTransform, 8, 0, 8, 2);
        rv.barText.textWrappingMode = TextWrappingModes.NoWrap;
        rv.barText.overflowMode = TextOverflowModes.Ellipsis;
        rv.barButton = PTap(bar.gameObject, bar, null, 1.02f);
        v.rowTemplate = rv;

        v.empty = PText(c, "Empty", "No events in the coming days.", 34, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.empty.rectTransform, P, 200, P, P);
        v.empty.textWrappingMode = TextWrappingModes.Normal;

        // ---- an event's tab: its card on the left, what it is beside it (user: no empty space)
        const float cardW = 750f, infoX = P + cardW + 32f;
        var ev = NewUI("Event", page);
        Stretch((RectTransform)ev.transform, 0, 0, 0, 0);
        v.eventPage = ev;
        v.headline = MakeHeadlineEvent(ev.transform);
        var hrt = (RectTransform)v.headline.transform;
        hrt.anchorMin = Vector2.zero;
        hrt.anchorMax = new Vector2(0f, 1f);
        hrt.pivot = new Vector2(0f, 0.5f);
        hrt.offsetMin = new Vector2(P, P);
        hrt.offsetMax = new Vector2(P + cardW, -P);
        var info = NewUI("Info", ev.transform);
        Stretch((RectTransform)info.transform, infoX, P, P, P);
        var it = info.transform;
        v.infoTitle = PText(it, "Title", "About the event", 44, ink, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.infoTitle.rectTransform, 0, 4, 0, 56);
        v.infoTitle.overflowMode = TextOverflowModes.Ellipsis;
        // three chips: when, who takes part, from which Town Hall
        var chips = NewUI("Chips", it);
        TopStrip((RectTransform)chips.transform, 0, 78, 0, 124);
        var ch = HRow(chips, 18f, TextAnchor.MiddleLeft);
        ch.childForceExpandWidth = true;
        TMP_Text Chip(string name, string label)
        {
            var card = PImage(chips.transform, name, "Card", true);
            CornerRadius(card, 20f);
            card.color = ParchmentKit.Hex("F6EBD6");
            card.raycastTarget = false;
            PText(card.transform, "Label", label, 19, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(20f, -14f), new Vector2(400f, 26f)).characterSpacing = 4f;
            var value = PText(card.transform, "Value", "", 26, ink, TextAlignmentOptions.TopLeft, PFont.Title);
            Stretch(value.rectTransform, 20, 44, 16, 10);
            value.textWrappingMode = TextWrappingModes.Normal;
            value.enableAutoSizing = true;
            value.fontSizeMin = 18;
            value.fontSizeMax = 34;
            return value;
        }
        v.whenText = Chip("When", "WHEN");
        v.whoText = Chip("Who", "WHO TAKES PART");
        v.levelText = Chip("Level", "OPENS AT");
        // how it works, then the rewards: a box each, filling the rest
        var how = PImage(it, "How", "Card");
        CornerRadius(how, 22f);
        how.color = new Color(1f, 1f, 1f, 0.42f);
        how.raycastTarget = false;
        Stretch(how.rectTransform, 0, 226, 0, 196);
        PText(how.transform, "Head", "How it works", 34, ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(26f, -18f), new Vector2(600f, 40f));
        v.howText = PText(how.transform, "Text", "", 26, ink, TextAlignmentOptions.TopLeft, PFont.Black);
        Stretch(v.howText.rectTransform, 26, 70, 26, 18);
        v.howText.textWrappingMode = TextWrappingModes.Normal;
        v.howText.lineSpacing = 34f;
        v.howText.enableAutoSizing = true;
        v.howText.fontSizeMin = 20;
        v.howText.fontSizeMax = 36;
        var rew = PImage(it, "Rewards", "Card");
        CornerRadius(rew, 22f);
        rew.color = ParchmentKit.Hex("F6EBD6");
        rew.raycastTarget = false;
        BottomStrip(rew.rectTransform, 0, 0, 0, 176);
        PText(rew.transform, "Head", "Rewards", 34, ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(26f, -18f), new Vector2(600f, 40f));
        v.rewardsText = PText(rew.transform, "Text", "", 26, ink, TextAlignmentOptions.TopLeft, PFont.Black);
        Stretch(v.rewardsText.rectTransform, 26, 68, 26, 16);
        v.rewardsText.textWrappingMode = TextWrappingModes.Normal;
        v.rewardsText.enableAutoSizing = true;
        v.rewardsText.fontSizeMin = 20;
        v.rewardsText.fontSizeMax = 34;
        ev.SetActive(false);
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
        var lockIcon = PIcon(clip, "Lock", Baked("Hud_Lock", HudIcons.Lock), MC, new Vector2(0f, -40f), 150f, ParchmentKit.Hex("F3E4C8"));
        c.lockIcon = lockIcon.gameObject;
        lockIcon.gameObject.SetActive(false);

        var week = PImage(go.transform, "Tag", "Card", TL, new Vector2(32f, -32f), new Vector2(190f, 52f));
        CornerRadius(week, 26f);
        week.color = ParchmentKit.Hex("FFD877");
        c.tagBg = week;
        c.tagText = PText(week.transform, "Text", "ON NOW", 24, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
        Stretch(c.tagText.rectTransform, 0, 0, 0, 2);
        var time = PImage(go.transform, "Timer", "Pill_Dark", TR, new Vector2(-32f, -32f), new Vector2(300f, 52f));
        c.timerPill = time.gameObject;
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
}
