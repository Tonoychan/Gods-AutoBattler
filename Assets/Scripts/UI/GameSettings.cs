using System;
using UnityEngine;

/// <summary>
/// The player's settings (Profile > Settings), saved in PlayerPrefs. All sound goes through BattleSfx, which reads
/// SfxVolume and ButtonSounds; MusicVolume is stored for when the game gets music.
/// </summary>
public static class GameSettings
{
    const string SfxKey = "settings.sfxVolume", MusicKey = "settings.musicVolume", ButtonKey = "settings.buttonSounds", IdKey = "player.id";

    /// <summary>Volume of every sound effect (battle and buttons), 0..1.</summary>
    public static float SfxVolume
    {
        get => PlayerPrefs.GetFloat(SfxKey, 1f);
        set { PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
    }

    /// <summary>Music volume, 0..1 (no music yet: kept for when it arrives).</summary>
    public static float MusicVolume
    {
        get => PlayerPrefs.GetFloat(MusicKey, 1f);
        set { PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
    }

    /// <summary>The hover and click ticks of buttons (battle sounds are not affected).</summary>
    public static bool ButtonSounds
    {
        get => PlayerPrefs.GetInt(ButtonKey, 1) == 1;
        set { PlayerPrefs.SetInt(ButtonKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    /// <summary>A short id for bug reports, made once per install.</summary>
    public static string PlayerId
    {
        get
        {
            var id = PlayerPrefs.GetString(IdKey, "");
            if (id.Length == 0)
            {
                id = Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant();
                PlayerPrefs.SetString(IdKey, id);
                PlayerPrefs.Save();
            }
            return id;
        }
    }
}
