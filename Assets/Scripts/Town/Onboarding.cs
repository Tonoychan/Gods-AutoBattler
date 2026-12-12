using UnityEngine;

/// <summary>
/// First-launch tutorial state: which step the player is on (saved, so it resumes after a restart).
/// A save that already has a rebuilt Summon Shrine (any game from before onboarding existed) counts as done.
/// Steps run in order; TownController.RunOnboarding shows each one.
/// </summary>
public static class Onboarding
{
    public const string Key = "onboarding.step";
    public const int RebuildShrine = 0, GotCoins = 1, SummonOnce = 2, FirstHero = 3, LeaveSummon = 4,
                     OpenHeroes = 5, HeroesIntro = 6, HeroesToSummon = 7, SummonTenHero = 8, SummonTenSkill = 9, LeaveSummon2 = 10,
                     OpenSkills = 11, CombineSkill = 12, LeaveSkills = 13,
                     OpenBackpack = 14, HeroTab = 15, CombineHero = 16, CloseBackpack = 17,
                     OpenLineup = 18, InLineup = 19,   // the lineup / first battle steps come next
                     Done = 99;
    public const int StartCoins = 200;          // exactly one summon at Shrine I
    public const string FirstHeroName = "Hanuman";     // the guaranteed x1 summon
    public const string SecondHeroName = "Ganesha";    // 10 shards from the first Summon x10, combined in the Backpack
    public const string FirstSkillName = "20_WarCry";  // 10 shards from the second Summon x10, combined in Skills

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
    /// <summary>The tutorial has reached (or passed) this step: what it unlocks is open.</summary>
    public static bool Reached(int step) => Step >= step;
}
