using System.Globalization;
using System.Text.Json;

/// <summary>One run of an event: this week's Power Surge. Its key marks everything stored for it (scores, claims) in the kingdom of the request.</summary>
sealed record EventRun(string Id, string Type, string Name, DateTime Start, DateTime End, JsonElement Config)
{
    public string Key => SharedKey + Kingdom.KeyPart;
    /// <summary>The same for every kingdom: only for what kingdoms do together (KingdomWar.cs).</summary>
    public string SharedKey => $"{Id}@{Start:yyyyMMddHHmm}";
    public bool ActiveAt(DateTime at) => Start <= at && at < End;
}

/// <summary>
/// When events run (Docs/Events.md, F1): the blueprint's <c>events.schedule[]</c>, times in UTC. An entry has
/// id, type, name, config and either startUtc + endUtc, or repeat "weekly" (startDay "Mon") / "monthly" (startDay 1-28)
/// with startTime "00:00" and days. A weekly entry with weeks [1, 3] runs only in those weeks of a round of four (see <see cref="Round"/>), up to 28 days long. An entry that can't be read is left out and logged once a blueprint version.
/// </summary>
static class EventSchedule
{
    public const int AheadDays = 7;
    /// <summary>The Monday a week 1 began: the event plan's four weeks go round from here (Docs/Events.md).</summary>
    static readonly DateTime Round = new(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc);

    // shortcut: debug starts and ends are forgotten when the server restarts; store them if a test ever needs longer
    static readonly Dictionary<string, (DateTime start, DateTime end)> Forced = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Testers' server (AllEventsOpen): every entry runs all of each week, Monday to Monday, whatever its timetable says.</summary>
    public static bool AllOpen;
    static int loggedVersion = -1;

    /// <summary>What a kingdom at war changes in its schedule (KingdomWar.Change), set at startup.</summary>
    public static Func<List<EventRun>, DateTime, List<EventRun>>? War;

    /// <summary>The kingdom's runs that are on now or start within <see cref="AheadDays"/>, the soonest first.</summary>
    public static List<EventRun> Runs(DateTime now, ILogger? log = null) => Scheduled(now, log) is var list && War != null ? War(list, now) : list;

