/// <summary>March targets resolved on the world-server (steps 5.4–5.7).</summary>
public static class WorldFightTargets
{
    public static bool IsServerResolved(string targetId)
    {
        if (string.IsNullOrEmpty(targetId)) return false;
        char c = char.ToLowerInvariant(targetId[0]);
        return c is 'c' or 'm' or 'p' or 'b' or 'r' or 'i' or 'd' or 'v';
    }
}