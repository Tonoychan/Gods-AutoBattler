using System.Linq;
using UnityEngine;

/// <summary>
/// Beast and High Beast types (user 2026-12-17): each type always has the same look (its own art) and a
/// small reward twist. Same table as the World server's BeastTypes.cs: keep the two in step. A site's name is its type.
/// </summary>
public static class BeastTypes
{
    public class Beast
    {
        public string name, look, twist;
        public float coinFactor = 1f, gemChance = 0.2f;
        public int shardBonus, foodPerLevel;
    }

    public class Boss
    {
        public string name, look, twist;
        public Color tint = Color.white;
        public int coinFactor = 1, gemFactor = 1, shardFactor = 1;
    }

    public static readonly Beast[] Beasts =
    {
        new Beast { name = "Rakshasa", look = "Rakshasa", gemChance = 0f, foodPerLevel = 300, twist = "Pays Food" },
        new Beast { name = "Naga", look = "Naga", gemChance = 0.6f, twist = "Gems more often" },
        new Beast { name = "Cyclops", look = "Cyclops", coinFactor = 2f, twist = "Double coins" },
        new Beast { name = "Minotaur", look = "Minotaur", gemChance = 0.6f, twist = "Gems more often" },
        new Beast { name = "Draugr", look = "Draugr", shardBonus = 2, twist = "More hero shards" },
        new Beast { name = "Troll", look = "Troll", gemChance = 0f, foodPerLevel = 300, twist = "Pays Food" },
        new Beast { name = "Ammit", look = "Ammit", coinFactor = 2f, twist = "Double coins" },
        new Beast { name = "Scorpion Man", look = "ScorpionMan", gemChance = 0.6f, twist = "Gems more often" },
        new Beast { name = "Oni", look = "Oni", shardBonus = 2, twist = "More hero shards" },
    };

    public static readonly Boss[] Bosses =
    {
        // the six High Beasts (real art, user 2026-12-19), only on the World Map; a tier's 6 bosses are one of each,
        // so each twist comes twice a tier. Older saves' Mahishasura / Ravana / Kumbhakarna are renamed by their id.
        new Boss { name = "Cerberus", look = "Cerberus", coinFactor = 2, twist = "Double coins" },
        new Boss { name = "Hydra", look = "Hydra", gemFactor = 2, twist = "Double gems" },
        new Boss { name = "Fenrir", look = "Fenrir", shardFactor = 2, twist = "Double hero shards" },
        new Boss { name = "Jormungandr", look = "Jormungandr", coinFactor = 2, twist = "Double coins" },
        new Boss { name = "Orochi", look = "Orochi", gemFactor = 2, twist = "Double gems" },
        new Boss { name = "Vritra", look = "Vritra", shardFactor = 2, twist = "Double hero shards" },
    };

    public static bool IsBeast(string name) => Beasts.Any(b => b.name == name);
    public static bool IsBoss(string name) => Bosses.Any(b => b.name == name);

    /// <summary>A beast's type by name; an older name falls back to a type picked from it (same on the server).</summary>
    public static Beast BeastOf(string name) => Beasts.FirstOrDefault(b => b.name == name) ?? Beasts[Stable(name) % Beasts.Length];
    public static Boss BossOf(string name) => Bosses.FirstOrDefault(b => b.name == name) ?? Bosses[Stable(name) % Bosses.Length];

    /// <summary>The type a boss of this id has ("r7" → the 8th in the cycle): renames an older save's bosses in place.</summary>
    public static Boss BossForId(string id) =>
        int.TryParse(id != null && id.Length > 1 ? id.Substring(1) : "", out int i) ? Bosses[i % Bosses.Length] : BossOf(id);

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

    static int Stable(string s) { int h = 0; foreach (char ch in s ?? "") h = unchecked(h * 31 + ch); return h & 0x7fffffff; }
}
