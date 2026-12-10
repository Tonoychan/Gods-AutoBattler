using UnityEngine;

/// <summary>The player's own details shown around the UI.</summary>
public static class PlayerProfile
{
    /// <summary>The player's name, set on the profile screen.</summary>
    public static string Name => PlayerPrefs.GetString("player.name", "Player");
}
