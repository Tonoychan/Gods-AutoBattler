using BattleSim;

static class WorldMarchFightTeams
{
    public static List<FightUnit> BuildAttackers(
        GameDatabase db,
        HeroCombatCatalog catalog,
        string playerId,
        List<string> heroIds,
        List<SquadHeroLoadout>? loadout = null,
        bool isLeft = true)
    {
        var snap = db.GetHeroes(playerId);
        var skillLevels = db.SkillLevels(playerId);   // the server's own levels, never the client's
        var units = new List<FightUnit>();
        int col = 0;
        foreach (var id in heroIds)
        {
            if (!catalog.TryGet(id, out var entry)) continue;
            int level = 1, rarity = 0;
            if (snap != null)
            {
                var p = snap.Value.Progress.FirstOrDefault(x => string.Equals(x.Hero, id, StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrEmpty(p.Hero))
                {
                    level = Math.Max(1, p.Level);
                    rarity = Math.Clamp(p.Rarity, 0, (int)Rarity.Mythic);
                }
            }
            string?[]? equipped = loadout?.FirstOrDefault(x =>
                string.Equals(x.Hero, id, StringComparison.OrdinalIgnoreCase))?.Equipped;
            if (!HeroCombatFactory.TryBuildFightUnit(catalog, new MeleeUnitDesc
            {
                HeroId = id,
                Level = level,
                Rarity = rarity,
                Column = col++,
                EquippedSkillIds = equipped,
            }, isLeft, out var unit, out _))
                continue;
            unit.EquippedSkillLevels = equipped?.Select(s => s != null && skillLevels.TryGetValue(s, out var l) ? l : 1).ToArray();
            unit.UniqueSkillLevel = Progression.SignatureLevel(level);
            units.Add(unit);
        }
        return units;
    }
}