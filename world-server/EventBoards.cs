using System.Text.Json;

/// <summary>A reward in the blueprint and on the wire. kind: coins, gems, food, wood, stone, heroShards, skillShards, tokens, allianceCoins, laurels, and hero
/// (id = the hero, amount = its shards for a player who already owns it), chest (id: common, rare, epic, divine; opens at once),
/// frame (id), heroChoice (id = the heroes, with commas; when nobody chooses: the first the player lacks).
/// id: the hero or skill; empty = the server picks one when it pays.</summary>
sealed record EventReward(string kind, int amount, string id = "");
sealed record EventTier(int points, List<EventReward> rewards);
/// <summary>Ranks up to and including rankUpTo (after the band before it).</summary>
sealed record EventRankBand(int rankUpTo, List<EventReward> rewards);
/// <summary>What a board pays: chests at point levels, and ranks when it ends. Kept with the board, so a changed blueprint
/// never changes what a finished one owes. unit: what the score is, for the letter ("rounds" = Tandava's).</summary>
sealed record EventPays(string name, List<EventTier> tiers, List<EventRankBand> ranks, string unit = "points");

/// <summary>Points, chests and ranks for any event (Docs/Events.md F4).</summary>
sealed class EventBoards(GameDatabase db, GachaPool pool, ILogger<EventBoards> log, IServiceProvider services)
{
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    static readonly object Settling = new();

    public static string ToJson(EventPays pays) => JsonSerializer.Serialize(pays, Json);

    /// <summary>Gives rewards; returns them with the hero or skill that was picked.</summary>
    public List<EventReward> Give(string playerId, IEnumerable<EventReward> rewards)
    {
        var given = new List<EventReward>();
        foreach (var r in rewards.Where(r => r.amount > 0).SelectMany(r => Open(playerId, r)))
        {
            string id = r.id;
            bool ok;
            if (r.kind == "summon")   // free summons: whatever they roll is given, listed one by one
            {
                foreach (var g in services.GetRequiredService<GachaService>().FreePulls(playerId, r.amount))
                    given.Add(g.Kind switch
                    {
                        "Hero" => g.IsNew ? new EventReward("hero", 1, g.HeroId ?? "") : new EventReward("heroShards", g.Amount, g.HeroId ?? ""),
                        "Skill" => g.IsNew ? new EventReward("skill", 1, g.SkillId ?? "") : new EventReward("skillShards", g.Amount, g.SkillId ?? ""),
                        "HeroShards" => new EventReward("heroShards", g.Amount, g.HeroId ?? ""),
                        _ => new EventReward("skillShards", g.Amount, g.SkillId ?? ""),
                    });
                continue;
            }
            if (r.kind == "hero")
            {
                // no id: a hero from the summon pool the player doesn't have yet (any, when they have them all)
                if (id.Length == 0 && pool.Heroes.Count > 0)
                    id = pool.Heroes.Where(h => !db.OwnsHero(playerId, h)).OrderBy(_ => Random.Shared.Next()).FirstOrDefault() ?? pool.Heroes[Random.Shared.Next(pool.Heroes.Count)];
                bool owned = db.OwnsHero(playerId, id);
                if ((owned ? db.GrantShards(playerId, id, r.amount) : db.GrantHero(playerId, id)) != null) given.Add(new EventReward(owned ? "heroShards" : "hero", owned ? r.amount : 1, id));
                else log.LogWarning("Event hero {Hero} not given to {Player}", id, playerId);
                continue;
            }
            if (r.kind == "frame")
            {
                if (db.TryEventClaim(Frames, playerId, id)) given.Add(r);
                continue;
            }
            if (r.kind == "heroShards")
            {
                if (id == "best")   // the player's highest-level hero: shards towards its next star
                    id = (db.GetHeroes(playerId)?.Progress ?? []).OrderByDescending(p => p.Level).Select(p => p.Hero).FirstOrDefault() ?? "";
                if (id.Length == 0 && pool.Heroes.Count > 0) id = pool.Heroes[Random.Shared.Next(pool.Heroes.Count)];
                ok = id.Length > 0 && db.GrantShards(playerId, id, r.amount) != null;
            }
            else if (r.kind == "skillShards")
            {
                if (id.Length == 0 && pool.Skills.Count > 0) id = pool.Skills[Random.Shared.Next(pool.Skills.Count)];
                ok = id.Length > 0 && db.GrantSkillShards(playerId, id, r.amount) != null;
            }
            else if (r.kind == "skill") ok = id.Length > 0 && db.GrantSkill(playerId, id) != null;   // owned already: its shards
            else if (r.kind == "tokens") ok = services.GetRequiredService<TokenShop>().Add(playerId, r.amount, EventClock.Now);
            else if (r.kind == "laurels") ok = db.AddLaurels(playerId, r.amount);
            else if (r.kind == "dice") ok = MokshaPatam.GiveDice(db, playerId, r.amount, EventClock.Now);
            else if (r.kind == "allianceCoins") ok = services.GetRequiredService<WorldAllianceService>().GiveCoins(playerId, r.amount);
            else ok = r.kind is "coins" or "gems" or "food" or "wood" or "stone" && db.Grant(playerId, r.kind, r.amount) != null;
            if (ok) given.Add(r with { id = id });
            else log.LogWarning("Event reward {Kind} x{Amount} not given to {Player}", r.kind, r.amount, playerId);
        }
        if (given.Count > 0) db.Track(playerId, Analytics.Rewards, "reward", string.Join(",", given.Select(g => g.id.Length > 0 ? $"{g.kind}:{g.id}:{g.amount}" : $"{g.kind}:{g.amount}")));
        return given;
    }

