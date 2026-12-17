/// <summary>
/// Beast and High Beast types (user 2026-12-17): each type always has the same look and a small reward twist.
/// Same table as Unity BeastTypes (Assets/Scripts/WorldMap/BeastTypes.cs): keep the two in step.
/// A site's Name is its type.
/// </summary>
static class BeastTypes
{
    public sealed record Beast(string Name, string Look, float CoinFactor, float GemChance, int ShardBonus, int FoodPerLevel);
    public sealed record Boss(string Name, string Look, int CoinFactor, int GemFactor, int ShardFactor);

    public static readonly Beast[] Beasts =
    {
        new("Rakshasa", "Yama", 1f, 0f, 0, 300),     // Food instead of the gem chance
        new("Asura", "Kubera", 2f, 0.2f, 0, 0),      // double coins
        new("Naga", "Varuna", 1f, 0.6f, 0, 0),       // gems more often
        new("Vetala", "Shiva", 1f, 0.2f, 2, 0),      // more hero shards
    };

    public static readonly Boss[] Bosses =
    {
        new("Mahishasura", "Kali", 2, 1, 1),         // double coins
        new("Ravana", "Brahma", 1, 2, 1),            // double gems
        new("Kumbhakarna", "Ganesha", 1, 1, 2),      // double hero shards
    };

    public static bool IsBeast(string? name) => Beasts.Any(b => b.Name == name);

    /// <summary>A beast's type by name; an older name falls back to a type picked from it (stable across runtimes).</summary>
    public static Beast BeastOf(string? name) => Beasts.FirstOrDefault(b => b.Name == name) ?? Beasts[Stable(name) % Beasts.Length];
    public static Boss BossOf(string? name) => Bosses.FirstOrDefault(b => b.Name == name) ?? Bosses[Stable(name) % Bosses.Length];

    static int Stable(string? s) { int h = 0; foreach (char ch in s ?? "") h = h * 31 + ch; return h & 0x7fffffff; }
}
