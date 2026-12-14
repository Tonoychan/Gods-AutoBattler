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

    /// <summary>A bot castle's card: <see cref="Made"/> from its power and castle team.</summary>
    public static PlayerCardInfo Bot(MapCastle c, List<CustomBattle.Unit> team) =>
        Made(c.id, c.power, c.tag, (team ?? new List<CustomBattle.Unit>()).Where(u => u != null)
            .Select(u => new HeroUse { hero = u.hero, level = u.level, rarity = u.rarity }));

    /// <summary>A made-up card for a bot (no real numbers exist): level and Town Hall from its power, the heroes given as
    /// its most used (none given: some from the catalog). Same every time for the same id.</summary>
    public static PlayerCardInfo Made(string id, int power, string tag, IEnumerable<HeroUse> team)
    {
        uint h = Hash(id);
        var given = (team ?? Enumerable.Empty<HeroUse>()).Where(u => u != null && !string.IsNullOrEmpty(u.hero)).ToList();
        // never below their best hero's level (a level-4 player with level-23 heroes reads wrong)
        int level = Mathf.Clamp(Mathf.Max(3 + power / 2500, given.Count > 0 ? given.Max(u => u.level) : 0), 3, 60);
        int arena = Arena.RankOf(id);
        var card = new PlayerCardInfo
        {
            level = level,
            townHall = Mathf.Clamp(1 + level / 6, 1, 11),
            arenaRank = arena > 0 ? arena : h % 10 < 3 ? 0 : (int)(h % 300) + 300,   // off the board: below its last place
            allianceName = string.IsNullOrEmpty(tag) ? "" : Alliance.Service.AllAlliances().FirstOrDefault(a => a != null && a.tag == tag)?.name ?? "",
        };
        var list = given.GroupBy(u => u.hero).Select(g => g.First()).Take(TopHeroes).ToList();
        if (list.Count == 0 && GameCatalog.Instance != null)
        {
            var all = GameCatalog.Instance.heroes.Where(x => x != null).ToList();
            for (int i = 0; i < TopHeroes && all.Count > 0; i++)
            {
                var pick = all[(int)((h >> i) % (uint)all.Count)];
                all.Remove(pick);
                list.Add(new HeroUse { hero = pick.name, level = Mathf.Clamp(level - 4 + (int)((h >> (i + 3)) % 8), 1, 60), rarity = (int)((h >> (i + 5)) % 4) });
            }
        }
        int fights = 30 + (int)(h % 40);
        foreach (var u in list)
        {
            card.heroes.Add(new HeroUse { hero = u.hero, level = Mathf.Max(1, u.level), rarity = u.rarity, fights = fights });
            fights = Mathf.Max(1, fights - 4 - (int)((h >>= 3) % 7));
        }
        return card;
    }

    /// <summary>A string hash that is the same on every run (string.GetHashCode is not promised to be).</summary>
    public static uint Hash(string s)
    {
        uint h = 2166136261;
        foreach (char ch in s ?? "") h = (h ^ ch) * 16777619;
        return h;
    }
}
