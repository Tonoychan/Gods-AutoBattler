using System.Text.Json;
using BattleSim;

/// <summary>A single squad at a small demon camp. Big camps and the Demon Lord are rallies (WorldRallyFightService).</summary>
sealed class InvasionFightService(GameDatabase db, HeroCombatData heroes, AsuraInvasion invasion)
{
    public WorldPveFightDto? TryResolveOnArrive(string playerId, WorldMarchRow march, MarchMeta? meta)
    {
        if (march.Rally || !AsuraInvasion.IsCamp(march.TargetId)) return null;
        var rep = new WorldPveFightDto { marchId = march.Id, targetId = march.TargetId, resolvedOnServer = true, siteKind = "camp" };
        var squad = JsonSerializer.Deserialize<List<string>>(march.HeroesJson) ?? [];
        var camp = db.Camp(march.TargetId);
        var attackers = WorldMarchFightTeams.BuildAttackers(db, heroes.Catalog, playerId, squad, meta?.SquadLoadout);
        string? why = camp == null ? "The invasion is over." : camp.ClearedUtc.Length > 0 ? "An ally got there first." : attackers.Count == 0 ? "Your squad is empty." : null;
        if (why != null)
        {
            rep.noFight = true;
            rep.title = "Nothing to fight";
            rep.lines.Add(why + " Your squad is coming back.");
            return rep;
        }
        string label = $"Lv {camp!.Level} {camp.Name}";
        long ticks = march.ArriveUtc.ToUniversalTime().Ticks;
        var sim = QuickBattleSim.RunMelee(attackers, invasion.Team(camp, 0), new MeleeSimRequest { Seed = unchecked((int)(ticks ^ (ticks >> 32)) ^ camp.Id.GetHashCode()), MaxRounds = 30 });
        rep.won = sim.Outcome == SimBattleRunner.Outcome.LeftWon;
        rep.title = (rep.won ? "Victory · " : "Defeat · ") + label;
        rep.replayId = db.SaveReplay(playerId, sim.Record!, label, db.PlayerName(playerId), label);
        if (rep.won && invasion.Cleared(camp, [playerId]) is > 0 and var points) rep.lines.Add($"+{points} invasion points for you and your alliance");
        rep.xpPerHero = (int)MathF.Round(camp.Level * WorldPveRules.BeastXpPerLevel * (rep.won ? 1f : WorldPveRules.LossXp));
        foreach (var h in squad) db.AddXp(playerId, h, rep.xpPerHero);
        rep.lines.Add($"+{rep.xpPerHero} XP to each hero");
        if (!rep.won)
        {
            rep.downHeroes = squad;
            rep.lines.Add($"Your {squad.Count} hero{(squad.Count == 1 ? " is" : "es are")} down for {WorldPveRules.DownMinutes} min.");
        }
        return rep;
    }
}
