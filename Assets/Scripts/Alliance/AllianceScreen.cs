using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// The Alliance Tower's screen. Not in an alliance: JOIN (browse alliances, join or apply) and CREATE (name, tag,
/// emblem, colour, notice, rules; costs coins). In one: the emblem banner, the notice, the feature tiles and a strip
/// with who is online, the latest chat and CHAT / CHECK-IN. Every part is a prefab (Assets/UI/Prefabs/Screens/Alliance
/// and the AllianceRow / ChatMessage / ShopCard items); this class finds the parts by name (UiRefs) and fills them in.
/// It only talks to <see cref="Alliance.Service"/>.
/// </summary>
public partial class AllianceScreen
{
    // parchment look: brown ink on cream cards
    static readonly Color Muted = Hex(0x6B5240);
    static readonly Color Ink = Hex(0x3B2A1E);
    static readonly Color Gold = Hex(0xB8730A);
    static readonly Color Green = Hex(0x2E8B3E);
    static readonly Color Red = Hex(0xC8372D);
    static readonly Color RowTint = Color.white;
    static readonly Color MineTint = Hex(0xFFE7A8);
    static readonly Color DoneTint = Hex(0xDCEFD2);
    static readonly Color OffTint = new Color(1f, 1f, 1f, 0.5f);
    static readonly Color LockedInk = Hex(0xA08C78);
    static readonly Color Faint = new Color(0.23f, 0.16f, 0.12f, 0.15f);
    const string SoftHex = "#6b5240", GoldHex = "#b8730a", GreenHex = "#2e8b3e", RedHex = "#c8372d";

    static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

    /// <summary>The screen's look (button, tab and chip sprites, runtime fonts), from the prefab.</summary>
    static AllianceView St;

    readonly UiKit ui;
    readonly Action<string> toast;
    readonly GameObject root, outside, inside, joinView, createView;
    readonly TMP_Text subtitle, coins, allianceCoins;
    readonly Chip joinTab, createTab;
    IAllianceService S => Alliance.Service;

    // join
    readonly RectTransform joinList;
    readonly RectTransform canvasRoot;   // the Player card opens here
    readonly List<Chip> filterChips = new List<Chip>();
    int filter;

    // create
    readonly TMP_InputField nameField, tagField, noticeField, powerField;
    readonly List<Image> emblemRings = new List<Image>(), colorRings = new List<Image>();
    readonly List<EmblemView> emblemButtons = new List<EmblemView>();
    readonly Chip anyoneChip, approvalChip;
    readonly EmblemView preview;
    readonly TMP_Text previewName, previewTag;
    int emblem = 4, color = 1;
    bool approval;

    // hub
    readonly EmblemView banner;
    readonly TMP_Text bannerName, bannerLine, notice, helpSub, membersSub, chat1, chat2, checkLabel, online;
    readonly UiProgressBar xpBar;
    readonly RectTransform onlineFaces;
    readonly GameObject helpBadge;
    readonly TMP_Text helpBadgeText;
    readonly Button checkBtn;
    string shownFaces;

    // panels
    readonly Panel helpPanel, membersPanel, chatPanel;
    readonly RectTransform myRequests, allyRequests, memberList, chatList;
    readonly TMP_Text helpFooter, leaveLabel;
    readonly Button helpAllBtn, askBtn;
    readonly TMP_InputField chatField;
    readonly ScrollRect chatScroll;
    float leaveArmedUntil, nextRefresh;
    bool dirty;

    public bool IsOpen => root.activeSelf;

    class Chip { public Image bg; public TMP_Text label; public bool tab; }
    class Panel { public GameObject overlay; public RectTransform win; public UiRefs r; }

    // the server's refusals of actions sent in the background: shown by the Town's toast (one live screen per Town)
    static AllianceScreen live;
    static AllianceScreen() => Alliance.Refused += why =>
    {
        if (live == null || live.root == null) return;
        live.toast?.Invoke(why);
        live.dirty = true;
    };

