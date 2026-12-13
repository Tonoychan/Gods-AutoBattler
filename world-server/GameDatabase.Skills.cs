using System.Data.Common;

partial class GameDatabase
{
    public bool PlayerHeroesSeededPublic(string playerId) => PlayerHeroesSeeded(playerId);

    public bool OwnsHero(string playerId, string heroId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM hero_owned WHERE player_id = $p AND hero_id = $h";
        SetParam(cmd, "$p", playerId);
        SetParam(cmd, "$h", heroId);
        return cmd.ExecuteScalar() != null;
    }

    public SkillsSnapshot? GetSkills(string playerId)
    {
        if (!PlayerSkillsSeeded(playerId)) return null;
        using var c = Open();
        return ReadSkills(c, playerId, true);
    }

    bool PlayerSkillsSeeded(string playerId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT skills_seeded FROM players WHERE id = $id";
        SetParam(cmd, "$id", playerId);
        return SeedFlag(cmd.ExecuteScalar());
    }

    public (bool ok, SkillsSnapshot? snap, string? error) BootstrapSkills(string playerId, SkillsBootstrap body)
    {
        if (!PlayerHeroesSeeded(playerId)) return (false, null, "heroes_not_ready");
        if (PlayerSkillsSeeded(playerId)) return (false, GetSkills(playerId), "already_seeded");

        using var c = Open();
        using var tx = c.BeginTransaction();
        ClearSkillRows(c, tx, playerId);
        foreach (var id in body.Owned.Distinct().Where(id => !string.IsNullOrWhiteSpace(id)))
            InsertOwnedSkill(c, tx, playerId, id.Trim());
        foreach (var s in body.Shards.Where(s => s.Count > 0 && !string.IsNullOrWhiteSpace(s.Id)))
            SetSkillShards(c, tx, playerId, s.Id.Trim(), s.Count);
        SetSkillsSeeded(c, tx, playerId);
        tx.Commit();
        return (true, GetSkills(playerId), null);
    }

    public SkillsSnapshot? GrantSkill(string playerId, string skillId)
    {
        if (!PlayerSkillsSeeded(playerId) || string.IsNullOrWhiteSpace(skillId)) return null;
        skillId = skillId.Trim();
        using var c = Open();
        using var tx = c.BeginTransaction();
        if (IsOwnedSkill(c, tx, playerId, skillId))
            AddSkillShards(c, tx, playerId, skillId, HeroProgression.ShardsPerUnit);
        else
            InsertOwnedSkill(c, tx, playerId, skillId);
        TouchPlayer(c, tx, playerId);
        tx.Commit();
        return GetSkills(playerId);
    }

    public SkillsSnapshot? GrantSkillShards(string playerId, string skillId, int count)
    {
        if (count <= 0 || !PlayerSkillsSeeded(playerId)) return GetSkills(playerId);
        using var c = Open();
        using var tx = c.BeginTransaction();
        AddSkillShards(c, tx, playerId, skillId.Trim(), count);
        TouchPlayer(c, tx, playerId);
        tx.Commit();
        return GetSkills(playerId);
    }

    public bool OwnsSkill(string playerId, string skillId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM skill_owned WHERE player_id = $p AND skill_id = $h";
        SetParam(cmd, "$p", playerId);
        SetParam(cmd, "$h", skillId);
        return cmd.ExecuteScalar() != null;
    }

    void InitSkillsSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS skill_owned (
                player_id TEXT NOT NULL,
                skill_id TEXT NOT NULL,
                PRIMARY KEY (player_id, skill_id)
            );
            CREATE TABLE IF NOT EXISTS skill_shards (
                player_id TEXT NOT NULL,
                skill_id TEXT NOT NULL,
                count INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (player_id, skill_id)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    SkillsSnapshot ReadSkills(DbConnection c, string playerId, bool seeded)
    {
        var owned = new List<string>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT skill_id FROM skill_owned WHERE player_id = $id ORDER BY skill_id";
            SetParam(cmd, "$id", playerId);
            using var r = cmd.ExecuteReader();
            while (r.Read()) owned.Add(r.GetString(0));
        }
        var shards = new List<ShardRow>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT skill_id, count FROM skill_shards WHERE player_id = $id AND count > 0";
            SetParam(cmd, "$id", playerId);
            using var r = cmd.ExecuteReader();
            while (r.Read()) shards.Add(new ShardRow(r.GetString(0), r.GetInt32(1)));
        }
        return new SkillsSnapshot(seeded, owned, shards);
    }

    void ClearSkillRows(DbConnection c, DbTransaction tx, string playerId)
    {
        foreach (var table in new[] { "skill_owned", "skill_shards" })
        {
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = $"DELETE FROM {table} WHERE player_id = $id";
            SetParam(cmd, "$id", playerId);
            cmd.ExecuteNonQuery();
        }
    }

    void SetSkillsSeeded(DbConnection c, DbTransaction tx, string playerId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "UPDATE players SET skills_seeded = 1, updated_utc = $utc WHERE id = $id";
        SetParam(cmd, "$id", playerId);
        SetParam(cmd, "$utc", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    bool IsOwnedSkill(DbConnection c, DbTransaction tx, string playerId, string skillId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT 1 FROM skill_owned WHERE player_id = $p AND skill_id = $s";
        SetParam(cmd, "$p", playerId);
        SetParam(cmd, "$s", skillId);
        return cmd.ExecuteScalar() != null;
    }

    void InsertOwnedSkill(DbConnection c, DbTransaction tx, string playerId, string skillId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = InsertOrIgnore("skill_owned", "player_id, skill_id", "$p, $s");
        SetParam(cmd, "$p", playerId);
        SetParam(cmd, "$s", skillId);
        cmd.ExecuteNonQuery();
    }

    int GetSkillShards(DbConnection c, DbTransaction tx, string playerId, string skillId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT count FROM skill_shards WHERE player_id = $p AND skill_id = $s";
        SetParam(cmd, "$p", playerId);
        SetParam(cmd, "$s", skillId);
        var o = cmd.ExecuteScalar();
        return o == null ? 0 : Convert.ToInt32(o);
    }

    void SetSkillShards(DbConnection c, DbTransaction tx, string playerId, string skillId, int count)
    {
        count = Math.Max(0, count);
        if (count == 0)
        {
            using var del = c.CreateCommand();
            del.Transaction = tx;
            del.CommandText = "DELETE FROM skill_shards WHERE player_id = $p AND skill_id = $s";
            SetParam(del, "$p", playerId);
            SetParam(del, "$s", skillId);
            del.ExecuteNonQuery();
            return;
        }
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO skill_shards (player_id, skill_id, count) VALUES ($p, $s, $c)
            ON CONFLICT(player_id, skill_id) DO UPDATE SET count = excluded.count;
            """;
        SetParam(cmd, "$p", playerId);
        SetParam(cmd, "$s", skillId);
        SetParam(cmd, "$c", count);
        cmd.ExecuteNonQuery();
    }

    void AddSkillShards(DbConnection c, DbTransaction tx, string playerId, string skillId, int delta)
    {
        int n = GetSkillShards(c, tx, playerId, skillId) + delta;
        SetSkillShards(c, tx, playerId, skillId, n);
    }

    public readonly record struct SkillsSnapshot(bool Seeded, List<string> Owned, List<ShardRow> Shards);

    public sealed class SkillsBootstrap
    {
        public List<string> Owned { get; set; } = [];
        public List<ShardRowDto> Shards { get; set; } = [];
    }
}