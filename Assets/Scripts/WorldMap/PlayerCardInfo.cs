using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>One of a player's most used heroes, for the Player card.</summary>
[Serializable]
public class HeroUse
{
    public string hero;
    public int level = 1, rarity, fights;
}

/// <summary>
/// What the Player card shows beyond the castle (name, tag, power, honor, status come from <see cref="MapCastle"/>):
/// player level, Town Hall, Arena rank, alliance name and most used heroes. Real players send theirs with the castle
/// profile (<see cref="Mine"/>); bots get one made up from their castle team (<see cref="Bot"/>).
/// </summary>
[Serializable]
public class PlayerCardInfo
{
    public const int TopHeroes = 5;

    public int level = 1, townHall = 1;
    /// <summary>Place in this week's Arena ranking; 0 = not on it.</summary>
    public int arenaRank;
    public string allianceName = "";
    public List<HeroUse> heroes = new List<HeroUse>();

    /// <summary>The player's own card, as other players see it.</summary>
    public static PlayerCardInfo Mine()
    {
        var ph = PlayerHeroes.Current;
        return new PlayerCardInfo
        {
            level = PlayerXp.Level,
            townHall = PlayerBuildings.Current.Level(Buildings.TownHall),
            arenaRank = Arena.PlayerRank(),
            allianceName = Alliance.Service.Mine?.name ?? "",
            heroes = HeroFights.Top(TopHeroes).Select(t =>
            {
                var e = ph.Hero(t.hero);
                return new HeroUse { hero = t.hero, level = e.level, rarity = (int)e.rarity, fights = t.fights };
            }).ToList(),
        };
    }

    /// <summary>The card of another castle: what its player sent, else one made up for a bot.</summary>
    public static PlayerCardInfo Of(MapCastle c, IWorldService w)
    {
        if (!string.IsNullOrEmpty(c.cardJson))
        {
            try
            {
                var got = JsonUtility.FromJson<PlayerCardInfo>(c.cardJson);
                if (got != null) return got;
            }
            catch (ArgumentException) { }   // an old or broken card: fall back to the made-up one
        }
        return Bot(c, w.CastleTeam(c));
    }

    /// <summary>A bot's card: level and Town Hall from its power, its castle team as its most used heroes. Same every time
    /// for the same castle.</summary>
    public static PlayerCardInfo Bot(MapCastle c, List<CustomBattle.Unit> team)
    {
        uint h = Hash(c.id);
        int level = Mathf.Clamp(3 + c.power / 2500, 3, 60);
        var card = new PlayerCardInfo
        {
            level = level,
            townHall = Mathf.Clamp(1 + level / 6, 1, 11),
            arenaRank = h % 10 < 3 ? 0 : (int)(h % 300) + 1,
            allianceName = string.IsNullOrEmpty(c.tag) ? "" : Alliance.Service.AllAlliances().FirstOrDefault(a => a != null && a.tag == c.tag)?.name ?? "",
        };
        int fights = 30 + (int)(h % 40);
        foreach (var u in (team ?? new List<CustomBattle.Unit>()).Where(u => u != null && !string.IsNullOrEmpty(u.hero)).Take(TopHeroes))
        {
            card.heroes.Add(new HeroUse { hero = u.hero, level = u.level, rarity = u.rarity, fights = fights });
            fights = Mathf.Max(1, fights - 4 - (int)((h >>= 3) % 7));
        }
        return card;
    }

    /// <summary>A string hash that is the same on every run (string.GetHashCode is not promised to be).</summary>
    static uint Hash(string s)
    {
        uint h = 2166136261;
        foreach (char ch in s ?? "") h = (h ^ ch) * 16777619;
        return h;
    }
}
