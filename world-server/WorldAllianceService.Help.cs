/// <summary>
/// Step 6.2: help requests and shard donations between real members. Same rules as Unity LocalAllianceService:
/// a help request per running build or research, each member helps once, helps per day by alliance level;
/// one shard request every 8 h (10 shards), one donation every 8 h. A donation moves the shard on the server.
/// The requester's game cuts its own timer by the helps it sees (build timers live in the device save).
/// </summary>
sealed partial class WorldAllianceService
{
    public const double ShardRequestHours = 8, DonateHours = 8, RequestLifeHours = 24;   // Unity Alliance.ShardRequestHours / DonateHours
    public const int ShardRequestSize = 10, MaxHelpsCap = 29, XpPerHelp = 5;             // MaxHelps(tower XXV) = 4 + 25

    public static int HelpsPerDay(int level) => 20 + 2 * Math.Max(0, level - 6);         // Unity Alliance.HelpsPerDay
    static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd");

    int HelpsLeft(string playerId, int level)
    {
        var k = db.GetAllianceClock(playerId);
        return Math.Max(0, HelpsPerDay(level) - (k.HelpDay == Today ? k.HelpsToday : 0));
    }

    static double ClockWait(string lastUtc, double hours) =>
        DateTime.TryParse(lastUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t)
            ? Math.Max(0, (t.AddHours(hours) - DateTime.UtcNow).TotalSeconds) : 0;

