using System.Data.Common;
using Microsoft.Data.Sqlite;
using Npgsql;

enum GameDbProvider { Sqlite, Postgres }

partial class GameDatabase
{
    readonly GameDbProvider provider;
    readonly string connectionString;
    readonly string? sqliteFilePath;

    public string ProviderName => provider == GameDbProvider.Postgres ? "postgres" : "sqlite";

    DbConnection Open()
    {
        DbConnection c = provider switch
        {
            GameDbProvider.Postgres => new NpgsqlConnection(connectionString),
            _ => new SqliteConnection(connectionString),
        };
        c.Open();
        return c;
    }

    internal static void SetParam(DbCommand cmd, string name, object? value)
    {
        // the SQL is written with SQLite's $name; Npgsql only knows @name, so set the CommandText before its parameters
        if (cmd is NpgsqlCommand && name.StartsWith('$'))
        {
            cmd.CommandText = System.Text.RegularExpressions.Regex.Replace(cmd.CommandText, @"\$" + System.Text.RegularExpressions.Regex.Escape(name[1..]) + @"\b", "@" + name[1..]);
            name = "@" + name[1..];
        }
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value ?? DBNull.Value;
        cmd.Parameters.Add(p);
    }

    static bool SeedFlag(object? o) => o switch
    {
        null => false,
        bool b => b,
        long l => l != 0,
        int i => i != 0,
        _ => Convert.ToInt64(o) != 0,
    };

    static string InsertOrIgnoreSql(string table, string columnList, string valueList) =>
        $"INSERT OR IGNORE INTO {table} ({columnList}) VALUES ({valueList})";

    string InsertOrIgnore(string table, string columnList, string valueList) =>
        provider == GameDbProvider.Postgres
            ? $"INSERT INTO {table} ({columnList}) VALUES ({valueList}) ON CONFLICT DO NOTHING"
            : InsertOrIgnoreSql(table, columnList, valueList);

    bool ColumnExists(DbConnection c, string table, string column)
    {
        if (provider == GameDbProvider.Postgres) return false;
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info({table})";
        using var r = cmd.ExecuteReader();
        while (r.Read())
            if (string.Equals(r.GetString(1), column, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    void EnsurePlayersColumn(DbConnection c, string column, string sqliteAlterSql)
    {
        if (provider == GameDbProvider.Postgres) return;
        if (!ColumnExists(c, "players", column))
        {
            using var alter = c.CreateCommand();
            alter.CommandText = sqliteAlterSql;
            alter.ExecuteNonQuery();
        }
    }
}