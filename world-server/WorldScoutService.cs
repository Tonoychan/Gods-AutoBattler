using System.Text.Json;
using BattleSim;

/// <summary>
/// A Hamsa scouting another player's castle: the server's copy of their Castle Defence lineup (levels, stars and skills
/// from the server's own records) and what a raid would take, and a notice so they know they were scouted. Beasts, bosses, bot castles and
/// buildings are scouted from the map data the game already has.
/// </summary>
sealed class WorldScoutService(GameDatabase db, HeroCombatData heroData)
{
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public (bool ok, object? result, string? error) Scout(string playerId, string targetId)
    {
        if (string.IsNullOrWhiteSpace(targetId) || !targetId.StartsWith(WorldCastleFightService.PlayerCastlePrefix, StringComparison.Ordinal))
            return (false, null, "not_a_player_castle");
        string defenderId = targetId[WorldCastleFightService.PlayerCastlePrefix.Length..];
        if (defenderId == playerId) return (false, null, "own_castle");
        var castle = db.GetPlayerCastle(defenderId);
        if (castle == null) return (false, null, "castle_not_found");

        var defence = JsonSerializer.Deserialize<List<SquadHeroLoadout>>(castle.DefenceJson, JsonOpts) ?? [];
        var units = WorldMarchFightTeams.BuildAttackers(db, heroData.Catalog, defenderId, defence.Select(d => d.Hero).ToList(), defence, isLeft: false);
        var progress = db.GetHeroes(defenderId)?.Progress ?? [];
        var heroes = units.Select((u, i) =>
        {
            var p = progress.FirstOrDefault(x => string.Equals(x.Hero, u.HeroId, StringComparison.OrdinalIgnoreCase));
            return new
            {
                hero = u.HeroId ?? "",
                column = u.Row * Formation.Size + u.Column,   // its cell, lane by lane
                level = Math.Max(1, p.Level),
                rarity = p.Rarity,
                skills = (u.EquippedSkillIds ?? []).Where(s => !string.IsNullOrEmpty(s)).ToArray(),
                power = WorldCastleRules.UnitPower(u.Stats, u.MaxHp),
            };
        }).ToList();

        var me = db.GetPlayerCastle(playerId);
        string who = me == null ? "Someone" : string.IsNullOrEmpty(me.Tag) ? me.Name : $"{me.Name} [{me.Tag}]";
        string where = me == null ? "" : $" at X {me.X} · Y {me.Y}";
        db.AddNotice(defenderId, "Your castle was scouted", $"{who}{where} sent a Hamsa and saw your Castle Defence lineup and what could be looted.");

        var loot = WorldCastleRules.PlayerLoot(db, defenderId).ToDictionary(l => l.kind, l => l.amount);
        return (true, new { name = castle.Name, tag = castle.Tag, units = heroes, loot }, null);
    }
}

sealed record ScoutBody(string targetId);
