using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// The Alliance Tower's screen. Not in an alliance: JOIN (browse alliances, join or apply) and CREATE (name, tag,
/// emblem, colour, notice, rules; costs coins). In one (design "2B · Temple courtyard hub"): the emblem banner,
/// the notice, feature tiles (Help and Members work now; the boss, donations, shop and quests come in later phases),
/// and a strip with who is online, the latest chat and CHAT / CHECK-IN. Help, Members and Chat open as panels.
/// It only talks to <see cref="Alliance.Service"/>.
/// </summary>
public partial class AllianceScreen
{
    static readonly Color Muted = new Color(0.8f, 0.72f, 0.94f);
    static readonly Color Green = new Color(0.49f, 0.88f, 0.56f);
    static readonly Color GreenBtn = new Color(0.18f, 0.54f, 0.26f);
    static readonly Color Orange = new Color(1f, 0.54f, 0.17f);
    static readonly Color Violet = new Color(0.36f, 0.23f, 0.71f);
    static readonly Color DimBtn = new Color(0.29f, 0.23f, 0.4f);
    static readonly Color Row = new Color(1f, 1f, 1f, 0.05f);
    static readonly Color PanelBg = new Color(0.1f, 0.05f, 0.22f, 0.99f);

    readonly UiKit ui;
    readonly Action<string> toast;
    readonly GameObject root, outside, inside, joinView, createView;
    readonly TMP_Text subtitle, coins, allianceCoins;
    readonly Chip joinTab, createTab;
    IAllianceService S => Alliance.Service;

    // join
    readonly RectTransform joinList;
    readonly List<Chip> filterChips = new List<Chip>();
    int filter;

    // create
    readonly TMP_InputField nameField, tagField, noticeField, powerField;
    readonly List<Image> emblemRings = new List<Image>(), colorRings = new List<Image>();
    readonly List<(Image shield, Image icon)> emblemButtons = new List<(Image, Image)>();
    readonly Chip anyoneChip, approvalChip;
    readonly (Image shield, Image icon) preview;
    readonly TMP_Text previewName, previewTag;
    int emblem = 4, color = 1;
    bool approval;

    // hub
    readonly (Image shield, Image icon) banner;
    readonly TMP_Text bannerName, bannerLine, notice, helpSub, membersSub, chat1, chat2, checkLabel, online;
    readonly RectTransform xpFill, onlineFaces;
    readonly GameObject helpBadge;
    readonly TMP_Text helpBadgeText;
    readonly Button checkBtn;

    // panels
    readonly Panel helpPanel, membersPanel, chatPanel;
    readonly RectTransform myRequests, allyRequests, memberList, chatList;
    readonly TMP_Text helpFooter, leaveLabel;
    readonly Button helpAllBtn, askBtn;
    readonly TMP_InputField chatField;
    ScrollRect chatScroll;
    float leaveArmedUntil, nextRefresh;
    bool dirty;

    public bool IsOpen => root.activeSelf;

    class Chip { public Image bg; public TMP_Text label; }
    class Panel { public GameObject overlay; public RectTransform win; }

