sealed class WorldChatService
{
    readonly GameDatabase db;
    readonly ILogger<WorldChatService> log;

    public WorldChatService(GameDatabase db, ILogger<WorldChatService> log)
    {
        this.db = db;
        this.log = log;
    }

    public (bool ok, ShardChatMessageDto? msg, string? error) Send(string playerId, ShardChatSendRequest req)
    {
        string shard = string.IsNullOrWhiteSpace(req.shardId) ? GameDatabase.DefaultShardId : req.shardId.Trim();
        if (!TryChannel(req.channel, out var channel, out var parseErr))
            return (false, null, parseErr);
        string body = (req.text ?? "").Trim();
        if (body.Length == 0) return (false, null, "empty");
        if (body.Length > WorldChatRules.MaxBodyLength) return (false, null, "too_long");

        string tag = channel == ShardChatChannel.Alliance ? db.AllianceTagOf(playerId) : "";   // the server alliance, not the client's claim
        if (channel == ShardChatChannel.Alliance && string.IsNullOrEmpty(tag))
            return (false, null, "no_alliance");

        string name = string.IsNullOrWhiteSpace(req.senderName) ? playerId[..Math.Min(8, playerId.Length)] : req.senderName.Trim();
        if (name.Length > 40) name = name[..40];

        var at = DateTime.UtcNow;
        long id = db.InsertShardChat(shard, channel, tag, playerId, name, body, at);
        log.LogInformation("Chat {Channel} [{Tag}] {Player}: {Len} chars", channel, tag, playerId, body.Length);
        return (true, ToDto(id, playerId, name, body, at), null);
    }

    public ShardChatFeedDto Fetch(string playerId, string? shardId, string? channelName, string? allianceTag, long sinceId)
    {
        string shard = string.IsNullOrWhiteSpace(shardId) ? GameDatabase.DefaultShardId : shardId.Trim();
        if (!TryChannel(channelName, out var channel, out _))
            return new ShardChatFeedDto { messages = [] };
        string tag = channel == ShardChatChannel.Alliance ? db.AllianceTagOf(playerId) : "";
        if (channel == ShardChatChannel.Alliance && tag.Length == 0) return new ShardChatFeedDto { messages = [] };
        var rows = db.ListShardChat(shard, channel, tag, sinceId, WorldChatRules.FetchLimit);
        return new ShardChatFeedDto
        {
            messages = rows.Select(r => ToDto(r.Id, r.PlayerId, r.SenderName, r.Body,
                DateTime.Parse(r.CreatedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime())).ToList(),
        };
    }

    static bool TryChannel(string? name, out ShardChatChannel channel, out string? error)
    {
        channel = ShardChatChannel.Global;
        error = null;
        if (string.IsNullOrWhiteSpace(name)) return true;
        if (string.Equals(name, "global", StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(name, "alliance", StringComparison.OrdinalIgnoreCase))
        {
            channel = ShardChatChannel.Alliance;
            return true;
        }
        error = "bad_channel";
        return false;
    }

    static ShardChatMessageDto ToDto(long id, string playerId, string senderName, string body, DateTime at) => new()
    {
        id = id,
        playerId = playerId,
        senderName = senderName,
        text = body,
        createdUtc = at.ToString("O"),
    };
}

sealed class ShardChatSendRequest
{
    public string? shardId { get; set; }
    public string? channel { get; set; }
    public string? allianceTag { get; set; }
    public string? senderName { get; set; }
    public string? text { get; set; }
}

sealed class ShardChatFeedDto
{
    public List<ShardChatMessageDto> messages { get; set; } = [];
}

sealed class ShardChatMessageDto
{
    public long id { get; set; }
    public string playerId { get; set; } = "";
    public string senderName { get; set; } = "";
    public string text { get; set; } = "";
    public string createdUtc { get; set; } = "";
}