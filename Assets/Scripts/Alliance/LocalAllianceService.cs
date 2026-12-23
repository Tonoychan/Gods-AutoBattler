using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// The offline alliance prototype: alliances full of bot members, saved on the device. Bots help your requests,
/// post their own, chat and come online, simulated minute by minute (also for the time the game was closed, up to
/// 12 hours). Replace with a Unity Gaming Services implementation of <see cref="IAllianceService"/> later.
/// </summary>
public partial class LocalAllianceService : IAllianceService
{
    const string Key = "player.alliance";
    const string PlayerMemberId = "player";
    const int MaxCatchUpMinutes = 12 * 60;
    const float ApplicationSeconds = 45f;

    [Serializable]
    partial class State
    {
        public bool inAlliance;
        public AllianceInfo mine = new AllianceInfo();
        public List<AllianceInfo> browse = new List<AllianceInfo>();
        public int coins;
        public long leftAt;
        public string checkInDay = "", helpDay = "", week = "";
        public int helpsToday;
        public string pending = "";
        public long pendingAt;
        public long lastSim;
        public int nextId = 1;
        public int growTo;              // an alliance the player created grows to this many members
        public bool serverOwned;        // step 6: membership comes from the world-server; no bot members or bot alliances
    }

    State s;
    float nextUpkeep;

    public event Action Changed;

    static DateTime Now => DateTime.UtcNow;
    static string Today => GameClock.UtcNow.ToString("yyyy-MM-dd");
    static string Week => $"{GameClock.UtcNow.Year}-{System.Globalization.CultureInfo.InvariantCulture.Calendar.GetWeekOfYear(GameClock.UtcNow, System.Globalization.CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday)}";

    public LocalAllianceService()
    {
        var json = PlayerPrefs.GetString(Key, "");
        if (!string.IsNullOrEmpty(json))
        {
            try { s = JsonUtility.FromJson<State>(json); } catch { s = null; }
        }
        if (s == null) s = new State();
        if (s.browse.Count == 0) s.browse = MakeBrowseList();
        if (s.lastSim == 0) s.lastSim = Now.Ticks;
        if (string.IsNullOrEmpty(s.week)) s.week = Week;
    }

