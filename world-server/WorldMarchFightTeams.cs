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
        // the Academy's Combat research plus the alliance's research and held buildings, as on the device
        var research = ResearchBonus.CombatPercents(db, playerId);
        var alliance = ResearchBonus.AlliancePercents(db, playerId);
        for (int i = 0; i < research.Length; i++) research[i] += alliance[i];
        var civ = Civilizations.Of(db, playerId);   // its battle perks, for its own heroes (Docs/Civilizations.md)
        var units = new List<FightUnit>();
        var taken = new HashSet<(int, int)>();
        foreach (var id in heroIds)
        {
            if (!catalog.TryGet(id, out var entry) || !entry.Playable) continue;   // a seasonal hero that is switched off stays home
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
            var place = loadout?.FirstOrDefault(x => string.Equals(x.Hero, id, StringComparison.OrdinalIgnoreCase));
            string?[]? equipped = place?.Equipped;
            if (!HeroCombatFactory.TryBuildFightUnit(catalog, new MeleeUnitDesc
            {
                HeroId = id,
                Level = level,
                Rarity = rarity,
                EquippedSkillIds = equipped,
            }, isLeft, out var unit, out _))
                continue;
            var pct = research;
            if (Civilizations.Owns(civ, id))
            {
                pct = (int[])research.Clone();
                pct[ResearchCombat.HP] += civ!.perks.hp;
                pct[ResearchCombat.Attack] += civ.perks.attack;        // ATK or INT, whichever the hero uses
                pct[ResearchCombat.Intelligence] += civ.perks.attack;
                if (civ.perks.lowHpDamage != 0 || civ.perks.startShield != 0)
                {
                    unit.Rules = new float[FightRules.Count];   // kept in the fight record: replays rebuild them
                    unit.Rules[FightRules.LowHpDealt] = civ.perks.lowHpDamage;
                    unit.Rules[FightRules.StartShield] = civ.perks.startShield;
                }
            }
            unit.Stats = ResearchCombat.Stats(entry.BaseStats, level, (Rarity)rarity, pct);
            unit.MaxHp = unit.Hp = Math.Max(1, ResearchCombat.MaxHealth(entry.MaxHealth, level, (Rarity)rarity, pct));
            unit.EquippedSkillLevels = equipped?.Select(s => s != null && skillLevels.TryGetValue(s, out var l) ? l : 1).ToArray();
            unit.UniqueSkillLevel = Progression.SignatureLevel(level);
            (unit.Column, unit.Row) = Formation.Cell(place?.X ?? -1, place?.Y ?? -1, taken);   // where the player put it
            units.Add(unit);
        }
        return units;
    }
}