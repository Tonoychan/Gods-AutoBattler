using UnityEngine;

/// <summary>
/// First-launch tutorial state: which step the player is on (saved, so it resumes after a restart).
/// A save that already has a rebuilt Summon Shrine (any game from before onboarding existed) counts as done.
/// </summary>
public static class Onboarding
{
    public const string Key = "onboarding.step";
    public const int RebuildShrine = 0, GotCoins = 1, SummonOnce = 2, FirstHero = 3, Done = 99;
    public const int StartCoins = 200;          // exactly one summon at Shrine I
    public const string FirstHeroName = "Hanuman";

    public static int Step
    {
        get
        {
            // decided once and saved: rebuilding the shrine mid-tutorial must not make it look "done"
            if (!PlayerPrefs.HasKey(Key)) Step = PlayerBuildings.Current.IsRuined(Buildings.SummonShrine) ? RebuildShrine : Done;
            return PlayerPrefs.GetInt(Key);
        }
        set { PlayerPrefs.SetInt(Key, value); PlayerPrefs.Save(); }
    }

    public static bool IsDone => Step >= Done;
}