    void Save(bool notify = true)
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(s));
        PlayerPrefs.Save();
        if (notify) Changed?.Invoke();
    }

    /// <summary>Debug: lets the bots catch up on the given minutes at the next Tick.</summary>
    public void FastForward(int minutes) => s.lastSim -= minutes * TimeSpan.TicksPerMinute;

    /// <summary>Debug: forget everything about alliances.</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
    }

    // ================================================================ reading

    public AllianceInfo Mine => s.inAlliance ? s.mine : null;
    public string PlayerId => PlayerMemberId;
    public IReadOnlyList<AllianceInfo> Browse() => s.browse;
    public double JoinCooldown => Math.Max(0, (new DateTime(s.leftAt).AddHours(Alliance.LeaveCooldownHours) - Now).TotalSeconds);
    public string PendingApplication => string.IsNullOrEmpty(s.pending) ? null : s.pending;
    public int Coins => s.coins;
    public bool CheckedInToday => s.checkInDay == Today;
    public int HelpsLeftToday => Math.Max(0, Alliance.HelpsPerDay(s.inAlliance ? s.mine.level : 1) - (s.helpDay == Today ? s.helpsToday : 0));

    protected static int TowerLevel => PlayerBuildings.Current.Level(Buildings.AllianceTower);

    // ================================================================ joining

    string CanJoin()
    {
        if (!TownFeatures.IsUnlocked(TownFeatures.Alliances)) return $"Alliances open at Town Hall {TownFeatures.RequiredTownHall(TownFeatures.Alliances)}";
        if (s.inAlliance) return "You are already in an alliance";
        if (JoinCooldown > 0) return $"You left an alliance recently: join again in {Buildings.Duration(JoinCooldown)}";
        return null;
    }

    public virtual string Join(string allianceId)
    {
        var err = CanJoin();
        if (err != null) return err;
        var a = s.browse.Find(x => x.id == allianceId);
        if (a == null) return "That alliance no longer exists";
        if (a.members.Count >= a.MaxMembers) return "That alliance is full";
        int power = PlayerPower.Total();
        if (power < a.minPower) return $"Needs {a.minPower:N0} power (you have {power:N0})";
        if (a.approval)
        {
            if (s.pending == a.id) return "Already applied";
            s.pending = a.id;
            s.pendingAt = Now.Ticks;
            Save();
            return null;
        }
        Enter(a);
        return null;
    }

    void Enter(AllianceInfo a)
    {
        s.browse.Remove(a);
        s.mine = a;
        s.inAlliance = true;
        s.pending = "";
        a.members.RemoveAll(m => m.isPlayer);
        a.members.Add(MakePlayer(AllianceRank.Member));
        Post("", $"{PlayerProfile.Name} joined the alliance");
        Mail("R5", $"Welcome to [{a.tag}] {a.name}",
             $"Glad to have you, {PlayerProfile.Name}! Check in every day, help your allies build, and join the wars and boss fights.");
        Post(a.members.Where(m => !m.isPlayer).OrderByDescending(m => m.activity).First().id, Pick(Welcomes));
        Save();
    }

    public virtual string Create(string name, string tag, int emblem, int color, string notice, bool approval, int minPower)
    {
        var err = CanJoin();
        if (err != null) return err;
        name = (name ?? "").Trim();
        tag = (tag ?? "").Trim().ToUpperInvariant();
        if (name.Length < 3 || name.Length > 20) return "The name needs 3 to 20 letters";
        if (tag.Length != 3 || !tag.All(char.IsLetterOrDigit)) return "The tag needs exactly 3 letters or digits";
        if (s.browse.Any(a => a.name.Equals(name, StringComparison.OrdinalIgnoreCase))) return "That name is taken";
        if (!PlayerInventory.Current.SpendCoins(Alliance.CreateCost)) return $"Not enough coins: needs {Alliance.CreateCost:N0}";
        var mine = new AllianceInfo
        {
            id = "a" + s.nextId++, name = name, tag = tag, emblem = emblem, color = color,
            notice = string.IsNullOrWhiteSpace(notice) ? "Welcome! Help each other and have fun." : notice.Trim(),
            motto = "A new alliance", approval = approval, minPower = Mathf.Max(0, minPower), level = 1,
        };
        mine.members.Add(MakePlayer(AllianceRank.Leader));
        s.mine = mine;
        s.inAlliance = true;
        s.pending = "";
        s.growTo = Random.Range(9, 13);
        Post("", $"{PlayerProfile.Name} founded {name}");
        Save();
        return null;
    }

    public virtual string Leave()
    {
        if (!s.inAlliance) return "You are not in an alliance";
        var a = s.mine;
        a.members.RemoveAll(m => m.isPlayer);
        a.requests.RemoveAll(r => r.memberId == PlayerMemberId);
        if (a.members.Count > 0)
        {
            if (a.members.All(m => m.rank != AllianceRank.Leader))
                a.members.OrderByDescending(m => m.power).First().rank = AllianceRank.Leader;
            s.browse.Add(a);
        }
        s.mine = new AllianceInfo();
        s.inAlliance = false;
        s.leftAt = Now.Ticks;
        Save();
        return null;
    }

    AllianceMember MakePlayer(AllianceRank rank) => new AllianceMember
    {
        id = PlayerMemberId, isPlayer = true, rank = rank, name = PlayerProfile.Name,
        hero = PlayerAvatar.Current()?.name ?? "", power = PlayerPower.Total(), lastSeen = Now.Ticks, activity = 1f,
    };

    // ================================================================ online (step 6)

    /// <summary>True once the world-server has owned the player's membership: bots stay off, even offline.</summary>
    public bool ServerOwned => s.serverOwned;

    /// <summary>
    /// The server's word on membership: its alliance (null = none) with real members, the player's rank, the wait
    /// after leaving and a pending application. The device keeps the alliance's other parts (help, boss, quests...)
    /// while the alliance stays the same. `me` is the player's server id (their own entry becomes "player").
    /// </summary>
    public void ApplyServer(AllianceInfo server, string me, AllianceRank rank, double joinCooldown, string pending, List<AllianceInfo> browse)
    {
        s.serverOwned = true;
        s.growTo = 0;
        s.leftAt = joinCooldown > 0 ? Now.AddHours(-Alliance.LeaveCooldownHours).AddSeconds(joinCooldown).Ticks : 0;
        s.pending = pending ?? "";
        if (browse != null) s.browse = browse;
        if (server == null)
        {
            if (s.inAlliance) s.mine = new AllianceInfo();
            s.inAlliance = false;
        }
        else
        {
            if (!s.inAlliance || s.mine.id != server.id) { s.mine = server; s.inAlliance = true; }
            var a = s.mine;
            a.name = server.name; a.tag = server.tag; a.motto = server.motto; a.notice = server.notice;
            a.emblem = server.emblem; a.color = server.color; a.level = server.level; a.xp = server.xp;
            a.approval = server.approval; a.minPower = server.minPower;
            a.members = server.members;
            a.applicants = server.applicants;
            foreach (var m in a.members)
                if (m.id == me) { m.id = PlayerMemberId; m.isPlayer = true; m.rank = rank; }
            a.requests.RemoveAll(r => a.Member(r.memberId) == null);
            // steps 6.3-6.5: the alliance's shared state
            a.quests = server.quests; a.questWeek = server.questWeek; a.research = server.research;
            a.expeditionStage = server.expeditionStage; a.expeditionWins = server.expeditionWins;
            a.boss = server.boss; a.war = server.war; a.bossDamageTotal = server.bossDamageTotal;
            foreach (var h in a.boss.hits) if (h.memberId == me) h.memberId = PlayerMemberId;
        }
        Save();
    }

    /// <summary>Steps 6.3-6.5: the player's part of the alliance as the server has it (alliance coins, clocks, shop, gifts, lending).</summary>
    /// <summary>Only the server knows it; the offline prototype has one alliance at a time.</summary>
    public virtual string TiedElsewhere(string activity) => null;

    protected void ApplyServerMe(WorldServer.AllianceMeWire m)
    {
        if (m == null) return;
        s.coins = m.coins;
        s.checkInDay = m.checkInDay ?? "";
        s.questClaimWeek = m.questClaimWeek ?? "";
        s.questClaimed = (m.questClaimed ?? new int[0]).ToList();
        s.shopDay = m.shopDay ?? "";
        s.shop = (m.shop ?? new AllianceShopItem[0]).ToList();
        foreach (var it in s.shop)   // the server names chosen items by id
        {
            if (string.IsNullOrEmpty(it.item)) continue;
            string shown = it.kind == "skillShards" ? GameCatalog.Instance.Skill(it.item)?.displayName : GameCatalog.Instance.Hero(it.item)?.displayName;
            if (!string.IsNullOrEmpty(shown)) it.name = it.name.Replace(it.item, shown);
        }
        s.gifts = (m.gifts ?? new AllianceGift[0]).ToList();
        s.expeditionDay = m.expeditionDay ?? "";
        s.bossDay = m.bossDay ?? "";
        s.bossAttacks = m.bossAttacks;
        s.lent = m.lent ?? "";
        s.lendDay = m.lendDay ?? "";
        s.lendUses = m.lendUses;
        s.borrowDay = m.borrowDay ?? "";
        s.borrowsToday = m.borrowsToday;
        s.researchDay = m.researchDay ?? "";
        s.researchToday = m.researchToday;
        Save();
    }

    // ================================================================ help

    public virtual int AskForHelp()
    {
        int posted = 0;
        foreach (var id in Buildings.All) if (AddRequest("build", id)) posted++;
        var pr = PlayerResearch.Current;
        if (pr.IsBusy && AddRequest("research", pr.busy)) posted++;
        if (posted > 0) Save();
        return posted;
    }

    public bool CanAskForHelp(string kind, string target)
    {
        if (!s.inAlliance || string.IsNullOrEmpty(target) || HasRequest(kind, target)) return false;
        if (kind == "build") return PlayerBuildings.Current.IsBuilding(target);
        if (kind == "research") { var pr = PlayerResearch.Current; return pr.IsBusy && pr.busy == target; }
        return false;
    }

    public virtual bool AskForHelp(string kind, string target)
    {
        if (!AddRequest(kind, target)) return false;
        Save();
        return true;
    }

    /// <summary>Adds the request (no save); false when it can't be asked.</summary>
    bool AddRequest(string kind, string target)
    {
        if (!CanAskForHelp(kind, target)) return false;
        s.mine.requests.Add(NewRequest(PlayerMemberId, kind, target, HelpLabel(kind, target), Alliance.MaxHelps(TowerLevel)));
        return true;
    }

    protected static string HelpLabel(string kind, string target) => kind == "build"
        ? $"{Buildings.Name(target)} {PlayerBuildings.Current.Level(target) + 1}"
        : $"Research: {Research.Get(target)?.name}";

    bool HasRequest(string kind, string target) =>
        s.mine.requests.Any(r => r.memberId == PlayerMemberId && r.kind == kind && r.target == target);

    HelpRequest NewRequest(string member, string kind, string target, string label, int max) => new HelpRequest
    {
        id = "r" + s.nextId++, memberId = member, kind = kind, target = target, label = label, maxHelps = max, created = Now.Ticks,
    };

    public virtual string Help(string requestId)
    {
        var err = HelpOne(requestId);
        if (err == null) { Save(); Quests.Report(Quests.Help); }
        return err;
    }

    public virtual int HelpAll()
    {
        if (!s.inAlliance) return 0;
        int n = 0;
        foreach (var r in s.mine.requests.ToList())
            if (r.memberId != PlayerMemberId && !r.helpers.Contains(PlayerMemberId) && HelpOne(r.id) == null) n++;
        if (n > 0) { Save(); Quests.Report(Quests.Help, n); }
        return n;
    }

    string HelpOne(string requestId)
    {
        if (!s.inAlliance) return "You are not in an alliance";
        var r = s.mine.requests.Find(x => x.id == requestId);
        if (r == null) return "That request is gone";
        if (r.memberId == PlayerMemberId) return "You can't help yourself";
        if (r.helpers.Contains(PlayerMemberId)) return "Already helped";
        if (HelpsLeftToday <= 0) return "No helps left today";
        if (s.helpDay != Today) { s.helpDay = Today; s.helpsToday = 0; }
        s.helpsToday++;
        s.coins += Alliance.CoinsPerHelp;
        var me = s.mine.Member(PlayerMemberId);
        if (me != null) me.weeklyPoints += Alliance.PointsPerHelp;
        AddHelp(r, PlayerMemberId);
        return null;
    }

    /// <summary>Step 6.2: the server's help and shard requests and clocks. The player's own requests cut their build or
    /// research timer by the helps that came in since the last poll; finished ones go into <paramref name="toClose"/>.
    /// True when the player's own shard request changed (shards arrived on the server).</summary>
    protected bool ApplyServerRequests(List<HelpRequest> helps, List<ShardRequest> shards, string me, int helpsLeft,
        double shardWait, double donateWait, List<string> toClose)
    {
        s.helpDay = Today;
        s.helpsToday = Math.Max(0, Alliance.HelpsPerDay(s.inAlliance ? s.mine.level : 1) - helpsLeft);
        s.lastShardRequest = shardWait > 0 ? Now.AddHours(-Alliance.ShardRequestHours).AddSeconds(shardWait).Ticks : 0;
        s.lastDonation = donateWait > 0 ? Now.AddHours(-Alliance.DonateHours).AddSeconds(donateWait).Ticks : 0;
        bool shardsChanged = false;
        if (s.inAlliance)
        {
            string Local(string id) => id == me ? PlayerMemberId : id;
            foreach (var r in helps) { r.memberId = Local(r.memberId); r.helpers = (r.helpers ?? new List<string>()).Select(Local).ToList(); }
            foreach (var r in shards) { r.memberId = Local(r.memberId); r.donors = (r.donors ?? new List<string>()).Select(Local).ToList(); }
            bool helped = false;
            foreach (var r in helps.Where(x => x.memberId == PlayerMemberId).ToList())
            {
                int fresh = r.helps - (s.mine.requests.Find(x => x.id == r.id)?.helps ?? 0);
                bool running = r.kind == "build" ? PlayerBuildings.Current.IsBuilding(r.target) : PlayerResearch.Current.busy == r.target;
                if (running && fresh > 0 && SaveSync.ServerOwnsTown) helped = true;   // the server cut the timer: fetch it below
                else if (running && fresh > 0)
                {
                    // offline only. shortcut: a request first seen with helps (e.g. after a reinstall) cuts the timer again
                    int secs = fresh * Alliance.HelpSeconds(TowerLevel);
                    running = r.kind == "build" ? PlayerBuildings.Current.SpeedUp(r.target, secs) : PlayerResearch.Current.SpeedUp(r.target, secs);
                }
                if (!running) { toClose.Add(r.id); helps.Remove(r); }   // a full one stays while its job runs: one request per job
            }
            // a request of ours the server dropped while the job still runs here: a help finished the job there
            helped |= s.mine.requests.Any(o => o.memberId == PlayerMemberId && helps.All(x => x.id != o.id)
                && (o.kind == "build" ? PlayerBuildings.Current.IsBuilding(o.target) : PlayerResearch.Current.busy == o.target));
            if (helped) _ = SaveSync.RefreshTownAsync();
            var oldMine = s.mine.shardRequests.Find(x => x.memberId == PlayerMemberId);
            var newMine = shards.Find(x => x.memberId == PlayerMemberId);
            shardsChanged = oldMine != null && (newMine == null || newMine.got != oldMine.got);
            s.mine.requests = helps;
            s.mine.shardRequests = shards;
        }
        Save();
        return shardsChanged;
    }

    /// <summary>Counts one help; on the player's own request it also cuts the build or research timer.</summary>
    void AddHelp(HelpRequest r, string helper)
    {
        r.helps++;
        QuestProgress("helps", 1);
        r.helpers.Add(helper);
        AddXp(5);
        if (r.memberId == PlayerMemberId)
        {
            int secs = Alliance.HelpSeconds(TowerLevel);
            bool running = r.kind == "build" ? PlayerBuildings.Current.SpeedUp(r.target, secs) : PlayerResearch.Current.SpeedUp(r.target, secs);
            if (!running) r.helps = r.maxHelps;      // finished meanwhile: close the request
        }
        // the player's own full request stays while its job runs (Tick drops it after): one request per job
        if (r.helps >= r.maxHelps && r.memberId != PlayerMemberId) s.mine.requests.Remove(r);
    }

    void AddXp(int xp)
    {
        var a = s.mine;
        a.xp += xp;
        while (a.xp >= a.XpToNext)
        {
            a.xp -= a.XpToNext;
            a.level++;
            Post("", $"The alliance reached level {a.level}!");
        }
    }

    // ================================================================ chat, check-in

    public void SendChat(string text)
    {
        if (!s.inAlliance || string.IsNullOrWhiteSpace(text)) return;
        Post(PlayerMemberId, text.Trim());
        ShardChatSync.TrySendAlliance(s.mine.tag, text);
        Save();
    }

    /// <summary>A letter in the mail's Alliance tab, from the alliance itself.</summary>
    void Mail(string tag, string title, string body)
    {
        if (!s.inAlliance || s.mine == null) return;
        PlayerMail.Send(MailKind.Alliance, title, body, $"[{s.mine.tag}] {s.mine.name}", null, tag);
    }

    void Post(string member, string text, string action = null)
    {
        s.mine.chat.Add(new ChatMessage { memberId = member, text = text, time = Now.Ticks, action = action });
        if (s.mine.chat.Count > 60) s.mine.chat.RemoveRange(0, s.mine.chat.Count - 60);
    }

    public virtual string CheckIn()
    {
        if (!s.inAlliance) return "You are not in an alliance";
        if (CheckedInToday) return "Already checked in today";
        s.checkInDay = Today;
        s.coins += Alliance.CheckInCoins;
        QuestProgress("checkins", 1);
        var me = s.mine.Member(PlayerMemberId);
        if (me != null) me.weeklyPoints += Alliance.CheckInPoints;
        AddXp(20);
        Save();
        return null;
    }

    // ================================================================ time: bots

    public virtual void Tick()
    {
        bool changed = false;

        // an application is accepted after a short wait
        if (!s.serverOwned && !string.IsNullOrEmpty(s.pending) && (Now - new DateTime(s.pendingAt)).TotalSeconds >= ApplicationSeconds)
        {
            var a = s.browse.Find(x => x.id == s.pending);
            if (a != null && !s.inAlliance && a.members.Count < a.MaxMembers) Enter(a);
            else { s.pending = ""; Save(); }
            changed = true;
        }

        if (s.week != Week)
        {
            s.week = Week;
            foreach (var m in s.mine.members) m.weeklyPoints = 0;
            changed = true;
        }

        // keep the player's own entry current, and drop requests whose build or research is over
        if (s.inAlliance && Time.unscaledTime >= nextUpkeep)
        {
            nextUpkeep = Time.unscaledTime + 2f;
            var me = s.mine.Member(PlayerMemberId);
            if (me != null)
            {
                me.name = PlayerProfile.Name;
                me.hero = PlayerAvatar.Current()?.name ?? me.hero;
                me.power = PlayerPower.Total();
                me.lastSeen = Now.Ticks;
            }
            int before = s.mine.requests.Count;
            s.mine.requests.RemoveAll(r => r.memberId == PlayerMemberId &&
                (r.kind == "build" ? !PlayerBuildings.Current.IsBuilding(r.target) : PlayerResearch.Current.busy != r.target));
            changed |= s.mine.requests.Count != before;
        }

        // online the server runs the weekly quests, the boss and the wars
        if (s.inAlliance && !s.serverOwned) { Upkeep2(ref changed); Upkeep3(ref changed); Upkeep4(ref changed); Upkeep5(ref changed); }

        // the bots, one simulated minute at a time
        long minute = TimeSpan.TicksPerMinute;
        int steps = (int)Math.Min(MaxCatchUpMinutes, (Now.Ticks - s.lastSim) / minute);
        if (steps > 0)
        {
            s.lastSim = Math.Max(s.lastSim + steps * minute, Now.Ticks - MaxCatchUpMinutes * minute);
            if (s.inAlliance && !s.serverOwned) for (int i = 0; i < steps; i++) SimulateMinute(new DateTime(s.lastSim - (steps - 1 - i) * minute));
            changed = true;
        }

        if (changed) Save();
    }

    void SimulateMinute(DateTime t)
    {
        var a = s.mine;
        var bots = a.members.Where(m => !m.isPlayer).ToList();

        // a created alliance fills up with new bots
        if (a.members.Count < Math.Min(s.growTo, a.MaxMembers) && Random.value < 0.25f)
        {
            var bot = MakeBot(a.members.Concat(a.applicants).Select(m => m.name), PlayerPower.Total());
            if (a.approval)
            {
                // an approval-only alliance: the bot applies, and the leader or an officer decides
                if (a.applicants.Count < 4 && a.members.Count + a.applicants.Count < Math.Min(s.growTo, a.MaxMembers)) a.applicants.Add(bot);
            }
            else
            {
                a.members.Add(bot);
                a.chat.Add(new ChatMessage { memberId = "", text = $"{bot.name} joined the alliance", time = t.Ticks });
                bots.Add(bot);
            }
        }
        if (bots.Count == 0) return;

        foreach (var b in bots)
            if (Random.value < b.activity * 0.05f) b.lastSeen = t.Ticks;

        // bots help: the player's requests first, then each other's
        foreach (var r in a.requests.ToList())
        {
            foreach (var b in bots)
            {
                if (r.helps >= r.maxHelps || !a.requests.Contains(r)) break;
                if (b.id == r.memberId || r.helpers.Contains(b.id)) continue;
                float chance = (r.memberId == PlayerMemberId ? 0.06f : 0.02f) * b.activity;
                if (Random.value >= chance) continue;
                b.weeklyPoints += Alliance.PointsPerHelp;
                b.lastSeen = t.Ticks;
                AddHelp(r, b.id);
            }
        }
        a.requests.RemoveAll(r => r.memberId != PlayerMemberId && (t - new DateTime(r.created)).TotalHours > 6
            || (r.memberId != PlayerMemberId && r.helpers.Contains(PlayerMemberId) && bots.All(b => b.id == r.memberId || r.helpers.Contains(b.id))));   // everyone has helped

        // bots ask for help
        if (a.requests.Count(r => r.memberId != PlayerMemberId) < 8 && Random.value < 0.04f)
        {
            var b = Weighted(bots);
            var req = NewRequest(b.id, "bot", "", Pick(BotRequests), Random.Range(6, 13));
            req.created = t.Ticks;
            req.helps = Random.Range(0, 3);
            for (int i = 0; i < req.helps; i++) req.helpers.Add("x" + i);
            a.requests.Add(req);
            b.lastSeen = t.Ticks;
        }

        // bots chat
        if (Random.value < 0.05f)
        {
            var b = Weighted(bots);
            a.chat.Add(new ChatMessage { memberId = b.id, text = Pick(BotLines), time = t.Ticks });
            if (a.chat.Count > 60) a.chat.RemoveAt(0);
            b.lastSeen = t.Ticks;
        }

        SimulatePhase2(t, a, bots);
        SimulatePhase3(t, a, bots);
        SimulatePhase4(t, a, bots);
        SimulatePhase5(t, a, bots);
    }

    // each phase adds its own bot behaviour, upkeep and quest hooks in its own file
    partial void SimulatePhase2(DateTime t, AllianceInfo a, List<AllianceMember> bots);
    partial void SimulatePhase3(DateTime t, AllianceInfo a, List<AllianceMember> bots);
    partial void SimulatePhase4(DateTime t, AllianceInfo a, List<AllianceMember> bots);
    partial void SimulatePhase5(DateTime t, AllianceInfo a, List<AllianceMember> bots);
    /// <summary>Daily and weekly resets of the later phases (runs every Tick).</summary>
    partial void Upkeep2(ref bool changed);
    partial void Upkeep3(ref bool changed);
    partial void Upkeep4(ref bool changed);
    partial void Upkeep5(ref bool changed);
    /// <summary>Counts toward the weekly alliance quests.</summary>
    partial void QuestProgress(string kind, int amount);

    static AllianceMember Weighted(List<AllianceMember> bots)
    {
        float total = bots.Sum(b => b.activity), roll = Random.value * total;
        foreach (var b in bots) { roll -= b.activity; if (roll <= 0f) return b; }
        return bots[bots.Count - 1];
    }

    static string Pick(string[] list) => list[Random.Range(0, list.Length)];

    // ================================================================ generated alliances and bots

    static readonly string[] BotNames =
    {
        "Garuda-Raj", "Kalika", "LotusQueen", "AgniFang", "VeenaVani", "Bajrang99", "Murli", "Ekadanta", "Nataraja", "Suryaputra",
        "Rudra_X", "Ambika", "Pavan", "Indra77", "Varuna", "Chandni", "Kartik", "Nandi", "Shakti", "Bhima", "Arjun_V", "Devika",
        "Mayura", "Tara", "Yaksha", "Ravi", "Uma", "Vritra", "Shesha", "Bodhi", "Kamadeva", "Rohini", "Aruna", "Dhruva", "Gauri",
        "Hari", "Jaya", "Kumbha", "Lila", "Meghnad", "Vayu", "Soma", "Agastya", "Bhairav", "Chitra", "Daksha", "Ganga", "Hamsa",
    };

    static readonly string[] Welcomes = { "Welcome! Ask for help any time.", "Hey, welcome to the family!", "Welcome aboard. Hit the help button often!", "Glad to have you!" };

    static readonly string[] BotRequests =
    {
        "Town Hall 4", "Town Hall 5", "Town Hall 6", "Summon Shrine 4", "Coin Mine 5", "Academy 3", "Academy 5", "Alliance Tower 4",
        "Research: Might I", "Research: Vitality II", "Research: Guard I", "Research: Wisdom II", "Research: Blessing I", "Coin Mine 7",
    };

    static readonly string[] BotLines =
    {
        "Thanks for the helps!", "Anyone have spare Durga shards?", "Area 4 boss is tough, any tips?", "Max Guard I early, trust me",
        "Finally got Shiva from the shrine!", "Who wants to push Area 6 together?", "Remember to check in every day", "gg everyone",
        "Coin Mine upgrades pay off, do them early", "Front row needs high HP heroes", "Skill levels matter more than you think",
        "Good morning gods", "Just finished my Academy upgrade", "Help please, my Town Hall takes forever", "Saving coins for x10 summons",
    };

    static readonly (string name, string tag, string motto, int level, int members, int emblem, int color, bool approval, int minPower, float activity)[] Seeds =
    {
        ("Order of Garuda", "GRD", "Daily help, chill chat, everyone welcome", 7, 28, 4, 1, false, 3000, 0.8f),
        ("Sons of Surya", "SUN", "Top alliance. No inactives.", 9, 30, 0, 5, true, 12000, 0.9f),
        ("Lotus Throne", "LTS", "New players welcome! We teach the game.", 4, 12, 1, 4, false, 0, 0.6f),
        ("Nagas of Patala", "NAG", "Shard donations every day. Evenings.", 6, 22, 3, 2, true, 5000, 0.7f),
        ("Vajra Legion", "VJR", "Grinding the campaign. Help answered fast.", 5, 17, 6, 1, false, 1500, 0.4f),
        ("Trishul Guard", "TRI", "Small and friendly. Everyone gets a role.", 3, 8, 2, 3, false, 0, 0.6f),
    };

    List<AllianceInfo> MakeBrowseList()
    {
        var list = new List<AllianceInfo>();
        var used = new HashSet<string>();
        foreach (var seed in Seeds)
        {
            var a = new AllianceInfo
            {
                id = "a" + s.nextId++, name = seed.name, tag = seed.tag, motto = seed.motto, notice = seed.motto,
                level = seed.level, xp = Random.Range(0, 1000 * seed.level), emblem = seed.emblem, color = seed.color,
                approval = seed.approval, minPower = seed.minPower,
            };
            int avg = Mathf.Max(1500, seed.minPower * 3 / 2 + seed.level * 600);
            for (int i = 0; i < seed.members; i++)
            {
                var bot = MakeBot(used, avg);
                bot.activity = Mathf.Clamp01(seed.activity + Random.Range(-0.35f, 0.25f));
                bot.rank = i == 0 ? AllianceRank.Leader : i < 3 ? AllianceRank.Officer : AllianceRank.Member;
                bot.weeklyPoints = Mathf.RoundToInt(bot.activity * Random.Range(200, 2200));
                a.members.Add(bot);
                used.Add(bot.name);
            }
            list.Add(a);
        }
        return list;
    }

    AllianceMember MakeBot(IEnumerable<string> taken, int avgPower)
    {
        var takenSet = new HashSet<string>(taken);
        var free = BotNames.Where(n => !takenSet.Contains(n)).ToList();
        string name = free.Count > 0 ? free[Random.Range(0, free.Count)] : "Deva" + Random.Range(100, 999);
        var heroes = GameCatalog.Instance != null ? GameCatalog.Instance.heroes.Where(h => h != null).ToList() : new List<HeroDefinition>();
        return new AllianceMember
        {
            id = "b" + s.nextId++, name = name, hero = heroes.Count > 0 ? heroes[Random.Range(0, heroes.Count)].name : "",
            rank = AllianceRank.Member, power = Mathf.Max(300, Mathf.RoundToInt(avgPower * Random.Range(0.6f, 1.4f))),
            activity = Random.Range(0.25f, 1f), lastSeen = Now.AddMinutes(-Random.Range(0, 3000)).Ticks,
        };
    }
}
