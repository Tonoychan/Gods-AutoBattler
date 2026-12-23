using System.Data.Common;

/// <summary>Kingdom Knockout (KingdomKnockout.cs): the tournament, who is in it, its matches and the bets on them; and the laurels in players.</summary>
partial class GameDatabase
{
    void InitKnockoutSchema(DbConnection c)
    {
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS knockout (
                    run_key TEXT NOT NULL PRIMARY KEY,
                    name TEXT NOT NULL,
                    start_utc TEXT NOT NULL,
                    run_end_utc TEXT NOT NULL,
                    config_json TEXT NOT NULL,
                    size INTEGER NOT NULL DEFAULT 0,
                    round INTEGER NOT NULL DEFAULT -1
                );
                CREATE TABLE IF NOT EXISTS knockout_player (
                    run_key TEXT NOT NULL,
                    player_id TEXT NOT NULL,
                    team_json TEXT NOT NULL,
                    heroes TEXT NOT NULL,
                    power INTEGER NOT NULL,
                    seed INTEGER NOT NULL DEFAULT 0,
                    place INTEGER NOT NULL DEFAULT 0,
                    PRIMARY KEY (run_key, player_id)
                );
                CREATE TABLE IF NOT EXISTS knockout_match (
                    run_key TEXT NOT NULL,
                    round INTEGER NOT NULL,
                    slot INTEGER NOT NULL,
                    a TEXT NOT NULL,
                    b TEXT NOT NULL,
                    winner TEXT NOT NULL DEFAULT '',
                    replay_id TEXT NOT NULL DEFAULT '',
                    PRIMARY KEY (run_key, round, slot)
                );
                CREATE TABLE IF NOT EXISTS knockout_bet (
                    run_key TEXT NOT NULL,
                    round INTEGER NOT NULL,
                    slot INTEGER NOT NULL,
                    player_id TEXT NOT NULL,
                    side TEXT NOT NULL,
                    amount INTEGER NOT NULL,
                    paid INTEGER NOT NULL DEFAULT -1,
                    PRIMARY KEY (run_key, round, slot, player_id)
                );
                """;
            cmd.ExecuteNonQuery();
        }
        if (provider != GameDbProvider.Postgres && ColumnExists(c, "players", "laurels")) return;
        using var alter = c.CreateCommand();
        alter.CommandText = "ALTER TABLE players ADD COLUMN " + (provider == GameDbProvider.Postgres ? "IF NOT EXISTS " : "") + "laurels INTEGER NOT NULL DEFAULT 0";
        alter.ExecuteNonQuery();
    }

    public int Laurels(string playerId) => EventQuery("SELECT laurels FROM players WHERE id = $p", r => r.GetInt32(0), ("$p", playerId)).FirstOrDefault();

    public bool AddLaurels(string playerId, int amount) => amount > 0 && EventExec("UPDATE players SET laurels = laurels + $a WHERE id = $p", ("$a", amount), ("$p", playerId)) == 1;

    public bool SpendLaurels(string playerId, int amount) => amount > 0 && EventExec(
        "UPDATE players SET laurels = laurels - $a WHERE id = $p AND laurels >= $a", ("$a", amount), ("$p", playerId)) == 1;

    const string KnockoutColumns = "run_key, name, start_utc, run_end_utc, config_json, size, round";
    static Knockout ReadKnockout(DbDataReader r) => new(r.GetString(0), r.GetString(1), InvasionTime(r.GetString(2)), InvasionTime(r.GetString(3)), r.GetString(4), r.GetInt32(5), r.GetInt32(6));

    /// <summary>Makes a run's tournament, unless it is there.</summary>
    public void StartKnockout(EventRun run, string configJson) => EventExec(
        InsertOrIgnore("knockout", "run_key, name, start_utc, run_end_utc, config_json", "$r, $n, $s, $e, $c"),
        ("$r", run.Key), ("$n", run.Name), ("$s", run.Start.ToString("O")), ("$e", run.End.ToString("O")), ("$c", configJson));

    public void SaveKnockout(Knockout k) => EventExec("UPDATE knockout SET start_utc = $s, size = $z, round = $t WHERE run_key = $r",
        ("$s", k.Start.ToString("O")), ("$z", k.Size), ("$t", k.Round), ("$r", k.RunKey));

    public Knockout? GetKnockout(string runKey) => EventQuery($"SELECT {KnockoutColumns} FROM knockout WHERE run_key = $r", ReadKnockout, ("$r", runKey)).FirstOrDefault();

    /// <summary>Those that aren't over.</summary>
    public List<Knockout> OpenKnockouts() => EventQuery($"SELECT {KnockoutColumns} FROM knockout WHERE round <> 0 AND {Kingdom.Owns("run_key")}", ReadKnockout);

    /// <summary>The latest tournament whose bracket was drawn: the shop's stock belongs to it.</summary>
    public string LastKnockout() => EventQuery($"SELECT run_key FROM knockout WHERE size > 0 AND {Kingdom.Owns("run_key")} ORDER BY run_end_utc DESC LIMIT 1", r => r.GetString(0)).FirstOrDefault() ?? "none";

    /// <summary>Signs a player up, or changes their team.</summary>
    public void SaveKnockoutTeam(string runKey, string playerId, string teamJson, string heroes, int power) => EventExec("""
        INSERT INTO knockout_player (run_key, player_id, team_json, heroes, power) VALUES ($r, $p, $t, $h, $w)
        ON CONFLICT (run_key, player_id) DO UPDATE SET team_json = excluded.team_json, heroes = excluded.heroes, power = excluded.power
        """, ("$r", runKey), ("$p", playerId), ("$t", teamJson), ("$h", heroes), ("$w", power));

    public void PlaceKnockoutPlayer(string runKey, string playerId, int seed, int place) => EventExec(
        "UPDATE knockout_player SET seed = $s, place = $l WHERE run_key = $r AND player_id = $p", ("$s", seed), ("$l", place), ("$r", runKey), ("$p", playerId));

    /// <summary>The best seed first; before the draw the strongest.</summary>
    public List<KnockoutPlayer> KnockoutPlayers(string runKey) => EventQuery(
        "SELECT player_id, team_json, heroes, power, seed, place FROM knockout_player WHERE run_key = $r ORDER BY seed, power DESC, player_id",
        r => new KnockoutPlayer(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5)), ("$r", runKey));

    public void AddKnockoutMatch(string runKey, KnockoutMatch m) => EventExec(
        InsertOrIgnore("knockout_match", "run_key, round, slot, a, b, winner, replay_id", "$r, $k, $s, $a, $b, $w, $i"),
        ("$r", runKey), ("$k", m.Round), ("$s", m.Slot), ("$a", m.A), ("$b", m.B), ("$w", m.Winner), ("$i", m.ReplayId));

    public void EndKnockoutMatch(string runKey, KnockoutMatch m) => EventExec("UPDATE knockout_match SET winner = $w, replay_id = $i WHERE run_key = $r AND round = $k AND slot = $s",
        ("$w", m.Winner), ("$i", m.ReplayId), ("$r", runKey), ("$k", m.Round), ("$s", m.Slot));

    /// <summary>The first round first.</summary>
    public List<KnockoutMatch> KnockoutMatches(string runKey) => EventQuery("SELECT round, slot, a, b, winner, replay_id FROM knockout_match WHERE run_key = $r ORDER BY round DESC, slot",
        r => new KnockoutMatch(r.GetInt32(0), r.GetInt32(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5)), ("$r", runKey));

    /// <summary>A new bet, or more on the same side.</summary>
    public void AddKnockoutBet(string runKey, KnockoutBet b) => EventExec("""
        INSERT INTO knockout_bet (run_key, round, slot, player_id, side, amount) VALUES ($r, $k, $s, $p, $w, $a)
        ON CONFLICT (run_key, round, slot, player_id) DO UPDATE SET amount = knockout_bet.amount + excluded.amount
        """, ("$r", runKey), ("$k", b.Round), ("$s", b.Slot), ("$p", b.PlayerId), ("$w", b.Side), ("$a", b.Amount));

    /// <summary>True only the first time: whoever gets true pays it.</summary>
    public bool PayKnockoutBet(string runKey, KnockoutBet b, int paid) => EventExec(
        "UPDATE knockout_bet SET paid = $a WHERE run_key = $r AND round = $k AND slot = $s AND player_id = $p AND paid < 0",
        ("$a", paid), ("$r", runKey), ("$k", b.Round), ("$s", b.Slot), ("$p", b.PlayerId)) == 1;

    public List<KnockoutBet> KnockoutBets(string runKey) => EventQuery("SELECT round, slot, player_id, side, amount, paid FROM knockout_bet WHERE run_key = $r ORDER BY round, slot, player_id",
        r => new KnockoutBet(r.GetInt32(0), r.GetInt32(1), r.GetString(2), r.GetString(3), r.GetInt32(4), r.GetInt32(5)), ("$r", runKey));

    /// <summary>Development: a tournament never happened.</summary>
    public void ForgetKnockout(string runKey, string prophets)
    {
        foreach (string table in new[] { "knockout_bet", "knockout_match", "knockout_player", "knockout" }) EventExec($"DELETE FROM {table} WHERE run_key = $r", ("$r", runKey));
        EventExec("DELETE FROM event_claim WHERE board_key = $r", ("$r", runKey));
        EventExec("DELETE FROM event_score WHERE board_key = $r", ("$r", prophets));
    }
}
