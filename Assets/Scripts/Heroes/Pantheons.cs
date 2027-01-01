using System.Collections.Generic;

/// <summary>Which pantheon a hero belongs to, for the Heroes screen's sections (user 2027-01-02). Matches the
/// civilizations' hero lists (world-server Civilizations.cs); heroes of no civilization are "Eastern" or "Other".</summary>
public static class Pantheons
{
    public static readonly string[] Order = { "Hindu", "Greek", "Norse", "Egyptian", "Eastern", "Other" };

    static readonly Dictionary<string, string[]> Members = new Dictionary<string, string[]>
    {
        { "Hindu", new[] { "Brahma", "Durga", "Ganesha", "Hanuman", "Kali", "Krishna", "Lakshmi", "Rama", "Shiva", "Vishnu", "Agni", "Annapurna",
                           "Bhudevi", "Chandra", "Ganga", "Indra", "Kamadeva", "Kartik", "Kubera", "Parvati", "Radha", "Rukmini", "Saraswati",
                           "Sita", "Surya", "Varuna", "Vayu", "Vishvakarma", "Yama", "Yamuna" } },
        { "Greek", new[] { "Aphrodite", "Apollo", "Ares", "Artemis", "Athena", "Hades", "Hera", "Hermes", "Poseidon", "Zeus" } },
        { "Norse", new[] { "Baldur", "Freya", "Heimdall", "Loki", "Odin", "Thor" } },
        { "Egyptian", new[] { "Anubis", "Isis", "Osiris", "Ra", "Set", "Thoth" } },
        { "Eastern", new[] { "Amaterasu", "Susanoo", "SunWukong", "ChangE", "Guanyin" } },
    };
    static Dictionary<string, string> of;

    public static string Of(string heroId)
    {
        if (of == null)
        {
            of = new Dictionary<string, string>();
            foreach (var kv in Members) foreach (var h in kv.Value) of[h] = kv.Key;
        }
        return heroId != null && of.TryGetValue(heroId, out var p) ? p : "Other";
    }

    /// <summary>The player's civilization's pantheon comes first.</summary>
    public static IEnumerable<string> OrderFor(string civId)
    {
        string first = civId switch { "bharata" => "Hindu", "hellas" => "Greek", "asgard" => "Norse", "kemet" => "Egyptian", _ => null };
        if (first != null) yield return first;
        foreach (var p in Order) if (p != first) yield return p;
    }
}
