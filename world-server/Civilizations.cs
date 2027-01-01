using System.Data.Common;
using System.Text.Json;

/// <summary>A civilization's perks, in percent (Docs/Civilizations.md). Battle ones are for the civ's own heroes only.</summary>
sealed record CivPerks(int hp = 0, int attack = 0, int lowHpDamage = 0, int startShield = 0,
    int yagna = 0, int research = 0, int march = 0, int build = 0, int food = 0, int wood = 0, int stone = 0, int coins = 0);
/// <summary>tutorial: the three heroes the tutorial gives (Onboarding first, second, third).</summary>
sealed record Civ(string id, string name, string color, List<string> heroes, List<string> tutorial, CivPerks perks);
/// <summary>blueprint "civilizations"; a part left out is the built-in one.</summary>
sealed record CivConfig(List<Civ>? civs, int patronShare = 35, int freeChangeDays = 7, int changeCooldownDays = 30, int changeGems = 500);

/// <summary>
/// Civilizations phase 1, the "patron pantheon" (Docs/Civilizations.md): the player picks one at the start; it picks the
/// tutorial's heroes, gives its heroes a bigger share of summoned heroes (<see cref="PatronShare"/>) and three small
/// perks (battle, Town, resource). One free change in the first days, then one per cooldown for gems.
/// </summary>
static class Civilizations
{
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    static readonly CivConfig Default = new(
    [
        new("bharata", "Bharata", "E8872A",
            ["Brahma", "Durga", "Ganesha", "Hanuman", "Kali", "Krishna", "Lakshmi", "Rama", "Shiva", "Vishnu",
             "Agni", "Annapurna", "Bhudevi", "Chandra", "Ganga", "Indra", "Kamadeva", "Kartik", "Kubera", "Parvati", "Radha",
             "Rukmini", "Saraswati", "Sita", "Surya", "Varuna", "Vayu", "Vishvakarma", "Yama", "Yamuna"],
            ["Hanuman", "Ganesha", "Vishnu"], new CivPerks(hp: 5, yagna: 25, food: 10)),
        new("hellas", "Hellas", "3F6FB0", ["Aphrodite", "Apollo", "Ares", "Artemis", "Athena", "Hades", "Hera", "Hermes", "Poseidon", "Zeus"],
            ["Athena", "Zeus", "Apollo"], new CivPerks(attack: 5, research: 10, coins: 5)),
        new("asgard", "Asgard", "5F7080", ["Baldur", "Freya", "Heimdall", "Loki", "Odin", "Thor"],
            ["Heimdall", "Thor", "Odin"], new CivPerks(lowHpDamage: 10, march: 15, wood: 10)),
        new("kemet", "Kemet", "C9A020", ["Anubis", "Isis", "Osiris", "Ra", "Set", "Thoth"],
            ["Anubis", "Isis", "Thoth"], new CivPerks(startShield: 6, build: 5, stone: 10)),
    ]);

    static (int version, CivConfig config) cache = (-1, Default);

    public static CivConfig Config
    {
        get
        {
            var have = cache;
            if (have.version == Blueprint.Version) return have.config;
            CivConfig? mine = null;
            if (Blueprint.Root is { } root && root.TryGetProperty("civilizations", out var c) && c.ValueKind == JsonValueKind.Object)
                try { mine = c.Deserialize<CivConfig>(Json); }
                catch (JsonException e) { Console.Error.WriteLine($"civilizations not read, the built-in ones are used: {e.Message}"); }
            var cfg = mine == null ? Default : mine with { civs = mine.civs is { Count: > 0 } ? mine.civs : Default.civs };
            cache = (Blueprint.Version, cfg);
            return cfg;
        }
    }

