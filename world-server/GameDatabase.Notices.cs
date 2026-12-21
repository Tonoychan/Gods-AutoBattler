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
        // databases made before notices could carry a fight
        if (provider == GameDbProvider.Postgres || !ColumnExists(c, "world_notice", "replay_id"))
        {
            using var alter = c.CreateCommand();
            alter.CommandText = "ALTER TABLE world_notice ADD COLUMN " + (provider == GameDbProvider.Postgres ? "IF NOT EXISTS " : "") + "replay_id TEXT NOT NULL DEFAULT ''";
            alter.ExecuteNonQuery();
        }
    }

    /// <param name="replayId">The fight it is about: the game makes a battle report of it.</param>
    public void AddNotice(string playerId, string title, string body, string replayId = "")
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO world_notice (id, player_id, title, body, created_utc, replay_id) VALUES ($id, $p, $t, $b, $c, $r)";
        SetParam(cmd, "$id", Guid.NewGuid().ToString("N"));
        SetParam(cmd, "$p", playerId);
        SetParam(cmd, "$t", title);
        SetParam(cmd, "$b", body);
        SetParam(cmd, "$r", replayId);
        SetParam(cmd, "$c", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    /// <summary>The player's waiting notices, oldest first; they are deleted as they are handed over.</summary>
    public List<(string title, string body, string createdUtc, string replayId)> TakeNotices(string playerId)
    {
        using var c = Open();
        var list = new List<(string, string, string, string)>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT title, body, created_utc, replay_id FROM world_notice WHERE player_id = $p ORDER BY created_utc";
            SetParam(cmd, "$p", playerId);
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add((r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3)));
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
