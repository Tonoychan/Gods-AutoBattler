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
    public const int StartCoins = 200;          // exactly one summon at Shrine I
    public const string FirstHeroName = "Hanuman";     // the guaranteed x1 summon
    public const string SecondHeroName = "Ganesha";    // 10 shards from the first Summon x10, combined in the Backpack
    public const string FirstSkillName = "20_WarCry";  // 10 shards from the second Summon x10, combined in Skills
    public const string ThirdHeroName = "Agni";        // the Level 0 reward
    public const int Level0Coins = 500, Level0Xp = 100;
    /// <summary>What the last Level 0 win gave, for the Rewards popup on its result screen.</summary>
    public static List<RewardItem> Level0Rewards;
    static readonly string[] Level0Enemies = { "Kubera", "Kamadeva" };   // weak, no skills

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

    /// <summary>Level 0: two weak heroes without skills against the player's lineup; a win gives the third hero, coins and hero XP.</summary>
    public static void StartLevel0()
    {
        var cat = GameCatalog.Instance;
        var req = new CustomBattle.Request { kind = "tutorial", title = "Level 0 · First battle", enemyName = "Demon scouts", maxRounds = 50, backdropLevel = 0 };
        for (int i = 0; i < Level0Enemies.Length; i++)
        {
            var def = cat.Hero(Level0Enemies[i]);
            if (def == null) continue;
            req.enemies.Add(new CustomBattle.Unit
            {
                hero = def.name, cell = new Vector2Int(i, 1), level = 1, useUnique = false, power = 0.5f,
                hp = Progression.MaxHealth(def.maxHealth, 1, Rarity.Common) / 2,
            });
        }
        req.onDone = res =>
        {
            res.lines ??= new List<string>();
            Level0Rewards = new List<RewardItem>();
            if (!res.won) { res.lines.Add("So close! Try Level 0 again from the town."); return; }
            var inv = PlayerInventory.Current;
            var third = cat.Hero(ThirdHeroName);
            if (third != null && inv.GrantHero(third.name))
            {
                res.lines.Add($"<color=#B0442E>{third.displayName} joins your heroes!</color>");
                Level0Rewards.Add(RewardItem.NewHero(third));
            }
            inv.AddCoins(Level0Coins);
            Level0Rewards.Add(RewardItem.Coins(Level0Coins));
            res.lines.Add($"+{Level0Coins:N0} coins");
            var team = PlayerLineup.Load().entries;
            foreach (var e in team) PlayerHeroes.Current.AddXp(e.hero, Level0Xp);
            if (team.Count > 0) res.lines.Add($"+{Level0Xp} hero XP for each hero in your team");
        };
        CustomBattle.Pending = req;
        SceneTransition.Load(GameScenes.Battle);
    }
}
