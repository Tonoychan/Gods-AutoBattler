/// <summary>
/// Step 6.1: real alliances on the server (replaces the device's bot alliances when online). Same rules as Unity
/// LocalAllianceService: create costs coins, tag 3 letters/digits, approval or open joining, a 1 h wait after leaving,
/// Leader > Officer > Member. The player's map tag (world_player_castle.tag) follows their membership.
/// Errors are player-facing sentences (the game shows them as they are).
/// </summary>
sealed partial class WorldAllianceService(GameDatabase db, GachaPool pool, ILogger<WorldAllianceService> log)
{
    public const int CreateCost = 1000;          // Unity Alliance.CreateCost
    public const double LeaveCooldownHours = 1;  // Unity Alliance.LeaveCooldownHours
    public const int Member = 0, Officer = 1, Leader = 2;   // Unity AllianceRank
    static readonly object Lock = new();
    static string Shard => GameDatabase.DefaultShardId;

    public static int MaxMembers(int level) => Math.Min(30, 18 + level * 2);   // Unity Alliance.MaxMembers

    // ---------------------------------------------------------------- reading

    /// <summary>The player's alliance with members and applicants, their rank, join cooldown and pending application.</summary>
    public AllianceStateDto State(string playerId)
    {
        lock (Lock) return StateLocked(playerId);   // reading runs the weekly resets and the war clock
    }

    AllianceStateDto StateLocked(string playerId)
    {
        var m = db.GetAllianceMember(playerId);
        if (m != null) db.TouchAllianceMember(playerId);
        var a = m == null ? null : db.GetAlliance(m.AllianceId);
        var left = db.AllianceLeftAt(playerId);
        var sh = a == null ? null : Shared(a);
        var me = Me(playerId, a, sh);
        AllianceWireDto? mine = null;
        if (a != null)
        {
            BotsHelp(a.Id);
            mine = WithRequests(Wire(a, full: true, viewer: playerId), playerId);
            mine.quests = sh!.quests; mine.questWeek = sh.questWeek; mine.boss = sh.boss; mine.research = sh.research;
            mine.expeditionStage = sh.expeditionStage; mine.expeditionWins = sh.expeditionWins;
            mine.war = sh.war; sh.war.attacksUsed = me.warAttacks;
            mine.loans = Loans(a, playerId);
            mine.held = ResearchBonus.HeldBuildings(db, a.ShardId, a.Tag);
        }
        return new AllianceStateDto
        {
            mine = mine,
            me = me,
            rank = m?.Rank ?? Member,
            joinCooldown = left == null ? 0 : Math.Max(0, (left.Value.AddHours(LeaveCooldownHours) - DateTime.UtcNow).TotalSeconds),
            pending = db.GetAllianceApplication(playerId)?.allianceId ?? "",
            helpsLeft = a == null ? 0 : HelpsLeft(playerId, a.Level),
            shardRequestCooldown = ClockWait(db.GetAllianceClock(playerId).LastRequestUtc, ShardRequestHours),
            donateCooldown = ClockWait(db.GetAllianceClock(playerId).LastDonationUtc, DonateHours),
        };
    }

    /// <summary>Every other alliance on the shard with its members (the browse list shows them); applicants stay private.</summary>
    public AllianceBrowseDto Browse(string playerId)
    {
        lock (Lock) EnsureBotAlliances();
        string mine = db.GetAllianceMember(playerId)?.AllianceId ?? "";
        return new AllianceBrowseDto { alliances = db.ListAlliances(Shard).Where(a => a.Id != mine).Select(a => Wire(a, full: true, applicants: false, viewer: playerId)).ToList() };
    }

