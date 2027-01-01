using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// First-launch tutorial state: which step the player is on (saved, so it resumes after a restart).
/// A save that already has a rebuilt Summon Shrine (any game from before onboarding existed) counts as done.
/// Steps run in order; TownController.RunOnboarding shows each one.
/// </summary>
public static class Onboarding
{
    public const string Key = "onboarding.step";
    /// <summary>The Quests tutorial (Daily Quests unlock, stage 1-5) has been shown; cleared by Reset All Game Data.</summary>
    public const string QuestsTutorialKey = "tutorial.quests";
    /// <summary>The Arena intro (was the Town Hall III tutorial) has been shown; cleared by Reset All Game Data.</summary>
    public const string TownHall3TutorialKey = "tutorial.townhall3";
    /// <summary>Features whose short unlock intro has been shown, comma-separated ids; cleared by Reset All Game Data.</summary>
    public const string UnlockIntrosKey = "tutorial.unlocks";
    public const int RebuildShrine = 0, GotCoins = 1, SummonOnce = 2, FirstHero = 3, LeaveSummon = 4,
                     OpenHeroes = 5, HeroesIntro = 6, HeroesToSummon = 7, SummonTenHero = 8, SummonTenSkill = 9, LeaveSummon2 = 10,
                     OpenSkills = 11, CombineSkill = 12, LeaveSkills = 13,
                     OpenBackpack = 14, HeroTab = 15, CombineHero = 16, CloseBackpack = 17,
                     OpenLineup = 18,
                     // Lineup scene (LineupController.RunOnboarding); reopening it restarts these from PickHero1
                     PickHero1 = 19, PlaceHero1 = 20, PickHero2 = 21, PlaceHero2 = 22, AttackOrder = 23, SelectHero2 = 24, MoveHero2 = 25,
                     SignatureSkill = 26, EquipSlots = 27, SelectHero1 = 28, TapSlot = 29, PickSkill = 30, EquipSkill = 31,
                     Experiment = 32, MaxTeam = 33, LeaveLineup = 34,
                     TapLevel0 = 35,
                     // Battle scene (LevelBattleController.RunOnboarding); leaving early goes back to TapLevel0
                     BattleIntro = 36, BattleSkills = 37, BattleHp = 38, SpeedUp = 39, Fighting = 40, TapLog = 41, LogInfo = 42, BattleTown = 43,
                     GoodLuck = 44,
                     Done = 99;
    public const int InLineup = PickHero1;
    internal const int LegacyStartCoins = 200;
    internal const string LegacyFirstHeroId = "Hanuman";
    internal const string LegacySecondHeroId = "Ganesha";
    internal const string LegacyFirstSkillId = "20_WarCry";
    internal const string LegacyThirdHeroId = "Vishnu";   // not the x10 shards' hero (Ganesha): the player owns that one by Level 0
    internal const int LegacyLevel0Coins = 500;
    internal const int LegacyLevel0Xp = 100;
    internal static readonly string[] LegacyLevel0EnemyIds = { "DraugrFoe", "RakshasaFoe" };

    public static int StartCoins => BlueprintOnboarding.StartCoins;
    // the chosen civilization's three heroes (Docs/Civilizations.md), else the blueprint's / built-in ones
    public static string FirstHeroName => CivClient.TutorialHero(0) ?? BlueprintOnboarding.FirstHeroId;
    public static string SecondHeroName => CivClient.TutorialHero(1) ?? BlueprintOnboarding.SecondHeroId;
    public static string FirstSkillName => BlueprintOnboarding.FirstSkillId;
    public static string ThirdHeroName => CivClient.TutorialHero(2) ?? BlueprintOnboarding.ThirdHeroId;
    public static int Level0Coins => BlueprintOnboarding.Level0Coins;
    public static int Level0Xp => BlueprintOnboarding.Level0XpPerHero;

    /// <summary>What the last Level 0 win gave, for the Rewards popup on its result screen.</summary>
    public static List<RewardItem> Level0Rewards;

