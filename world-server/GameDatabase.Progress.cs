using Microsoft.Data.Sqlite;

partial class GameDatabase
{
    void InitProgressSchema(SqliteConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS player_progress (
                player_id TEXT NOT NULL PRIMARY KEY,
                highest_cleared INTEGER NOT NULL DEFAULT -1,
                selected_level INTEGER NOT NULL DEFAULT 0,
                stars_json TEXT NOT NULL DEFAULT '{"levels":[],"chests":[]}',
                buildings_json TEXT NOT NULL DEFAULT '{}',
                research_json TEXT NOT NULL DEFAULT '{}',
                quests_json TEXT NOT NULL DEFAULT '{}'
            );
            """;
        cmd.ExecuteNonQuery();

        if (!ColumnExists(c, "players", "progress_seeded"))
        {
            using var alter = c.CreateCommand();
            alter.CommandText = "ALTER TABLE players ADD COLUMN progress_seeded INTEGER NOT NULL DEFAULT 0";
            alter.ExecuteNonQuery();
        }
    }

    public ProgressSnapshot? GetProgress(string playerId)
    {
        if (!PlayerProgressSeeded(playerId)) return null;
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT highest_cleared, selected_level, stars_json, buildings_json, research_json, quests_json
            FROM player_progress WHERE player_id = $id
            """;
        cmd.Parameters.AddWithValue("$id", playerId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new ProgressSnapshot(
            true,
            r.GetInt32(0),
            r.GetInt32(1),
            r.GetString(2),
            r.GetString(3),
            r.GetString(4),
            r.GetString(5));
    }

    bool PlayerProgressSeeded(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT progress_seeded FROM players WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", playerId);
        var o = cmd.ExecuteScalar();
        return o is long n && n != 0;
    }

    public (bool ok, ProgressSnapshot? snap, string? error) BootstrapProgress(string playerId, ProgressPush body)
    {
        if (!WalletReady(playerId)) return (false, null, "wallet_not_ready");
        if (PlayerProgressSeeded(playerId)) return (false, GetProgress(playerId), "already_seeded");
        WriteProgress(playerId, body, seed: true);
        return (true, GetProgress(playerId), null);
    }

    public (bool ok, ProgressSnapshot? snap) PushProgress(string playerId, ProgressPush body)
    {
        if (!PlayerProgressSeeded(playerId)) return (false, null);
        int? floor = GetProgress(playerId)?.HighestCleared;
        if (floor != null && body.HighestCleared < floor.Value)
            body = body with { HighestCleared = floor.Value };
        WriteProgress(playerId, body, seed: false);
        return (true, GetProgress(playerId));
    }

    void WriteProgress(string playerId, ProgressPush body, bool seed)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO player_progress (player_id, highest_cleared, selected_level, stars_json, buildings_json, research_json, quests_json)
            VALUES ($id, $hc, $sel, $stars, $bld, $res, $q)
            ON CONFLICT(player_id) DO UPDATE SET
                highest_cleared = excluded.highest_cleared,
                selected_level = excluded.selected_level,
                stars_json = excluded.stars_json,
                buildings_json = excluded.buildings_json,
                research_json = excluded.research_json,
                quests_json = excluded.quests_json;
            """;
        cmd.Parameters.AddWithValue("$id", playerId);
        cmd.Parameters.AddWithValue("$hc", body.HighestCleared);
        cmd.Parameters.AddWithValue("$sel", Math.Max(0, body.SelectedLevel));
        cmd.Parameters.AddWithValue("$stars", body.StarsJson ?? """{"levels":[],"chests":[]}""");
        cmd.Parameters.AddWithValue("$bld", body.BuildingsJson ?? "{}");
        cmd.Parameters.AddWithValue("$res", body.ResearchJson ?? "{}");
        cmd.Parameters.AddWithValue("$q", body.QuestsJson ?? "{}");
        cmd.ExecuteNonQuery();

        using var flag = c.CreateCommand();
        flag.Transaction = tx;
        flag.CommandText = "UPDATE players SET progress_seeded = 1, updated_utc = $utc WHERE id = $id";
        flag.Parameters.AddWithValue("$id", playerId);
        flag.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
        flag.ExecuteNonQuery();
        tx.Commit();
        log.LogInformation(seed ? "Progress bootstrapped for {PlayerId}" : "Progress saved for {PlayerId}", playerId);
    }

    public readonly record struct ProgressSnapshot(
        bool Seeded,
        int HighestCleared,
        int SelectedLevel,
        string StarsJson,
        string BuildingsJson,
        string ResearchJson,
        string QuestsJson);

    public sealed record ProgressPush(
        int HighestCleared,
        int SelectedLevel,
        string? StarsJson,
        string? BuildingsJson,
        string? ResearchJson,
        string? QuestsJson);
}