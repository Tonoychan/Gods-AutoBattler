using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What a finished level battle pays out: coins for a win (full on the first clear, half on replays) and XP for
/// every hero you own in the team, alive or not (a quarter on a loss). Draws give the loss share.
/// </summary>
public static class LevelRewards
{
    public class HeroGain
    {
        public HeroDefinition hero;
        public int xp, levelsGained, level;
        public bool atCap;
    }

    public class Result
    {
        public bool won, replay;
        public int coins, gems, xp;
        public readonly List<HeroGain> heroes = new List<HeroGain>();
    }

    public static Result Grant(int levelIndex, bool won, bool replay, IEnumerable<HeroDefinition> team)
    {
        var r = new Result { won = won, replay = replay };
        int fullCoins = Progression.FirstClearCoins(levelIndex);
        r.coins = !won ? 0 : replay ? Mathf.RoundToInt(fullCoins * Progression.ReplayCoinFactor) : fullCoins;
        if (won && !replay) r.gems = Gems.ChapterFirstClearGems(levelIndex);
        r.xp = Mathf.RoundToInt(Progression.LevelXp(levelIndex) * (won ? 1f : Progression.LossXpFactor));

        var inv = PlayerInventory.Current;
        var progress = PlayerHeroes.Current;
        foreach (var h in team)
        {
            if (h == null || !inv.OwnsHero(h.name)) continue;
            int gained = progress.AddXp(h.name, r.xp, false);
            r.heroes.Add(new HeroGain { hero = h, xp = r.xp, levelsGained = gained, level = progress.Level(h.name), atCap = progress.AtCap(h.name) });
        }
        progress.Save();
        if (r.coins > 0) inv.AddCoins(r.coins);
        if (r.gems > 0) inv.AddGems(r.gems);
        return r;
    }
}