    AllianceWireDto Wire(GameDatabase.AllianceRow a, bool full, bool applicants = true, string viewer = "")
    {
        var castles = db.ListPlayerCastles().ToDictionary(p => p.PlayerId);
        AllianceMemberWireDto Person(string id, int rank, string lastSeen)
        {
            castles.TryGetValue(id, out var p);
            var bot = p == null ? db.GetMapCastle(Shard, id) : null;   // a bot alliance's member is a bot castle
            var ap = db.GetAlliancePlayer(id);
            return new AllianceMemberWireDto { id = id, name = p?.Name ?? bot?.Name ?? "Player", hero = p?.Avatar ?? BotFace(id), rank = rank, power = p?.Power ?? (bot != null ? WorldCastleRules.BotPower(db, viewer, bot.Power) : 0), lastSeenUtc = lastSeen,
                weeklyPoints = ap.week == Week ? ap.weeklyPoints : 0 };
        }
        var members = db.ListAllianceMembers(a.Id);
        var shared = db.GetAllianceShared(a.Id);
        return new AllianceWireDto
        {
            bossDamageTotal = shared.bossDamageTotal, warWins = shared.war.wins, warLosses = shared.war.losses,
            id = a.Id, name = a.Name, tag = a.Tag, motto = a.Motto, notice = a.Notice, emblem = a.Emblem, color = a.Color,
            level = a.Level, xp = a.Xp, approval = a.Approval, minPower = a.MinPower, memberCount = members.Count,
            totalPower = members.Sum(x => castles.TryGetValue(x.PlayerId, out var p) ? p.Power : 0),
            members = full ? members.Select(x => Person(x.PlayerId, x.Rank, x.LastSeenUtc)).OrderByDescending(x => x.rank).ThenByDescending(x => x.power).ToList() : [],
            applicants = full && applicants ? db.ListAllianceApplicants(a.Id).Select(id => Person(id, Member, "")).ToList() : [],
        };
    }

    // ---------------------------------------------------------------- joining

    string? CanJoin(string playerId)
    {
        if (db.GetPlayerCastle(playerId) == null) return "Still connecting to the server: try again in a moment";   // the game sends the castle profile on its first alliance poll
        if (db.GetAllianceMember(playerId) != null) return "You are already in an alliance";
        var left = db.AllianceLeftAt(playerId);
        if (left != null && left.Value.AddHours(LeaveCooldownHours) > DateTime.UtcNow)
            return $"You left an alliance recently: join again in {Wait(left.Value.AddHours(LeaveCooldownHours) - DateTime.UtcNow)}";
        return null;
    }

    public string? Create(string playerId, AllianceCreateBody b)
    {
        lock (Lock)
        {
            var err = CanJoin(playerId);
            if (err != null) return err;
            string name = (b.name ?? "").Trim(), tag = (b.tag ?? "").Trim().ToUpperInvariant();
            if (name.Length < 3 || name.Length > 20) return "The name needs 3 to 20 letters";
            if (tag.Length != 3 || !tag.All(char.IsLetterOrDigit)) return "The tag needs exactly 3 letters or digits";
            if (db.AllianceNameTaken(Shard, name)) return "That name is taken";
            if (db.AllianceTagTaken(Shard, tag) || MapBotTags().Contains(tag)) return "That tag is taken";
            var (ok, _) = db.Spend(playerId, "coins", CreateCost);
            if (!ok) return $"Not enough coins: needs {CreateCost:N0}";
            Activity.Report(db, playerId, Activity.CoinsSpent, CreateCost);
            var a = new GameDatabase.AllianceRow
            {
                Id = "al" + Guid.NewGuid().ToString("N")[..12], ShardId = Shard, Name = name, Tag = tag,
                Notice = string.IsNullOrWhiteSpace(b.notice) ? "Welcome! Help each other and have fun." : Clip(b.notice, 200),
                Motto = "A new alliance", Emblem = Math.Max(0, b.emblem), Color = Math.Max(0, b.color), Approval = b.approval, MinPower = Math.Max(0, b.minPower),
            };
            db.InsertAlliance(a);
            db.SetAllianceMember(playerId, a.Id, Leader, a.Tag);
            log.LogInformation("Alliance {Id} [{Tag}] {Name} founded by {Player}", a.Id, a.Tag, a.Name, playerId);
            return null;
        }
    }

    /// <summary>Joins an open alliance, or applies to one that needs approval. `applied` tells which.</summary>
    public string? Join(string playerId, string allianceId, out bool applied)
    {
        applied = false;
        lock (Lock)
        {
            var err = CanJoin(playerId);
            if (err != null) return err;
            var a = db.GetAlliance(allianceId ?? "");
            if (a == null || a.ShardId != Shard) return "That alliance no longer exists";
            if (db.ListAllianceMembers(a.Id).Count >= MaxMembers(a.Level)) return "That alliance is full";
            int power = db.GetPlayerCastle(playerId)?.Power ?? 0;   // shortcut: the client's display power; compute it on the server when power gates more than joining
            if (power < a.MinPower) return $"Needs {a.MinPower:N0} power (you have {power:N0})";
            if (a.Approval)
            {
                if (db.GetAllianceApplication(playerId)?.allianceId == a.Id) return "Already applied";
                db.SetAllianceApplication(playerId, a.Id);
                applied = true;
                return null;
            }
            db.SetAllianceMember(playerId, a.Id, Member, a.Tag);
            return null;
        }
    }

