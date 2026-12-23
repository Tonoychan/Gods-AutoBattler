using System.Collections.Concurrent;
using System.Data.Common;

/// <summary>The kingdoms (Docs/Events.md 5.3): new players join the newest one, the next opens when it is full, nobody moves.</summary>
partial class GameDatabase
{
    /// <summary>Players a kingdom has room for (setting KingdomSize).</summary>
    public static int KingdomSize = 200;

    readonly ConcurrentDictionary<string, string> kingdomOf = new();
    readonly object kingdomGate = new();

    void InitKingdomSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS kingdom (id TEXT NOT NULL PRIMARY KEY, number INTEGER NOT NULL, opened_utc TEXT NOT NULL);";
        cmd.ExecuteNonQuery();
        cmd.CommandText = InsertOrIgnore("kingdom", "id, number, opened_utc", "$i, 1, $o");
        SetParam(cmd, "$i", Kingdom.First);
        SetParam(cmd, "$o", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    /// <summary>All of them, the newest first.</summary>
    public List<(string id, DateTime opened)> Kingdoms() => EventQuery("SELECT id, opened_utc FROM kingdom ORDER BY number DESC", r => (r.GetString(0), ParseUtc(r.GetString(1))));

    /// <summary>The player's kingdom. Somebody new joins the newest one here, for good.</summary>
    public string KingdomOf(string playerId) => kingdomOf.GetOrAdd(playerId, id => { EnsureWorldCastleRow(id); return GetWorldCastle(id)!.Value.ShardId; });

    /// <summary>Where a new player goes: the newest kingdom, or the next one, opened now, when it is full. Counted are castles on the map and whoever was here in the last day:
    /// players who left before they saw the map don't take a place for good.</summary>
    string KingdomForNewcomer()
    {
        lock (kingdomGate)
        {
            string newest = Kingdoms()[0].id;
            int here = EventQuery("SELECT COUNT(*) FROM world_player_castle WHERE shard_id = $s AND (x >= 0 OR updated_utc > $d)", r => Convert.ToInt32(r.GetValue(0)),
                ("$s", newest), ("$d", DateTime.UtcNow.AddDays(-1).ToString("O")))[0];
            return here < KingdomSize ? newest : OpenKingdom();
        }
    }

    string OpenKingdom()
    {
        lock (kingdomGate)
        {
            int number = Kingdom.Number(Kingdoms()[0].id) + 1;
            EventExec(InsertOrIgnore("kingdom", "id, number, opened_utc", "$i, $n, $o"), ("$i", $"k{number}"), ("$n", number), ("$o", DateTime.UtcNow.ToString("O")));
            log.LogInformation("Kingdom {Number} opened", number);
            return $"k{number}";
        }
    }

    /// <summary>Development: puts the player into a new kingdom, or back into the first. Call after they left their alliance.</summary>
    public string DebugMoveKingdom(string playerId, bool fresh)
    {
        string to = fresh ? OpenKingdom() : Kingdom.First;
        KingdomOf(playerId);
        EventExec("DELETE FROM world_march WHERE player_id = $p", ("$p", playerId));
        EventExec("UPDATE world_player_castle SET shard_id = $s, x = -1, y = -1, tag = '' WHERE player_id = $p", ("$s", to), ("$p", playerId));
        kingdomOf[playerId] = to;
        return to;
    }
}
