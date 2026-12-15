using System.Data.Common;
using System.Text.Json;

/// <summary>Step 6.3+: each player's alliance economy (alliance coins, check-in, shop, quest claims, clocks, gifts,
/// lending) and each alliance's shared state (quests, boss, expedition, research, war, ranking totals), one JSON row each.</summary>
partial class GameDatabase
{
    void InitAllianceEconomySchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS alliance_player (
                player_id TEXT NOT NULL PRIMARY KEY,
                json TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS alliance_shared (
                alliance_id TEXT NOT NULL PRIMARY KEY,
                json TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public AlliancePlayerState GetAlliancePlayer(string playerId) =>
        Query("SELECT json FROM alliance_player WHERE player_id = $p", r => r.GetString(0), ("$p", playerId))
            .Select(j => JsonSerializer.Deserialize<AlliancePlayerState>(j)).FirstOrDefault() ?? new AlliancePlayerState();

    public void SetAlliancePlayer(string playerId, AlliancePlayerState s)
    {
        Exec("DELETE FROM alliance_player WHERE player_id = $p", ("$p", playerId));
        Exec("INSERT INTO alliance_player (player_id, json) VALUES ($p, $j)", ("$p", playerId), ("$j", JsonSerializer.Serialize(s)));
    }

    public AllianceSharedState GetAllianceShared(string allianceId) =>
        Query("SELECT json FROM alliance_shared WHERE alliance_id = $a", r => r.GetString(0), ("$a", allianceId))
            .Select(j => JsonSerializer.Deserialize<AllianceSharedState>(j)).FirstOrDefault() ?? new AllianceSharedState();

    public void SetAllianceShared(string allianceId, AllianceSharedState s)
    {
        Exec("DELETE FROM alliance_shared WHERE alliance_id = $a", ("$a", allianceId));
        Exec("INSERT INTO alliance_shared (alliance_id, json) VALUES ($a, $j)", ("$a", allianceId), ("$j", JsonSerializer.Serialize(s)));
    }
}
