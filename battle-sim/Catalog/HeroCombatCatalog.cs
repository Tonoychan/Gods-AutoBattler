using System.Text.Json;

namespace BattleSim;

public sealed class HeroCombatEntry
{
    public required string Id { get; init; }
    public string DisplayName { get; init; } = "";
    public int MaxHealth { get; init; } = 100;
    public HeroStats BaseStats { get; init; }
    /// <summary>Hero signature skill asset name (from Unity export).</summary>
    public string? UniqueSkillId { get; init; }
    /// <summary>Unity HeroAttackStyle: 0 battle default, 1 ranged only, 2 melee only.</summary>
    public int AttackStyle { get; init; }
    /// <summary>Ranged attacks shoot an arrow (physical) instead of the beam.</summary>
    public bool ArrowShot { get; init; }
    /// <summary>Melee attacks deal magical damage from Intelligence.</summary>
    public bool MagicalMelee { get; init; }
    /// <summary>One of the heroes players and bots use now. False: seasonal heroes, summons and monsters.</summary>
    public bool Playable { get; init; } = true;
    /// <summary>Unity HeroRole: Attacker, Tank, Healer or Support.</summary>
    public string Role { get; init; } = "Attacker";
}

/// <summary>Server-side hero combat data (exported from Unity HeroDefinition assets).</summary>
public sealed class HeroCombatCatalog
{
    readonly Dictionary<string, HeroCombatEntry> byId;

    HeroCombatCatalog(Dictionary<string, HeroCombatEntry> byId) => this.byId = byId;

    public int Count => byId.Count;

    /// <summary>The heroes players and bots use now; TryGet also finds seasonal ones, summons and monsters.</summary>
    public IReadOnlyList<string> ListHeroIds() => byId.Values.Where(e => e.Playable).Select(e => e.Id).ToList();

    public bool TryGet(string heroId, out HeroCombatEntry entry)
    {
        if (string.IsNullOrWhiteSpace(heroId))
        {
            entry = null!;
            return false;
        }
        return byId.TryGetValue(heroId.Trim(), out entry!);
    }

    /// <summary>The file fights read when none is given (the server sets its own); null = look for server/ above the program.</summary>
    public static string? DefaultPath { get; set; }

    public static string ResolveDefaultDataPath()
    {
        if (DefaultPath != null) return DefaultPath;
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++)
        {
            var candidate = Path.Combine(dir, "server", "hero-combat.json");
            if (File.Exists(candidate)) return candidate;
            dir = Directory.GetParent(dir)?.FullName;
        }

        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "server", "hero-combat.json"));
    }

    public static HeroCombatCatalog Load(string path)
    {
        var map = new Dictionary<string, HeroCombatEntry>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path))
            return new HeroCombatCatalog(map);

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        if (!root.TryGetProperty("heroes", out var heroesEl))
            return new HeroCombatCatalog(map);

        if (heroesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var h in heroesEl.EnumerateArray())
                AddHero(map, h, null);
        }
        else if (heroesEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in heroesEl.EnumerateObject())
                AddHero(map, prop.Value, prop.Name);
        }

        return new HeroCombatCatalog(map);
    }

    static void AddHero(Dictionary<string, HeroCombatEntry> map, JsonElement h, string? idOverride)
    {
        string? id = idOverride;
        if (string.IsNullOrEmpty(id) && h.TryGetProperty("id", out var idEl))
            id = idEl.GetString();
        if (string.IsNullOrWhiteSpace(id)) return;

        string display = id!;
        if (h.TryGetProperty("displayName", out var dn))
            display = dn.GetString() ?? display;

        int maxHp = 100;
        if (h.TryGetProperty("maxHealth", out var mh))
            maxHp = Math.Max(1, mh.GetInt32());

        var baseStats = ReadBaseStats(h);
        string? uniqueSkill = null;
        if (h.TryGetProperty("uniqueSkillId", out var us) && us.ValueKind == JsonValueKind.String)
            uniqueSkill = us.GetString();
        map[id!] = new HeroCombatEntry
        {
            Id = id!,
            DisplayName = display,
            MaxHealth = maxHp,
            BaseStats = baseStats,
            UniqueSkillId = uniqueSkill,
            AttackStyle = h.TryGetProperty("attackStyle", out var st) ? st.GetInt32() : 0,
            ArrowShot = h.TryGetProperty("rangedShot", out var rs) && rs.GetInt32() == 1,
            MagicalMelee = h.TryGetProperty("magicalMelee", out var mm) && mm.ValueKind == JsonValueKind.True,
            Playable = !h.TryGetProperty("playable", out var pl) || pl.ValueKind != JsonValueKind.False,
            Role = h.TryGetProperty("role", out var ro) ? ro.GetString() ?? "Attacker" : "Attacker",
        };
    }

    static HeroStats ReadBaseStats(JsonElement h)
    {
        if (!h.TryGetProperty("baseStats", out var bs))
            return new HeroStats(10, 5, 10, 5, 10, 5);

        static int V(JsonElement el, string name, int fallback) =>
            el.TryGetProperty(name, out var p) ? p.GetInt32() : fallback;

        return new HeroStats(
            V(bs, "attack", 10),
            V(bs, "defense", 5),
            V(bs, "speed", 10),
            V(bs, "armour", 5),
            V(bs, "intelligence", 10),
            V(bs, "luck", 5));
    }
}