    /// <summary>The avatar frames a player has won.</summary>
    public const string Frames = "frames";

    static readonly Dictionary<string, EventReward[]> Chests = new()
    {
        ["common"] = [new("coins", 3000), new("heroShards", 2)], ["rare"] = [new("coins", 5000), new("heroShards", 4), new("skillShards", 3)],
        ["epic"] = [new("coins", 8000), new("heroShards", 8), new("skillShards", 5), new("gems", 30)],
        ["divine"] = [new("coins", 15000), new("heroShards", 15), new("skillShards", 10), new("gems", 80)],
    };

    /// <summary>What a reward turns into when it is given: a chest its contents, a choice nobody made a hero.</summary>
    IEnumerable<EventReward> Open(string playerId, EventReward r)
    {
        if (r.kind == "chest") return Enumerable.Range(0, r.amount).SelectMany(_ => Chests.GetValueOrDefault(r.id) ?? Chests["common"]);
        if (r.kind != "heroChoice") return [r];
        var heroes = r.id.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return heroes.Length == 0 ? [] : [new EventReward("hero", DivinePath.HeroShardsIfOwned, heroes.FirstOrDefault(h => !db.OwnsHero(playerId, h)) ?? heroes[0])];
    }

    public static string TierClaim(int points) => "t" + points;

    public static bool Claimed(HashSet<string> claims, EventTier t) => claims.Contains(TierClaim(t.points));

    /// <summary>Opens a chest the player's points reach. The rewards, or why not.</summary>
    public (List<EventReward>? given, string? error) Claim(string key, string playerId, EventPays pays, int points)
    {
        if (pays.tiers.FirstOrDefault(t => t.points == points) is not { } tier) return (null, "No such chest");
        if (db.EventStanding(key, playerId).score < points) return (null, "Not enough points yet");
        if (!db.TryEventClaim(key, playerId, TierClaim(points))) return (null, "Already claimed");
        if (EventLevels.Open(db, playerId, DivinePath.Type)) DivinePath.CountChest(db, playerId, EventClock.Now);
        if (EventLevels.Open(db, playerId, MokshaPatam.Type)) MokshaPatam.CountChest(db, playerId, EventClock.Now);
        return (Merge(Give(playerId, tier.rewards)).ToList(), null);
    }

    /// <summary>Pays out boards that ended: each player's unopened chests and rank, in one letter. Every part is claimed
    /// before it is given, so a restart in the middle neither pays twice nor skips the players after it.</summary>
    public void Settle(DateTime now)
    {
        lock (Settling)
            foreach (var (key, json) in db.EndedEventBoards(now))
            {
                if (key.EndsWith(AllianceDuel.BoardEnd)) services.GetRequiredService<AllianceDuel>().Settle(key, json);
                else if (key.EndsWith(AllianceBoard) && JsonSerializer.Deserialize<EventPays>(json, Json) is { } shared) SettleAlliances(key, shared);
                else if (JsonSerializer.Deserialize<EventPays>(json, Json) is { } pays)
                {
                    int rank = 0;
                    foreach (var (player, score) in db.EventScores(key))
                    {
                        rank++;
                        if (player.StartsWith(Rival)) continue;
                        var owed = new List<EventReward>();
                        foreach (var t in pays.tiers.Where(t => t.points <= score))
                            if (db.TryEventClaim(key, player, TierClaim(t.points))) owed.AddRange(t.rewards);
                        bool chests = owed.Count > 0;
                        var band = pays.ranks.OrderBy(b => b.rankUpTo).FirstOrDefault(b => rank <= b.rankUpTo);
                        bool ranked = band != null && db.TryEventClaim(key, player, "rank");
                        if (ranked) owed.AddRange(band!.rewards);
                        if (owed.Count == 0) continue;
                        string had = pays.unit == "rounds" ? $"Your best: {Tandava.Text(score)}" : pays.unit == "waves" ? $"Your castle held {BarbarianSiege.WaveOf(score)} waves" : $"You had {score:N0} {pays.unit}";
                        string body = $"{pays.name} is over. {had}" + (ranked ? $" and finished #{rank}." : ".")
                                      + (chests ? " The chests you hadn't opened are included." : "");
                        MailHeld(player, pays.name + (ranked ? $": rank #{rank}" : ": your chests"), body, owed);
                    }
                    log.LogInformation("Event board {Key} settled for {Count} players", key, rank);
                }
                db.SettleEventBoard(key);
            }
    }

