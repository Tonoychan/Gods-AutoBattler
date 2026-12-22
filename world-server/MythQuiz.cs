using System.Text.Json;

sealed record QuizQuestion(string text, List<string> answers, int correct, string heroId, string fact);
/// <summary>events.quiz in the blueprint; a part left out: server/myth-quiz.json and the built-in rewards.</summary>
sealed record QuizConfig(List<QuizQuestion>? questions, List<EventReward>? right, List<EventReward>? wrong);

/// <summary>
/// Myth Quiz (event 34): one question a day, the same for everyone, one try. The right answer and the fact leave the server
/// only after the player has answered.
/// </summary>
sealed class MythQuiz(GameDatabase db, EventBoards boards, IConfiguration config, ILogger<MythQuiz> log)
{
    public const string Type = "mythQuiz";
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    static readonly List<EventReward> Right = [new("tokens", 40), new("gems", 10)], Wrong = [new("tokens", 10)];
    List<QuizQuestion>? builtIn;

    static bool Good(QuizQuestion? q) => q is { text.Length: > 0, answers.Count: 4 } && q.correct is >= 0 and < 4;

    List<QuizQuestion> BuiltIn()
    {
        if (builtIn != null) return builtIn;
        string path = Path.GetFullPath(config["Quiz:DataPath"] ?? "../server/myth-quiz.json");
        try { builtIn = JsonSerializer.Deserialize<QuizConfig>(File.ReadAllText(path), Json)?.questions?.Where(Good).ToList() ?? []; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { builtIn = []; log.LogWarning("Myth Quiz questions not read from {Path}: {Error}", path, e.Message); }
        return builtIn;
    }

    (List<QuizQuestion> questions, List<EventReward> right, List<EventReward> wrong) Config()
    {
        QuizConfig? c = null;
        if (Blueprint.Root is { } root && root.TryGetProperty("events", out var ev) && ev.ValueKind == JsonValueKind.Object && ev.TryGetProperty("quiz", out var quiz))
            try { c = quiz.Deserialize<QuizConfig>(Json); }
            catch (JsonException e) { log.LogWarning("events.quiz not read, the built-in quiz is used: {Error}", e.Message); }
        var mine = c?.questions?.Where(Good).ToList();
        return (mine is { Count: > 0 } ? mine : BuiltIn(), c?.right is { Count: > 0 } ? c.right : Right, c?.wrong is { Count: > 0 } ? c.wrong : Wrong);
    }

    static string Key(DateTime now) => "mythquiz@" + now.ToString("yyyyMMdd");
    static QuizQuestion Today(List<QuizQuestion> q, DateTime now) => q[(int)((now.Date - DateTime.UnixEpoch).TotalDays % q.Count)];

    /// <summary>What the player answered today, or null.</summary>
    int? Answered(string playerId, DateTime now) =>
        db.EventClaims(Key(now), playerId).FirstOrDefault(c => c.StartsWith("choice:")) is { } c ? c[^1] - '0' : null;

    /// <summary>Today's question, or null while the quiz doesn't run.</summary>
    public object? State(string playerId, DateTime now)
    {
        if (EventSchedule.Active(Type, now) == null) return null;
        var c = Config();
        if (c.questions.Count == 0) return null;
        var q = Today(c.questions, now);
        int? choice = Answered(playerId, now);
        bool done = choice != null;
        return new
        {
            q.text, q.answers, answered = done, choice = choice ?? -1, correct = done ? q.correct : -1, fact = done ? q.fact : "", heroId = done ? q.heroId : "",
            c.right, c.wrong, nextUtc = now.Date.AddDays(1).ToString("O"),
        };
    }

    public (List<EventReward>? given, string? error) Answer(string playerId, int choice, DateTime now)
    {
        if (EventSchedule.Active(Type, now) == null) return (null, "The Myth Quiz is over");
        if (choice is < 0 or > 3) return (null, "No such answer");
        var c = Config();
        if (c.questions.Count == 0) return (null, "No question today");
        if (!db.TryEventClaim(Key(now), playerId, "answered")) return (null, "You already answered today");   // one try, also with two phones
        db.TryEventClaim(Key(now), playerId, "choice:" + choice);
        return (boards.Give(playerId, choice == Today(c.questions, now).correct ? c.right : c.wrong), null);
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, DateTime now) =>
        Answered(playerId, now) == null ? ("Today's question is open", 0, 0, 1) : ("Answered. A new question tomorrow", 0, 0, 0);

    /// <summary>Development: forget today's answer.</summary>
    public void Forget(string playerId, DateTime now) => db.ForgetEventClaims(Key(now), playerId);
}

sealed record QuizAnswerBody(int choice);