    public AllianceScreen(UiKit ui, RectTransform canvasRoot, Action<string> toast)
    {
        this.ui = ui;
        this.toast = toast;
        var r = UiKit.Make("AllianceScreen", canvasRoot);
        UiKit.Stretch(r);
        root = r.gameObject;
        UiKit.Img(r, null, new Color(0.08f, 0.04f, 0.12f, 1f));
        SummonArt.Deco(r, "Glow", SummonArt.Glow, new Color(0.62f, 0.25f, 0.33f, 0.55f), new Vector2(2200f, 1200f), new Vector2(0f, 420f));

        BackButton(r, Close);
        ScreenTitle(ui, r, "ALLIANCE");
        subtitle = ui.Text(r, "", 22, Muted, TextAlignmentOptions.Left, true);
        At(subtitle.rectTransform, TopLeft, new Vector2(140f, -98f), new Vector2(700f, 32f));
        coins = Pill(r, new Vector2(-36f, -36f), HudIcons.Coin, Color.white, Gold);
        allianceCoins = Pill(r, new Vector2(-306f, -36f), null, Green, Green);

        // ================================================================ not in an alliance
        var o = UiKit.Make("Outside", r);
        UiKit.Stretch(o);
        outside = o.gameObject;
        var tabs = At(UiKit.Make("Tabs", o), Top, new Vector2(0f, -36f), new Vector2(330f, 64f));
        Rounded(tabs, new Color(0f, 0f, 0f, 0.35f), 32f);
        joinTab = MakeChip(tabs, "JOIN", new Vector2(-80f, 0f), new Vector2(150f, 52f), () => ShowCreate(false), 24f);
        createTab = MakeChip(tabs, "CREATE", new Vector2(80f, 0f), new Vector2(150f, 52f), () => ShowCreate(true), 24f);

        // join: the list
        var jv = UiKit.Make("Join", o);
        UiKit.Stretch(jv);
        joinView = jv.gameObject;
        var list = Box(jv, new Vector2(36f, -150f), new Vector2(1230f, 894f), new Color(0f, 0f, 0f, 0.25f));
        string[] filters = { "All", "Open to join", "Very active" };
        for (int i = 0; i < filters.Length; i++)
        {
            int k = i;
            filterChips.Add(MakeChip(list, filters[i], new Vector2(0f, 0f), new Vector2(200f, 52f), () => { filter = k; dirty = true; }, 20f, TopLeft, new Vector2(24f + i * 214f, -22f)));
        }
        var area = UiKit.Make("Area", list);
        UiKit.Stretch(area, 18, 96, 18, 18);
        joinList = UiKit.ScrollArea(area, false, out _);
        Vertical(joinList, 12);

        var why = Box(jv, new Vector2(1290f, -150f), new Vector2(594f, 894f), PanelBg, true);
        var wt = ui.Text(why, "Why join?", 38, TitleGold, TextAlignmentOptions.Left, true);
        At(wt.rectTransform, TopLeft, new Vector2(34f, -30f), new Vector2(520f, 50f));
        (Sprite icon, string title, string text)[] perks =
        {
            (HudIcons.Up, "Faster upgrades", "Allies tap your help requests to cut build and research time."),
            (HudIcons.Skills, "Shard donations", "Ask for shards of the hero you're collecting; allies send spares. (coming soon)"),
            (HudIcons.Swords, "Alliance boss", "Hit a giant boss with your Lineup every day for rewards. (coming soon)"),
            (HudIcons.Store, "Alliance shop", "Spend alliance coins on hero and skill shards. (coming soon)"),
            (HudIcons.Heroes, "Chat", "Plan, share tips and meet other gods."),
        };
        for (int i = 0; i < perks.Length; i++)
        {
            float y = -112f - i * 132f;
            var ic = At(UiKit.Make("Perk", why), TopLeft, new Vector2(34f, y), new Vector2(66f, 66f));
            var ici = ic.gameObject.AddComponent<Image>();
            ici.sprite = SummonArt.Circle;
            ici.color = new Color(0.23f, 0.14f, 0.47f);
            SummonArt.Deco(ic, "Icon", perks[i].icon, TitleGold, new Vector2(36f, 36f), Vector2.zero);
            var pt = ui.Text(why, perks[i].title, 24, Color.white, TextAlignmentOptions.Left, true);
            At(pt.rectTransform, TopLeft, new Vector2(120f, y), new Vector2(440f, 34f));
            var px = ui.Text(why, perks[i].text, 19, Muted, TextAlignmentOptions.TopLeft);
            At(px.rectTransform, TopLeft, new Vector2(120f, y - 36f), new Vector2(440f, 80f));
            px.textWrappingMode = TextWrappingModes.Normal;
        }
        var wf = ui.Text(why, $"Leaving an alliance: you can join another after {Alliance.LeaveCooldownHours:0} hour.", 18, Muted, TextAlignmentOptions.Left);
        At(wf.rectTransform, BottomLeft, new Vector2(34f, 28f), new Vector2(530f, 30f));

        // create: the form
        var cv = UiKit.Make("Create", o);
        UiKit.Stretch(cv);
        createView = cv.gameObject;
        var form = Box(cv, new Vector2(36f, -150f), new Vector2(1230f, 894f), new Color(0f, 0f, 0f, 0.25f));
        Label(form, "Alliance name", new Vector2(44f, -34f));
        nameField = Field(form, new Vector2(44f, -72f), new Vector2(760f, 72f), "e.g. Riders of Garuda", 20, false);
        Label(form, "Tag (3 letters)", new Vector2(840f, -34f));
        tagField = Field(form, new Vector2(840f, -72f), new Vector2(240f, 72f), "RDG", 3, false);
        tagField.onValidateInput = (s, i, c) => char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : '\0';
        nameField.onValueChanged.AddListener(_ => RefreshPreview());
        tagField.onValueChanged.AddListener(_ => RefreshPreview());

        Label(form, "Emblem", new Vector2(44f, -176f));
        for (int i = 0; i < AllianceArt.EmblemNames.Length; i++)
        {
            int k = i;
            var b = At(UiKit.Make("Emblem" + i, form), TopLeft, new Vector2(44f + i * 112f, -214f), new Vector2(96f, 96f));
            var ring = Rounded(b, new Color(1f, 1f, 1f, 0.08f), 22f);
            emblemRings.Add(ring);
            var e = AllianceArt.Emblem(b, Center, Vector2.zero, 64f);
            emblemButtons.Add(e);
            Clickable(b, () => { emblem = k; RefreshForm(); }, 1.05f);
        }

        Label(form, "Colour", new Vector2(44f, -340f));
        for (int i = 0; i < 6; i++)
        {
            int k = i;
            var b = At(UiKit.Make("Colour" + i, form), TopLeft, new Vector2(44f + i * 92f, -378f), new Vector2(72f, 72f));
            var ring = b.gameObject.AddComponent<Image>();
            ring.sprite = SummonArt.Circle;
            colorRings.Add(ring);
            var dot = SummonArt.Deco(b, "Dot", SummonArt.Circle, AllianceArt.ColorOf(i), new Vector2(58f, 58f), Vector2.zero);
            dot.raycastTarget = false;
            Clickable(b, () => { color = k; RefreshForm(); }, 1.08f);
        }

        Label(form, "Notice for members", new Vector2(44f, -484f));
        noticeField = Field(form, new Vector2(44f, -522f), new Vector2(1140f, 120f), "Help every request and be kind in chat!", 140, true);

        Label(form, "Who can join", new Vector2(44f, -680f));
        var rule = At(UiKit.Make("Rule", form), TopLeft, new Vector2(44f, -718f), new Vector2(560f, 64f));
        Rounded(rule, new Color(0f, 0f, 0f, 0.35f), 32f);
        anyoneChip = MakeChip(rule, "Anyone can join", new Vector2(-138f, 0f), new Vector2(268f, 52f), () => { approval = false; RefreshForm(); }, 20f);
        approvalChip = MakeChip(rule, "Approval needed", new Vector2(138f, 0f), new Vector2(268f, 52f), () => { approval = true; RefreshForm(); }, 20f);
        Label(form, "Minimum power", new Vector2(660f, -680f));
        powerField = Field(form, new Vector2(660f, -718f), new Vector2(260f, 64f), "0", 7, false);
        powerField.contentType = TMP_InputField.ContentType.IntegerNumber;

        var pv = Box(cv, new Vector2(1290f, -150f), new Vector2(594f, 894f), PanelBg, true);
        var pvl = ui.Text(pv, "PREVIEW", 18, Muted, TextAlignmentOptions.Left, true);
        At(pvl.rectTransform, TopLeft, new Vector2(34f, -30f), new Vector2(300f, 28f));
        pvl.characterSpacing = 6f;
        preview = AllianceArt.Emblem(pv, Top, new Vector2(0f, -86f), 220f);
        previewName = ui.Text(pv, "", 38, TitleGold, TextAlignmentOptions.Center, true);
        At(previewName.rectTransform, Top, new Vector2(0f, -352f), new Vector2(540f, 52f));
        previewName.enableAutoSizing = true;
        previewName.fontSizeMin = 22;
        previewName.fontSizeMax = 38;
        previewTag = ui.Text(pv, "", 22, Muted, TextAlignmentOptions.Center, true);
        At(previewTag.rectTransform, Top, new Vector2(0f, -410f), new Vector2(540f, 32f));
        var pn = ui.Text(pv, "You become the Leader. Bot members join over the next few minutes (prototype).", 19, Muted, TextAlignmentOptions.Center);
        At(pn.rectTransform, Bottom, new Vector2(0f, 150f), new Vector2(520f, 60f));
        pn.textWrappingMode = TextWrappingModes.Normal;
        var create = ActionButton(ui, pv, $"CREATE  ·  {Alliance.CreateCost:N0} coins", true, DoCreate, 28f);
        At((RectTransform)create.transform, Bottom, new Vector2(0f, 40f), new Vector2(526f, 92f));

        // ================================================================ in an alliance (the hub)
        var h = UiKit.Make("Inside", r);
        UiKit.Stretch(h);
        inside = h.gameObject;
        banner = AllianceArt.Emblem(h, Top, new Vector2(0f, -18f), 104f);
        bannerName = ui.Text(h, "", 50, TitleGold, TextAlignmentOptions.Center, true);
        At(bannerName.rectTransform, Top, new Vector2(0f, -138f), new Vector2(1000f, 60f));
        bannerLine = ui.Text(h, "", 20, Gold, TextAlignmentOptions.Right, true);
        At(bannerLine.rectTransform, Top, new Vector2(-250f, -202f), new Vector2(440f, 30f));
        var xp = At(UiKit.Make("Xp", h), Top, new Vector2(120f, -210f), new Vector2(240f, 14f));
        Rounded(xp, new Color(0f, 0f, 0f, 0.5f), 7f);
        xpFill = UiKit.Make("Fill", xp);
        xpFill.anchorMin = Vector2.zero;
        xpFill.offsetMin = xpFill.offsetMax = Vector2.zero;
        Rounded(xpFill, Gold, 7f);
        online = ui.Text(h, "", 20, Muted, TextAlignmentOptions.Left, true);
        At(online.rectTransform, Top, new Vector2(480f, -202f), new Vector2(440f, 30f));

        var nb = At(UiKit.Make("Notice", h), Top, new Vector2(0f, -256f), new Vector2(1500f, 64f));
        Rounded(nb, new Color(0.88f, 0.47f, 0.16f, 0.16f), 32f);
        Frame(nb, new Color(1f, 0.67f, 0.35f, 0.45f), 32f);
        var nl = ui.Text(nb, "NOTICE", 18, new Color(1f, 0.7f, 0.42f), TextAlignmentOptions.Left, true);
        At(nl.rectTransform, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(120f, 30f));
        nl.characterSpacing = 5f;
        notice = ui.Text(nb, "", 22, new Color(1f, 0.94f, 0.88f), TextAlignmentOptions.Left, true);
        At(notice.rectTransform, new Vector2(0f, 0.5f), new Vector2(150f, 0f), new Vector2(1320f, 40f));
        notice.enableAutoSizing = true;
        notice.fontSizeMin = 14;
        notice.fontSizeMax = 22;

        const float TW = 432f, TG = 24f, X0 = -(TW * 2f + TG * 1.5f);
        float Tx(int i) => X0 + i * (TW + TG);
        var help = Tile(h, Tx(0), -346f, 280f, HudIcons.Up, "Help", new Color(0.16f, 0.35f, 0.23f), Green, true, () => OpenPanel(helpPanel), out helpSub);
        var hb = At(UiKit.Make("Badge", help), TopRight, new Vector2(-20f, -20f), new Vector2(52f, 52f));
        var hbi = hb.gameObject.AddComponent<Image>();
        hbi.sprite = SummonArt.Circle;
        hbi.color = new Color(0.88f, 0.31f, 0.31f);
        hbi.raycastTarget = false;
        helpBadgeText = ui.Text(hb, "", 26, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(helpBadgeText.rectTransform, 0, 0, 0, 2);
        helpBadge = hb.gameObject;
        Tile(h, Tx(1), -346f, 280f, HudIcons.Swords, "Alliance Boss", new Color(0.36f, 0.12f, 0.17f), new Color(1f, 0.6f, 0.5f), true, Feature("boss"), out var bossSub, "");
        Tile(h, Tx(2), -346f, 280f, HudIcons.Skills, "Donations", new Color(0.27f, 0.18f, 0.11f), Gold, true, Feature("donations"), out var donationsSub, "");
        Tile(h, Tx(3), -346f, 280f, HudIcons.Store, "Shop", new Color(0.27f, 0.18f, 0.11f), Gold, true, Feature("shop"), out var shopSub, "");
        Tile(h, Tx(0), -650f, 210f, HudIcons.Heroes, "Members", new Color(0.2f, 0.12f, 0.36f), Gold, true, () => OpenPanel(membersPanel), out membersSub);
        Tile(h, Tx(1), -650f, 210f, HudIcons.Check, "Quests", new Color(0.2f, 0.12f, 0.36f), Gold, true, Feature("quests"), out var questsSub, "");
        Tile(h, Tx(2), -650f, 210f, HudIcons.Eye, "Research", new Color(0.14f, 0.2f, 0.36f), new Color(0.6f, 0.78f, 1f), true, Feature("research"), out var researchSub, "");
        Tile(h, Tx(3), -650f, 210f, HudIcons.Shield, "Wars", new Color(0.3f, 0.1f, 0.14f), new Color(1f, 0.55f, 0.55f), true, Feature("wars"), out var warsSub, "");
        tileSubs["boss"] = bossSub; tileSubs["donations"] = donationsSub; tileSubs["shop"] = shopSub;
        tileSubs["quests"] = questsSub; tileSubs["research"] = researchSub; tileSubs["wars"] = warsSub;

        var strip = At(UiKit.Make("Strip", h), Bottom, new Vector2(0f, 30f), new Vector2(1800f, 112f));
        Rounded(strip, new Color(0.08f, 0.04f, 0.12f, 0.92f), 56f);
        Frame(strip, new Color(1f, 0.82f, 0.48f, 0.35f), 56f);
        onlineFaces = At(UiKit.Make("Faces", strip), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(330f, 72f));
        chat1 = ui.Text(strip, "", 21, new Color(0.9f, 0.86f, 1f), TextAlignmentOptions.Left);
        At(chat1.rectTransform, new Vector2(0f, 0.5f), new Vector2(380f, 18f), new Vector2(880f, 32f));
        chat2 = ui.Text(strip, "", 21, new Color(0.9f, 0.86f, 1f), TextAlignmentOptions.Left);
        At(chat2.rectTransform, new Vector2(0f, 0.5f), new Vector2(380f, -18f), new Vector2(880f, 32f));
        chat1.overflowMode = chat2.overflowMode = TextOverflowModes.Ellipsis;
        checkBtn = ActionButton(ui, strip, "CHECK-IN", false, DoCheckIn, 22f);
        At((RectTransform)checkBtn.transform, new Vector2(1f, 0.5f), new Vector2(-270f, 0f), new Vector2(240f, 76f));
        checkLabel = checkBtn.GetComponentInChildren<TMP_Text>();
        var chatBtn = ActionButton(ui, strip, "CHAT", true, () => OpenPanel(chatPanel), 24f);
        At((RectTransform)chatBtn.transform, new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(230f, 76f));

        // ================================================================ panels
        helpPanel = MakePanel(r, "HELP", out var hw);
        var ml = ui.Text(hw, "Your requests", 24, Gold, TextAlignmentOptions.Left, true);
        At(ml.rectTransform, TopLeft, new Vector2(40f, -110f), new Vector2(500f, 34f));
        askBtn = ActionButton(ui, hw, "ASK FOR HELP", true, DoAsk, 22f);
        At((RectTransform)askBtn.transform, TopRight, new Vector2(-40f, -100f), new Vector2(280f, 60f));
        myRequests = At(UiKit.Make("Mine", hw), TopLeft, new Vector2(40f, -172f), new Vector2(1220f, 200f));
        Vertical(myRequests, 10);
        var al = ui.Text(hw, "Allies need help", 24, Gold, TextAlignmentOptions.Left, true);
        At(al.rectTransform, TopLeft, new Vector2(40f, -384f), new Vector2(500f, 34f));
        helpAllBtn = ActionButton(ui, hw, "HELP ALL", false, DoHelpAll, 22f);
        At((RectTransform)helpAllBtn.transform, TopRight, new Vector2(-40f, -374f), new Vector2(240f, 60f));
        var ar = UiKit.Make("Allies", hw);
        UiKit.Stretch(ar, 40, 446, 40, 70);
        allyRequests = UiKit.ScrollArea(ar, false, out _);
        Vertical(allyRequests, 10);
        helpFooter = ui.Text(hw, "", 19, Muted, TextAlignmentOptions.Left);
        At(helpFooter.rectTransform, BottomLeft, new Vector2(40f, 22f), new Vector2(1220f, 30f));

        membersPanel = MakePanel(r, "MEMBERS", out var mw);
        var mr = UiKit.Make("List", mw);
        UiKit.Stretch(mr, 40, 104, 40, 110);
        memberList = UiKit.ScrollArea(mr, false, out _);
        Vertical(memberList, 8);
        var leave = ActionButton(ui, mw, "LEAVE ALLIANCE", false, DoLeave, 22f);
        At((RectTransform)leave.transform, Bottom, new Vector2(0f, 24f), new Vector2(420f, 68f));
        leaveLabel = leave.GetComponentInChildren<TMP_Text>();

        chatPanel = MakePanel(r, "CHAT", out var cw);
        var cr = UiKit.Make("Messages", cw);
        UiKit.Stretch(cr, 40, 104, 40, 120);
        chatList = UiKit.ScrollArea(cr, false, out chatScroll);
        Vertical(chatList, 12);
        chatField = Field(cw, new Vector2(40f, -742f), new Vector2(1060f, 72f), "Say something...", 120, false);
        chatField.onSubmit.AddListener(_ => DoSend());
        var send = ActionButton(ui, cw, "SEND", true, DoSend, 24f);
        At((RectTransform)send.transform, TopRight, new Vector2(-40f, -742f), new Vector2(150f, 72f));

        BuildPhase2(r);
        BuildPhase3(r);
        BuildPhase4(r);
        BuildPhase5(r);

        Subscribe();
        root.SetActive(false);
    }

    IAllianceService subscribed;

    /// <summary>Listens to the current service (a debug reset replaces it).</summary>
    void Subscribe()
    {
        if (subscribed == S) return;
        if (subscribed != null) subscribed.Changed -= OnChanged;
        subscribed = S;
        subscribed.Changed += OnChanged;
        dirty = true;
    }

    public void Dispose() { if (subscribed != null) subscribed.Changed -= OnChanged; }

    static readonly Color LockedInk = new Color(0.6f, 0.53f, 0.76f);

    void OnChanged() => dirty = true;

    // ================================================================ open / close / tick

    public void Open()
    {
        root.SetActive(true);
        root.transform.SetAsLastSibling();
        ShowCreate(false);
        nameField.text = "";
        tagField.text = "";
        noticeField.text = "";
        powerField.text = "0";
        RefreshForm();
        Refresh();
    }

    public void Close()
    {
        foreach (var p in panels) p.overlay.SetActive(false);
        root.SetActive(false);
    }

    /// <summary>Esc: closes an open panel first, then the screen.</summary>
    public void Back()
    {
        foreach (var p in panels)
            if (p.overlay.activeSelf) { p.overlay.SetActive(false); return; }
        Close();
    }

    public void Tick()
    {
        if (!IsOpen) return;
        Subscribe();
        if (!dirty && Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 1f;
        dirty = false;
        Refresh();
    }

    void ShowCreate(bool create)
    {
        joinView.SetActive(!create);
        createView.SetActive(create);
        StyleChip(joinTab, !create);
        StyleChip(createTab, create);
    }

    void OpenPanel(Panel p)
    {
        p.overlay.SetActive(true);
        p.overlay.transform.SetAsLastSibling();
        Refresh();
        if (p == chatPanel) { Canvas.ForceUpdateCanvases(); chatScroll.verticalNormalizedPosition = 0f; }
    }

    UnityEngine.Events.UnityAction Soon(string what) => () => toast?.Invoke($"{what}: coming soon");

    // ================================================================ refresh

    void Refresh()
    {
        coins.text = PlayerInventory.Current.coins.ToString("N0");
        allianceCoins.text = $"{S.Coins:N0}";
        var a = S.Mine;
        outside.SetActive(a == null);
        inside.SetActive(a != null);
        if (a == null)
        {
            foreach (var p in panels) p.overlay.SetActive(false);
            double cd = S.JoinCooldown;
            subtitle.text = cd > 0 ? $"You left an alliance: join again in {Buildings.Duration(cd)}"
                : S.PendingApplication != null ? "Application sent: waiting for approval"
                : $"Your power {PlayerPower.Total():N0}  ·  join one, or found your own";
            RefreshJoin();
            return;
        }
        subtitle.text = $"Alliance Tower {Buildings.Roman(PlayerBuildings.Current.Level(Buildings.AllianceTower))}  ·  each help cuts {Buildings.HelpMinutes(PlayerBuildings.Current.Level(Buildings.AllianceTower))} min";
        RefreshHub(a);
        if (helpPanel.overlay.activeSelf) RefreshHelp(a);
        if (membersPanel.overlay.activeSelf) RefreshMembers(a);
        if (chatPanel.overlay.activeSelf) RefreshChat(a);
        RefreshTiles(a);
        RefreshPhase2(a);
        RefreshPhase3(a);
        RefreshPhase4(a);
        RefreshPhase5(a);
    }

    void RefreshJoin()
    {
        for (int i = 0; i < filterChips.Count; i++) StyleChip(filterChips[i], i == filter);
        Clear(joinList);
        int power = PlayerPower.Total();
        var list = S.Browse().Where(x => filter == 0 || (filter == 1 && !x.approval && x.members.Count < x.MaxMembers)
                                       || (filter == 2 && x.members.Average(m => m.activity) >= 0.65f))
                             .OrderByDescending(x => x.level).ToList();
        foreach (var al in list) JoinRow(al, power);
    }

    void JoinRow(AllianceInfo al, int power)
    {
        var row = UiKit.Make(al.tag, joinList);
        UiKit.Height(row, 140f);
        Rounded(row, Row, 22f);
        var e = AllianceArt.Emblem(row, new Vector2(0f, 0.5f), new Vector2(22f, 0f), 88f);
        AllianceArt.SetEmblem(e, al.emblem, al.color);
        var name = ui.Text(row, $"{al.name}  <size=70%><color=#cbb8f0>[{al.tag}]</color>  <color=#ffd27a>LV {al.level}</color></size>", 30, TitleGold, TextAlignmentOptions.Left, true);
        At(name.rectTransform, TopLeft, new Vector2(134f, -16f), new Vector2(760f, 42f));
        var motto = ui.Text(row, al.motto, 20, new Color(0.85f, 0.8f, 0.95f), TextAlignmentOptions.Left);
        At(motto.rectTransform, TopLeft, new Vector2(134f, -58f), new Vector2(760f, 30f));
        motto.overflowMode = TextOverflowModes.Ellipsis;
        float act = al.members.Average(m => m.activity);
        string activity = act >= 0.65f ? "<color=#7ee08f>Very active</color>" : act >= 0.45f ? "<color=#7ee08f>Active</color>" : "Quiet";
        string rule = (al.approval ? "Approval" : "Open") + (al.minPower > 0 ? $" · power {al.minPower:N0}+" : " · any power");
        var stats = ui.Text(row, $"{al.members.Count}/{al.MaxMembers} members     Power {al.TotalPower:N0}     {rule}     {activity}", 18, new Color(0.73f, 0.66f, 0.87f), TextAlignmentOptions.Left, true);
        At(stats.rectTransform, TopLeft, new Vector2(134f, -94f), new Vector2(800f, 28f));

        bool full = al.members.Count >= al.MaxMembers, weak = power < al.minPower, pending = S.PendingApplication == al.id;
        string label = pending ? "APPLIED" : full ? "FULL" : al.approval ? "APPLY" : "JOIN";
        bool live = !pending && !full && S.JoinCooldown <= 0;
        var btn = ActionButton(ui, row, label, !al.approval, () =>
        {
            var err = S.Join(al.id);
            toast?.Invoke(err ?? (al.approval ? $"Applied to {al.name}: they'll answer shortly" : $"Welcome to {al.name}!"));
            dirty = true;
        }, 24f);
        At((RectTransform)btn.transform, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(170f, 72f));
        btn.interactable = live;
        if (!live) btn.GetComponent<Image>().color = new Color(0.55f, 0.5f, 0.65f);
        if (weak && live) { var t = btn.GetComponentInChildren<TMP_Text>(); t.text = $"{label}\n<size=60%>needs {al.minPower:N0}</size>"; }
    }

    void RefreshForm()
    {
        for (int i = 0; i < emblemButtons.Count; i++)
        {
            AllianceArt.SetEmblem(emblemButtons[i], i, color);
            emblemRings[i].color = i == emblem ? Gold : new Color(1f, 1f, 1f, 0.08f);
        }
        for (int i = 0; i < colorRings.Count; i++) colorRings[i].color = i == color ? Color.white : new Color(1f, 1f, 1f, 0.15f);
        StyleChip(anyoneChip, !approval);
        StyleChip(approvalChip, approval);
        RefreshPreview();
    }

    void RefreshPreview()
    {
        AllianceArt.SetEmblem(preview, emblem, color);
        previewName.text = string.IsNullOrWhiteSpace(nameField.text) ? "Your alliance" : nameField.text.Trim();
        string tag = string.IsNullOrWhiteSpace(tagField.text) ? "???" : tagField.text;
        previewTag.text = $"[{tag}]  ·  Level 1  ·  1 / 20 members";
    }

    void RefreshHub(AllianceInfo a)
    {
        AllianceArt.SetEmblem(banner, a.emblem, a.color);
        bannerName.text = a.name;
        bannerLine.text = $"[{a.tag}]  ·  LEVEL {a.level}";
        xpFill.anchorMax = new Vector2(Mathf.Clamp01(a.xp / (float)a.XpToNext), 1f);
        var on = a.members.Where(Online).ToList();
        online.text = $"{a.members.Count}/{a.MaxMembers} members  ·  {on.Count} online";
        notice.text = a.notice;

        int open = a.requests.Count(r => r.memberId != S.PlayerId && !r.helpers.Contains(S.PlayerId));
        helpBadge.SetActive(open > 0);
        helpBadgeText.text = open.ToString();
        var mine = a.requests.Where(r => r.memberId == S.PlayerId).ToList();
        helpSub.text = $"{open} request{(open == 1 ? "" : "s")} waiting" + (mine.Count > 0 ? $"  ·  yours {mine[0].helps}/{mine[0].maxHelps}" : "");
        membersSub.text = $"{a.members.Count} / {a.MaxMembers}  ·  {on.Count} online";

        Clear(onlineFaces);
        var faces = on.OrderByDescending(m => m.isPlayer).ThenByDescending(m => m.power).Take(5).ToList();
        for (int i = 0; i < faces.Count; i++)
        {
            var f = AllianceArt.Face(onlineFaces, new Vector2(0f, 0.5f), new Vector2(i * 52f, 0f), 70f, Green, out _);
            f.sprite = AllianceArt.FaceOf(faces[i].hero);
        }
        if (on.Count > faces.Count)
        {
            var more = At(UiKit.Make("More", onlineFaces), new Vector2(0f, 0.5f), new Vector2(faces.Count * 52f, 0f), new Vector2(70f, 70f));
            var mi = more.gameObject.AddComponent<Image>();
            mi.sprite = SummonArt.Circle;
            mi.color = new Color(0.23f, 0.14f, 0.47f);
            var mt = ui.Text(more, $"+{on.Count - faces.Count}", 22, Color.white, TextAlignmentOptions.Center, true);
            UiKit.Stretch(mt.rectTransform, 0, 0, 0, 2);
        }
        var last = a.chat.Where(c => !string.IsNullOrEmpty(c.memberId)).Skip(Math.Max(0, a.chat.Count(c => !string.IsNullOrEmpty(c.memberId)) - 2)).ToList();
        chat1.text = last.Count > 0 ? ChatLine(a, last[0]) : "No messages yet. Say hello!";
        chat2.text = last.Count > 1 ? ChatLine(a, last[1]) : "";

        bool done = S.CheckedInToday;
        checkBtn.interactable = !done;
        checkLabel.text = done ? "CHECKED IN" : $"CHECK-IN  +{Alliance.CheckInCoins}";
    }

    string ChatLine(AllianceInfo a, ChatMessage c)
    {
        var m = a.Member(c.memberId);
        return $"<b><color=#ffd27a>{(m != null ? m.name : "?")}:</color></b> {c.text}";
    }

    static bool Online(AllianceMember m) => m.isPlayer || (DateTime.UtcNow - new DateTime(m.lastSeen)).TotalMinutes < 15;

    static string Seen(AllianceMember m)
    {
        if (Online(m)) return "Online";
        double min = (DateTime.UtcNow - new DateTime(m.lastSeen)).TotalMinutes;
        return min < 60 ? $"{min:0} min ago" : min < 60 * 24 ? $"{min / 60:0} h ago" : $"{min / 1440:0} days ago";
    }

    void RefreshHelp(AllianceInfo a)
    {
        int tower = PlayerBuildings.Current.Level(Buildings.AllianceTower);
        Clear(myRequests);
        var mine = a.requests.Where(r => r.memberId == S.PlayerId).ToList();
        foreach (var r in mine)
            RequestRow(myRequests, a, r, $"{r.helps} / {r.maxHelps} helps  ·  {r.helps * Buildings.HelpMinutes(tower)} min saved", null, new Color(1f, 0.54f, 0.17f));
        bool canAsk = AnyRunningWithoutRequest(a);
        askBtn.interactable = canAsk;
        if (mine.Count == 0)
        {
            var t = ui.Text(myRequests, canAsk ? "Ask your allies to speed up your build or research." : "Nothing is building or researching right now.", 20, Muted, TextAlignmentOptions.Left);
            UiKit.Height(t.rectTransform, 40f);
        }

        Clear(allyRequests);
        var allies = a.requests.Where(r => r.memberId != S.PlayerId).OrderBy(r => r.helpers.Contains(S.PlayerId)).ToList();
        foreach (var r in allies)
        {
            bool helped = r.helpers.Contains(S.PlayerId);
            RequestRow(allyRequests, a, r, $"{r.helps} / {r.maxHelps} helps", helped ? null : r.id, Green);
        }
        if (allies.Count == 0)
        {
            var t = ui.Text(allyRequests, "No one needs help right now.", 20, Muted, TextAlignmentOptions.Left);
            UiKit.Height(t.rectTransform, 40f);
        }
        int openCount = allies.Count(r => !r.helpers.Contains(S.PlayerId));
        helpAllBtn.interactable = openCount > 0 && S.HelpsLeftToday > 0;
        helpFooter.text = $"Helps left today: {S.HelpsLeftToday} / {Alliance.HelpsPerDay(a.level)}  ·  each help earns you {Alliance.CoinsPerHelp} alliance coins  ·  allies' helps cut {Buildings.HelpMinutes(tower)} min off yours (Alliance Tower {Buildings.Roman(tower)})";
    }

    bool AnyRunningWithoutRequest(AllianceInfo a)
    {
        var pb = PlayerBuildings.Current;
        foreach (var id in Buildings.All)
            if (pb.IsBuilding(id) && !a.requests.Any(r => r.memberId == S.PlayerId && r.kind == "build" && r.target == id)) return true;
        var pr = PlayerResearch.Current;
        return pr.IsBusy && !a.requests.Any(r => r.memberId == S.PlayerId && r.kind == "research" && r.target == pr.busy);
    }

    void RequestRow(RectTransform parent, AllianceInfo a, HelpRequest r, string count, string helpId, Color barColor)
    {
        var m = a.Member(r.memberId);
        var row = UiKit.Make("Request", parent);
        UiKit.Height(row, 92f);
        Rounded(row, r.memberId == S.PlayerId ? new Color(1f, 0.54f, 0.17f, 0.12f) : Row, 20f);
        var f = AllianceArt.Face(row, new Vector2(0f, 0.5f), new Vector2(16f, 0f), 64f, new Color(1f, 0.82f, 0.48f, 0.7f), out _);
        f.sprite = AllianceArt.FaceOf(m != null ? m.hero : "");
        var title = ui.Text(row, $"{(m != null ? m.name : "?")}  <color=#cbb8f0>· {r.label}</color>", 22, Color.white, TextAlignmentOptions.Left, true);
        At(title.rectTransform, TopLeft, new Vector2(96f, -10f), new Vector2(760f, 32f));
        var bar = At(UiKit.Make("Bar", row), TopLeft, new Vector2(96f, -48f), new Vector2(560f, 12f));
        Rounded(bar, new Color(0f, 0f, 0f, 0.5f), 6f);
        var fill = UiKit.Make("Fill", bar);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(Mathf.Clamp01(r.helps / (float)Mathf.Max(1, r.maxHelps)), 1f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        Rounded(fill, barColor, 6f);
        var c = ui.Text(row, count, 17, Muted, TextAlignmentOptions.Left);
        At(c.rectTransform, TopLeft, new Vector2(96f, -62f), new Vector2(700f, 26f));
        if (r.memberId == S.PlayerId) return;
        var btn = ActionButton(ui, row, helpId != null ? "HELP" : "HELPED", false, () =>
        {
            var err = S.Help(helpId);
            if (err != null) toast?.Invoke(err);
            dirty = true;
        }, 22f);
        At((RectTransform)btn.transform, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(160f, 64f));
        btn.interactable = helpId != null && S.HelpsLeftToday > 0;
        if (helpId != null && ui.Green != null) btn.GetComponent<Image>().sprite = ui.Green;
    }

    void RefreshMembers(AllianceInfo a)
    {
        Clear(memberList);
        var list = a.members.OrderByDescending(m => m.rank).ThenByDescending(m => m.power).ToList();
        for (int i = 0; i < list.Count; i++)
        {
            var m = list[i];
            var row = UiKit.Make(m.name, memberList);
            UiKit.Height(row, 80f);
            Rounded(row, m.isPlayer ? new Color(1f, 0.82f, 0.48f, 0.14f) : Row, 18f);
            if (!m.isPlayer) { var id = m.id; Clickable(row, () => OpenMember(id), 1.01f); }
            var n = ui.Text(row, (i + 1).ToString(), 20, Muted, TextAlignmentOptions.Right, true);
            At(n.rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(36f, 30f));
            var f = AllianceArt.Face(row, new Vector2(0f, 0.5f), new Vector2(60f, 0f), 60f, Online(m) ? Green : new Color(0.44f, 0.37f, 0.59f), out _);
            f.sprite = AllianceArt.FaceOf(m.hero);
            var name = ui.Text(row, m.isPlayer ? $"{m.name} <color=#cbb8f0>(you)</color>" : m.name, 24, Color.white, TextAlignmentOptions.Left, true);
            At(name.rectTransform, TopLeft, new Vector2(138f, -8f), new Vector2(480f, 34f));
            var seen = ui.Text(row, Seen(m), 17, Online(m) ? Green : Muted, TextAlignmentOptions.Left);
            At(seen.rectTransform, TopLeft, new Vector2(138f, -44f), new Vector2(480f, 26f));
            var rank = At(UiKit.Make("Rank", row), new Vector2(1f, 0.5f), new Vector2(-470f, 0f), new Vector2(150f, 40f));
            Rounded(rank, m.rank == AllianceRank.Leader ? new Color(0.88f, 0.64f, 0.23f) : m.rank == AllianceRank.Officer ? new Color(1f, 0.82f, 0.48f, 0.22f) : new Color(1f, 1f, 1f, 0.08f), 20f);
            var rt = ui.Text(rank, m.rank.ToString(), 18, m.rank == AllianceRank.Leader ? new Color(0.23f, 0.1f, 0f) : Gold, TextAlignmentOptions.Center, true);
            UiKit.Stretch(rt.rectTransform, 0, 0, 0, 2);
            var p = ui.Text(row, $"Power {m.power:N0}", 21, Color.white, TextAlignmentOptions.Right, true);
            At(p.rectTransform, new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(240f, 32f));
            var w = ui.Text(row, $"{m.weeklyPoints:N0} pts", 19, Green, TextAlignmentOptions.Right, true);
            At(w.rectTransform, new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(150f, 32f));
        }
        leaveLabel.text = Time.unscaledTime < leaveArmedUntil ? "TAP AGAIN TO LEAVE" : "LEAVE ALLIANCE";
    }

    void RefreshChat(AllianceInfo a)
    {
        bool atBottom = chatScroll.verticalNormalizedPosition < 0.02f;
        Clear(chatList);
        foreach (var c in a.chat)
        {
            if (string.IsNullOrEmpty(c.memberId))
            {
                var t = ui.Text(chatList, c.text, 18, Gold, TextAlignmentOptions.Center, true);
                UiKit.Height(t.rectTransform, 30f);
                continue;
            }
            var m = a.Member(c.memberId);
            bool me = c.memberId == S.PlayerId;
            int lines = Mathf.Max(1, Mathf.CeilToInt(c.text.Length / 70f));
            var row = UiKit.Make("Msg", chatList);
            UiKit.Height(row, 46f + lines * 28f);
            var f = AllianceArt.Face(row, me ? new Vector2(1f, 1f) : TopLeft, Vector2.zero, 54f, new Color(1f, 0.82f, 0.48f, 0.6f), out _);
            f.sprite = AllianceArt.FaceOf(m != null ? m.hero : "");
            var bubble = At(UiKit.Make("Bubble", row), me ? new Vector2(1f, 1f) : TopLeft, new Vector2(me ? -68f : 68f, 0f), new Vector2(900f, 40f + lines * 28f));
            Rounded(bubble, me ? new Color(0.36f, 0.23f, 0.71f) : new Color(1f, 1f, 1f, 0.07f), 18f);
            var who = ui.Text(bubble, m != null ? m.name : "?", 17, me ? TitleGold : Gold, TextAlignmentOptions.Left, true);
            At(who.rectTransform, TopLeft, new Vector2(18f, -6f), new Vector2(860f, 24f));
            var tx = ui.Text(bubble, c.text, 21, Color.white, TextAlignmentOptions.TopLeft);
            At(tx.rectTransform, TopLeft, new Vector2(18f, -32f), new Vector2(864f, lines * 28f + 4f));
            tx.textWrappingMode = TextWrappingModes.Normal;
        }
        if (atBottom) { Canvas.ForceUpdateCanvases(); chatScroll.verticalNormalizedPosition = 0f; }
    }

    // ================================================================ actions

    void DoCreate()
    {
        int.TryParse(powerField.text, out int minPower);
        var err = S.Create(nameField.text, tagField.text, emblem, color, noticeField.text, approval, minPower);
        toast?.Invoke(err ?? $"You founded {nameField.text.Trim()}!");
        dirty = true;
    }

    void DoAsk()
    {
        int n = S.AskForHelp();
        toast?.Invoke(n > 0 ? "Your allies have been asked for help" : "Nothing to ask help for");
        dirty = true;
    }

    void DoHelpAll()
    {
        int n = S.HelpAll();
        toast?.Invoke(n > 0 ? $"Helped {n} all{(n == 1 ? "y" : "ies")}: +{n * Alliance.CoinsPerHelp} alliance coins" : "No one to help");
        dirty = true;
    }

    void DoCheckIn()
    {
        var err = S.CheckIn();
        toast?.Invoke(err ?? $"Checked in: +{Alliance.CheckInCoins} alliance coins");
        dirty = true;
    }

    void DoLeave()
    {
        if (Time.unscaledTime >= leaveArmedUntil)
        {
            leaveArmedUntil = Time.unscaledTime + 3f;
            leaveLabel.text = "TAP AGAIN TO LEAVE";
            return;
        }
        var name = S.Mine?.name;
        var err = S.Leave();
        toast?.Invoke(err ?? $"You left {name}");
        dirty = true;
    }

    void DoSend()
    {
        if (string.IsNullOrWhiteSpace(chatField.text)) return;
        S.SendChat(chatField.text);
        chatField.text = "";
        chatField.ActivateInputField();
        dirty = true;
        Refresh();
        Canvas.ForceUpdateCanvases();
        chatScroll.verticalNormalizedPosition = 0f;
    }

    // ================================================================ building blocks

    RectTransform Box(RectTransform parent, Vector2 pos, Vector2 size, Color fill, bool goldFrame = false)
    {
        var b = At(UiKit.Make("Box", parent), TopLeft, pos, size);
        Rounded(b, fill, 30f);
        Frame(b, new Color(1f, 0.82f, 0.48f, goldFrame ? 0.55f : 0.25f), 30f);
        return b;
    }

    TMP_Text Pill(RectTransform parent, Vector2 pos, Sprite icon, Color iconColor, Color frame)
    {
        var p = At(UiKit.Make("Pill", parent), TopRight, pos, new Vector2(250f, 64f));
        Rounded(p, new Color(0.05f, 0.02f, 0.1f, 0.85f), 32f);
        Frame(p, new Color(frame.r, frame.g, frame.b, 0.5f), 32f);
        var dot = At(UiKit.Make("Icon", p), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(44f, 44f));
        var di = dot.gameObject.AddComponent<Image>();
        di.sprite = icon != null ? icon : SummonArt.Circle;
        di.color = icon != null ? iconColor : new Color(0.18f, 0.6f, 0.36f);
        di.raycastTarget = false;
        if (icon == null) SummonArt.Deco(dot, "Icon", HudIcons.Heroes, Color.white, new Vector2(26f, 26f), Vector2.zero);
        var t = ui.Text(p, "", 28, Color.white, TextAlignmentOptions.Right, true);
        At(t.rectTransform, new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(170f, 40f));
        return t;
    }

    Chip MakeChip(RectTransform parent, string text, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, float font, Vector2? anchor = null, Vector2? anchorPos = null)
    {
        var b = At(UiKit.Make(text, parent), anchor ?? Center, anchorPos ?? pos, size);
        var bg = Rounded(b, Color.clear, size.y * 0.5f);
        Clickable(b, onClick, 1.03f);
        var t = ui.Text(b, text, font, Color.white, TextAlignmentOptions.Center, true);
        UiKit.Stretch(t.rectTransform, 0, 0, 0, 2);
        return new Chip { bg = bg, label = t };
    }

    static void StyleChip(Chip c, bool on)
    {
        c.bg.color = on ? Gold : new Color(1f, 1f, 1f, 0.06f);
        c.label.color = on ? new Color(0.23f, 0.1f, 0f) : new Color(0.9f, 0.86f, 1f);
    }

    void Label(RectTransform parent, string text, Vector2 pos)
    {
        var t = ui.Text(parent, text, 20, Muted, TextAlignmentOptions.Left, true);
        At(t.rectTransform, TopLeft, pos, new Vector2(600f, 30f));
    }

    TMP_InputField Field(RectTransform parent, Vector2 pos, Vector2 size, string placeholder, int limit, bool multi)
    {
        var box = At(UiKit.Make("Field", parent), TopLeft, pos, size);
        var bg = Rounded(box, new Color(1f, 1f, 1f, 0.07f), 18f);
        Frame(box, new Color(1f, 0.82f, 0.48f, 0.35f), 18f);
        var area = UiKit.Make("TextArea", box);
        UiKit.Stretch(area, 20, 10, 20, 10);
        area.gameObject.AddComponent<RectMask2D>();
        var ph = ui.Text(area, placeholder, 24, new Color(1f, 1f, 1f, 0.35f), multi ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Left);
        UiKit.Stretch(ph.rectTransform);
        ph.fontStyle = FontStyles.Italic;
        var text = ui.Text(area, "", 24, Color.white, multi ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Left, true);
        UiKit.Stretch(text.rectTransform);
        var f = box.gameObject.AddComponent<TMP_InputField>();
        f.targetGraphic = bg;
        f.textViewport = area;
        f.textComponent = text;
        f.placeholder = ph;
        f.characterLimit = limit;
        f.lineType = multi ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
        f.caretColor = new Color(1f, 0.84f, 0.5f);
        f.customCaretColor = true;
        f.caretWidth = 3;
        f.selectionColor = new Color(0.66f, 0.48f, 1f, 0.5f);
        return f;
    }

    RectTransform Tile(RectTransform parent, float x, float y, float h, Sprite icon, string title, Color fill, Color ink, bool live,
                       UnityEngine.Events.UnityAction onClick, out TMP_Text sub, string subText = "")
    {
        var t = At(UiKit.Make(title, parent), Top, new Vector2(x + 216f, y), new Vector2(432f, h));
        Rounded(t, fill, 28f);
        Frame(t, new Color(ink.r, ink.g, ink.b, live ? 0.9f : 0.35f), 28f);
        Clickable(t, onClick, 1.03f);
        var ic = SummonArt.Deco(t, "Icon", icon, ink, new Vector2(58f, 58f), Vector2.zero);
        At(ic.rectTransform, TopLeft, new Vector2(28f, -24f), new Vector2(58f, 58f));
        var tt = ui.Text(t, title, 34, live ? Color.white : new Color(0.85f, 0.8f, 0.92f), TextAlignmentOptions.Left, true);
        At(tt.rectTransform, BottomLeft, new Vector2(28f, h > 200f ? 74f : 56f), new Vector2(380f, 44f));
        sub = ui.Text(t, "", 20, ink, TextAlignmentOptions.Left, true);
        At(sub.rectTransform, BottomLeft, new Vector2(28f, h > 200f ? 34f : 20f), new Vector2(390f, 30f));
        sub.enableAutoSizing = true;
        sub.fontSizeMin = 14;
        sub.fontSizeMax = 20;
        sub.text = subText;
        if (!live) t.GetComponent<Image>().color = new Color(fill.r, fill.g, fill.b, 0.7f);
        return t;
    }

    Panel MakePanel(RectTransform parent, string title, out RectTransform win, Vector2? size = null)
    {
        win = ui.Popup(parent, title + "Panel", size ?? new Vector2(1300f, 860f), null, out var overlay);
        var p = new Panel { overlay = overlay, win = win };
        panels.Add(p);
        overlay.GetComponent<Button>().onClick.AddListener(() => overlay.SetActive(false));
        var t = ui.Text(win, title, 46, TitleGold, TextAlignmentOptions.Left, true);
        At(t.rectTransform, TopLeft, new Vector2(40f, -26f), new Vector2(600f, 60f));
        var close = GachaScreen.RoundButton(win, "Close", new Color(0.05f, 0.02f, 0.13f, 0.85f), 64f, () => overlay.SetActive(false));
        At(close, TopRight, new Vector2(-24f, -20f), new Vector2(64f, 64f));
        GachaScreen.AddRing(close, new Color(1f, 0.82f, 0.48f, 0.6f));
        var x = ui.Text(close, "X", 28, Gold, TextAlignmentOptions.Center, true);
        UiKit.Stretch(x.rectTransform, 0, 0, 0, 2);
        overlay.SetActive(false);
        return p;
    }

    static void Vertical(RectTransform content, float spacing)
    {
        var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        v.padding = new RectOffset(4, 14, 4, 4);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    static void Clear(RectTransform rt)
    {
        foreach (Transform c in rt) UnityEngine.Object.Destroy(c.gameObject);
    }
}