    /// <summary>Ends the key of a board whose owners are alliances: the run's key + this.</summary>
    public const string AllianceBoard = "#alliances";

    /// <summary>An alliance's rank pays everybody who scored for it, wherever they are now: their part belongs to one alliance only.</summary>
    void SettleAlliances(string key, EventPays pays)
    {
        int rank = 0;
        foreach (var (alliance, score) in db.EventScores(key))
        {
            rank++;
            if (alliance.StartsWith(Rival) || pays.ranks.OrderBy(b => b.rankUpTo).FirstOrDefault(b => rank <= b.rankUpTo) is not { } band) continue;
            foreach (string player in db.TiedPlayers(key[..^AllianceBoard.Length], alliance))
                if (db.TryEventClaim(key, player, "rank"))
                    MailHeld(player, $"{pays.name}: your alliance is #{rank}", $"{Name(alliance)} finished #{rank} with {score:N0} {pays.unit}. Thank you for fighting with them!", band.rewards);
        }
    }

    public static IEnumerable<EventReward> Merge(List<EventReward> list) =>
        list.GroupBy(r => (r.kind, r.id)).Select(g => new EventReward(g.Key.kind, g.Sum(r => r.amount), g.Key.id));

    /// <summary>The letters waiting for the player (handed over once).</summary>
    public List<object> TakeMail(string playerId) => db.TakeEventMail(playerId)
        .Select(m => (object)new { m.id, m.title, m.body, m.held, rewards = JsonSerializer.Deserialize<List<EventReward>>(m.rewardsJson, Json) ?? [] }).ToList();

    /// <summary>
    /// A prize sent by letter: chests opened and random shards picked now (so the letter shows what it holds), given only
    /// when the player claims it (user: rewards that land on their own make the player unsure).
    /// </summary>
    public void MailHeld(string playerId, string title, string body, IEnumerable<EventReward> rewards)
    {
        var held = new List<EventReward>();
        foreach (var r in rewards.Where(r => r.amount > 0).SelectMany(r => Open(playerId, r)))
        {
            string id = r.id;
            if (r.kind == "heroShards" && id.Length == 0 && pool.Heroes.Count > 0) id = pool.Heroes[Random.Shared.Next(pool.Heroes.Count)];
            if (r.kind == "skillShards" && id.Length == 0 && pool.Skills.Count > 0) id = pool.Skills[Random.Shared.Next(pool.Skills.Count)];
            held.Add(r with { id = id });
        }
        if (held.Count > 0) db.AddHeldMail(playerId, title, body, JsonSerializer.Serialize(Merge(held), Json));
        else db.AddEventMail(playerId, title, body, "[]");
    }

    /// <summary>The player claims a held letter: its prize goes into the account. Null = no such letter (claimed already).</summary>
    public List<EventReward>? ClaimMail(string playerId, string id) =>
        db.TakeHeldMail(playerId, id) is { } json ? Give(playerId, JsonSerializer.Deserialize<List<EventReward>>(json, Json) ?? []) : null;

    /// <summary>The top of a board and the player's own line.</summary>
    public object Board(string key, string playerId, int top, Func<long, string>? text = null)
    {
        var (score, rank) = db.EventStanding(key, playerId);
        return new
        {
            rows = db.EventScores(key, top).Select((s, i) => new { rank = i + 1, name = Name(s.owner), s.score, me = s.owner == playerId, text = text?.Invoke(s.score) ?? "" }),
            score, rank, text = text?.Invoke(score) ?? "",
        };
    }

    /// <summary>A made-up player on a board (EventCheats): rival:Ravi. Gets no prizes.</summary>
    public const string Rival = "rival:";

    public string NameOf(string playerId) => Name(playerId);
    string Name(string playerId) => playerId.StartsWith(Rival) ? playerId[Rival.Length..] : db.GetPlayerCastle(playerId) is { } c && !string.IsNullOrEmpty(c.Name)
        ? c.Name + (string.IsNullOrEmpty(c.Tag) ? "" : $" [{c.Tag}]") : db.GetAlliance(playerId) is { } a ? $"[{a.Tag}] {a.Name}" : "Player";
}
