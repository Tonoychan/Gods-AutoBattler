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
        foreach (var l in body.Levels.Where(l => !string.IsNullOrWhiteSpace(l.Id) && body.Owned.Contains(l.Id)))
            SetSkillLevel(c, tx, playerId, l.Id.Trim(), Math.Clamp(l.Level, 1, MaxSkillLevel));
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
        bool had = IsOwnedSkill(c, tx, playerId, skillId);
        if (had)
            AddSkillShards(c, tx, playerId, skillId, HeroProgression.ShardsPerUnit);
        else
            InsertOwnedSkill(c, tx, playerId, skillId);
        TouchPlayer(c, tx, playerId);
        tx.Commit();
        if (had) Track(playerId, Analytics.Shards, "earn", $"skill_shards:{skillId}:+{HeroProgression.ShardsPerUnit}");
        else Track(playerId, Analytics.Unlocks, "unlock", $"skill:{skillId}");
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
        Track(playerId, Analytics.Shards, "earn", $"skill_shards:{skillId.Trim()}:+{count}");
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
            CREATE TABLE IF NOT EXISTS skill_level (
                player_id TEXT NOT NULL,
                skill_id TEXT NOT NULL,
                level INTEGER NOT NULL DEFAULT 1,
                PRIMARY KEY (player_id, skill_id)
            );
            """;
        cmd.ExecuteNonQuery();
        // accounts seeded before skill levels lived on the server send their levels once (BootstrapSkillLevels)
        if (provider == GameDbProvider.Sqlite)
            EnsurePlayersColumn(c, "skill_levels_seeded", "ALTER TABLE players ADD COLUMN skill_levels_seeded INTEGER NOT NULL DEFAULT 0");
        else
        {
            using var alter = c.CreateCommand();
            alter.CommandText = "ALTER TABLE players ADD COLUMN IF NOT EXISTS skill_levels_seeded INTEGER NOT NULL DEFAULT 0";
            alter.ExecuteNonQuery();
        }
    }

    public const int MaxSkillLevel = 11;
    /// <summary>Unity Progression.SkillShardCost / SkillUpgradeCost: the step from this level to the next.</summary>
    public static int SkillShardCost(int level) => HeroProgression.ShardStep * Math.Max(1, level);
    public static int SkillCoinCost(int level) => 100 * Math.Max(1, level);

    /// <summary>One level up: spends the skill's shards and coins on the server, in one transaction.</summary>
    public (bool ok, SkillsSnapshot? snap, WalletRow? wallet, string? error) UpgradeSkill(string playerId, string skillId)
    {
        if (!PlayerSkillsSeeded(playerId) || string.IsNullOrWhiteSpace(skillId)) return (false, null, null, "not_ready");
        skillId = skillId.Trim();
        using var c = Open();
        using var tx = c.BeginTransaction();
        string? err = null;
        int level = GetSkillLevel(c, tx, playerId, skillId);
        int shards = GetSkillShards(c, tx, playerId, skillId);
        if (!IsOwnedSkill(c, tx, playerId, skillId)) err = "skill_not_owned";
        else if (level >= MaxSkillLevel) err = "max_level";
        else if (shards < SkillShardCost(level)) err = "not_enough_shards";
        if (err == null)
        {
            using var pay = c.CreateCommand();
            pay.Transaction = tx;
            pay.CommandText = "UPDATE players SET coins = coins - $amt WHERE id = $id AND wallet_seeded = 1 AND coins >= $amt";
            SetParam(pay, "$amt", SkillCoinCost(level));
            SetParam(pay, "$id", playerId);
            if (pay.ExecuteNonQuery() != 1) err = "not_enough_coins";
        }
        if (err != null)
        {
            tx.Rollback();
            return (false, GetSkills(playerId), GetWallet(playerId), err);
        }
        SetSkillShards(c, tx, playerId, skillId, shards - SkillShardCost(level));
        SetSkillLevel(c, tx, playerId, skillId, level + 1);
        TouchPlayer(c, tx, playerId);
        tx.Commit();
        Track(playerId, Analytics.Shards, "spend", $"skill_shards:{skillId}:-{SkillShardCost(level)}:level_{level + 1}");
        Track(playerId, Analytics.Currency, "spend", $"coins:-{SkillCoinCost(level)}");
        return (true, GetSkills(playerId), GetWallet(playerId), null);
    }

    /// <summary>Turns 10 shards into the skill (like CombineHero): refused when it is owned or the shards aren't there.</summary>
    public (bool ok, SkillsSnapshot? snap) CombineSkill(string playerId, string skillId)
    {
        if (!PlayerSkillsSeeded(playerId) || string.IsNullOrWhiteSpace(skillId)) return (false, null);
        skillId = skillId.Trim();
        using var c = Open();
        using var tx = c.BeginTransaction();
        int have = GetSkillShards(c, tx, playerId, skillId);
        if (IsOwnedSkill(c, tx, playerId, skillId) || have < HeroProgression.ShardsPerUnit) { tx.Rollback(); return (false, GetSkills(playerId)); }
        SetSkillShards(c, tx, playerId, skillId, have - HeroProgression.ShardsPerUnit);
        InsertOwnedSkill(c, tx, playerId, skillId);
        TouchPlayer(c, tx, playerId);
        tx.Commit();
        Track(playerId, Analytics.Unlocks, "unlock", $"skill:{skillId}:combine");
        return (true, GetSkills(playerId));
    }

    public SkillsSnapshot? SpendSkillShards(string playerId, string skillId, int count)
    {
        if (count <= 0 || !PlayerSkillsSeeded(playerId)) return null;
        using var c = Open();
        using var tx = c.BeginTransaction();
        int have = GetSkillShards(c, tx, playerId, skillId.Trim());
        if (have < count) { tx.Rollback(); return null; }
        SetSkillShards(c, tx, playerId, skillId.Trim(), have - count);
        TouchPlayer(c, tx, playerId);
        tx.Commit();
        return GetSkills(playerId);
    }

    /// <summary>Once per account: levels from a save made before the server kept them (owned skills only, capped).</summary>
    public SkillsSnapshot? BootstrapSkillLevels(string playerId, List<SkillLevelRow> levels)
    {
        if (!PlayerSkillsSeeded(playerId)) return null;
        using var c = Open();
        using var tx = c.BeginTransaction();
        using (var flag = c.CreateCommand())
        {
            flag.Transaction = tx;
            flag.CommandText = "UPDATE players SET skill_levels_seeded = 1 WHERE id = $id AND skill_levels_seeded = 0";
            SetParam(flag, "$id", playerId);
            if (flag.ExecuteNonQuery() != 1) { tx.Rollback(); return GetSkills(playerId); }
        }
        foreach (var l in levels.Where(l => !string.IsNullOrWhiteSpace(l.Id)))
            if (IsOwnedSkill(c, tx, playerId, l.Id.Trim()))
                SetSkillLevel(c, tx, playerId, l.Id.Trim(), Math.Clamp(l.Level, 1, MaxSkillLevel));
        tx.Commit();
        return GetSkills(playerId);
    }

    /// <summary>Levels of these skills (missing = 1), for fights.</summary>
    public Dictionary<string, int> SkillLevels(string playerId)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT skill_id, level FROM skill_level WHERE player_id = $p";
        SetParam(cmd, "$p", playerId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) map[r.GetString(0)] = r.GetInt32(1);
        return map;
    }

    int GetSkillLevel(DbConnection c, DbTransaction tx, string playerId, string skillId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT level FROM skill_level WHERE player_id = $p AND skill_id = $s";
        SetParam(cmd, "$p", playerId);
        SetParam(cmd, "$s", skillId);
        var o = cmd.ExecuteScalar();
        return o == null ? 1 : Math.Max(1, Convert.ToInt32(o));
    }

    void SetSkillLevel(DbConnection c, DbTransaction tx, string playerId, string skillId, int level)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO skill_level (player_id, skill_id, level) VALUES ($p, $s, $l)
            ON CONFLICT(player_id, skill_id) DO UPDATE SET level = excluded.level;
            """;
        SetParam(cmd, "$p", playerId);
        SetParam(cmd, "$s", skillId);
        SetParam(cmd, "$l", level);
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
        var levels = new List<SkillLevelRow>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT skill_id, level FROM skill_level WHERE player_id = $id AND level > 1";
            SetParam(cmd, "$id", playerId);
            using var r = cmd.ExecuteReader();
            while (r.Read()) levels.Add(new SkillLevelRow { Id = r.GetString(0), Level = r.GetInt32(1) });
        }
        bool levelsSeeded;
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT skill_levels_seeded FROM players WHERE id = $id";
            SetParam(cmd, "$id", playerId);
            levelsSeeded = SeedFlag(cmd.ExecuteScalar());
        }
        return new SkillsSnapshot(seeded, owned, shards, levels, levelsSeeded);
    }

    void ClearSkillRows(DbConnection c, DbTransaction tx, string playerId)
    {
        foreach (var table in new[] { "skill_owned", "skill_shards", "skill_level" })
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
        cmd.CommandText = "UPDATE players SET skills_seeded = 1, skill_levels_seeded = 1, updated_utc = $utc WHERE id = $id";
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

    public readonly record struct SkillsSnapshot(bool Seeded, List<string> Owned, List<ShardRow> Shards, List<SkillLevelRow> Levels, bool LevelsSeeded);

    public sealed class SkillLevelRow
    {
        public string Id { get; set; } = "";
        public int Level { get; set; } = 1;
    }

    public sealed class SkillsBootstrap
    {
        public List<string> Owned { get; set; } = [];
        public List<ShardRowDto> Shards { get; set; } = [];
        public List<SkillLevelRow> Levels { get; set; } = [];
    }
}