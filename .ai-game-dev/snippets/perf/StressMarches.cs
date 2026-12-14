using System.Collections.Generic;
using UnityEngine;

public static class StressMarches
{
    /// <summary>Every bot castle sends `squads` marches of 4 heroes at random other castles, already mid-way (fought = true: no fights, no mail).</summary>
    public static int Add(int squads = 4)
    {
        var st = World.Service.State;
        var castles = new List<MapCastle>(st.castles);
        var heroes = new List<string>();
        foreach (var h in GameCatalog.Instance.heroes) if (h != null) heroes.Add(h.name);
        var rng = new System.Random(7);
        long now = System.DateTime.UtcNow.Ticks;
        int n = 0;
        foreach (var c in castles)
        {
            if (c.isPlayer) continue;
            for (int sq = 0; sq < squads; sq++)
            {
                var t = castles[rng.Next(castles.Count)];
                if (t == c) continue;
                long trip = System.Math.Max(LocalWorldService.Trip(c.x, c.y, t.x, t.y), System.TimeSpan.FromMinutes(3).Ticks);
                long start = now - (long)(rng.NextDouble() * trip * 0.6);
                var team = new List<string>();
                for (int i = 0; i < 4; i++) team.Add(heroes[rng.Next(heroes.Count)]);
                st.botMarches.Add(new March { marchId = $"stress{n}@{start}", target = t.id, fromX = c.x, fromY = c.y, toX = t.x, toY = t.y,
                    start = start, arrive = start + trip, back = start + 2 * trip, heroes = team, owner = c.name, ownerTag = c.tag ?? "",
                    hostile = false, fought = true, squad = sq });
                n++;
            }
        }
        return n;
    }
}