    public static Civ? Get(string? id) => Config.civs!.FirstOrDefault(c => string.Equals(c.id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>The player's civilization, or null before they chose one (an older account: no perks, no share).</summary>
    public static Civ? Of(GameDatabase db, string playerId) => Get(db.GetCiv(playerId)?.civ);

    public static CivPerks PerksOf(GameDatabase db, string playerId) => Of(db, playerId)?.perks ?? new CivPerks();

    /// <summary>Is this hero one of the civ's (battle perks, the summon share)?</summary>
    public static bool Owns(Civ? civ, string? heroId) =>
        civ != null && heroId != null && civ.heroes.Any(h => string.Equals(h, heroId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Percent of summoned heroes (and hero shards) that come from the player's civ.</summary>
    public static int PatronShare => Math.Clamp(Config.patronShare, 0, 100);

    /// <summary>Every civ's tutorial heroes (GachaService.TutorialIds keeps only the player's own civ's).</summary>
    public static IEnumerable<string> TutorialHeroes => Config.civs!.SelectMany(c => c.tutorial);

    public static object State(GameDatabase db, string playerId, DateTime now)
    {
        var row = db.GetCiv(playerId);
        var (can, gems, next) = ChangeTerms(row, now);
        return new
        {
            civ = row?.civ ?? "", chosenUtc = row?.chosenUtc.ToString("O") ?? "", changes = row?.changes ?? 0,
            canChange = row != null && can, changeGems = gems, nextChangeUtc = next?.ToString("O") ?? "",
            Config.patronShare, civs = Config.civs,
        };
    }

    /// <summary>Whether a change is allowed now, what it costs, and when the next one is (null = now).</summary>
    static (bool can, int gems, DateTime? next) ChangeTerms(GameDatabase.CivRow? row, DateTime now)
    {
        var c = Config;
        if (row == null) return (false, 0, null);
        if (row.changes == 0 && now < row.chosenUtc.AddDays(c.freeChangeDays)) return (true, 0, null);   // the free one
        var next = (row.changes == 0 ? row.chosenUtc : row.changedUtc).AddDays(c.changeCooldownDays);
        return now >= next ? (true, Math.Max(0, c.changeGems), null) : (false, Math.Max(0, c.changeGems), next);
    }

    /// <summary>The first choice. Null, or why not.</summary>
    public static string? Choose(GameDatabase db, string playerId, string? civId, DateTime now)
    {
        if (Get(civId) is not { } civ) return "Unknown civilization";
        return db.ChooseCiv(playerId, civ.id, now) ? null : "You already chose a civilization";
    }

    /// <summary>A later change: free once early on, then once per cooldown for gems. Null, or why not.</summary>
    public static string? Change(GameDatabase db, string playerId, string? civId, DateTime now)
    {
        if (Get(civId) is not { } civ) return "Unknown civilization";
        var row = db.GetCiv(playerId);
        if (row == null) return "Choose a civilization first";
        if (string.Equals(row.civ, civ.id, StringComparison.OrdinalIgnoreCase)) return "That is already your civilization";
        var (can, gems, next) = ChangeTerms(row, now);
        if (!can) return $"You can change again on {next:yyyy-MM-dd}";
        if (gems > 0 && !db.Spend(playerId, "gems", gems).ok) return "Not enough gems";
        if (!db.ChangeCiv(playerId, civ.id, row.changes, now))
        {
            if (gems > 0) db.Grant(playerId, "gems", gems);   // someone else changed it at the same moment: give them back
            return "Try again";
        }
        db.LogEvent(playerId, "civ_changed", $"{row.civ}>{civ.id}");
        return null;
    }
}

sealed record CivBody(string? civ);

partial class GameDatabase
{
    public sealed record CivRow(string civ, DateTime chosenUtc, int changes, DateTime changedUtc);

    void InitCivSchema(DbConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS player_civ (player_id TEXT NOT NULL PRIMARY KEY, civ TEXT NOT NULL, chosen_utc TEXT NOT NULL, changes INTEGER NOT NULL DEFAULT 0, changed_utc TEXT NOT NULL DEFAULT '');";
        cmd.ExecuteNonQuery();
    }

    static DateTime CivUtc(string s) => string.IsNullOrEmpty(s) ? DateTime.MinValue : DateTime.Parse(s, null, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime();

    public CivRow? GetCiv(string playerId) =>
        EventQuery("SELECT civ, chosen_utc, changes, changed_utc FROM player_civ WHERE player_id = $p",
            r => new CivRow(r.GetString(0), CivUtc(r.GetString(1)), r.GetInt32(2), CivUtc(r.GetString(3))), ("$p", playerId)).FirstOrDefault();

    /// <summary>True only the first time.</summary>
    public bool ChooseCiv(string playerId, string civ, DateTime now) =>
        EventExec(InsertOrIgnore("player_civ", "player_id, civ, chosen_utc, changes, changed_utc", "$p, $c, $t, 0, ''"),
            ("$p", playerId), ("$c", civ), ("$t", now.ToString("O"))) == 1;

    /// <summary>Only if nobody changed it since it was read (changes still as seen).</summary>
    public bool ChangeCiv(string playerId, string civ, int changesSeen, DateTime now) =>
        EventExec("UPDATE player_civ SET civ = $c, changes = changes + 1, changed_utc = $t WHERE player_id = $p AND changes = $n",
            ("$p", playerId), ("$c", civ), ("$t", now.ToString("O")), ("$n", changesSeen)) == 1;
}