    static long Ticks(string utc) =>
        DateTime.TryParse(utc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t.Ticks : 0;

    static bool Expired(string createdUtc) => new DateTime(Ticks(createdUtc), DateTimeKind.Utc).AddHours(RequestLifeHours) < DateTime.UtcNow;

    /// <summary>Open requests on the player's own alliance. A full help request stays visible to its owner only,
    /// until their game has counted the last helps and closes it.</summary>
    AllianceWireDto WithRequests(AllianceWireDto w, string playerId)
    {
        foreach (var h in db.ListHelps(w.id))
        {
            if (Expired(h.CreatedUtc)) { db.DeleteHelp(h.Id); continue; }
            if (h.Helps >= h.MaxHelps && h.PlayerId != playerId) continue;
            w.requests.Add(new HelpWireDto
            {
                id = h.Id, memberId = h.PlayerId, kind = h.Kind, target = h.Target, label = h.Label, helps = h.Helps,
                maxHelps = h.MaxHelps, helpers = db.ListHelpers(h.Id), created = Ticks(h.CreatedUtc),
            });
        }
        foreach (var s in db.ListShardRequests(w.id))
        {
            if (Expired(s.CreatedUtc) || s.Got >= s.Max) { db.DeleteShardRequest(s.Id); continue; }
            w.shardRequests.Add(new ShardRequestWireDto
            {
                id = s.Id, memberId = s.PlayerId, item = s.Item, skill = s.Skill, got = s.Got, max = s.Max,
                donors = db.ListShardDonors(s.Id), created = Ticks(s.CreatedUtc),
            });
        }
        return w;
    }

    void AddXp(GameDatabase.AllianceRow a, int xp)
    {
        a.Xp += xp;
        while (a.Xp >= 1000 * a.Level) { a.Xp -= 1000 * a.Level; a.Level++; }   // Unity AllianceInfo.XpToNext
        db.UpdateAlliance(a);
    }

    // ---------------------------------------------------------------- help

    /// <summary>Asks for help with one running build or research. The game says what runs (the server doesn't keep build timers).</summary>
    public string? AskHelp(string playerId, AllianceHelpAskBody b)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            string kind = b.kind ?? "", target = (b.target ?? "").Trim();
            if ((kind != "build" && kind != "research") || target.Length == 0 || target.Length > 60) return "Nothing to help with";
            if (db.ListHelps(a.Id).Any(h => h.PlayerId == playerId && h.Kind == kind && h.Target == target)) return "Already asked";
            // shortcut: the game sends maxHelps (its Alliance Tower level) and the label; capped here, check the tower on the server when buildings move there
            db.InsertHelp(new GameDatabase.HelpRow("h" + Guid.NewGuid().ToString("N")[..12], a.Id, playerId, kind, target,
                Clip(b.label ?? target, 40), 0, Math.Clamp(b.maxHelps, 1, MaxHelpsCap), ""));
            return null;
        }
    }

    public string? Help(string playerId, string helpId)
    {
        lock (Lock) return HelpLocked(playerId, helpId);
    }

    /// <summary>Helps every request the player can; `helped` counts them.</summary>
    public string? HelpAll(string playerId, out int helped)
    {
        helped = 0;
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            foreach (var h in db.ListHelps(a.Id))
                if (h.PlayerId != playerId && h.Helps < h.MaxHelps && !db.ListHelpers(h.Id).Contains(playerId))
                {
                    if (HelpLocked(playerId, h.Id) != null) break;   // out of helps for today
                    helped++;
                }
            return null;
        }
    }

    string? HelpLocked(string playerId, string helpId)
    {
        var (_, a) = Mine(playerId);
        if (a == null) return "You are not in an alliance";
        var h = db.GetHelp(helpId ?? "");
        if (h == null || h.AllianceId != a.Id || h.Helps >= h.MaxHelps) return "That request is gone";
        if (h.PlayerId == playerId) return "You can't help yourself";
        if (db.ListHelpers(h.Id).Contains(playerId)) return "Already helped";
        if (HelpsLeft(playerId, a.Level) <= 0) return "No helps left today";
        var k = db.GetAllianceClock(playerId);
        db.SetAllianceClock(playerId, k with { HelpDay = Today, HelpsToday = (k.HelpDay == Today ? k.HelpsToday : 0) + 1 });
        db.AddHelper(h.Id, playerId);
        Pay(playerId, CoinsPerHelp, PointsPerHelp);
        Quest(a, "helps", 1);
        AddXp(a, XpPerHelp);
        return null;
    }

    /// <summary>The owner closes their request (build or research over, or every help counted).</summary>
    public string? CloseHelp(string playerId, string helpId)
    {
        lock (Lock)
        {
            var h = db.GetHelp(helpId ?? "");
            if (h == null) return null;
            if (h.PlayerId != playerId) return "That's not your request";
            db.DeleteHelp(h.Id);
            return null;
        }
    }

    // ---------------------------------------------------------------- shards

    public string? RequestShards(string playerId, AllianceShardAskBody b)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            var k = db.GetAllianceClock(playerId);
            double wait = ClockWait(k.LastRequestUtc, ShardRequestHours);
            if (wait > 0) return $"Next request in {Wait(TimeSpan.FromSeconds(wait))}";
            string item = (b.item ?? "").Trim();
            if (item.Length == 0 || item.Length > 60) return "Unknown item";   // a made-up item gets no donations: nobody has its shards
            if (!db.ShardsReady(playerId, b.skill)) return "Still connecting to the server: try again in a moment";
            foreach (var old in db.ListShardRequests(a.Id).Where(s => s.PlayerId == playerId)) db.DeleteShardRequest(old.Id);
            db.InsertShardRequest(new GameDatabase.ShardRequestRow("s" + Guid.NewGuid().ToString("N")[..12], a.Id, playerId, item, b.skill, 0, ShardRequestSize, ""));
            db.SetAllianceClock(playerId, k with { LastRequestUtc = DateTime.UtcNow.ToString("O") });
            return null;
        }
    }

    /// <summary>Gives one shard from the donor's server inventory to the requester's.</summary>
    public string? Donate(string playerId, string requestId)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            var r = db.GetShardRequest(requestId ?? "");
            if (r == null || r.AllianceId != a.Id) return "That request is gone";
            if (r.PlayerId == playerId) return "That's your own request";
            if (r.Got >= r.Max) return "That request is complete";
            var k = db.GetAllianceClock(playerId);
            double wait = ClockWait(k.LastDonationUtc, DonateHours);
            if (wait > 0) return $"Next donation in {Wait(TimeSpan.FromSeconds(wait))}";
            if (!db.ShardsReady(r.PlayerId, r.Skill)) return "That request is gone";
            bool paid = r.Skill ? db.SpendSkillShards(playerId, r.Item, 1) != null : db.SpendShards(playerId, r.Item, 1).ok;
            if (!paid) return "You have no shards of that to spare";
            if (r.Skill) db.GrantSkillShards(r.PlayerId, r.Item, 1); else db.GrantShards(r.PlayerId, r.Item, 1);
            db.AddShardDonor(r.Id, playerId);
            db.SetAllianceClock(playerId, k with { LastDonationUtc = DateTime.UtcNow.ToString("O") });
            Pay(playerId, CoinsPerDonation, PointsPerDonation);
            Quest(a, "donations", 1);
            AddXp(a, XpPerHelp);
            if (r.Got + 1 >= r.Max) db.DeleteShardRequest(r.Id);
            return null;
        }
    }
}

sealed class AllianceHelpAskBody
{
    public string? kind { get; set; }
    public string? target { get; set; }
    public string? label { get; set; }
    public int maxHelps { get; set; }
}

sealed class AllianceShardAskBody
{
    public string? item { get; set; }
    public bool skill { get; set; }
}

sealed class AllianceRequestBody
{
    public string? id { get; set; }
}

sealed class HelpWireDto
{
    public string id { get; set; } = "";
    public string memberId { get; set; } = "";
    public string kind { get; set; } = "";
    public string target { get; set; } = "";
    public string label { get; set; } = "";
    public int helps { get; set; }
    public int maxHelps { get; set; }
    public List<string> helpers { get; set; } = [];
    public long created { get; set; }
}

sealed class ShardRequestWireDto
{
    public string id { get; set; } = "";
    public string memberId { get; set; } = "";
    public string item { get; set; } = "";
    public bool skill { get; set; }
    public int got { get; set; }
    public int max { get; set; }
    public List<string> donors { get; set; } = [];
    public long created { get; set; }
}
