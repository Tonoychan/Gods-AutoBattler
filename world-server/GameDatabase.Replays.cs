using System.Data.Common;
using System.Text.Json;
using BattleSim;

/// <summary>Fights kept so they can be watched again (MatchRecord JSON), as long as mail is: 30 days.</summary>
partial class GameDatabase
{
    const int ReplayDays = 30;

    void InitReplaySchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS fight_replay (
                id TEXT NOT NULL PRIMARY KEY,
                player_id TEXT NOT NULL,
                created_utc TEXT NOT NULL,
                record_json TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_fight_replay_player ON fight_replay(player_id, created_utc);
            """;
        cmd.ExecuteNonQuery();
    }

    /// <summary>Keeps a fight; returns its id for the player's report.</summary>
    public string SaveReplay(string playerId, MatchRecord record, string title, string leftName, string rightName)
    {
        record.title = title;
        record.leftName = leftName;
        record.rightName = rightName;
        string id = "f" + Guid.NewGuid().ToString("N");
        Exec("DELETE FROM fight_replay WHERE player_id = $p AND created_utc < $old", ("$p", playerId), ("$old", DateTime.UtcNow.AddDays(-ReplayDays).ToString("O")));
        Exec("INSERT INTO fight_replay (id, player_id, created_utc, record_json) VALUES ($id, $p, $u, $j)",
            ("$id", id), ("$p", playerId), ("$u", DateTime.UtcNow.ToString("O")), ("$j", JsonSerializer.Serialize(record)));
        return id;
    }

    public string PlayerName(string playerId) => GetPlayerCastle(playerId)?.Name is { Length: > 0 } n ? n : "Player";

    /// <summary>A kept fight's JSON. Whoever has the id may watch it: ids can't be guessed, and a report can be shared.</summary>
    public string? GetReplay(string id) =>
        Query("SELECT record_json FROM fight_replay WHERE id = $id", r => r.GetString(0), ("$id", id)).FirstOrDefault();
}
