/// <summary>Private chat limits.</summary>
static class PrivateChatRules
{
    public const int MaxBodyLength = 280;
    public const int FetchLimit = 100;
    public const int KeepPerConversation = 200;
    /// <summary>The map shows real players' castles as this + player id; the game may send either form.</summary>
    public const string CastlePrefix = WorldCastleFightService.PlayerCastlePrefix;
}

/// <summary>One-to-one chat between real players. The game polls its messages and groups them by the other player.</summary>
sealed class WorldPrivateChatService
{
    readonly GameDatabase db;
    readonly ILogger<WorldPrivateChatService> log;

    public WorldPrivateChatService(GameDatabase db, ILogger<WorldPrivateChatService> log)
    {
        this.db = db;
        this.log = log;
    }

    public (PrivateChatMessageDto? msg, string? error) Send(string playerId, PrivateChatSendRequest req)
    {
        string to = (req.to ?? "").Trim();
        if (to.StartsWith(PrivateChatRules.CastlePrefix)) to = to[PrivateChatRules.CastlePrefix.Length..];
        if (to.Length == 0 || to == playerId) return (null, "bad_recipient");
        if (!db.PlayerExists(to)) return (null, "no_player");
        string body = (req.text ?? "").Trim();
        if (body.Length == 0) return (null, "empty");
        if (body.Length > PrivateChatRules.MaxBodyLength) return (null, "too_long");

        string fromName = string.IsNullOrWhiteSpace(req.senderName) ? db.PlayerName(playerId) : req.senderName.Trim();
        if (fromName.Length > 40) fromName = fromName[..40];
        string toName = db.PlayerName(to);
        var at = DateTime.UtcNow;
        long id = db.InsertPrivateChat(playerId, to, fromName, toName, body, at);
        log.LogInformation("Private chat {From} -> {To}: {Len} chars", playerId, to, body.Length);
        return (ToDto(new PrivateChatRow(id, playerId, to, fromName, toName, body, at.ToString("O"))), null);
    }

    public PrivateChatFeedDto Fetch(string playerId, long sinceId) => new()
    {
        messages = db.ListPrivateChat(playerId, sinceId, PrivateChatRules.FetchLimit).Select(ToDto).ToList(),
    };

    static PrivateChatMessageDto ToDto(PrivateChatRow r) => new()
    {
        id = r.Id, fromId = r.FromId, toId = r.ToId, fromName = r.FromName, toName = r.ToName, text = r.Body, createdUtc = r.CreatedUtc,
    };
}

sealed class PrivateChatSendRequest
{
    public string? to { get; set; }
    public string? senderName { get; set; }
    public string? text { get; set; }
}

sealed class PrivateChatFeedDto
{
    public List<PrivateChatMessageDto> messages { get; set; } = [];
}

sealed class PrivateChatMessageDto
{
    public long id { get; set; }
    public string fromId { get; set; } = "";
    public string toId { get; set; } = "";
    public string fromName { get; set; } = "";
    public string toName { get; set; } = "";
    public string text { get; set; } = "";
    public string createdUtc { get; set; } = "";
}