    public AllianceScreen(UiKit ui, RectTransform canvasRoot, Action<string> toast)
    {
        live = this;
        this.ui = ui;
        this.toast = toast;
        this.canvasRoot = canvasRoot;
        var view = UnityEngine.Object.Instantiate(UiScreens.Instance.alliance, canvasRoot, false);
        view.name = "AllianceScreen";
        var r = (RectTransform)view.transform;
        UiKit.Stretch(r);
        root = r.gameObject;
        var R = view.GetComponent<UiRefs>();
        St = view;
        view.back.onClick.AddListener(Close);
        subtitle = view.subtitle;
        coins = view.coins;
        allianceCoins = view.allianceCoins;

        // ================================================================ not in an alliance
        outside = view.outside.gameObject;
        joinView = R.Go("joinView");
        createView = R.Go("createView");
        joinTab = MakeChip(R, "joinTab", () => ShowCreate(false));
        createTab = MakeChip(R, "createTab", () => ShowCreate(true));
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            filterChips.Add(MakeChip(R, "filter" + i, () => { filter = k; dirty = true; }));
        }
        joinList = R.Rect("joinList");
        R.Text("leaveNote").text = $"Leaving an alliance: you can join another after {Alliance.LeaveCooldownHours:0} hour.";

        nameField = R.Get<TMP_InputField>("nameField");
        tagField = R.Get<TMP_InputField>("tagField");
        noticeField = R.Get<TMP_InputField>("noticeField");
        powerField = R.Get<TMP_InputField>("powerField");
        powerField.contentType = TMP_InputField.ContentType.IntegerNumber;
        tagField.onValidateInput = (s, i, c) => char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : '\0';
        nameField.onValueChanged.AddListener(_ => RefreshPreview());
        tagField.onValueChanged.AddListener(_ => RefreshPreview());
        for (int i = 0; i < AllianceArt.EmblemNames.Length; i++)
        {
            int k = i;
            emblemButtons.Add(R.Get<EmblemView>("emblemView" + i));
            emblemRings.Add(R.Image("emblem" + i));
            R.Button("emblem" + i).onClick.AddListener(() => { emblem = k; RefreshForm(); });
        }
        for (int i = 0; i < AllianceArt.ColorNames.Length; i++)
        {
            int k = i;
            colorRings.Add(R.Image("colour" + i));
            R.Button("colour" + i).onClick.AddListener(() => { color = k; RefreshForm(); });
        }
        anyoneChip = MakeChip(R, "anyoneChip", () => { approval = false; RefreshForm(); });
        approvalChip = MakeChip(R, "approvalChip", () => { approval = true; RefreshForm(); });
        preview = R.Get<EmblemView>("preview");
        previewName = R.Text("previewName");
        previewTag = R.Text("previewTag");
        R.Button("createButton").onClick.AddListener(DoCreate);
        R.Text("createButtonLabel").text = $"CREATE  ·  {RewardItem.Short(Alliance.CreateCost)} coins";

        // ================================================================ in an alliance (the hub)
        inside = view.inside.gameObject;
        banner = R.Get<EmblemView>("banner");
        bannerName = R.Text("bannerName");
        bannerLine = R.Text("bannerLine");
        xpBar = R.Get<UiProgressBar>("xpBar");
        online = R.Text("online");
        notice = R.Text("notice");
        foreach (var id in new[] { "boss", "donations", "shop", "quests", "gifts", "expedition", "research", "wars", "temples", "rankings" })
        {
            R.Button("tile_" + id).onClick.AddListener(Feature(id));
            tileSubs[id] = R.Text("tileSub_" + id);
        }
        foreach (var id in new[] { "gifts", "expedition", "quests" }) tileBadges[id] = (R.Go("badge_" + id), R.Text("badgeText_" + id));
        R.Button("tile_help").onClick.AddListener(() => OpenPanel(helpPanel));
        R.Button("tile_members").onClick.AddListener(() => OpenPanel(membersPanel));
        R.Button("hexDefence").onClick.AddListener(Feature("defence"));
        R.Button("hexSettings").onClick.AddListener(() => { settingsLoaded = false; OpenPanel(settingsPanel); });
        helpSub = R.Text("tileSub_help");
        membersSub = R.Text("tileSub_members");
        helpBadge = R.Go("helpBadge");
        helpBadgeText = R.Text("helpBadgeText");
        onlineFaces = R.Rect("onlineFaces");
        chat1 = R.Text("chat1");
        chat2 = R.Text("chat2");
        checkBtn = R.Button("checkIn");
        checkBtn.onClick.AddListener(DoCheckIn);
        checkLabel = R.Text("checkInLabel");
        R.Button("chatButton").onClick.AddListener(() => { if (OpenChatScreen != null) OpenChatScreen(); else OpenPanel(chatPanel); });

