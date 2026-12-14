using System.Data.Common;

/// <summary>Short messages waiting for a player (e.g. "your castle was scouted"); the next /world/tick hands them over once.</summary>
partial class GameDatabase
{
    void InitNoticeSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS world_notice (
                id TEXT NOT NULL PRIMARY KEY,
                player_id TEXT NOT NULL,
                title TEXT NOT NULL,
                body TEXT NOT NULL,
                created_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_world_notice_player ON world_notice(player_id);
            """;
        cmd.ExecuteNonQuery();
    }

    public void AddNotice(string playerId, string title, string body)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO world_notice (id, player_id, title, body, created_utc) VALUES ($id, $p, $t, $b, $c)";
        SetParam(cmd, "$id", Guid.NewGuid().ToString("N"));
        SetParam(cmd, "$p", playerId);
        SetParam(cmd, "$t", title);
        SetParam(cmd, "$b", body);
        SetParam(cmd, "$c", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    /// <summary>The player's waiting notices, oldest first; they are deleted as they are handed over.</summary>
    public List<(string title, string body, string createdUtc)> TakeNotices(string playerId)
    {
        using var c = Open();
        var list = new List<(string, string, string)>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT title, body, created_utc FROM world_notice WHERE player_id = $p ORDER BY created_utc";
            SetParam(cmd, "$p", playerId);
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add((r.GetString(0), r.GetString(1), r.GetString(2)));
        }
        if (list.Count > 0)
        {
            using var del = c.CreateCommand();
            del.CommandText = "DELETE FROM world_notice WHERE player_id = $p";
            SetParam(del, "$p", playerId);
            del.ExecuteNonQuery();
        }
        return list;
    }
}