    public static int Step
    {
        get
        {
            // decided once and saved: rebuilding the shrine mid-tutorial must not make it look "done"
            if (!PlayerPrefs.HasKey(Key))
            {
                int initial;
                if (PlayerBuildings.Current.IsRuined(Buildings.SummonShrine))
                    initial = RebuildShrine;
                else if (BlueprintOnboarding.SkipIfShrineAlreadyBuilt)
                    initial = BlueprintOnboarding.ShrineBuiltSkipStep;
                else
                    initial = RebuildShrine;
                Step = initial;
            }
            return PlayerPrefs.GetInt(Key);
        }
        set
        {
            if (value >= Done && PlayerPrefs.GetInt(Key, Done) < Done) NewPlayerScreen.TutorialFinished();   // not an older save that skips it
            if (value > PlayerPrefs.GetInt(Key, -1)) Tracking.Event(value >= Done ? "tutorial_done" : "tutorial_step", ("step", value));   // the tutorial funnel
            bool finishing = value >= Done && PlayerPrefs.GetInt(Key, Done) < Done;
            PlayerPrefs.SetInt(Key, value);
            PlayerPrefs.Save();
            if (finishing) PhoneNotifications.AskOnceAfterTutorial();   // notifications permission: after the tutorial, not at launch
            SaveSync.ProfileChanged();   // name, avatar, lineups and tutorial steps live on the server too
        }
    }

    public static bool IsDone => !LiveGameData.AllowTutorial || Step >= Done;
    /// <summary>The tutorial has reached (or passed) this step: what it unlocks is open.</summary>
    public static bool Reached(int step) => !LiveGameData.AllowTutorial || Step >= step;

    /// <summary>Level 0: two weak heroes without skills against the player's lineup; a win gives the third hero, coins and hero XP.</summary>
    public static void StartLevel0()
    {
        var cat = GameCatalog.Instance;
        var req = new CustomBattle.Request
        {
            kind = "tutorial",
            title = "Level 0 · First battle",
            enemyName = "Demon scouts",
            maxRounds = BlueprintOnboarding.Level0MaxRounds,
            backdropLevel = 0,
        };
        var enemyIds = BlueprintOnboarding.Level0EnemyIds;
        for (int i = 0; i < enemyIds.Length; i++)
        {
            var def = cat.Hero(enemyIds[i]);
            if (def == null) continue;
            int maxHp = Progression.MaxHealth(def.maxHealth, 1, Rarity.Common);
            req.enemies.Add(new CustomBattle.Unit
            {
                hero = def.name,
                cell = new Vector2Int(i, 1),
                level = 1,
                useUnique = false,
                power = BlueprintOnboarding.Level0EnemyPower,
                hp = BlueprintOnboarding.Level0EnemyHpHalf ? maxHp / 2 : maxHp,
            });
        }
        req.onDone = res =>
        {
            res.lines ??= new List<string>();
            Level0Rewards = new List<RewardItem>();
            if (!res.won) { res.lines.Add("So close! Try Level 0 again from the town."); return; }
            var inv = PlayerInventory.Current;
            var third = cat.Hero(ThirdHeroName);
            var team = PlayerLineup.Load().entries;
            if (third != null && !inv.OwnsHero(third.name))
            {
                res.lines.Add($"<color=#B0442E>{third.displayName} joins your heroes!</color>");
                Level0Rewards.Add(RewardItem.NewHero(third));
            }
            Level0Rewards.Add(RewardItem.Coins(Level0Coins));
            res.lines.Add($"+{RewardItem.Short(Level0Coins)} coins");
            // the server pays it, once an account (the fight itself is still the device's: Docs/ServerRewards.md step 2)
            _ = TutorialGifts.Claim("level0", () =>
            {
                if (third != null) inv.GrantHero(third.name);
                inv.AddCoins(Level0Coins);
                foreach (var e in team) PlayerHeroes.Current.AddXp(e.hero, Level0Xp);
            }, team: team.ConvertAll(e => e.hero));
            if (team.Count > 0) res.lines.Add($"+{Level0Xp} hero XP for each hero in your team");
        };
        CustomBattle.Pending = req;
        SceneTransition.Load(GameScenes.Battle);
    }
}
