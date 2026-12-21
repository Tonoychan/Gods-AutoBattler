using BattleSim;

/// <summary>
/// Development and Technical research (Unity Research.cs: every such line is 1% a level, ids "&lt;line&gt;.&lt;tier&gt;"),
/// read from the research the server owns (Town, Docs/ServerAuthority.md phase 1).
/// </summary>
static class ResearchBonus
{
    /// <summary>Total percent of a line, e.g. "teleport" or "forager".</summary>
    public static int Percent(GameDatabase db, string playerId, string line) =>
        Math.Clamp(Levels(db, playerId).Where(x => x.id.StartsWith(line + ".")).Sum(x => x.level), 0, 100);

    /// <summary>The Combat research's percent per stat (ResearchCombat indexes), for the player's heroes in server fights.</summary>
    public static int[] CombatPercents(GameDatabase db, string playerId) => ResearchCombat.Percents(Levels(db, playerId));

    /// <summary>The alliance's stat bonus per stat (ResearchCombat indexes), as Unity AllianceBonus.StatPercent: United Might /
    /// Vitality / Guard 1% a level, plus the Neutral-Buildings the alliance holds (Small HP 1%, Medium ATK 1%, Big DEF 2%,
    /// Throne 3% to every stat). All of it is the server's own data.</summary>
    public static int[] AlliancePercents(GameDatabase db, string playerId)
    {
        var pct = new int[ResearchCombat.Count];
        var m = db.GetAllianceMember(playerId);
        var a = m == null ? null : db.GetAlliance(m.AllianceId);
        if (a == null) return pct;
        foreach (var r in db.GetAllianceShared(a.Id).research)
        {
            int stat = r.id switch { "might" => ResearchCombat.Attack, "vitality" => ResearchCombat.HP, "guard" => ResearchCombat.Defense, _ => -1 };
            if (stat >= 0) pct[stat] += Math.Max(0, r.level);
        }
        var held = HeldBuildings(db, a.ShardId, a.Tag);
        pct[ResearchCombat.HP] += held[0];
        pct[ResearchCombat.Attack] += held[1];
        pct[ResearchCombat.Defense] += 2 * held[2];
        for (int s = 0; s < ResearchCombat.Count; s++) pct[s] += 3 * held[3];
        return pct;
    }

    /// <summary>How many Neutral-Buildings an alliance holds, by size (Small, Medium, Big, Throne).</summary>
    public static int[] HeldBuildings(GameDatabase db, string shardId, string tag)
    {
        var held = new int[4];
        if (tag.Length == 0) return held;
        foreach (var id in db.ListMapIds("world_map_building", "building_id", shardId))
            if (db.GetMapBuilding(shardId, id) is { } b && b.OwnerTag == tag) held[Math.Clamp((int)b.Size, 0, 3)]++;
        return held;
    }

    /// <summary>The research levels the server owns (Town): (id "might.3", level).</summary>
    static List<(string id, int level)> Levels(GameDatabase db, string playerId) => Town.ResearchLevels(db, playerId);

    /// <summary>A gem price after its Technical line: rounded up, never below 1 (Unity Research.Gems).</summary>
    public static int Gems(GameDatabase db, string playerId, string line, int gems) =>
        gems <= 0 ? 0 : Math.Max(1, (int)Math.Ceiling(gems * (100 - Percent(db, playerId, line)) / 100.0 - 0.0001));
}
