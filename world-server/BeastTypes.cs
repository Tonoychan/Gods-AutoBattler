using BattleSim;

/// <summary>
/// Beast and High Beast types (user 2026-12-17): each type always has the same look and a small reward twist.
/// Same table as Unity BeastTypes (Assets/Scripts/WorldMap/BeastTypes.cs): keep the two in step.
/// A site's Name is its type.
/// </summary>
static class BeastTypes
{
    public sealed record Beast(string Name, string Look, string Stats, float CoinFactor, float GemChance, int ShardBonus, int FoodPerLevel);
    /// <summary>Stats: the hero whose combat stats the fight uses (the beast art has none here; Unity's beast
    /// definition copied the same hero's).</summary>
    public sealed record Boss(string Name, string Look, string Stats, int CoinFactor, int GemFactor, int ShardFactor);

    public static readonly Beast[] Beasts =
    {
        new("Rakshasa", "Rakshasa", "Yama", 1f, 0f, 0, 300),     // Food instead of the gem chance
        new("Naga", "Naga", "Varuna", 1f, 0.6f, 0, 0),       // gems more often
        new("Cyclops", "Cyclops", "Shiva", 2f, 0.2f, 0, 0),
        new("Minotaur", "Minotaur", "Yama", 1f, 0.6f, 0, 0),
        new("Draugr", "Draugr", "Kubera", 1f, 0.2f, 2, 0),
        new("Troll", "Troll", "Varuna", 1f, 0f, 0, 300),
        new("Ammit", "Ammit", "Shiva", 2f, 0.2f, 0, 0),
        new("Scorpion Man", "ScorpionMan", "Yama", 1f, 0.6f, 0, 0),
        new("Oni", "Oni", "Kubera", 1f, 0.2f, 2, 0),
    };

    public static readonly Boss[] Bosses =
    {
        // the six High Beasts, one of each a tier (older Mahishasura / Ravana / Kumbhakarna rows renamed by id)
        new("Cerberus", "Cerberus", "Kali", 2, 1, 1),            // double coins
        new("Hydra", "Hydra", "Brahma", 1, 2, 1),                // double gems
        new("Fenrir", "Fenrir", "Ganesha", 1, 1, 2),             // double hero shards
        new("Jormungandr", "Jormungandr", "Kali", 2, 1, 1),      // double coins
        new("Orochi", "Orochi", "Kali", 1, 2, 1),                // double gems
        new("Vritra", "Vritra", "Kali", 1, 1, 2),                // double hero shards
    };

    static readonly HeroStats MonsterStats = new(10, 5, 10, 5, 10, 5);
    const int MonsterHealth = 100;

    /// <summary>A stand-in gives a monster its skill and attack style only: its strength stays the same when heroes are rebalanced.</summary>
    public static void UseMonsterStats(FightUnit unit, int level, int rarity)
    {
        unit.Stats = Progression.Stats(MonsterStats, level, (Rarity)rarity);
        unit.MaxHp = unit.Hp = Progression.MaxHealth(MonsterHealth, level, (Rarity)rarity);
    }

    public static bool IsBeast(string? name) => Beasts.Any(b => b.Name == name);
    public static bool IsBoss(string? name) => Bosses.Any(b => b.Name == name);

    /// <summary>The type a boss of this id has ("r7" → the 8th in the cycle).</summary>
    public static Boss BossForId(string id) =>
        int.TryParse(id.Length > 1 ? id[1..] : "", out int i) ? Bosses[i % Bosses.Length] : BossOf(id);

    /// <summary>A beast's type by name; an older name falls back to a type picked from it (stable across runtimes).</summary>
    public static Beast BeastOf(string? name) => Beasts.FirstOrDefault(b => b.Name == name) ?? Beasts[Stable(name) % Beasts.Length];
    public static Boss BossOf(string? name) => Bosses.FirstOrDefault(b => b.Name == name) ?? Bosses[Stable(name) % Bosses.Length];

    /// <summary>The campaign's villains (user 2026-12-22): they also fight at resource points, as building guards, beside
    /// beasts and High Beasts, and in expeditions. Same order in Unity and world-server: a team is picked by place in it.</summary>
    public static readonly string[] AllVillains =
    {
        "BabaYaga", "Bhasmasura", "Circe", "Echidna", "Eris", "Hel", "Hiranyakashipu", "Humbaba", "Kronos", "Kumbhakarna",
        "Mahishasura", "Medusa", "Narakasura", "Pazuzu", "Raktabija", "Ravana", "Sekhmet", "Surtr", "Thrym",
    };

    /// <summary>Different villains for a place: the same key gives the same ones in the game and on the server, so a scout
    /// report shows who will fight. Their number is prime, so any step visits each once.</summary>
    public static string[] Villains(string key, int count)
    {
        int h = Stable(key), n = AllVillains.Length, step = 1 + h / n % (n - 1);
        return Enumerable.Range(0, count).Select(i => AllVillains[(h % n + i * step) % n]).ToArray();
    }

    static int Stable(string? s) { int h = 0; foreach (char ch in s ?? "") h = h * 31 + ch; return h & 0x7fffffff; }
}
