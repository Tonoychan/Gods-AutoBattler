using System.Data.Common;

/// <summary>Caravans on their way home (Caravans.cs).</summary>
partial class GameDatabase
{
    void InitCaravanSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS caravan (
                id TEXT NOT NULL PRIMARY KEY,
                shard_id TEXT NOT NULL,
                player_id TEXT NOT NULL,
                name TEXT NOT NULL,
                tag TEXT NOT NULL,
                kind TEXT NOT NULL,
                amount INTEGER NOT NULL,
                from_x INTEGER NOT NULL,
                from_y INTEGER NOT NULL,
                to_x INTEGER NOT NULL,
                to_y INTEGER NOT NULL,
                start_utc TEXT NOT NULL,
                home_utc TEXT NOT NULL,
                guard_power INTEGER NOT NULL DEFAULT 0,
                guard_utc TEXT NOT NULL DEFAULT '',
                bot_raid_utc TEXT NOT NULL DEFAULT ''
            );
            CREATE INDEX IF NOT EXISTS ix_caravan_shard ON caravan(shard_id);
            """;
        cmd.ExecuteNonQuery();
    }

    const string CaravanColumns = "id, player_id, name, tag, kind, amount, from_x, from_y, to_x, to_y, start_utc, home_utc, guard_power, guard_utc, bot_raid_utc";
    static Caravan ReadCaravan(DbDataReader r) => new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt32(5), r.GetInt32(6), r.GetInt32(7), r.GetInt32(8), r.GetInt32(9),
        ParseUtc(r.GetString(10)), ParseUtc(r.GetString(11)), r.GetInt32(12), r.GetString(13).Length > 0 ? ParseUtc(r.GetString(13)) : null, r.GetString(14).Length > 0 ? ParseUtc(r.GetString(14)) : null);

    public void AddCaravan(Caravan v) => EventExec(
        $"INSERT INTO caravan (shard_id, {CaravanColumns}) VALUES ($sh, $i, $p, $n, $t, $k, $a, $fx, $fy, $tx, $ty, $s, $h, $gp, $gu, $br)",
        ("$sh", Kingdom.Id), ("$i", v.Id), ("$p", v.PlayerId), ("$n", v.Name), ("$t", v.Tag), ("$k", v.Kind), ("$a", v.Amount), ("$fx", v.FromX), ("$fy", v.FromY), ("$tx", v.ToX), ("$ty", v.ToY),
        ("$s", v.Start.ToString("O")), ("$h", v.Home.ToString("O")), ("$gp", v.GuardPower), ("$gu", v.GuardFrom?.ToString("O") ?? ""), ("$br", v.BotRaid?.ToString("O") ?? ""));

    /// <summary>The kingdom's caravans that were neither raided nor paid out.</summary>
    public List<Caravan> Caravans() => EventQuery($"SELECT {CaravanColumns} FROM caravan WHERE shard_id = $s ORDER BY home_utc", ReadCaravan, ("$s", Kingdom.Id));
    public Caravan? GetCaravan(string id) => EventQuery($"SELECT {CaravanColumns} FROM caravan WHERE id = $i AND shard_id = $s", ReadCaravan, ("$i", id), ("$s", Kingdom.Id)).FirstOrDefault();

    /// <summary>True once: its load may be given to whoever asked.</summary>
    public bool TakeCaravan(string id) => EventExec("DELETE FROM caravan WHERE id = $i", ("$i", id)) == 1;

    public void SetCaravanGuard(string id, int power, DateTime? from) => EventExec("UPDATE caravan SET guard_power = $p, guard_utc = $u WHERE id = $i",
        ("$p", power), ("$u", from?.ToString("O") ?? ""), ("$i", id));
    public void ForgetBotRaid(string id) => EventExec("UPDATE caravan SET bot_raid_utc = '' WHERE id = $i", ("$i", id));

    /// <summary>The guard lost its caravan: from there it walks home alone.</summary>
    public void SendGuardHome(string marchId, int x, int y, DateTime at, double tripSeconds) => EventExec(
        "UPDATE world_march SET to_x = $x, to_y = $y, start_utc = $s, arrive_utc = $a, back_utc = $b, fought = 1 WHERE id = $i",
        ("$x", x), ("$y", y), ("$s", at.AddSeconds(-tripSeconds).ToString("O")), ("$a", at.ToString("O")), ("$b", at.AddSeconds(tripSeconds).ToString("O")), ("$i", marchId));

}
