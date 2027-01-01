using System.Data.Common;

/// <summary>One-to-one messages between real players (any kingdom).</summary>
partial class GameDatabase
{
    void InitPrivateChatSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = $$"""
            CREATE TABLE IF NOT EXISTS private_chat (
                id {{(provider == GameDbProvider.Postgres ? "BIGSERIAL PRIMARY KEY" : "INTEGER PRIMARY KEY AUTOINCREMENT")}},
                from_id TEXT NOT NULL,
                to_id TEXT NOT NULL,
                from_name TEXT NOT NULL DEFAULT '',
                to_name TEXT NOT NULL DEFAULT '',
                body TEXT NOT NULL,
                created_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_private_chat_to ON private_chat(to_id, id);
            CREATE INDEX IF NOT EXISTS idx_private_chat_from ON private_chat(from_id, id);
            """;
        cmd.ExecuteNonQuery();
    }

    public bool PlayerExists(string playerId) =>
        EventQuery("SELECT 1 FROM players WHERE id = $p", r => 1, ("$p", playerId)).Count > 0;

    public long InsertPrivateChat(string fromId, string toId, string fromName, string toName, string body, DateTime createdUtc)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            INSERT INTO private_chat (from_id, to_id, from_name, to_name, body, created_utc)
            VALUES ($f, $t, $fn, $tn, $body, $ts)
            RETURNING id;
            """;
        SetParam(cmd, "$f", fromId);
        SetParam(cmd, "$t", toId);
        SetParam(cmd, "$fn", fromName);
        SetParam(cmd, "$tn", toName);
        SetParam(cmd, "$body", body);
        SetParam(cmd, "$ts", createdUtc.ToString("O"));
        long id = Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);
        TrimPrivateChat(c, fromId, toId);
        return id;
    }

    /// <summary>Keeps the newest lines of one conversation (both directions).</summary>
    void TrimPrivateChat(DbConnection c, string a, string b)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            DELETE FROM private_chat WHERE id NOT IN (
                SELECT id FROM private_chat
                WHERE (from_id = $a AND to_id = $b) OR (from_id = $b AND to_id = $a)
                ORDER BY id DESC LIMIT $keep
            ) AND ((from_id = $a AND to_id = $b) OR (from_id = $b AND to_id = $a));
            """;
        SetParam(cmd, "$a", a);
        SetParam(cmd, "$b", b);
        SetParam(cmd, "$keep", PrivateChatRules.KeepPerConversation);
        cmd.ExecuteNonQuery();
    }

    /// <summary>The player's messages (sent and received) after sinceId; from nothing (0) the newest ones.</summary>
    public List<PrivateChatRow> ListPrivateChat(string playerId, long sinceId, int limit)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        const string cols = "id, from_id, to_id, from_name, to_name, body, created_utc";
        cmd.CommandText = sinceId <= 0
            ? $"SELECT * FROM (SELECT {cols} FROM private_chat WHERE (from_id = $p OR to_id = $p) ORDER BY id DESC LIMIT $lim) newest ORDER BY id ASC"
            : $"SELECT {cols} FROM private_chat WHERE (from_id = $p OR to_id = $p) AND id > $since ORDER BY id ASC LIMIT $lim";
        SetParam(cmd, "$p", playerId);
        SetParam(cmd, "$since", sinceId);
        SetParam(cmd, "$lim", Math.Clamp(limit, 1, PrivateChatRules.FetchLimit));
        var list = new List<PrivateChatRow>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(new PrivateChatRow(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6)));
        return list;
    }
}

public sealed record PrivateChatRow(long Id, string FromId, string ToId, string FromName, string ToName, string Body, string CreatedUtc);