    /// <summary>As the blueprint has them, for every kingdom.</summary>
    public static List<EventRun> Scheduled(DateTime now, ILogger? log = null)
    {
        var list = new List<EventRun>();
        if (Blueprint.Root is not { } root || !root.TryGetProperty("events", out var ev) || ev.ValueKind != JsonValueKind.Object
            || !ev.TryGetProperty("schedule", out var schedule) || schedule.ValueKind != JsonValueKind.Array) return list;
        bool tell = log != null && loggedVersion != Blueprint.Version;
        loggedVersion = Blueprint.Version;
        foreach (var e in schedule.EnumerateArray())
        {
            string id = Text(e, "id"), type = Text(e, "type");
            if (id.Length == 0 || type.Length == 0 || Times(e, id, now) is not { } times)
            {
                if (tell) log!.LogWarning("Event schedule: entry '{Id}' can't be read, left out", id);
                continue;
            }
            foreach (var (start, end) in times)
                if (end > now && start <= now.AddDays(AheadDays))
                    list.Add(new EventRun(id, type, Text(e, "name") is { Length: > 0 } n ? n : id, start, end, e.TryGetProperty("config", out var c) ? c : default));
        }
        return list.OrderBy(r => r.Start).ThenBy(r => r.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>Every entry's id.</summary>
    public static List<string> Ids() =>
        Blueprint.Root is { } root && root.TryGetProperty("events", out var ev) && ev.ValueKind == JsonValueKind.Object && ev.TryGetProperty("schedule", out var s) && s.ValueKind == JsonValueKind.Array
            ? s.EnumerateArray().Select(e => Text(e, "id")).Where(id => id.Length > 0).ToList() : [];

    /// <summary>The ids of the entries of a type.</summary>
    public static List<string> Entries(string type) =>
        Blueprint.Root is { } root && root.TryGetProperty("events", out var ev) && ev.ValueKind == JsonValueKind.Object && ev.TryGetProperty("schedule", out var s) && s.ValueKind == JsonValueKind.Array
            ? s.EnumerateArray().Where(e => Text(e, "type") == type).Select(e => Text(e, "id")).Where(id => id.Length > 0).ToList() : [];

    /// <summary>The running event of a type, or null.</summary>
    public static EventRun? Active(string type, DateTime now) => Runs(now).FirstOrDefault(r => r.Type == type && r.ActiveAt(now));

    /// <summary>Development: starts a scheduled event now for some days, ends it now, or (reset) follows the schedule again.</summary>
    public static string? Force(string id, string action, float days, DateTime now)
    {
        lock (Forced)
        {
            if (action == "reset") { Forced.Remove(id); return null; }
            if (action == "start") { Forced[id] = (Minute(now), now.AddDays(days > 0 ? days : 1)); return Runs(now).Any(r => r.Id == id) ? null : "unknown_event"; }
            if (action != "end") return "unknown_action";
            if (Runs(now).FirstOrDefault(r => r.Id == id && r.ActiveAt(now)) is not { } run) return "not_running";
            Forced[id] = (run.Start, now);
            return null;
        }
    }

    static DateTime Minute(DateTime t) => new(t.Ticks - t.Ticks % TimeSpan.TicksPerMinute, DateTimeKind.Utc);

    /// <summary>The runs around now, or null when the entry's times can't be read.</summary>
    static List<(DateTime, DateTime)>? Times(JsonElement e, string id, DateTime now)
    {
        lock (Forced) if (Forced.TryGetValue(id, out var f)) return [f];
        if (AllOpen)
        {
            var monday = now.Date.AddDays(-(((int)now.DayOfWeek + 6) % 7));
            return [(DateTime.SpecifyKind(monday, DateTimeKind.Utc), DateTime.SpecifyKind(monday.AddDays(7), DateTimeKind.Utc))];
        }
        string repeat = Text(e, "repeat");
        if (repeat.Length == 0)
            return Date(Text(e, "startUtc")) is { } s && Date(Text(e, "endUtc")) is { } t && t > s ? [(s, t)] : null;

        if (!TimeSpan.TryParseExact(Text(e, "startTime") is { Length: > 0 } st ? st : "00:00", "hh\\:mm", CultureInfo.InvariantCulture, out var time)) return null;
        if (!e.TryGetProperty("days", out var d) || d.ValueKind != JsonValueKind.Number || d.GetSingle() is not (> 0 and var days)) return null;
        if (repeat == "weekly")
        {
            var weeks = new List<int>();
            if (e.TryGetProperty("weeks", out var w))
            {
                if (w.ValueKind != JsonValueKind.Array || w.GetArrayLength() == 0) return null;
                foreach (var x in w.EnumerateArray())
                    if (x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out int n) && n is >= 1 and <= 4) weeks.Add(n); else return null;
            }
            if (days > (weeks.Count > 0 ? 28 : 7) || Array.FindIndex(CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedDayNames, x => x.Equals(Text(e, "startDay"), StringComparison.OrdinalIgnoreCase)) is not (>= 0 and var day)) return null;
            if (weeks.Count > 0)
            {
                var round = Round.AddDays(28 * Math.Floor((now - Round).TotalDays / 28));   // the four weeks now is in
                return (from r in new[] { -1, 0, 1 } from n in weeks.Order()
                        let start = round.AddDays(28 * r + 7 * (n - 1) + (day + 6) % 7) + time
                        select (start, start.AddDays(days))).ToList();
            }
            var first = now.Date.AddDays(-(((int)now.DayOfWeek - day + 7) % 7)) + time;
            if (first > now) first = first.AddDays(-7);
            return [(first, first.AddDays(days)), (first.AddDays(7), first.AddDays(7 + days))];
        }
        if (repeat == "monthly")
        {
            if (days > 28 || !e.TryGetProperty("startDay", out var dm) || dm.ValueKind != JsonValueKind.Number || dm.GetInt32() is not (>= 1 and <= 28 and var day)) return null;
            var first = new DateTime(now.Year, now.Month, day, 0, 0, 0, DateTimeKind.Utc) + time;
            if (first > now) first = first.AddMonths(-1);
            return [(first, first.AddDays(days)), (first.AddMonths(1), first.AddMonths(1).AddDays(days))];
        }
        return null;
    }

    static DateTime? Date(string s) =>
        DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d) ? d : null;

    static string Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : "";
}

sealed record EventDebugBody(string? id, string? action, float days);