        // ================================================================ panels
        helpPanel = MakePanel(r, "HelpPanel");
        var hp = helpPanel.r;
        askBtn = hp.Button("ask");
        askBtn.onClick.AddListener(DoAsk);
        myRequests = hp.Rect("mine");
        helpAllBtn = hp.Button("helpAll");
        helpAllBtn.onClick.AddListener(DoHelpAll);
        allyRequests = hp.Rect("allies");
        helpFooter = hp.Text("footer");

        membersPanel = MakePanel(r, "MembersPanel");
        memberList = membersPanel.r.Rect("list");
        membersPanel.r.Button("leave").onClick.AddListener(DoLeave);
        leaveLabel = membersPanel.r.Text("leaveLabel");

        chatPanel = MakePanel(r, "ChatPanel");
        chatList = chatPanel.r.Rect("list");
        chatScroll = chatPanel.r.Get<ScrollRect>("listScroll");
        chatField = chatPanel.r.Get<TMP_InputField>("field");
        chatField.onSubmit.AddListener(_ => DoSend());
        chatPanel.r.Button("send").onClick.AddListener(DoSend);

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

    /// <summary>The Chat tile opens the full Chat screen (set by the Town); without it, the small chat panel.</summary>
    public Action OpenChatScreen;

    /// <summary>Opens a feature as its tile would ("boss", "wars", "temples", "expedition", ...).</summary>
    public void OpenFeature(string id) => Feature(id)();

