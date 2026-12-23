/// <summary>
/// The kingdom this request is for: its player's. Everything shared by players (the map, alliances, boards, chat, sieges, tournaments) belongs to one kingdom, and the code that
/// works on it asks here. Set once a request (Program.cs); outside a request it is the first kingdom.
/// </summary>
static class Kingdom
{
    public const string First = "dev-1";   // the name it has had since there was only one
    static readonly AsyncLocal<string?> current = new();

    public static string Id => current.Value ?? First;
    public static void Enter(string id) => current.Value = id;

    /// <summary>Part of the key of everything stored for a run of an event here ("" for the first kingdom, whose keys are older than this).</summary>
    public static string KeyPart => KeyPartOf(Id);
    public static string KeyPartOf(string id) => id == First ? "" : $"~{id}~";

    /// <summary>Does something in another kingdom than the request's own.</summary>
    public static T In<T>(string id, Func<T> act)
    {
        var mine = current.Value;
        current.Value = id;
        try { return act(); }
        finally { current.Value = mine; }
    }

    /// <summary>SQL: only rows whose key belongs to this kingdom. column is a name from the code, never input.</summary>
    public static string Owns(string column) => Id == First ? $"{column} NOT LIKE '%~%'" : $"{column} LIKE '%{KeyPart}%'";

    public static int Number(string id) => id == First ? 1 : int.Parse(id[1..]);
    public static string Name(string id) => $"Kingdom {Number(id)}";
}
