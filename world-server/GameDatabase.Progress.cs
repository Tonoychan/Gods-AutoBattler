using System.Data.Common;

partial class GameDatabase
{
    void InitProgressSchema(DbConnection c)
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

        // the player's own profile (name, avatar, lineups, tutorial steps): the device's, stored as it sends it
        if (provider == GameDbProvider.Postgres || !ColumnExists(c, "player_progress", "profile_json"))
        {
            using var alter = c.CreateCommand();
            alter.CommandText = $"ALTER TABLE player_progress ADD COLUMN {(provider == GameDbProvider.Postgres ? "IF NOT EXISTS " : "")}profile_json TEXT NOT NULL DEFAULT '{{}}'";
            alter.ExecuteNonQuery();
        }
    }

    const int MaxProfileChars = 32 * 1024;   // a name, an avatar id, lineups and loadouts: far below this

    public ProgressSnapshot? GetProgress(string playerId)
    {
        if (!PlayerProgressSeeded(playerId)) return null;
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT highest_cleared, selected_level, stars_json, buildings_json, research_json, quests_json, profile_json
            FROM player_progress WHERE player_id = $id
            """;
        SetParam(cmd, "$id", playerId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new ProgressSnapshot(
            true,
            r.GetInt32(0),
            r.GetInt32(1),
            r.GetString(2),
            r.GetString(3),
            r.GetString(4),
            r.GetString(5),
            r.GetString(6));
    }

    bool PlayerProgressSeeded(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT progress_seeded FROM players WHERE id = $id";
        SetParam(cmd, "$id", playerId);
        return SeedFlag(cmd.ExecuteScalar());
    }

    public (bool ok, ProgressSnapshot? snap, string? error) BootstrapProgress(string playerId, ProgressPush body)
    {
        if (!WalletReady(playerId)) return (false, null, "wallet_not_ready");
        if (PlayerProgressSeeded(playerId)) return (false, GetProgress(playerId), "already_seeded");
        // the device never sets the Town: a new account starts as a new game (Docs/ServerAuthority.md, phase 1)
        WriteProgress(playerId, body with { BuildingsJson = Town.NewBuildingsJson(), ResearchJson = Town.NewResearchJson() }, seed: true);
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
        // buildings and research are the server's (Town): a save never writes them, not even back as they were, or it
        // would undo an upgrade that starts in the same moment
        string town = seed ? "buildings_json = excluded.buildings_json, research_json = excluded.research_json," : "";
        // the cleared level and the stars are the server's too since campaign fights run here (CampaignFights)
        string campaign = seed ? "highest_cleared = excluded.highest_cleared, stars_json = excluded.stars_json," : "";
        // an older game sends no profile (null): keep the stored one; an oversized one is ignored too
        bool profileOk = body.ProfileJson != null && body.ProfileJson.Length <= MaxProfileChars;
        string profile = profileOk ? "profile_json = excluded.profile_json," : "";
        cmd.CommandText = $"""
            INSERT INTO player_progress (player_id, highest_cleared, selected_level, stars_json, buildings_json, research_json, quests_json, profile_json)
            VALUES ($id, $hc, $sel, $stars, $bld, $res, $q, $pf)
            ON CONFLICT(player_id) DO UPDATE SET
                {campaign}
                {profile}
                selected_level = excluded.selected_level,
                {town}
                quests_json = excluded.quests_json;
            """;
        SetParam(cmd, "$id", playerId);
        SetParam(cmd, "$hc", body.HighestCleared);
        SetParam(cmd, "$sel", Math.Max(0, body.SelectedLevel));
        SetParam(cmd, "$stars", body.StarsJson ?? """{"levels":[],"chests":[]}""");
        SetParam(cmd, "$bld", body.BuildingsJson ?? "{}");
        SetParam(cmd, "$res", body.ResearchJson ?? "{}");
        SetParam(cmd, "$q", body.QuestsJson ?? "{}");
        SetParam(cmd, "$pf", profileOk ? body.ProfileJson! : "{}");
        cmd.ExecuteNonQuery();

        using var flag = c.CreateCommand();
        flag.Transaction = tx;
        flag.CommandText = "UPDATE players SET progress_seeded = 1, updated_utc = $utc WHERE id = $id";
        SetParam(flag, "$id", playerId);
        SetParam(flag, "$utc", DateTime.UtcNow.ToString("O"));
        flag.ExecuteNonQuery();
        tx.Commit();
        log.LogInformation(seed ? "Progress bootstrapped for {PlayerId}" : "Progress saved for {PlayerId}", playerId);
    }

    /// <summary>Writes the Town (buildings and research JSON); only Town calls it.</summary>
    public void SetTown(string playerId, string buildingsJson, string researchJson) =>
        Exec("UPDATE player_progress SET buildings_json = $b, research_json = $r WHERE player_id = $p",
            ("$b", buildingsJson), ("$r", researchJson), ("$p", playerId));

    public readonly record struct ProgressSnapshot(
        bool Seeded,
        int HighestCleared,
        int SelectedLevel,
        string StarsJson,
        string BuildingsJson,
        string ResearchJson,
        string QuestsJson,
        string ProfileJson);

    public sealed record ProgressPush(
        int HighestCleared,
        int SelectedLevel,
        string? StarsJson,
        string? BuildingsJson,
        string? ResearchJson,
        string? QuestsJson,
        string? ProfileJson = null);

    /// <summary>The campaign's cleared level and stars after a server fight or chest.</summary>
    public void SetCampaign(string playerId, int highestCleared, string starsJson) =>
        Exec("UPDATE player_progress SET highest_cleared = $h, stars_json = $s WHERE player_id = $p", ("$h", highestCleared), ("$s", starsJson), ("$p", playerId));
}