    /// <summary>Opens straight onto the chat (the Town's chat ticker); the hub when not in an alliance.</summary>
    public void OpenChat()
    {
        Open();
        if (S.Mine != null) OpenPanel(chatPanel);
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

    // ================================================================ refresh

    void Refresh()
    {
        RefreshAll();
        FlushPools();
    }

    void RefreshAll()
    {
        coins.text = RewardItem.Short(PlayerInventory.Current.coins);
        allianceCoins.text = $"{RewardItem.Short(S.Coins)}";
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
        subtitle.text = $"Alliance Tower {PlayerBuildings.Current.Level(Buildings.AllianceTower)}  ·  each help cuts {Buildings.HelpMinutes(PlayerBuildings.Current.Level(Buildings.AllianceTower))} min";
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

    /// <summary>The first alliance the player can join with one tap (open, not full, strong enough), for the starter
    /// invite (RetentionPlan step 8); null when none is listed.</summary>
    public Button StarterJoin { get; private set; }

    void RefreshJoin()
    {
        for (int i = 0; i < filterChips.Count; i++) StyleChip(filterChips[i], i == filter);
        Clear(joinList);
        StarterJoin = null;
        int power = PlayerPower.Total();
        var list = S.Browse().Where(x => filter == 0 || (filter == 1 && !x.approval && x.members.Count < x.MaxMembers)
                                       || (filter == 2 && x.members.Average(m => m.activity) >= 0.65f))
                             .OrderByDescending(x => x.level).ToList();
        foreach (var al in list) JoinRow(al, power);
        if (list.Count == 0) Note(joinList, "No alliances match this filter.");
    }

    void JoinRow(AllianceInfo al, int power)
    {
        var row = NewRow(joinList, 140f);
        row.Use(row.emblem.gameObject);
        row.emblem.Set(al.emblem, al.color);
        Show(row.title, $"{al.name}  <size=70%><color={SoftHex}>[{al.tag}]</color>  <color={GoldHex}>LV {al.level}</color></size>", Gold).fontSize = 28;
        Show(row.sub, al.motto, Ink).fontSize = 20;
        float act = al.members.Average(m => m.activity);
        string activity = act >= 0.65f ? $"<color={GreenHex}>Very active</color>" : act >= 0.45f ? $"<color={GreenHex}>Active</color>" : "Quiet";
        string rule = (al.approval ? "Approval" : "Open") + (al.minPower > 0 ? $" · power {al.minPower:N0}+" : " · any power");
        Show(row.sub2, $"{al.members.Count}/{al.MaxMembers} members     Power {al.TotalPower:N0}     {rule}     {activity}");

        bool full = al.members.Count >= al.MaxMembers, weak = power < al.minPower, pending = S.PendingApplication == al.id;
        string label = pending ? "Applied" : full ? "Full" : al.approval ? "Apply" : "Join";
        bool live = !pending && !full && S.JoinCooldown <= 0;
        var b = RowButton(row, label, al.approval ? St.orange : St.green, live, () =>
        {
            var err = S.Join(al.id);
            toast?.Invoke(err ?? (al.approval ? $"Applied to {al.name}: they'll answer shortly" : $"Welcome to {al.name}!"));
            dirty = true;
        }, 180f, 76f);
        if (weak && live) row.buttonLabel.text = $"{label}\n<size=60%>needs {al.minPower:N0}</size>";
        if (StarterJoin == null && live && !weak && !al.approval) StarterJoin = b;
    }

    void RefreshForm()
    {
        for (int i = 0; i < emblemButtons.Count; i++)
        {
            emblemButtons[i].Set(i, color);
            emblemRings[i].sprite = i == emblem ? St.ringOn : St.ringOff;
        }
        for (int i = 0; i < colorRings.Count; i++) colorRings[i].color = i == color ? Ink : Faint;
        StyleChip(anyoneChip, !approval);
        StyleChip(approvalChip, approval);
        RefreshPreview();
    }

    void RefreshPreview()
    {
        preview.Set(emblem, color);
        previewName.text = string.IsNullOrWhiteSpace(nameField.text) ? "Your alliance" : nameField.text.Trim();
        string tag = string.IsNullOrWhiteSpace(tagField.text) ? "???" : tagField.text;
        previewTag.text = $"[{tag}]  ·  Level 1  ·  1 / 20 members";
    }

    void RefreshHub(AllianceInfo a)
    {
        banner.Set(a.emblem, a.color);
        bannerName.text = a.name;
        bannerLine.text = $"[{a.tag}]  ·  LEVEL {a.level}";
        xpBar.Value = a.xp / (float)a.XpToNext;
        var on = a.members.Where(Online).ToList();
        online.text = $"{a.members.Count}/{a.MaxMembers} members  ·  {on.Count} online";
        notice.text = a.notice;

        int open = a.requests.Count(r => r.memberId != S.PlayerId && !r.helpers.Contains(S.PlayerId));
        helpBadge.SetActive(open > 0);
        helpBadgeText.text = open.ToString();
        var mine = a.requests.Where(r => r.memberId == S.PlayerId).ToList();
        helpSub.text = $"{open} request{(open == 1 ? "" : "s")} waiting" + (mine.Count > 0 ? $"  ·  yours {mine[0].helps}/{mine[0].maxHelps}" : "");
        membersSub.text = $"{a.members.Count} / {a.MaxMembers}  ·  {on.Count} online";

        var faces = on.OrderByDescending(m => m.isPlayer).ThenByDescending(m => m.power).Take(4).ToList();
        string facesKey = string.Join(",", faces.Select(m => m.hero)) + "+" + (on.Count - faces.Count);
        if (facesKey != shownFaces)   // only when who's online changes (rebuilding every second made them blink)
        {
            shownFaces = facesKey;
            Clear(onlineFaces);
            foreach (var m in faces) Avatar(onlineFaces, m.hero, 88f);
            if (on.Count > faces.Count) Avatar(onlineFaces, null, 88f, $"+{on.Count - faces.Count}");
        }

        // online the alliance chat is the server's (the same feed as the Chat screen's alliance tab)
        var said = ShardChatSync.Active
            ? ShardChatSync.Alliance.Select(c => $"<color={GoldHex}>{c.senderName}:</color> {c.text}").ToList()
            : a.chat.Where(c => !string.IsNullOrEmpty(c.memberId)).Select(c => ChatLine(a, c)).ToList();
        var last = said.Skip(Math.Max(0, said.Count - 2)).ToList();
        chat1.text = last.Count > 0 ? last[0] : "No messages yet. Say hello!";
        chat2.text = last.Count > 1 ? last[1] : "";

        bool done = S.CheckedInToday;
        Look(checkBtn, St.green, !done);
        checkLabel.text = done ? "Checked in" : $"Check-in  +{Alliance.CheckInCoins}";
    }

    string ChatLine(AllianceInfo a, ChatMessage c)
    {
        var m = a.Member(c.memberId);
        return $"<color={GoldHex}>{(m != null ? m.name : "?")}:</color> {c.text}";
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
            RequestRow(myRequests, a, r, $"{r.helps} / {r.maxHelps} helps  ·  {r.helps * Buildings.HelpMinutes(tower)} min saved", null);
        bool canAsk = AnyRunningWithoutRequest(a);
        Look(askBtn, St.orange, canAsk);
        if (mine.Count == 0) Note(myRequests, canAsk ? "Ask your allies to speed up your build or research." : "Nothing is building or researching right now.");

        Clear(allyRequests);
        var allies = a.requests.Where(r => r.memberId != S.PlayerId).OrderBy(r => r.helpers.Contains(S.PlayerId)).ToList();
        foreach (var r in allies)
            RequestRow(allyRequests, a, r, $"{r.helps} / {r.maxHelps} helps", r.helpers.Contains(S.PlayerId) ? null : r.id);
        if (allies.Count == 0) Note(allyRequests, "No one needs help right now.");
        int openCount = allies.Count(r => !r.helpers.Contains(S.PlayerId));
        Look(helpAllBtn, St.green, openCount > 0 && S.HelpsLeftToday > 0);
        helpFooter.text = $"Helps left today: {S.HelpsLeftToday} / {Alliance.HelpsPerDay(a.level)}  ·  each help earns you {Alliance.CoinsPerHelp} alliance coins  ·  allies' helps cut {Buildings.HelpMinutes(tower)} min off yours (Alliance Tower {tower})";
    }

    bool AnyRunningWithoutRequest(AllianceInfo a)
    {
        var pb = PlayerBuildings.Current;
        foreach (var id in Buildings.All)
            if (pb.IsBuilding(id) && !a.requests.Any(r => r.memberId == S.PlayerId && r.kind == "build" && r.target == id)) return true;
        var pr = PlayerResearch.Current;
        return pr.IsBusy && !a.requests.Any(r => r.memberId == S.PlayerId && r.kind == "research" && r.target == pr.busy);
    }

    void RequestRow(RectTransform parent, AllianceInfo a, HelpRequest r, string count, string helpId)
    {
        var m = a.Member(r.memberId);
        bool mine = r.memberId == S.PlayerId;
        var row = NewRow(parent, 96f, mine ? MineTint : RowTint);
        Face(row.avatar, m != null ? m.hero : null, 76f);
        Show(row.title, $"{(m != null ? m.name : "?")}  <color={SoftHex}>· {r.label}</color>");
        ShowBar(row, r.helps / (float)Mathf.Max(1, r.maxHelps), mine ? Gold : Green);
        Show(row.sub2, count);
        if (mine) return;
        RowButton(row, helpId != null ? "Help" : "Helped", St.green, helpId != null && S.HelpsLeftToday > 0, () =>
        {
            var err = S.Help(helpId);
            if (err != null) toast?.Invoke(err);
            dirty = true;
        });
    }

    void RefreshMembers(AllianceInfo a)
    {
        Clear(memberList);
        var list = a.members.OrderByDescending(m => m.rank).ThenByDescending(m => m.power).ToList();
        for (int i = 0; i < list.Count; i++)
        {
            var m = list[i];
            var row = NewRow(memberList, 92f, m.isPlayer ? MineTint : RowTint);
            if (!m.isPlayer)
            {
                var id = m.id;
                row.rowButton.enabled = true;
                row.rowButton.onClick.AddListener(() => OpenMember(id));
            }
            Show(row.number, (i + 1).ToString(), Muted);
            Face(row.avatar, m.hero, 72f);
            Show(row.title, m.isPlayer ? $"{m.name} <color={SoftHex}>(you)</color>" : m.name);
            Show(row.sub, Seen(m), Online(m) ? Green : Muted);
            row.Use(row.pill.gameObject);
            row.pill.color = m.rank == AllianceRank.Leader ? Hex(0xF5C04A) : m.rank == AllianceRank.Officer ? Hex(0xF8E2A6) : Hex(0xEFE3CF);
            row.pillText.text = m.rank.ToString();
            Show(row.value, $"Power {m.power:N0}");
            Show(row.value2, $"{m.weeklyPoints:N0} pts", Green);
        }
        leaveLabel.text = Time.unscaledTime < leaveArmedUntil ? "Tap again to leave" : "Leave alliance";
    }

    void RefreshChat(AllianceInfo a)
    {
        bool atBottom = chatScroll.verticalNormalizedPosition < 0.02f;
        Clear(chatList);
        foreach (var c in a.chat)
        {
            var msg = UnityEngine.Object.Instantiate(UiScreens.Instance.chatMessage, chatList, false);
            if (string.IsNullOrEmpty(c.memberId))
            {
                msg.avatar.gameObject.SetActive(false);
                msg.bubble.gameObject.SetActive(false);
                msg.system.gameObject.SetActive(true);
                msg.system.text = c.text;
                continue;
            }
            var m = a.Member(c.memberId);
            bool me = c.memberId == S.PlayerId;
            msg.avatar.Show(Hero(m != null ? m.hero : null));
            msg.who.text = m != null ? m.name : "?";
            msg.text.text = c.text;
            if (me)
            {
                msg.layout.childAlignment = TextAnchor.UpperRight;
                msg.avatar.transform.SetAsLastSibling();
                msg.bubble.color = MineTint;
                msg.who.color = Ink;
            }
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
            leaveLabel.text = "Tap again to leave";
            toast?.Invoke("Quests, boss, expedition and war you already took part in only go on in this alliance");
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

    static UiTheme Theme => UiTheme.Instance;

    /// <summary>One of the Alliance panel prefabs (by file name), wired to close on the dim and the X.</summary>
    Panel MakePanel(RectTransform parent, string prefabName)
    {
        var prefab = UiScreens.Instance.alliancePanels.First(p => p != null && p.name == prefabName);
        var pv = UnityEngine.Object.Instantiate(prefab, parent, false);
        pv.name = prefabName;
        UiKit.Stretch((RectTransform)pv.transform);
        var overlay = pv.gameObject;
        pv.dim.onClick.AddListener(() => overlay.SetActive(false));
        pv.close.onClick.AddListener(() => overlay.SetActive(false));
        var p = new Panel { overlay = overlay, win = pv.window, r = pv.GetComponent<UiRefs>() };
        panels.Add(p);
        overlay.SetActive(false);
        return p;
    }

    static Chip MakeChip(UiRefs r, string name, UnityAction onClick)
    {
        var b = r.Button(name);
        b.onClick.AddListener(onClick);
        return new Chip { bg = (Image)b.targetGraphic, label = r.Text(name + "Label"), tab = name.StartsWith("tab") };
    }

    static void StyleChip(Chip c, bool on)
    {
        if (c.tab)
        {
            c.bg.sprite = on ? St.tabOn : St.tabOff;
            c.label.color = on ? St.tabOnText : St.tabOffText;
        }
        else
        {
            c.bg.sprite = on ? St.chipOn : St.chipOff;
            c.label.color = on ? St.chipOnText : St.chipOffText;
        }
    }

    /// <summary>A kit button in its colour, or grey when it can't be pressed.</summary>
    static void Look(Button b, Sprite on, bool interactable)
    {
        b.interactable = interactable;
        if (b.targetGraphic is Image img) img.sprite = interactable ? on : St.grey;
    }

    AllianceRowView NewRow(RectTransform list, float height, Color? tint = null)
    {
        var row = Reuse(list, UiScreens.Instance.allianceRow).Reset(height);
        row.background.color = tint ?? RowTint;
        return row;
    }

    static TMP_Text Show(TMP_Text t, string text, Color? color = null) => AllianceRowView.Show(t, text, color);

    static void ShowBar(AllianceRowView row, float t, Color fill)
    {
        row.Use(row.bar.gameObject);
        row.bar.Value = t;
        // parchment bars are coloured sprites: gold for "yours / funded", green for progress
        if (row.bar.transform.Find("Fill") is Transform f && f.TryGetComponent<Image>(out var img))
        {
            img.sprite = fill == Gold ? St.barGold : St.barGreen;
            img.color = Color.white;
        }
    }

    /// <summary>The row's main button: text, colour (grey when off), action and size.</summary>
    Button RowButton(AllianceRowView row, string text, Sprite look, bool on, UnityAction onClick, float w = 170f, float h = 62f)
        => SetButton(row.button, row.buttonLabel, text, look, on, onClick, w, h);

    static Button SetButton(Button b, TMP_Text label, string text, Sprite look, bool on, UnityAction onClick, float w, float h)
    {
        var row = b.GetComponentInParent<AllianceRowView>(true);
        if (row != null) row.Use(b.gameObject);
        else b.gameObject.SetActive(true);
        label.text = text;
        AllianceRowView.Size(b, w, h);
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(onClick);
        Look(b, look, on);
        return b;
    }

    static HeroDefinition Hero(string id) => string.IsNullOrEmpty(id) ? null : GameCatalog.Instance.Hero(id);

    static void Face(AvatarIconView a, string hero, float size)
    {
        var row = a.GetComponentInParent<AllianceRowView>(true);
        if (row != null) row.Use(a.gameObject);
        else a.gameObject.SetActive(true);
        AllianceRowView.Size(a, size, size);
        a.Show(Hero(hero));
    }

    /// <summary>A loose avatar (online strip, expedition team, defence): a hero face, or a letter when hero is null.</summary>
    static AvatarIconView Avatar(RectTransform parent, string hero, float size, string fallback = "?")
    {
        var a = UnityEngine.Object.Instantiate(UiScreens.Instance.avatarIcon, parent, false);
        ((RectTransform)a.transform).sizeDelta = new Vector2(size, size);
        a.Show(Hero(hero), true, fallback);
        return a;
    }

    /// <summary>A one-line message inside a list.</summary>
    TMP_Text Note(RectTransform list, string text, float size = 20f, Color? color = null)
    {
        var t = Txt(list, text, size, color ?? Muted, TextAlignmentOptions.Left);
        t.textWrappingMode = TextWrappingModes.Normal;
        UiKit.Height(t.rectTransform, size * 2f);
        return t;
    }

    /// <summary>Runtime text in the parchment body font.</summary>
    TMP_Text Txt(RectTransform parent, string text, float size, Color color, TextAlignmentOptions align, bool title = false)
    {
        var t = ui.Text(parent, text, size, color, align, true);
        var f = title ? St.titleFont : St.bodyFont;
        if (f != null) { t.font = f; t.fontSharedMaterial = f.material; }
        return t;
    }

    // ---------------------------------------------------------------- reusing rows
    // The panels refresh every second. Rebuilding their rows from scratch made buttons under the cursor flicker
    // (a new button starts un-hovered) and bars refill from empty. So Clear keeps a list's rows and shop cards
    // aside, NewRow / Reuse hand them back in order, and FlushPools (end of Refresh) removes the ones not used.
    // Reset also leaves a part active when this pass shows it again: turning a bar or button off and on
    // restarts the fill-from-empty and the button's hover / colour fade.

    readonly Dictionary<Transform, List<Component>> pool = new Dictionary<Transform, List<Component>>();

    void Clear(RectTransform rt)
    {
        if (!pool.TryGetValue(rt, out var keep)) pool[rt] = keep = new List<Component>();
        foreach (Transform c in rt)
        {
            if (!c.gameObject.activeSelf) continue;   // already on its way out
            if (c.TryGetComponent<AllianceRowView>(out var row)) { if (!keep.Contains(row)) keep.Add(row); }
            else if (c.TryGetComponent<ShopCardView>(out var card)) { if (!keep.Contains(card)) keep.Add(card); }
            else { c.gameObject.SetActive(false); UnityEngine.Object.Destroy(c.gameObject); }
        }
    }

    /// <summary>A kept item of this kind from the list (moved to the end), or a new one.</summary>
    T Reuse<T>(RectTransform list, T prefab) where T : Component
    {
        if (pool.TryGetValue(list, out var keep))
            for (int i = 0; i < keep.Count; i++)
                if (keep[i] is T t && t != null)
                {
                    keep.RemoveAt(i);
                    t.transform.SetAsLastSibling();
                    return t;
                }
        return UnityEngine.Object.Instantiate(prefab, list, false);
    }

    void FlushPools()
    {
        foreach (var keep in pool.Values)
            foreach (var c in keep)
                if (c != null) { c.gameObject.SetActive(false); UnityEngine.Object.Destroy(c.gameObject); }
        pool.Clear();
    }
}
