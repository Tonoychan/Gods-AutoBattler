/// <summary>
/// The map's bot alliances (the tags on bot castles) as real alliances a player can join: one per tag, its bot castles
/// as members (the strongest leads), open to join. Bots never act; they fill the member list. Made once per tag, when
/// the alliance list is first asked for after the map has its castles.
/// </summary>
sealed partial class WorldAllianceService
{
    /// <summary>Set at startup: bot alliances only on a Development server (testing alone); Production has real ones only.</summary>
    public static bool BotAlliances;

    static readonly string[] BotNames = { "Warband", "Legion", "Guard", "Order", "Clan", "Host", "Pact", "Circle" };

    /// <summary>A bot member's face: a hero picked from its id (stable between restarts; string.GetHashCode is not).</summary>
    string BotFace(string id)
    {
        var heroes = pool.Heroes;
        return heroes.Count == 0 ? "" : heroes[(id.Aggregate(7, (h, ch) => unchecked(h * 31 + ch)) & int.MaxValue) % heroes.Count];
    }

    void EnsureBotAlliances()
    {
        if (!BotAlliances) return;
        var bots = db.ListMapIds("world_map_castle", "castle_id", Shard)
            .Select(id => db.GetMapCastle(Shard, id)).Where(c => c != null && c.Tag.Length > 0)
            .GroupBy(c => c!.Tag.ToUpperInvariant());
        foreach (var g in bots)
        {
            if (db.AllianceTagTaken(Shard, g.Key)) continue;
            int seed = g.Key.Aggregate(17, (h, ch) => h * 31 + ch);
            string name = $"{g.Key} {BotNames[Math.Abs(seed) % BotNames.Length]}";
            if (db.AllianceNameTaken(Shard, name)) continue;
            var a = new GameDatabase.AllianceRow
            {
                Id = "bot" + g.Key.ToLowerInvariant(), ShardId = Shard, Name = name, Tag = g.Key,
                Motto = "Strength in numbers", Notice = "All are welcome. Help each other and grow strong.",
                Emblem = Math.Abs(seed / 7) % 8, Color = Math.Abs(seed / 3) % 8, Approval = false, MinPower = 0,
            };
            db.InsertAlliance(a);
            int rank = Leader;
            foreach (var c in g.OrderByDescending(c => c!.Power))
            {
                db.AddBotAllianceMember(c!.Id, a.Id, rank);
                rank = Member;
            }
            log.LogInformation("Bot alliance {Id} [{Tag}] {Name} made with {Count} bot castles", a.Id, a.Tag, a.Name, g.Count());
        }
    }
}
