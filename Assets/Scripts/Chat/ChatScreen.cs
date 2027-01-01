using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum ChatTab { World, Alliance, Private }

/// <summary>
/// The Chat screen (ChatView prefab). World: everyone (bots for now). Alliance: your alliance's chat, with rally cards
/// for its events (Go opens that feature) and the notice. Private: one-to-one conversations; tap a face in World or
/// Alliance to start one. Rows are reused between refreshes, so nothing flickers while bots talk.
/// </summary>
public class ChatScreen
{
    readonly ChatView v;
    readonly Action<string> goAlliance;
    readonly List<ChatLineView> lines = new List<ChatLineView>();
    readonly List<ChatPersonView> people = new List<ChatPersonView>();
    ChatTab tab = ChatTab.World;
    string convo;               // Private: who we're talking to (null = none picked)
    bool showNotice;
    string shownKey = "", shownSideKey = "";

    public bool IsOpen => v.gameObject.activeSelf;

    static IAllianceService A => Alliance.Service;
    readonly RectTransform canvasRoot;

    /// <param name="goAlliance">A rally card's Go: opens the Alliance screen on that feature ("boss", "wars", ...).</param>
    public ChatScreen(RectTransform canvasRoot, Action<string> goAlliance)
    {
        this.goAlliance = goAlliance;
        this.canvasRoot = canvasRoot;
        PlayerCardPopup.OpenChat = OpenPrivate;   // the Player card's Message button
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.chat, canvasRoot, false);
        v.name = "ChatScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        for (int i = 0; i < v.tabs.Length; i++)
        {
            var k = (ChatTab)i;
            v.tabs[i].onClick.AddListener(() => PickTab(k));
        }
        v.send.onClick.AddListener(Send);
        v.field.onSubmit.AddListener(_ => Send());
        v.channelBack.onClick.AddListener(() => { convo = null; Refresh(); });
        v.chatToggle.onClick.AddListener(() => { showNotice = false; Refresh(); });
        v.noticeToggle.onClick.AddListener(() => { showNotice = true; Refresh(); });
        GameChat.Changed += OnChanged;
        ShardChatSync.Changed += OnChanged;
        A.Changed += OnChanged;
        v.gameObject.SetActive(false);
    }

    public void Dispose()
    {
        GameChat.Changed -= OnChanged;
        ShardChatSync.Changed -= OnChanged;
        A.Changed -= OnChanged;
    }

    /// <summary>Opens on a tab: the alliance one when you're in an alliance, else World (unless a tab is given).</summary>
    public void Open(ChatTab? on = null)
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        tab = on ?? (A.Mine != null ? ChatTab.Alliance : ChatTab.World);
        showNotice = false;
        shownKey = shownSideKey = "";
        Refresh();
        ScrollToEnd();
    }

    /// <summary>Opens a private conversation with someone (a World player or an alliance member).</summary>
    public void OpenPrivate(ChatPerson who)
    {
        if (!IsOpen) { v.gameObject.SetActive(true); v.transform.SetAsLastSibling(); }
        tab = ChatTab.Private;
        convo = GameChat.Open(who).with.id;   // online: the player's server conversation id
        shownKey = shownSideKey = "";
        Refresh();
        ScrollToEnd();
        v.field.ActivateInputField();
    }

    public void Close() => v.gameObject.SetActive(false);

    void OnChanged()
    {
        if (!IsOpen) { RefreshBadges(); return; }
        Refresh();
    }

    void PickTab(ChatTab t)
    {
        if (t == tab) return;
        tab = t;
        showNotice = false;
        if (t == ChatTab.Private && convo == null) convo = GameChat.Conversations.FirstOrDefault()?.with.id;   // the latest conversation
        shownKey = shownSideKey = "";
        Refresh();
        ScrollToEnd();
    }

    // ================================================================ refresh

    bool refreshing;

    void Refresh()
    {
        if (refreshing) return;   // marking a conversation read raises Changed while we draw
        refreshing = true;
        try { Draw(); }
        finally { refreshing = false; }
    }

    void Draw()
    {
        for (int i = 0; i < v.tabs.Length; i++)
        {
            bool on = (int)tab == i;
            v.tabImages[i].sprite = on ? v.tabOn : v.tabOff;
            v.tabLabels[i].color = on ? v.tabOnText : v.tabOffText;
        }

        var mine = A.Mine;
        bool alliance = tab == ChatTab.Alliance;
        bool canAlliance = mine != null;
        v.noticeSwitch.SetActive(alliance && canAlliance);
        v.chatToggleImage.color = !showNotice ? Color.white : new Color(1f, 1f, 1f, 0f);
        v.noticeToggleImage.color = showNotice ? Color.white : new Color(1f, 1f, 1f, 0f);
        bool notice = alliance && canAlliance && showNotice;
        v.noticePage.SetActive(notice);
        if (notice) v.noticeText.text = string.IsNullOrWhiteSpace(mine.notice) ? "No notice yet." : mine.notice;

        // the private conversation bar
        var c = tab == ChatTab.Private && convo != null ? GameChat.Conversation(convo) : null;
        if (tab == ChatTab.Private && c == null) convo = null;
        v.channelBack.transform.parent.gameObject.SetActive(c != null);
        if (c != null)
        {
            v.channelTitle.text = Name(c.with);
            GameChat.MarkRead(c.with.id);
        }
        RefreshBadges();   // after MarkRead, so the open conversation doesn't count as unread
        var listRt = (RectTransform)v.scroll.transform;
        listRt.offsetMax = new Vector2(listRt.offsetMax.x, c != null ? -92f : -16f);

        bool typing = !notice && (tab == ChatTab.World || (alliance && canAlliance) || c != null);
        v.inputBar.SetActive(typing);
        v.placeholder.text = tab switch
        {
            ChatTab.World => "[World] Tap to type",
            ChatTab.Alliance => "[Alliance] Tap to type",
            _ => c != null ? $"[To {c.with.name}] Tap to type" : "",
        };

        // the messages
        v.scroll.gameObject.SetActive(!notice);
        if (!notice) FillLines(mine, c);

        RefreshSide(mine);
    }

    void RefreshBadges()
    {
        int unread = GameChat.UnreadPrivate;
        for (int i = 0; i < v.tabBadges.Length; i++)
        {
            bool show = i == (int)ChatTab.Private && unread > 0;
            v.tabBadges[i].SetActive(show);
            if (show) v.tabBadgeTexts[i].text = unread > 9 ? "9+" : unread.ToString();
        }
    }

    // ---------------------------------------------------------------- messages

    /// <summary>One entry in the message list before it is drawn.</summary>
    struct Entry
    {
        public long time;
        public string from;     // "" = system line
        public string text, action, senderName;
    }

    void FillLines(AllianceInfo mine, ChatConversation c)
    {
        var entries = new List<Entry>();
        string emptyText = null;
        switch (tab)
        {
            case ChatTab.World:
                if (ShardChatSync.Active)
                {
                    entries.AddRange(ShardChatSync.Global.Select(l => new Entry
                    {
                        time = l.time,
                        from = l.playerId == Account.PlayerId ? GameChat.Me : l.playerId,
                        text = l.text,
                        senderName = l.senderName,
                    }));
                }
                else
                    entries.AddRange(GameChat.World.Select(l => new Entry { time = l.time, from = l.from, text = l.text }));
                emptyText = "No messages yet. Say hello to the world!";
                break;
            case ChatTab.Alliance:
                if (mine == null) emptyText = "Join an alliance to chat with your allies.\nFind one in the Alliance Tower.";
                else
                {
                    entries.AddRange(mine.chat.Select(m => new Entry { time = m.time, from = m.memberId ?? "", text = m.text, action = m.action }));
                    if (ShardChatSync.Active)
                    {
                        foreach (var l in ShardChatSync.Alliance)
                        {
                            if (l.playerId == Account.PlayerId) continue;
                            entries.Add(new Entry { time = l.time, from = l.playerId, text = l.text, senderName = l.senderName });
                        }
                        entries.Sort((a, b) => a.time.CompareTo(b.time));
                    }
                    emptyText = "No messages yet. Say hello!";
                }
                break;
            case ChatTab.Private:
                if (c == null) emptyText = GameChat.Conversations.Count > 0
                    ? "Pick a conversation on the right."
                    : "No conversations yet.\nTap someone's face in World or Alliance chat to message them.";
                else
                {
                    entries.AddRange(c.lines.Select(l => new Entry { time = l.time, from = l.from, text = l.text }));
                    emptyText = $"Say hello to {c.with.name}!";
                }
                break;
        }

        // nothing new: leave the rows alone (no flicker, keeps the scroll position)
        var lastTime = entries.Count > 0 ? entries[^1].time : 0;
        string key = $"{tab}|{convo}|{entries.Count}|{lastTime}|{mine?.id}";
        v.empty.SetActive(entries.Count == 0);
        v.emptyText.text = emptyText ?? "";
        if (key == shownKey) return;
        shownKey = key;
        bool atEnd = v.scroll.verticalNormalizedPosition < 0.02f || v.scroll.content.rect.height <= ((RectTransform)v.scroll.transform).rect.height;

        int used = 0;
        long prev = 0;
        var ranks = mine != null ? Ranks(mine) : null;
        foreach (var e in entries)
        {
            if (prev == 0 || e.time - prev >= TimeSpan.FromMinutes(15).Ticks)
            {
                var s = Line(used++);
                s.ShowOnly(s.stamp);
                s.stampText.text = Stamp(e.time);
                var pill = s.stampText.transform.parent.GetComponent<LayoutElement>();
                if (pill != null) pill.preferredWidth = s.stampText.GetPreferredValues(s.stampText.text).x + 44f;
            }
            prev = e.time;
            var row = Line(used++);
            if (string.IsNullOrEmpty(e.from)) FillSystem(row, e);
            else FillMessage(row, e, mine, ranks, c);
        }
        for (int i = used; i < lines.Count; i++) lines[i].gameObject.SetActive(false);
        if (atEnd) ScrollToEnd();
    }

    ChatLineView Line(int i)
    {
        while (lines.Count <= i) lines.Add(UnityEngine.Object.Instantiate(v.linePrefab, v.list, false));
        var l = lines[i];
        l.gameObject.SetActive(true);
        return l;
    }

    void FillSystem(ChatLineView row, Entry e)
    {
        int k = string.IsNullOrEmpty(e.action) || v.rallyActions == null ? -1 : Array.IndexOf(v.rallyActions, e.action);
        if (k < 0)
        {
            row.ShowOnly(row.system);
            row.systemText.text = e.text;
            return;
        }
        row.ShowOnly(row.rally);
        row.rallyIcon.sprite = k < v.rallyIcons.Length ? v.rallyIcons[k] : null;
        row.rallyTitle.text = e.action switch
        {
            "boss" => "Alliance Boss",
            "wars" => "Alliance War",
            "temples" => "Temples",
            "expedition" => "Expedition",
            _ => "Alliance",
        };
        row.rallyText.text = e.text;
        string action = e.action;
        row.rallyGo.onClick.RemoveAllListeners();
        row.rallyGo.onClick.AddListener(() => goAlliance?.Invoke(action));
    }

    void FillMessage(ChatLineView row, Entry e, AllianceInfo mine, Dictionary<string, int> ranks, ChatConversation c)
    {
        row.ShowOnly(row.message);
        bool me = e.from == GameChat.Me || (tab == ChatTab.Alliance && e.from == A.PlayerId);
        ChatPerson who = null;
        int rank = 0;
        if (me) who = MePerson();
        else if (tab == ChatTab.World) who = GameChat.WorldPerson(e.from) ?? ServerPerson(e);
        else if (tab == ChatTab.Private) who = c?.with;
        else if (mine != null)
        {
            var m = mine.Member(e.from);
            if (m != null) who = FromMember(m, mine);
        }
        if (tab == ChatTab.Alliance && ranks != null && ranks.TryGetValue(e.from, out var r)) rank = r;

        row.avatar.Show(Hero(who?.hero), true, who != null && who.name.Length > 0 ? who.name.Substring(0, 1) : "?");
        row.rankTag.SetActive(rank > 0);
        if (rank > 0)
        {
            row.rankTagText.text = "R" + rank;
            if (v.rankColors != null && rank - 1 < v.rankColors.Length) row.rankTagImage.color = v.rankColors[rank - 1];
        }
        string label = who == null
            ? (string.IsNullOrEmpty(e.senderName) ? "?" : e.senderName)
            : me ? who.name
            : tab == ChatTab.World && !string.IsNullOrEmpty(who.tag) ? $"<color=#{ColorUtility.ToHtmlStringRGB(v.tagColor)}>[{who.tag}]</color> {who.name}" : who.name;
        row.who.text = label;
        row.who.color = me ? v.myNameColor : v.nameColor;
        row.who.gameObject.SetActive(tab != ChatTab.Private);
        row.text.text = e.text;
        row.bubble.color = me ? v.myBubble : v.theirBubble;

        // mirrored for your own messages
        var face = row.avatarButton.transform;
        if (me) face.SetAsLastSibling(); else face.SetAsFirstSibling();
        row.messageLayout.childAlignment = me ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
        row.column.childAlignment = me ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
        row.who.alignment = me ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        row.FitBubble();

        row.avatarButton.onClick.RemoveAllListeners();
        row.avatarButton.interactable = !me && who != null;
        if (!me && who != null)
        {
            // their Player card (Message on it opens the private chat)
            var target = who;
            int power = tab == ChatTab.Alliance && mine != null ? mine.Member(e.from)?.power ?? 0 : 0;
            row.avatarButton.onClick.AddListener(() => PlayerCardPopup.OpenPerson(canvasRoot, target.id, target.name, target.hero, target.tag, power));
        }
    }

    // ---------------------------------------------------------------- side column

    void RefreshSide(AllianceInfo mine)
    {
        var rows = new List<(ChatPerson who, string sub, string rank, bool on, int unread, bool picked)>();
        string title = "", empty = "";
        bool hasSwitch = tab == ChatTab.Alliance && mine != null;
        switch (tab)
        {
            case ChatTab.World:
            {
                var online = GameChat.WorldPeople.Where(GameChat.Online).OrderByDescending(p => p.lastSeen).ToList();
                title = $"Online · {online.Count}";
                foreach (var p in online.Take(30))
                    rows.Add((p, string.IsNullOrEmpty(p.tag) ? "No alliance" : $"Alliance [{p.tag}]", "", true, 0, false));
                empty = "Nobody online right now.";
                break;
            }
            case ChatTab.Alliance:
            {
                if (mine == null) { title = ""; empty = "You're not in an alliance yet."; break; }
                var ranks = Ranks(mine);
                var list = mine.members.OrderByDescending(m => m.isPlayer || Online(m)).ThenByDescending(m => ranks.TryGetValue(m.id, out var rr) ? rr : 0).ThenByDescending(m => m.power).ToList();
                title = $"Online · {mine.members.Count(m => m.isPlayer || Online(m))} of {mine.members.Count}";
                foreach (var m in list)
                {
                    var p = FromMember(m, mine);
                    string sub = m.isPlayer ? "You" : m.rank == AllianceRank.Leader ? "Leader" : m.rank == AllianceRank.Officer ? "Officer" : "Member";
                    rows.Add((p, sub, "R" + (ranks.TryGetValue(m.id, out var rk) ? rk : 1), m.isPlayer || Online(m), 0, false));
                }
                break;
            }
            case ChatTab.Private:
            {
                var list = GameChat.Conversations;
                title = "Conversations";
                foreach (var c in list)
                {
                    var last = c.lines.Count > 0 ? c.lines[^1] : null;
                    string sub = last == null ? "No messages yet" : (last.from == GameChat.Me ? "You: " : "") + last.text;
                    rows.Add((c.with, sub, "", GameChat.Online(c.with), c.unread, c.with.id == convo));
                }
                empty = "";   // the message area already explains how to start one
                break;
            }
        }

        v.sideTitle.text = title;
        var titleRt = v.sideTitle.rectTransform;
        titleRt.anchoredPosition = new Vector2(titleRt.anchoredPosition.x, hasSwitch ? -100f : -24f);
        var srt = (RectTransform)v.sideScroll.transform;
        srt.offsetMax = new Vector2(srt.offsetMax.x, hasSwitch ? -148f : -72f);
        v.sideEmpty.text = rows.Count == 0 ? empty : "";

        string key = tab + "|" + convo + "|" + string.Join(";", rows.Select(x => $"{x.who.id},{x.sub},{x.on},{x.unread},{x.picked},{x.rank}"));
        if (key == shownSideKey) return;
        shownSideKey = key;

        for (int i = 0; i < rows.Count; i++)
        {
            while (people.Count <= i) people.Add(UnityEngine.Object.Instantiate(v.personPrefab, v.sideList, false));
            var pv = people[i];
            pv.gameObject.SetActive(true);
            var x = rows[i];
            pv.avatar.Show(Hero(x.who.hero), true, x.who.name.Length > 0 ? x.who.name.Substring(0, 1) : "?");
            pv.title.text = Name(x.who);
            pv.sub.text = x.sub;
            pv.rank.text = x.rank;
            pv.onlineDot.color = x.on ? v.online : v.offline;
            pv.unread.SetActive(x.unread > 0);
            if (x.unread > 0) pv.unreadText.text = x.unread > 9 ? "9+" : x.unread.ToString();
            pv.background.color = x.picked ? new Color(1f, 0.93f, 0.72f) : new Color(0.984f, 0.965f, 0.925f);
            pv.button.onClick.RemoveAllListeners();
            bool isMe = x.who.id == GameChat.Me || (mine != null && x.who.id == A.PlayerId);
            pv.button.interactable = !isMe;
            if (!isMe)
            {
                var who = x.who;
                pv.button.onClick.AddListener(() => OpenPrivate(who));
            }
        }
        for (int i = rows.Count; i < people.Count; i++) people[i].gameObject.SetActive(false);
    }

    // ================================================================ actions

    void Send()
    {
        var text = v.field.text;
        if (string.IsNullOrWhiteSpace(text)) return;
        switch (tab)
        {
            case ChatTab.World: GameChat.SendWorld(text); break;
            case ChatTab.Alliance: if (A.Mine != null) A.SendChat(text); break;
            case ChatTab.Private: if (convo != null) GameChat.SendPrivate(convo, text); break;
        }
        v.field.text = "";
        v.field.ActivateInputField();
        shownKey = "";
        Refresh();
        ScrollToEnd();
    }

    void ScrollToEnd()
    {
        Canvas.ForceUpdateCanvases();
        v.scroll.verticalNormalizedPosition = 0f;
    }

    // ================================================================ helpers

    /// <summary>A real player's World chat line (server chat): face and tag from their castle on the map, if it is there.</summary>
    static ChatPerson ServerPerson(Entry e)
    {
        if (string.IsNullOrEmpty(e.senderName)) return null;
        var c = World.Service?.State?.castles.FirstOrDefault(x => !x.isPlayer && x.id == "u:" + e.from);   // the server's PlayerCastlePrefix
        return new ChatPerson { id = "u:" + e.from, name = e.senderName, hero = c?.avatar ?? "", tag = c?.tag ?? "" };
    }

    static HeroDefinition Hero(string id) => string.IsNullOrEmpty(id) || GameCatalog.Instance == null ? null : GameCatalog.Instance.Hero(id);

    static string Name(ChatPerson p) => string.IsNullOrEmpty(p.tag) ? p.name : $"[{p.tag}] {p.name}";

    static bool Online(AllianceMember m) => (DateTime.UtcNow - new DateTime(m.lastSeen)).TotalMinutes < 15;

    static ChatPerson MePerson() => new ChatPerson { id = GameChat.Me, name = PlayerProfile.Name, hero = PlayerAvatar.Current()?.name ?? "", tag = A.Mine?.tag ?? "" };

    static ChatPerson FromMember(AllianceMember m, AllianceInfo a) =>
        new ChatPerson { id = "m:" + a.id + ":" + m.id, name = m.name, hero = m.hero, tag = a.tag, activity = m.activity, lastSeen = m.isPlayer ? DateTime.UtcNow.Ticks : m.lastSeen };

    /// <summary>Rank tags: R5 leader, R4 officers, members R3 / R2 / R1 by power (top third, middle, rest).</summary>
    static Dictionary<string, int> Ranks(AllianceInfo a)
    {
        var d = new Dictionary<string, int>();
        var plain = a.members.Where(m => m.rank == AllianceRank.Member).OrderByDescending(m => m.power).ToList();
        for (int i = 0; i < plain.Count; i++) d[plain[i].id] = i < plain.Count / 3 ? 3 : i < plain.Count * 2 / 3 ? 2 : 1;
        foreach (var m in a.members)
            if (m.rank == AllianceRank.Leader) d[m.id] = 5;
            else if (m.rank == AllianceRank.Officer) d[m.id] = 4;
        return d;
    }

    /// <summary>"11:28" today, "Yesterday 11:28", else "12 Dec 11:28" (local time).</summary>
    static string Stamp(long ticks)
    {
        var t = new DateTime(ticks, DateTimeKind.Utc).ToLocalTime();
        var today = DateTime.Now.Date;
        if (t.Date == today) return t.ToString("HH:mm");
        if (t.Date == today.AddDays(-1)) return "Yesterday " + t.ToString("HH:mm");
        return t.ToString("d MMM HH:mm");
    }
}
