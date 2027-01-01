using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Events screen: tabs along the top like Quests. Calendar = the Daily Sign-in (Design board "Calendar": the
/// month's hero on a purple card at the left, 31 day cells in a 7-column grid at runtime); Arena, Unranked and Ranked are
/// "coming soon" pages for now. Prefabs: Items/CalendarDay, Screens/Events.
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Events Screen", priority = 45)]
    public static void RebuildEvents()
    {
        var reg = Screens();
        BuildEvents(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildEvents(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        var day = SavePrefab<CalendarDayView>(MakeCalendarDay(), ItemDir, "CalendarDay", overwrite);
        reg.events = SavePrefab<EventsView>(MakeEventsScreen(day, reg.rewardTile), ScreenDir, "Events", overwrite);
        reg.beginnerLogin = SavePrefab<BeginnerLoginView>(MakeBeginnerLogin(day, reg.rewardTile), ScreenDir, "BeginnerLogin", overwrite);
        // the screen used to be Screens/Calendar
        var old = ScreenDir + "/Calendar.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(old) != null) AssetDatabase.DeleteAsset(old);
    }

    /// <summary>The 7-day Welcome Gifts popup (Docs/RetentionPlan.md step 4): the calendar's day cards in one row, Claim,
    /// and the gift tomorrow brings (the reason to come back).</summary>
    static GameObject MakeBeginnerLogin(CalendarDayView day, RewardTileView tile)
    {
        var root = NewUI("BeginnerLogin");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<BeginnerLoginView>();
        var p = PModal(root, new Vector2(1500f, 760f), "Welcome Gifts", out var dim, out var close, out var title);
        v.title = title;
        v.dim = dim;
        v.close = close;
        v.dayPrefab = day;
        v.tilePrefab = tile;
        v.subtitle = PText(p, "Subtitle", "Day 1 of 7: a gift every day you play", 32, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black, TC, new Vector2(0f, -30f), new Vector2(1300f, 44f));
        var row = NewUI("Days", p);
        var rrt = (RectTransform)row.transform;
        Pin(rrt, TC, new Vector2(0f, -100f), new Vector2(1380f, 300f));
        var h = row.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 14f;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        v.row = rrt;
        v.tomorrow = PText(p, "Tomorrow", "Come back tomorrow for: 5K coins", 32, ParchmentKit.Hex("8A4B12"), TextAlignmentOptions.Center, PFont.Title, BC, new Vector2(0f, 170f), new Vector2(1300f, 46f));
        (v.claim, v.claimLabel) = PButton(p, "Claim", "Button_Gold", "Claim", 40, BC, new Vector2(0f, 40f), new Vector2(380f, 110f));
        root.SetActive(false);
        return root;
    }

    /// <summary>A day: "Day N" at the top left, the reward tile in the middle, a strip along the bottom for today
    /// (Claim) or a missed day (coin price); claimed days get a dark wash and a green tick.</summary>
    static GameObject MakeCalendarDay()
    {
        var go = NewUI("CalendarDay");
        Size(go, 180f, 214f);
        var v = go.AddComponent<CalendarDayView>();
        v.normalBack = ParchmentKit.S("Card_Outlined");
        v.bigBack = ParchmentKit.S("Card_Highlight");
        v.todayBack = ParchmentKit.S("Card_Highlight");
        v.background = AddImage(go, v.normalBack, true);
        v.button = PTap(go, v.background, null, 1.04f);

        v.day = PText(go.transform, "Day", "Day 1", 24, v.dayColor, TextAlignmentOptions.TopLeft, PFont.Black);
        TopStrip(v.day.rectTransform, 14, 8, 10, 34);

        var slot = NewUI("Reward", go.transform);
        v.rewardSlot = (RectTransform)slot.transform;
        Stretch(v.rewardSlot, 0, 40, 0, 44);

        // today: a teal strip with "Claim"
        var today = PSolid(go.transform, "Today", ParchmentKit.Teal);
        BottomStrip(today.rectTransform, 4, 4, 4, 42);
        CornerRadius(today, 12f);
        today.sprite = ParchmentKit.S("Card");
        today.type = Image.Type.Sliced;
        today.raycastTarget = false;
        var tl = PText(today.transform, "Label", "Claim", 28, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(tl.rectTransform, 0, 0, 0, 4);
        v.todayStrip = today.gameObject;

        // missed: a red strip with the make-up price
        var missed = PSolid(go.transform, "Missed", ParchmentKit.Hex("C0504A"));
        BottomStrip(missed.rectTransform, 4, 4, 4, 42);
        missed.sprite = ParchmentKit.S("Card");
        missed.type = Image.Type.Sliced;
        missed.raycastTarget = false;
        var coin = NewUI("Coin", missed.transform);
        Pin((RectTransform)coin.transform, ML, new Vector2(16f, 1f), new Vector2(32f, 32f));
        AddImage(coin, UiTheme.Instance.coinIcon, false).raycastTarget = false;
        v.missedPrice = PText(missed.transform, "Price", "2,000", 26, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.missedPrice.rectTransform, 48, 0, 8, 4);
        v.missedStrip = missed.gameObject;

        // claimed: dark wash and a big green tick
        var wash = PSolid(go.transform, "Claimed", new Color(0.23f, 0.16f, 0.12f, 0.35f));
        wash.sprite = ParchmentKit.S("Card");
        wash.type = Image.Type.Sliced;
        Stretch(wash.rectTransform, 0, 0, 0, 0);
        wash.raycastTarget = false;
        var tick = NewUI("Tick", wash.transform);
        v.tick = (RectTransform)tick.transform;
        Pin(v.tick, MC, new Vector2(0f, 4f), new Vector2(84f, 84f));
        var ti = AddImage(tick, Baked("Hud_Check", HudIcons.Check), false);
        ti.color = ParchmentKit.Hex("5FD391");
        ti.preserveAspect = true;
        ti.raycastTarget = false;
        var outline = tick.AddComponent<Outline>();
        outline.effectColor = ParchmentKit.Ink;
        outline.effectDistance = new Vector2(3f, -3f);
        v.claimed = wash.gameObject;

        today.gameObject.SetActive(false);
        missed.gameObject.SetActive(false);
        wash.gameObject.SetActive(false);
        return go;
    }

    static GameObject MakeEventsScreen(CalendarDayView dayPrefab, RewardTileView tile)
    {
        const float head = 116f, side = 20f, heroW = 520f;
        var root = NewUI("Events");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        root.AddComponent<Image>().color = ParchmentKit.Frame;
        root.AddComponent<RectMask2D>();
        var v = root.AddComponent<EventsView>();
        v.dayPrefab = dayPrefab;
        v.tilePrefab = tile;

        // header: back, title, tabs, countdown
        var header = PHeader(root.transform, "Events");
        v.back = header.back;
        v.title = header.title;
        header.title.rectTransform.sizeDelta = new Vector2(240f, 76f);
        string[] names = { "Live", "Calendar", "Arena", "Unranked", "Ranked" };
        int n = names.Length;
        v.tabs = new Button[n];
        v.tabImages = new Image[n];
        v.tabLabels = new TMP_Text[n];
        v.tabBadges = new GameObject[n];
        v.pages = new GameObject[n];
        v.tabOn = ParchmentKit.S("Tab_Active");
        v.tabOff = ParchmentKit.S("Tab_Inactive");
        for (int i = 0; i < n; i++)
        {
            var tab = PImage(root.transform, names[i] + "Tab", i == 0 ? "Tab_Active" : "Tab_Inactive", TL, new Vector2(400f + i * 212f, -(head - 84f)), new Vector2(200f, 84f), true);   // clear of the timer at 1920 wide
            v.tabImages[i] = tab;
            v.tabLabels[i] = PText(tab.transform, "Label", names[i], 34, i == 0 ? v.tabOnText : v.tabOffText, TextAlignmentOptions.Center, PFont.Title);
            Stretch(v.tabLabels[i].rectTransform, 6, 0, 6, 6);
            v.tabs[i] = PTap(tab.gameObject, tab, null, 1.03f);
            var dot = PDot(tab.transform, TR, new Vector2(8f, 8f), 34f);
            v.tabBadges[i] = dot;
            dot.SetActive(false);
        }
        var timer = PImage(root.transform, "Timer", "Pill_Dark", TR, new Vector2(-28f, -30f), new Vector2(400f, 58f));
        v.timerPill = timer.gameObject;
        v.timer = PText(timer.transform, "Text", "Next day in 00:00:00", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 10, 0, 10, 3);

        // the Live tab's pill in the timer's place: tokens, and into the token shop
        (v.tokens, v.tokensText) = TokenPill(root.transform);

        // ================================================================ Calendar page
        var cal = NewUI("CalendarPage", root.transform);
        Stretch((RectTransform)cal.transform, 0, 0, 0, 0);
        v.pages[1] = cal;
        cal.SetActive(false);

        // the month's hero (left)
        var card = PImage(cal.transform, "Hero", "Card");
        CornerRadius(card, 26f);
        card.color = ParchmentKit.Hex("7A4FC8");
        var crt = card.rectTransform;
        crt.anchorMin = Vector2.zero;
        crt.anchorMax = new Vector2(0f, 1f);
        crt.pivot = new Vector2(0f, 0.5f);
        crt.offsetMin = new Vector2(side, side);
        crt.offsetMax = new Vector2(side + heroW, -head);
        var clip = PClip(card.transform, "Clip", 0f, 26f);
        // a soft light behind the hero
        var rays = NewUI("Rays", clip);
        Pin((RectTransform)rays.transform, MC, new Vector2(0f, -20f), new Vector2(900f, 900f));
        var ri = AddImage(rays, ParchmentKit.S("Rays"), false);
        ri.color = new Color(1f, 0.9f, 1f, 0.22f);
        ri.raycastTarget = false;
        // the whole picture fits between the note and the progress box (nothing cut off)
        var art = NewUI("Art", clip);
        Stretch((RectTransform)art.transform, 20, 250, 20, 172);
        v.heroArt = AddImage(art, null, false);
        v.heroArt.preserveAspect = true;
        v.heroArt.raycastTarget = false;

        var tagBack = PSolid(card.transform, "Tag", new Color(0.12f, 0.06f, 0.2f, 0.6f));
        tagBack.sprite = ParchmentKit.S("Pill_Dark");
        tagBack.type = Image.Type.Sliced;
        Pin(tagBack.rectTransform, TL, new Vector2(24f, -24f), new Vector2(380f, 46f));
        v.heroTag = PText(tagBack.transform, "Text", "DECEMBER · DAY 28 REWARD", 22, ParchmentKit.Hex("FFE27A"), TextAlignmentOptions.Center, PFont.Black);
        v.heroTag.rectTransform.Fill();
        v.heroName = PText(card.transform, "Name", "Hero", 60, Color.white, TextAlignmentOptions.TopLeft, PFont.TitleOutlined,
                           TL, new Vector2(24f, -80f), new Vector2(460f, 76f));
        v.heroNote = PText(card.transform, "Note", "Sign in every day this month to claim them.", 24, Color.white, TextAlignmentOptions.TopLeft, PFont.Black,
                           TL, new Vector2(24f, -160f), new Vector2(470f, 90f));
        v.heroNote.textWrappingMode = TextWrappingModes.Normal;
        var noteShadow = v.heroNote.gameObject.AddComponent<Shadow>();
        noteShadow.effectColor = new Color(0.1f, 0.04f, 0.18f, 0.7f);
        noteShadow.effectDistance = new Vector2(0f, -2f);

        var box = PSolid(card.transform, "Progress", new Color(0.12f, 0.06f, 0.2f, 0.62f));
        box.sprite = ParchmentKit.S("Card");
        box.type = Image.Type.Sliced;
        BottomStrip(box.rectTransform, 20, 20, 20, 140);
        PText(box.transform, "Label", "Monthly progress", 24, Color.white, TextAlignmentOptions.Left, PFont.Black,
              TL, new Vector2(18f, -12f), new Vector2(300f, 36f));
        v.progressText = PText(box.transform, "Count", "0 / 31", 24, Color.white, TextAlignmentOptions.Right, PFont.Black,
                               TR, new Vector2(-18f, -12f), new Vector2(160f, 36f));
        v.progress = PBar(box.transform, "Bar", "Bar_Fill_Gold", 3f);
        TopStrip((RectTransform)v.progress.transform, 18, 54, 18, 28);
        v.makeUpNote = PText(box.transform, "MakeUp", "Missed a day? Make it up for 2,000 coins.", 21, ParchmentKit.Hex("E2CFFC"), TextAlignmentOptions.Left, PFont.Black,
                             BL, new Vector2(18f, 12f), new Vector2(440f, 34f));

        // the days (right)
        var panel = PImage(cal.transform, "Days", "Card");
        CornerRadius(panel, 26f);
        panel.color = ParchmentKit.Parchment;
        Stretch(panel.rectTransform, side * 2f + heroW, head, side, side);
        var grid = panel.gameObject.AddComponent<GridLayoutGroup>();
        grid.padding = new RectOffset(18, 18, 18, 18);
        grid.spacing = new Vector2(14f, 14f);
        grid.cellSize = new Vector2(176f, 208f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 7;
        grid.childAlignment = TextAnchor.MiddleCenter;
        v.grid = grid;

        // ================================================================ Arena, Unranked, Ranked (HyperCasualKit.PvpScreens)
        for (int i = 0; i < n; i++)
        {
            if (i == 1) continue;   // the Calendar, made above
            var page = PImage(root.transform, names[i] + "Page", "Card");
            CornerRadius(page, 26f);
            page.color = ParchmentKit.Parchment;
            Stretch(page.rectTransform, side, head, side, side);
            v.pages[i] = page.gameObject;
            page.gameObject.SetActive(i == 0);
        }
        v.live = MakeLivePage((RectTransform)v.pages[0].transform);
        v.arena = MakeArenaPage((RectTransform)v.pages[2].transform);
        v.unranked = MakePvpPage((RectTransform)v.pages[3].transform, false);
        v.ranked = MakePvpPage((RectTransform)v.pages[4].transform, true);

        v.callout = PCallout(root.transform);
        return root;
    }
}
