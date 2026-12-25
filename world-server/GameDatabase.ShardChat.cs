using System.Data.Common;

partial class GameDatabase
{
    void InitShardChatSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = $$"""
            CREATE TABLE IF NOT EXISTS shard_chat (
                id {{(provider == GameDbProvider.Postgres ? "BIGSERIAL PRIMARY KEY" : "INTEGER PRIMARY KEY AUTOINCREMENT")}},
                shard_id TEXT NOT NULL,
                channel INTEGER NOT NULL,
                alliance_tag TEXT NOT NULL DEFAULT '',
                player_id TEXT NOT NULL,
                sender_name TEXT NOT NULL DEFAULT '',
                body TEXT NOT NULL,
                created_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_shard_chat_feed
                ON shard_chat(shard_id, channel, alliance_tag, id);
            """;
        cmd.ExecuteNonQuery();
    }

    public long InsertShardChat(string shardId, ShardChatChannel channel, string allianceTag, string playerId, string senderName, string body, DateTime createdUtc)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            INSERT INTO shard_chat (shard_id, channel, alliance_tag, player_id, sender_name, body, created_utc)
            VALUES ($sh, $ch, $tag, $pid, $nm, $body, $ts)
            RETURNING id;
            """;
        SetParam(cmd, "$sh", shardId);
        SetParam(cmd, "$ch", (int)channel);
        SetParam(cmd, "$tag", allianceTag ?? "");
        SetParam(cmd, "$pid", playerId);
        SetParam(cmd, "$nm", senderName ?? "");
        SetParam(cmd, "$body", body);
        SetParam(cmd, "$ts", createdUtc.ToString("O"));
        var id = Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);
        TrimShardChat(c, shardId, channel, allianceTag ?? "");
        return id;
    }

    void TrimShardChat(DbConnection c, string shardId, ShardChatChannel channel, string allianceTag)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            DELETE FROM shard_chat WHERE id NOT IN (
                SELECT id FROM shard_chat
                WHERE shard_id = $sh AND channel = $ch AND alliance_tag = $tag
                ORDER BY id DESC LIMIT $keep
            ) AND shard_id = $sh AND channel = $ch AND alliance_tag = $tag;
            """;
        SetParam(cmd, "$sh", shardId);
        SetParam(cmd, "$ch", (int)channel);
        SetParam(cmd, "$tag", allianceTag);
        SetParam(cmd, "$keep", WorldChatRules.KeepPerChannel);
        cmd.ExecuteNonQuery();
    }

    public List<ShardChatRow> ListShardChat(string shardId, ShardChatChannel channel, string allianceTag, long sinceId, int limit)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        // a device starting from nothing (since 0) gets the newest lines, not the channel's oldest; later it asks for what follows
        cmd.CommandText = sinceId <= 0
            ? """
            SELECT * FROM (SELECT id, player_id, sender_name, body, created_utc FROM shard_chat
                WHERE shard_id = $sh AND channel = $ch AND alliance_tag = $tag AND id > $since ORDER BY id DESC LIMIT $lim) newest
            ORDER BY id ASC
            """
            : """
            SELECT id, player_id, sender_name, body, created_utc
            FROM shard_chat
            WHERE shard_id = $sh AND channel = $ch AND alliance_tag = $tag AND id > $since
            ORDER BY id ASC
            LIMIT $lim
            """;
        SetParam(cmd, "$sh", shardId);
        SetParam(cmd, "$ch", (int)channel);
        SetParam(cmd, "$tag", allianceTag ?? "");
        SetParam(cmd, "$since", sinceId);
        SetParam(cmd, "$lim", Math.Clamp(limit, 1, WorldChatRules.FetchLimit));
        var list = new List<ShardChatRow>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new ShardChatRow(
                r.GetInt64(0),
                r.GetString(1),
                r.GetString(2),
                r.GetString(3),
                r.GetString(4)));
        }
        return list;
    }
}

public enum ShardChatChannel { Global = 0, Alliance = 1 }

public sealed record ShardChatRow(long Id, string PlayerId, string SenderName, string Body, string CreatedUtc);