    public string? Leave(string playerId)
    {
        lock (Lock)
        {
            var m = db.GetAllianceMember(playerId);
            if (m == null) return "You are not in an alliance";
            db.RemoveAllianceMember(playerId, cooldown: true);
            db.DeletePlayerRequests(playerId);
            var rest = db.ListAllianceMembers(m.AllianceId);
            if (rest.Count == 0) { db.DeleteAlliance(m.AllianceId); return null; }
            if (m.Rank == Leader)
            {
                // the leader left: the highest rank takes over, then the strongest
                var castles = db.ListPlayerCastles().ToDictionary(p => p.PlayerId, p => p.Power);
                var next = rest.OrderByDescending(x => x.Rank).ThenByDescending(x => castles.GetValueOrDefault(x.PlayerId)).First();
                db.SetAllianceRank(next.PlayerId, Leader);
            }
            return null;
        }
    }

    // ---------------------------------------------------------------- leader and officer tools

    public string? UpdateSettings(string playerId, AllianceSettingsBody b)
    {
        lock (Lock)
        {
            var (me, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            if (me!.Rank == Member) return "Only the leader and officers can change settings";
            if (!string.IsNullOrWhiteSpace(b.notice)) a.Notice = Clip(b.notice, 200);
            if (me.Rank == Leader)
            {
                a.Emblem = Math.Max(0, b.emblem);
                a.Color = Math.Max(0, b.color);
                a.Approval = b.approval;
                a.MinPower = Math.Max(0, b.minPower);
            }
            db.UpdateAlliance(a);
            if (me.Rank == Leader && !a.Approval)
                foreach (var ap in db.ListAllianceApplicants(a.Id)) AcceptLocked(a, ap);
            return null;
        }
    }

    public string? Accept(string playerId, string applicantId)
    {
        lock (Lock)
        {
            var (me, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            if (me!.Rank == Member) return "Only the leader and officers can accept members";
            if (!db.ListAllianceApplicants(a.Id).Contains(applicantId)) return "That application is gone";
            return AcceptLocked(a, applicantId);
        }
    }

    string? AcceptLocked(GameDatabase.AllianceRow a, string applicantId)
    {
        if (db.ListAllianceMembers(a.Id).Count >= MaxMembers(a.Level)) return "The alliance is full";
        if (db.GetAllianceMember(applicantId) != null) { db.DeleteAllianceApplication(applicantId, a.Id); return "They joined another alliance"; }
        db.SetAllianceMember(applicantId, a.Id, Member, a.Tag);
        db.AddNotice(applicantId, $"Welcome to [{a.Tag}] {a.Name}", "Your application was accepted.");
        return null;
    }

    public string? Reject(string playerId, string applicantId)
    {
        lock (Lock)
        {
            var (me, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            if (me!.Rank == Member) return "Only the leader and officers can reject applications";
            return db.DeleteAllianceApplication(applicantId, a.Id) ? null : "That application is gone";
        }
    }

    string? CanManage(string playerId, string memberId, out GameDatabase.AllianceMemberRow? me, out GameDatabase.AllianceMemberRow? them, out GameDatabase.AllianceRow? a)
    {
        (me, a) = Mine(playerId);
        them = null;
        if (a == null) return "You are not in an alliance";
        if (memberId == playerId) return "That's you";
        them = db.GetAllianceMember(memberId);
        if (them == null || them.AllianceId != a.Id) return "That member is gone";
        if (me!.Rank <= them.Rank) return "You can only manage members below your rank";
        return null;
    }

    public string? Promote(string playerId, string memberId)
    {
        lock (Lock)
        {
            var err = CanManage(playerId, memberId, out var me, out var them, out _);
            if (err != null) return err;
            if (them!.Rank == Member)
            {
                if (me!.Rank != Leader) return "Only the leader can promote";
                db.SetAllianceRank(memberId, Officer);
            }
            else if (them.Rank == Officer && me!.Rank == Leader)
            {
                // handing over leadership: the leader steps down to Officer
                db.SetAllianceRank(memberId, Leader);
                db.SetAllianceRank(playerId, Officer);
            }
            else return "Can't promote further";
            return null;
        }
    }

    public string? Demote(string playerId, string memberId)
    {
        lock (Lock)
        {
            var err = CanManage(playerId, memberId, out var me, out var them, out _);
            if (err != null) return err;
            if (me!.Rank != Leader) return "Only the leader can demote";
            if (them!.Rank != Officer) return "Already a Member";
            db.SetAllianceRank(memberId, Member);
            return null;
        }
    }

    public string? Kick(string playerId, string memberId)
    {
        lock (Lock)
        {
            var err = CanManage(playerId, memberId, out _, out _, out var a);
            if (err != null) return err;
            db.RemoveAllianceMember(memberId, cooldown: false);
            db.DeletePlayerRequests(memberId);
            db.AddNotice(memberId, $"You were removed from [{a!.Tag}] {a.Name}", "You can join another alliance right away.");
            return null;
        }
    }

    (GameDatabase.AllianceMemberRow? me, GameDatabase.AllianceRow? a) Mine(string playerId)
    {
        var me = db.GetAllianceMember(playerId);
        return (me, me == null ? null : db.GetAlliance(me.AllianceId));
    }

    /// <summary>The map's bot alliances' tags: a real alliance can't take one.</summary>
    HashSet<string> MapBotTags() =>
        db.ListMapIds("world_map_castle", "castle_id", Shard).Select(id => db.GetMapCastle(Shard, id)?.Tag ?? "")
          .Where(t => t.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);

    static string Clip(string s, int max) { s = s.Trim(); return s.Length > max ? s[..max] : s; }
    static string Wait(TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes:00}m" : $"{Math.Max(1, (int)Math.Ceiling(t.TotalMinutes))}m";
}

sealed class AllianceCreateBody
{
    public string? name { get; set; }
    public string? tag { get; set; }
    public int emblem { get; set; }
    public int color { get; set; }
    public string? notice { get; set; }
    public bool approval { get; set; }
    public int minPower { get; set; }
}

sealed class AllianceSettingsBody
{
    public string? notice { get; set; }
    public int emblem { get; set; }
    public int color { get; set; }
    public bool approval { get; set; }
    public int minPower { get; set; }
}

sealed class AlliancePlayerBody
{
    public string? playerId { get; set; }
    public string? allianceId { get; set; }
}

sealed class AllianceBrowseDto
{
    public List<AllianceWireDto> alliances { get; set; } = [];
}

sealed class AllianceStateDto
{
    public AllianceWireDto? mine { get; set; }
    public int rank { get; set; }
    public double joinCooldown { get; set; }
    public string pending { get; set; } = "";
    public AllianceMeDto? me { get; set; }
    public AllianceRewardDto? reward { get; set; }
    public int helpsLeft { get; set; }
    public double shardRequestCooldown { get; set; }
    public double donateCooldown { get; set; }
}

sealed class AllianceWireDto
{
    public string id { get; set; } = "";
    public string name { get; set; } = "";
    public string tag { get; set; } = "";
    public string motto { get; set; } = "";
    public string notice { get; set; } = "";
    public int emblem { get; set; }
    public int color { get; set; }
    public int level { get; set; }
    public int xp { get; set; }
    public bool approval { get; set; }
    public int minPower { get; set; }
    public int memberCount { get; set; }
    public int totalPower { get; set; }
    public List<AllianceMemberWireDto> members { get; set; } = [];
    public List<AllianceMemberWireDto> applicants { get; set; } = [];
    public List<HelpWireDto> requests { get; set; } = [];
    public List<ShardRequestWireDto> shardRequests { get; set; } = [];
    // step 6.3+: shared state, only on the player's own alliance (rankings totals on every alliance)
    public List<AllianceQuestDto> quests { get; set; } = [];
    public string questWeek { get; set; } = "";
    public AllianceBossDto? boss { get; set; }
    public List<AllianceResearchDto> research { get; set; } = [];
    /// <summary>Neutral-Buildings it holds, by size: their hero stat bonus shows in the game without opening the map.</summary>
    public int[]? held { get; set; }
    public int expeditionStage { get; set; } = 1;
    public int expeditionWins { get; set; }
    public AllianceWarDto? war { get; set; }
    public List<LoanOfferDto> loans { get; set; } = [];
    public long bossDamageTotal { get; set; }
    public int warWins { get; set; }
    public int warLosses { get; set; }
}

sealed class AllianceMemberWireDto
{
    public string id { get; set; } = "";
    public string name { get; set; } = "";
    public string hero { get; set; } = "";
    public int rank { get; set; }
    public int power { get; set; }
    public string lastSeenUtc { get; set; } = "";
    public int weeklyPoints { get; set; }
}
