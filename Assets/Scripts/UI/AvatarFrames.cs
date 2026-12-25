using System.Linq;
using UnityEngine;

/// <summary>The avatar frames there are (world-server EventBoards: reward kind "frame"), the rarest first. The player wears the rarest they have.</summary>
// shortcut: no choice between them; add a picker to the Profile when players own several
public static class AvatarFrames
{
    static readonly (string id, string name, Color tint)[] All =
    {
        ("king", "King's frame", new Color(0.62f, 0.2f, 0.85f)),
        ("champion", "Champion's frame", new Color(0.86f, 0.22f, 0.16f)), ("trimurti", "Trimurti frame", new Color(0.93f, 0.47f, 0.1f)),   // the top of the Trimurti tower ("finalist", "Silver frame", new Color(0.78f, 0.82f, 0.87f)), ("third", "Bronze frame", new Color(0.72f, 0.43f, 0.2f)),
        ("golden", "Golden frame", new Color(0.96f, 0.65f, 0.14f)), ("laurel", "Laurel frame", new Color(0.18f, 0.62f, 0.42f)),
    };

    public static string Name(string id) => All.FirstOrDefault(f => f.id == id).name ?? "Avatar frame";
    public static Color Tint(string id) => All.Any(f => f.id == id) ? All.First(f => f.id == id).tint : new Color(0.96f, 0.65f, 0.14f);
    /// <summary>The one the player wears, or null.</summary>
    public static string Worn => All.FirstOrDefault(f => LiveEvents.HasFrame(f.id)).id;
}
