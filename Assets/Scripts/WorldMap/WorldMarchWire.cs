using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>JSON shapes for world-server march endpoints (step 5.3).</summary>
public static class WorldMarchMapper
{
    public static March ToMarch(WorldServer.WorldMarchWire dto)
    {
        if (dto == null) return null;
        return new March
        {
            marchId = dto.id,
            squad = dto.squad,
            target = dto.targetId,
            fromX = dto.fromX,
            fromY = dto.fromY,
            toX = dto.toX,
            toY = dto.toY,
            start = Ticks(dto.start),
            arrive = Ticks(dto.arrive),
            back = Ticks(dto.back),
            fought = dto.fought,
            rally = dto.rally,
            rallyOf = dto.rallyOf ?? "",
            heroes = dto.heroes != null ? new List<string>(dto.heroes) : new List<string>(),
            joined = Joined(dto.joinedJson),
            returnTicks = dto.returnSeconds > 0 ? TimeSpan.FromSeconds(dto.returnSeconds).Ticks : 0,
        };
    }

    /// <summary>A rally's other squads (world-server WorldRallyFightService.OthersJson).</summary>
    static List<RallyMember> Joined(string json)
    {
        var list = new List<RallyMember>();
        if (string.IsNullOrEmpty(json) || json[0] != '{') return list;
        var root = UnityEngine.JsonUtility.FromJson<RallyJoinedSyncJson>(json);
        if (root?.members == null) return list;
        foreach (var j in root.members)
        {
            var m = new RallyMember { name = j.name, power = j.power, joinAt = Ticks(j.joinAtUtc), fromX = j.x, fromY = j.y, bot = j.bot };
            foreach (var h in j.heroes ?? new string[0]) m.team.Add(new CustomBattle.Unit { hero = h });
            list.Add(m);
        }
        return list;
    }

    public static long Ticks(string iso)
    {
        if (string.IsNullOrEmpty(iso)) return 0;
        return DateTime.Parse(iso, null, DateTimeStyles.RoundtripKind).ToUniversalTime().Ticks;
    }

    [Serializable] class HitsWire { public string[] hits; }

    /// <summary>A castle's latest hits: the server's JSON list of UTC times, as ticks.</summary>
    public static System.Collections.Generic.List<long> Hits(string json)
    {
        var list = new System.Collections.Generic.List<long>();
        if (string.IsNullOrEmpty(json)) return list;
        // JsonUtility can't read a bare list
        foreach (var iso in UnityEngine.JsonUtility.FromJson<HitsWire>("{\"hits\":" + json + "}").hits ?? Array.Empty<string>()) list.Add(Ticks(iso));
        return list;
    }
}