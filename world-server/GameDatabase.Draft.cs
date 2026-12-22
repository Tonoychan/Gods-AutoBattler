using System.Data.Common;

/// <summary>The one run a player has going in Kurukshetra Draft (KurukshetraDraft.cs) or the Relic Labyrinth (RelicLabyrinth.cs), and drafted
/// teams as they stood at each record, for others to fight.</summary>
partial class GameDatabase
{
    void InitDraftSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS draft_run (
                player_id TEXT NOT NULL PRIMARY KEY,
                run_key TEXT NOT NULL,
                run_name TEXT NOT NULL,
                ends_utc TEXT NOT NULL,
                version INTEGER NOT NULL DEFAULT 0,
                state_json TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS labyrinth_run (
                player_id TEXT NOT NULL PRIMARY KEY,
                run_key TEXT NOT NULL,
                run_name TEXT NOT NULL,
                ends_utc TEXT NOT NULL,
                version INTEGER NOT NULL DEFAULT 0,
                state_json TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS draft_team (
                run_key TEXT NOT NULL,
                player_id TEXT NOT NULL,
                wins INTEGER NOT NULL,
                losses INTEGER NOT NULL,
                team_json TEXT NOT NULL,
                PRIMARY KEY (run_key, wins, losses, player_id)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public const string DraftRuns = "draft_run", LabyrinthRuns = "labyrinth_run";

    public DraftRow? Draft(string playerId, string table = DraftRuns) => EventQuery($"SELECT run_key, run_name, ends_utc, version, state_json FROM {table} WHERE player_id = $p",
        r => new DraftRow(r.GetString(0), r.GetString(1), ParseUtc(r.GetString(2)), r.GetInt32(3), r.GetString(4)), ("$p", playerId)).FirstOrDefault();

    /// <summary>False when the player already has a run.</summary>
    public bool StartDraft(string playerId, EventRun run, string stateJson, string table = DraftRuns) => EventExec(
        InsertOrIgnore(table, "player_id, run_key, run_name, ends_utc, state_json", "$p, $r, $n, $e, $s"),
        ("$p", playerId), ("$r", run.Key), ("$n", run.Name), ("$e", run.End.ToString("O")), ("$s", stateJson)) == 1;

    /// <summary>Saves the next state of a run; false when something else changed it since it was read.</summary>
    public bool SaveDraft(string playerId, int version, string stateJson, string table = DraftRuns) => EventExec(
        $"UPDATE {table} SET state_json = $s, version = version + 1 WHERE player_id = $p AND version = $v", ("$s", stateJson), ("$p", playerId), ("$v", version)) == 1;

    /// <summary>True once: the run is gone and may be paid.</summary>
    public bool EndDraft(string playerId, int version, string table = DraftRuns) => EventExec($"DELETE FROM {table} WHERE player_id = $p AND version = $v", ("$p", playerId), ("$v", version)) == 1;

    /// <summary>Keeps the team that fights at a record; a player's newest one counts.</summary>
    public void KeepDraftTeam(string runKey, string playerId, int wins, int losses, string teamJson) => EventExec("""
        INSERT INTO draft_team (run_key, player_id, wins, losses, team_json) VALUES ($r, $p, $w, $l, $t)
        ON CONFLICT (run_key, wins, losses, player_id) DO UPDATE SET team_json = excluded.team_json
        """, ("$r", runKey), ("$p", playerId), ("$w", wins), ("$l", losses), ("$t", teamJson));

    /// <summary>Teams of others with this record, in no order.</summary>
    public List<(string player, string teamJson)> DraftTeams(string runKey, string playerId, int wins, int losses, int limit) => EventQuery(
        $"SELECT player_id, team_json FROM draft_team WHERE run_key = $r AND wins = $w AND losses = $l AND player_id <> $p ORDER BY RANDOM() LIMIT {limit}",
        r => (r.GetString(0), r.GetString(1)), ("$r", runKey), ("$w", wins), ("$l", losses), ("$p", playerId));

    /// <summary>Development: the run's end is now, or the player never drafted.</summary>
    public void EndDrafts(string runKey, DateTime now, string table = DraftRuns) => EventExec($"UPDATE {table} SET ends_utc = $n WHERE run_key = $r AND ends_utc > $n", ("$n", now.ToString("O")), ("$r", runKey));
    public void ForgetDraft(string playerId, string table = DraftRuns) => EventExec($"DELETE FROM {table} WHERE player_id = $p", ("$p", playerId));
}
