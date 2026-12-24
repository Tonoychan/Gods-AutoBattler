using System.Data.Common;

sealed record WarBattle(string Id, string RunKey, int Battle, DateTime Starts, string A, string B, string InfoJson, string StateJson, bool Done);

/// <summary>Samudra Manthan (SamudraManthan.cs): who joined a battle, their votes on its time, the time that was set, and the battles.</summary>
partial class GameDatabase
{
    void InitManthanSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS war_signup (
                run_key TEXT NOT NULL,
                battle INTEGER NOT NULL,
                player_id TEXT NOT NULL,
                alliance_id TEXT NOT NULL,
                power INTEGER NOT NULL,
                PRIMARY KEY (run_key, battle, player_id)
            );
            CREATE TABLE IF NOT EXISTS war_vote (
                run_key TEXT NOT NULL,
                battle INTEGER NOT NULL,
                player_id TEXT NOT NULL,
                alliance_id TEXT NOT NULL,
                slot INTEGER NOT NULL,
                PRIMARY KEY (run_key, battle, player_id)
            );
            CREATE TABLE IF NOT EXISTS war_time (
                run_key TEXT NOT NULL,
                battle INTEGER NOT NULL,
                alliance_id TEXT NOT NULL,
                slot INTEGER NOT NULL,
                set_by TEXT NOT NULL,
                PRIMARY KEY (run_key, battle, alliance_id)
            );
            CREATE TABLE IF NOT EXISTS war_battle (
                id TEXT NOT NULL PRIMARY KEY,
                run_key TEXT NOT NULL,
                battle INTEGER NOT NULL,
                starts_utc TEXT NOT NULL,
                side_a TEXT NOT NULL,
                side_b TEXT NOT NULL,
                info_json TEXT NOT NULL,
                state_json TEXT NOT NULL,
                done INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS war_seat (
                battle_id TEXT NOT NULL,
                player_id TEXT NOT NULL,
                paid INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (battle_id, player_id)
            );
            CREATE TABLE IF NOT EXISTS war_paired (
                run_key TEXT NOT NULL,
                battle INTEGER NOT NULL,
                PRIMARY KEY (run_key, battle)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public void JoinWar(string runKey, int battle, string playerId, string allianceId, int power) => EventExec("""
        INSERT INTO war_signup (run_key, battle, player_id, alliance_id, power) VALUES ($r, $b, $p, $a, $w)
        ON CONFLICT (run_key, battle, player_id) DO UPDATE SET alliance_id = excluded.alliance_id, power = excluded.power
        """, ("$r", runKey), ("$b", battle), ("$p", playerId), ("$a", allianceId), ("$w", power));
    public void LeaveWar(string runKey, int battle, string playerId) => EventExec("DELETE FROM war_signup WHERE run_key = $r AND battle = $b AND player_id = $p", ("$r", runKey), ("$b", battle), ("$p", playerId));
    /// <summary>Everybody who joined a battle, the strongest first.</summary>
    public List<(string player, string alliance, int power)> WarSignups(string runKey, int battle) => EventQuery(
        "SELECT player_id, alliance_id, power FROM war_signup WHERE run_key = $r AND battle = $b ORDER BY power DESC, player_id", r => (r.GetString(0), r.GetString(1), r.GetInt32(2)), ("$r", runKey), ("$b", battle));

    public void VoteWar(string runKey, int battle, string playerId, string allianceId, int slot) => EventExec("""
        INSERT INTO war_vote (run_key, battle, player_id, alliance_id, slot) VALUES ($r, $b, $p, $a, $s)
        ON CONFLICT (run_key, battle, player_id) DO UPDATE SET alliance_id = excluded.alliance_id, slot = excluded.slot
        """, ("$r", runKey), ("$b", battle), ("$p", playerId), ("$a", allianceId), ("$s", slot));
    public List<(string player, string alliance, int slot)> WarVotes(string runKey, int battle) => EventQuery(
        "SELECT player_id, alliance_id, slot FROM war_vote WHERE run_key = $r AND battle = $b", r => (r.GetString(0), r.GetString(1), r.GetInt32(2)), ("$r", runKey), ("$b", battle));

    public void SetWarTime(string runKey, int battle, string allianceId, int slot, string by) => EventExec("""
        INSERT INTO war_time (run_key, battle, alliance_id, slot, set_by) VALUES ($r, $b, $a, $s, $n)
        ON CONFLICT (run_key, battle, alliance_id) DO UPDATE SET slot = excluded.slot, set_by = excluded.set_by
        """, ("$r", runKey), ("$b", battle), ("$a", allianceId), ("$s", slot), ("$n", by));
    public (int slot, string by)? WarTime(string runKey, int battle, string allianceId) => EventQuery(
        "SELECT slot, set_by FROM war_time WHERE run_key = $r AND battle = $b AND alliance_id = $a", r => ((int, string)?)(r.GetInt32(0), r.GetString(1)), ("$r", runKey), ("$b", battle), ("$a", allianceId)).FirstOrDefault();

    public bool WarPaired(string runKey, int battle) => EventQuery("SELECT 1 FROM war_paired WHERE run_key = $r AND battle = $b", r => 1, ("$r", runKey), ("$b", battle)).Count > 0;
    public void SetWarPaired(string runKey, int battle) => EventExec(InsertOrIgnore("war_paired", "run_key, battle", "$r, $b"), ("$r", runKey), ("$b", battle));

    public void AddWarBattle(WarBattle w, IEnumerable<string> players)
    {
        EventExec(InsertOrIgnore("war_battle", "id, run_key, battle, starts_utc, side_a, side_b, info_json, state_json", "$i, $r, $n, $u, $a, $b, $j, $s"),
            ("$i", w.Id), ("$r", w.RunKey), ("$n", w.Battle), ("$u", w.Starts.ToString("O")), ("$a", w.A), ("$b", w.B), ("$j", w.InfoJson), ("$s", w.StateJson));
        foreach (string p in players) EventExec(InsertOrIgnore("war_seat", "battle_id, player_id", "$i, $p"), ("$i", w.Id), ("$p", p));
    }

    List<WarBattle> WarBattles(string where, params (string name, object? value)[] args) => EventQuery(
        "SELECT b.id, b.run_key, b.battle, b.starts_utc, b.side_a, b.side_b, b.info_json, b.state_json, b.done FROM war_battle b " + where,
        r => new WarBattle(r.GetString(0), r.GetString(1), r.GetInt32(2), ParseUtc(r.GetString(3)), r.GetString(4), r.GetString(5), r.GetString(6), r.GetString(7), r.GetInt32(8) == 1), args);
    public WarBattle? GetWarBattle(string id) => WarBattles("WHERE b.id = $i", ("$i", id)).FirstOrDefault();
    /// <summary>The player's battles that aren't paid yet, or all of a run.</summary>
    public List<WarBattle> WarBattlesOf(string playerId, string? runKey) => runKey == null
        ? WarBattles("JOIN war_seat s ON s.battle_id = b.id WHERE s.player_id = $p AND s.paid = 0", ("$p", playerId))
        : WarBattles("JOIN war_seat s ON s.battle_id = b.id WHERE s.player_id = $p AND b.run_key = $r", ("$p", playerId), ("$r", runKey));
    public void SaveWarBattle(string id, string stateJson) => EventExec("UPDATE war_battle SET state_json = $s WHERE id = $i", ("$s", stateJson), ("$i", id));
    /// <summary>True once: the battle is over and its alliances may be paid.</summary>
    public bool EndWarBattle(string id) => EventExec("UPDATE war_battle SET done = 1 WHERE id = $i AND done = 0", ("$i", id)) == 1;
    public bool WarPaid(string id, string playerId) => EventQuery("SELECT paid FROM war_seat WHERE battle_id = $i AND player_id = $p", r => r.GetInt32(0), ("$i", id), ("$p", playerId)).FirstOrDefault() == 1;
    /// <summary>True once: the player may be paid for the battle.</summary>
    public bool PayWarSeat(string id, string playerId) => EventExec("UPDATE war_seat SET paid = 1 WHERE battle_id = $i AND player_id = $p AND paid = 0", ("$i", id), ("$p", playerId)) == 1;

    /// <summary>Development: moves a battle's start, or forgets an alliance's part in a run.</summary>
    public void MoveWarBattle(string id, DateTime starts) => EventExec("UPDATE war_battle SET starts_utc = $u WHERE id = $i", ("$u", starts.ToString("O")), ("$i", id));
    public void DropWarBattle(string id)
    {
        EventExec("DELETE FROM war_seat WHERE battle_id = $i", ("$i", id));
        EventExec("DELETE FROM war_battle WHERE id = $i", ("$i", id));
    }
    public void ForgetWar(string playerId)
    {
        foreach (string table in new[] { "war_signup", "war_vote", "war_seat" }) EventExec($"DELETE FROM {table} WHERE player_id = $p", ("$p", playerId));
    }
}
