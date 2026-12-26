using System.Text.Json;
using BattleSim;

/// <summary>Round: how many rounds are still to be fought, the next one included: 4 = the last 16, 1 = the final; -1 = sign-up, 0 = over. Size: places in the bracket.</summary>
sealed record Knockout(string RunKey, string Name, DateTime Start, DateTime RunEnd, string ConfigJson, int Size, int Round);
sealed record KnockoutPlayer(string PlayerId, string TeamJson, string Heroes, int Power, int Seed, int Place);
/// <summary>B empty: a free place, A is through. Round 1 has the final (slot 0) and the match for the third place (slot 1).</summary>
sealed record KnockoutMatch(int Round, int Slot, string A, string B, string Winner = "", string ReplayId = "");
/// <summary>Side: the player who should win. Paid: what came back, -1 = still open.</summary>
sealed record KnockoutBet(int Round, int Slot, string PlayerId, string Side, int Amount, int Paid = -1);

/// <summary>The schedule entry's config; what it leaves out (0) is the built-in number. The run starts with the sign-up, open for signupHours. The last 128 fight one round
/// (roundMinutes) after it, so the final comes seven rounds after it however many players there are. house: laurels the kingdom adds on each side of a match.</summary>
sealed record KnockoutConfig(int townHall, float signupHours, int roundMinutes, int lockMinutes, int gift, int signGift, int minBet, int maxBet, int house, bool? betting,
    List<EventRankBand>? places, List<EventRankBand>? prophets, List<TokenItem>? shop);

/// <summary>
/// Kingdom Knockout (event 40): everybody signs up a team, the strongest is seed 1, one fight decides a match, a round an hour. From the last 16 on everybody sees
/// the bracket and can bet laurels on who wins. Laurels are never sold and never turn into gems or coins. Nothing runs by itself on the server: whoever asks next has
/// the rounds fought that are due (<see cref="Upkeep"/>).
/// </summary>
sealed class KingdomKnockout(GameDatabase db, EventBoards boards, HeroCombatData heroes, ILogger<KingdomKnockout> log)
{
    public const string Type = "kingdomKnockout", Prophets = "#prophets";
    const int BiggestRound = 8, OpenRound = 4, Rounds = 30, BoardRows = 20;   // 256 places; the bracket opens with the last 16
    const string LaurelFrame = "laurel";
    static readonly object Gate = new();
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    static EventReward R(string kind, int amount, string id = "") => new(kind, amount, id);
    // places are ranks: 5 to 8 lost a quarterfinal, 9 to 16 in the round of 16, each by seed
    static readonly KnockoutConfig Default = new(5, 37f, 60, 10, 100, 100, 10, 100, 100, true,
        [new(1, [R("chest", 2, "divine"), R("gems", 300), R("tokens", 200), R("frame", 1, "champion")]), new(2, [R("chest", 1, "divine"), R("gems", 200), R("frame", 1, "finalist")]),
            new(3, [R("chest", 1, "divine"), R("gems", 120), R("frame", 1, "third")]), new(10, [R("chest", 1, "epic"), R("gems", 60)]), new(16, [R("chest", 1, "epic")]),
            new(32, [R("chest", 1, "rare"), R("tokens", 40)]), new(int.MaxValue, [R("chest", 1, "rare")])],
        [new(1, [R("laurels", 150)]), new(3, [R("laurels", 100)]), new(10, [R("laurels", 50)])],
        [new("frame", "Laurel frame", 600, 1, [R("frame", 1, LaurelFrame)]), new("hero_shards", "Hero shards", 100, 3, [R("heroShards", 10)]), new("skill_shards", "Skill shards", 80, 3, [R("skillShards", 10)]),
            new("food", "Food pack", 30, 5, [R("food", 10000)]), new("wood", "Wood pack", 30, 5, [R("wood", 10000)]), new("stone", "Stone pack", 30, 5, [R("stone", 8000)])]);

    static KnockoutConfig Fill(KnockoutConfig? c)
    {
        static T Or<T>(T? mine, T built) where T : struct, IComparable<T> => mine is { } m && m.CompareTo(default) > 0 ? m : built;
        var d = Default;
        return new KnockoutConfig(Or(c?.townHall, d.townHall), Or(c?.signupHours, d.signupHours), Or(c?.roundMinutes, d.roundMinutes), Or(c?.lockMinutes, d.lockMinutes), Or(c?.gift, d.gift), Or(c?.signGift, d.signGift),
            Or(c?.minBet, d.minBet), Or(c?.maxBet, d.maxBet), Or(c?.house, d.house), c?.betting ?? true, EventFights.Or(c?.places, d.places!).OrderBy(b => b.rankUpTo).ToList(), EventFights.Or(c?.prophets, d.prophets!).OrderBy(b => b.rankUpTo).ToList(),
            EventFights.Or(c?.shop?.Where(Fair).ToList(), d.shop!));
    }
    static KnockoutConfig Config(EventRun run) => Fill(EventFights.Config<KnockoutConfig>(run));
    /// <summary>As it was when the first player signed up: a tournament keeps its rules.</summary>
    static KnockoutConfig Config(Knockout k) => Fill(JsonSerializer.Deserialize<KnockoutConfig>(k.ConfigJson, Json));

    /// <summary>Laurels are bet: nothing with a money value may be bought with them, whatever the admin enters (Docs/Events.md 6.4).</summary>
    static bool Fair(TokenItem i) => i is { price: > 0, stock: > 0, rewards.Count: > 0 } && !string.IsNullOrEmpty(i.id) && i.rewards.All(r => r.kind is "heroShards" or "skillShards" or "food" or "wood" or "stone" or "frame");

    static DateTime Closes(Knockout k, KnockoutConfig c) => k.Start.AddHours(c.signupHours);
    /// <summary>When a round is fought.</summary>
    static DateTime At(Knockout k, KnockoutConfig c, int round) => Closes(k, c).AddMinutes((BiggestRound - round) * c.roundMinutes);
    static DateTime Locks(Knockout k, KnockoutConfig c, int round) => At(k, c, round).AddMinutes(-c.lockMinutes);
    static string RoundName(int round) => round switch { 1 => "Final", 2 => "Semifinal", 3 => "Quarterfinal", _ => $"Round of {1 << round}" };
    static bool Open(Knockout k) => k.Size > 0 && k.Round <= OpenRound;

    EventRun? Run(DateTime now) => EventSchedule.Active(Type, now);
    /// <summary>The tournament of a run as it stands; before anybody signed up one that isn't stored.</summary>
    Knockout Of(EventRun run) => db.GetKnockout(run.Key) ?? new Knockout(run.Key, run.Name, run.Start, run.End, JsonSerializer.Serialize(Config(run)), 0, -1);

    // ---------------------------------------------------------------- the team

    /// <summary>Signs the player up with the lineup the game sent, or changes their team. Null when done, else why not.</summary>
    public string? SetTeam(string playerId, string? lineupJson, DateTime now)
    {
        Upkeep(now);
        lock (Gate)
        {
            if (Run(now) is not { } run) return "The knockout is over";
            var k = Of(run);
            var c = Config(k);
            var me = db.KnockoutPlayers(k.RunKey).FirstOrDefault(p => p.PlayerId == playerId);
            if (me == null && (k.Size > 0 || k.Round == 0 || now >= Closes(k, c))) return "Sign-up is closed";
            if (me == null && Town.BuildingLevel(db, playerId, Town.TownHall) < c.townHall) return $"Opens at Town Hall {c.townHall}";
            if (me != null && k.Size > 0)
            {
                if (me.Place > 0 || k.Round == 0) return "You are out of the knockout";
                if (now >= Locks(k, c, k.Round)) return "Teams are locked until the round is fought";
            }
            var (team, error) = EventFights.Mine(db, heroes.Catalog, playerId, lineupJson);
            if (team == null) return error;
            db.StartKnockout(run, k.ConfigJson);
            db.SaveKnockoutTeam(k.RunKey, playerId, JsonSerializer.Serialize(MarchLoadoutJson.Parse(lineupJson)), string.Join(",", team.Select(u => u.HeroId)), PowerOf(team));
            return null;
        }
    }

    static int PowerOf(IEnumerable<FightUnit> team) => team.Sum(u => WorldCastleRules.UnitPower(u.Stats, u.MaxHp));

    List<FightUnit> Team(KnockoutPlayer p, bool left)
    {
        if (p.PlayerId.StartsWith(EventBoards.Rival)) return BotTeamGenerator.TeamOfPower(heroes.Catalog, p.PlayerId, p.Power, p.Heroes.Split(','));
        var lineup = JsonSerializer.Deserialize<List<SquadHeroLoadout>>(p.TeamJson, Json) ?? [];
        return WorldMarchFightTeams.BuildAttackers(db, heroes.Catalog, p.PlayerId, lineup.Select(l => l.Hero).Where(h => db.OwnsHero(p.PlayerId, h)).ToList(), lineup, left);
    }

    /// <summary>Heroes grow between the rounds: the power shown is today's.</summary>
    KnockoutPlayer Weigh(Knockout k, KnockoutPlayer p)
    {
        if (p.PlayerId.StartsWith(EventBoards.Rival)) return p;
        p = p with { Power = PowerOf(Team(p, true)) };
        db.SaveKnockoutTeam(k.RunKey, p.PlayerId, p.TeamJson, p.Heroes, p.Power);
        return p;
    }

    // ---------------------------------------------------------------- running it

    static bool Due(Knockout k, DateTime now) => Config(k) is var c && (k.Size == 0 ? now >= Closes(k, c) : now >= At(k, c, k.Round));

    /// <summary>Draws the bracket and fights every round that is due.</summary>
    public void Upkeep(DateTime now)
    {
        if (!db.OpenKnockouts().Any(k => Due(k, now))) return;
        lock (Gate)
            foreach (var found in db.OpenKnockouts())
            {
                var k = found;
                var c = Config(k);
                if (k.Size == 0 && Due(k, now)) k = Draw(k, c);
                while (k.Round > 0 && Due(k, now)) k = Fight(k, c, now);
            }
    }

    /// <summary>Who meets whom, best seed first: 1 meets the last, and 1 and 2 can only meet in the final.</summary>
    static List<int> Seats(int size)
    {
        var seats = new List<int> { 1 };
        while (seats.Count < size) seats = seats.SelectMany(s => new[] { s, 2 * seats.Count + 1 - s }).ToList();
        return seats;
    }

    Knockout Draw(Knockout k, KnockoutConfig c)
    {
        var players = db.KnockoutPlayers(k.RunKey).Select(p => Weigh(k, p)).OrderByDescending(p => p.Power).ThenBy(p => p.PlayerId, StringComparer.Ordinal).ToList();
        for (int i = 0; i < players.Count; i++) db.PlaceKnockoutPlayer(k.RunKey, players[i].PlayerId, i + 1, 0);
        const int most = 1 << BiggestRound;   // shortcut: only the 256 strongest fight, the rest share the last place; a kingdom has 200 players
        if (players.Count > most) log.LogWarning("Knockout {Run}: {Count} players, only {Most} fight", k.RunKey, players.Count, most);
        foreach (var p in players.Skip(most)) db.PlaceKnockoutPlayer(k.RunKey, p.PlayerId, players.IndexOf(p) + 1, players.IndexOf(p) + 1);
        int round = 1;
        while (1 << round < Math.Min(most, players.Count)) round++;
        k = k with { Size = 1 << round, Round = players.Count < 2 ? 0 : round };
        if (k.Round == 0)
        {
            foreach (var p in players)
            {
                boards.MailHeld(p.PlayerId, $"{k.Name}: no opponent", "Nobody else signed up this time. Take this for being ready!", c.places![^1].rewards);
            }
            db.SaveKnockout(k);
            return k;
        }
        string Seat(int seed) => seed <= players.Count ? players[seed - 1].PlayerId : "";
        foreach (var (pair, slot) in Seats(k.Size).Chunk(2).Select((p, i) => (p, i)))
            db.AddKnockoutMatch(k.RunKey, new KnockoutMatch(round, slot, Seat(pair[0]), Seat(pair[1]), Seat(pair[1]) == "" ? Seat(pair[0]) : ""));
        db.SaveKnockout(k);
        log.LogInformation("Knockout {Run}: {Count} players, {Size} places", k.RunKey, players.Count, k.Size);
        foreach (var p in players.Take(most)) Tell(p.PlayerId, $"{k.Name}: you are seed {players.IndexOf(p) + 1}", $"{players.Count} players fight. See in Events who you meet, and make your team ready.");
        return k;
    }

    // without the replay: the game would make a castle defence report of it; the event shows the fight
    void Tell(string playerId, string title, string body)
    {
        if (!playerId.StartsWith(EventBoards.Rival)) db.AddNotice(playerId, title, body);
    }

    static int Seed(string s) { int h = 17; foreach (char ch in s) h = unchecked(h * 31 + ch); return h; }

    /// <summary>Fights the round that is due and pays the bets on it. A match that was fought before a restart is not fought again.</summary>
    Knockout Fight(Knockout k, KnockoutConfig c, DateTime now)
    {
        int round = k.Round;
        var players = db.KnockoutPlayers(k.RunKey).ToDictionary(p => p.PlayerId);
        var bets = db.KnockoutBets(k.RunKey).Where(b => b.Round == round && b.Paid < 0).ToList();
        var fought = new List<KnockoutMatch>();
        foreach (var found in db.KnockoutMatches(k.RunKey).Where(m => m.Round == round))
        {
            var m = found;
            bool real = true;
            if (m.Winner == "")
            {
                KnockoutPlayer a = players[m.A], b = players[m.B];
                List<FightUnit> left = Team(a, true), right = Team(b, false);
                real = left.Count > 0 && right.Count > 0;
                string better = a.Seed < b.Seed ? a.PlayerId : b.PlayerId;
                if (!real) m = m with { Winner = left.Count > 0 ? m.A : right.Count > 0 ? m.B : better };
                else
                {
                    var res = QuickBattleSim.RunMelee(left, right, new MeleeSimRequest { Seed = Seed($"{k.RunKey}|{round}|{m.Slot}"), MaxRounds = Rounds });
                    // nobody beaten after all rounds: who has more health left, in shares
                    double Share(long hp, List<FightUnit> team) => hp / (double)Math.Max(1, team.Sum(u => (long)u.MaxHp));
                    double l = Share(res.Record!.leftHp.Sum(h => (long)h), left), r = Share(res.Record.rightHp.Sum(h => (long)h), right);
                    string winner = res.Outcome == SimBattleRunner.Outcome.LeftWon ? m.A : res.Outcome == SimBattleRunner.Outcome.RightWon ? m.B : l > r ? m.A : r > l ? m.B : better;
                    EventFights.HeroXp(db, m.A, left.Select(u => u.HeroId), winner == m.A);   // a bot owns no heroes: nothing
                    EventFights.HeroXp(db, m.B, right.Select(u => u.HeroId), winner == m.B);
                    m = m with { Winner = winner, ReplayId = db.SaveReplay(m.A, res.Record, $"{k.Name}: {MatchName(m)}", boards.NameOf(m.A), boards.NameOf(m.B)) };
                }
                PayBets(k, c, m, bets.Where(b => b.Slot == m.Slot).ToList(), real, now);   // first: the match is over once it is written down
                db.EndKnockoutMatch(k.RunKey, m);
                foreach (var (me, foe) in new[] { (m.A, m.B), (m.B, m.A) })
                    Tell(me, m.Winner == me ? $"{k.Name}: you won!" : $"{k.Name}: you lost", $"{MatchName(m)}: {boards.NameOf(m.Winner)} beat {boards.NameOf(m.Winner == me ? foe : me)}."
                        + (m.Winner == me && round > 1 ? $" The next round is in {c.roundMinutes} minutes." : "") + (m.ReplayId != "" ? " Watch the fight in the event." : ""));
            }
            fought.Add(m);
        }
        static string Loser(KnockoutMatch m) => m.Winner == m.A ? m.B : m.A;

        // who is out has a place: behind everybody still in, by seed
        int places = 1 << (round - 1);
        if (round == 1)
        {
            foreach (var m in fought) foreach (var (who, place) in new[] { (m.Winner, 1 + 2 * m.Slot), (Loser(m), 2 + 2 * m.Slot) }) if (who != "") db.PlaceKnockoutPlayer(k.RunKey, who, players[who].Seed, place);
        }
        else if (round > 2)
            foreach (var (p, i) in fought.Select(Loser).Where(x => x != "").Select(x => players[x]).OrderBy(p => p.Seed).Select((p, i) => (p, i))) db.PlaceKnockoutPlayer(k.RunKey, p.PlayerId, p.Seed, places + i + 1);

        if (round > 1)
        {
            var next = fought.OrderBy(m => m.Slot).Select(m => m.Winner).Chunk(2).Select((p, i) => new KnockoutMatch(round - 1, i, p[0], p[1])).ToList();
            // with three players one semifinal is a free place: its winner has no loser to send, and the other loser is third
            if (round == 2) { var lost = fought.Select(Loser).Where(x => x != "").ToList(); if (lost.Count > 0) next.Add(new KnockoutMatch(1, 1, lost[0], lost.ElementAtOrDefault(1) ?? "", lost.Count == 1 ? lost[0] : "")); }
            foreach (var m in next) { foreach (string p in new[] { m.A, m.B }.Where(x => x != "")) Weigh(k, players[p]); db.AddKnockoutMatch(k.RunKey, m); }
        }
        k = k with { Round = round - 1 };
        if (k.Round == 0) Pay(k, c);   // before it counts as over: a restart in the middle goes on with it
        db.SaveKnockout(k);
        return k;
    }

    static string MatchName(KnockoutMatch m) => m.Round == 1 && m.Slot == 1 ? "Match for the third place" : RoundName(m.Round);

    /// <summary>Everything bet on a match goes to those who backed the winner, by how much they bet; the kingdom's own share counts on both sides. A match without a fight: all get theirs back.</summary>
    void PayBets(Knockout k, KnockoutConfig c, KnockoutMatch m, List<KnockoutBet> bets, bool real, DateTime now)
    {
        long pool = 2L * c.house + bets.Sum(b => (long)b.Amount), won = c.house + bets.Where(b => b.Side == m.Winner).Sum(b => (long)b.Amount);
        foreach (var b in bets)
        {
            int paid = !real ? b.Amount : b.Side == m.Winner ? (int)(b.Amount * pool / won) : 0;
            if (!db.PayKnockoutBet(k.RunKey, b, paid)) continue;
            db.AddLaurels(b.PlayerId, paid);
            db.AddEventScore(k.RunKey + Prophets, b.PlayerId, paid - b.Amount, now);
        }
    }

    /// <summary>The final is fought: a letter for everybody who took part and for the best prophets.</summary>
    void Pay(Knockout k, KnockoutConfig c)
    {
        static EventRankBand? Band(List<EventRankBand> bands, int rank) => bands.FirstOrDefault(b => rank <= b.rankUpTo);
        void Letter(string player, string claim, string title, string body, EventRankBand? band)
        {
            if (band == null || player.StartsWith(EventBoards.Rival) || !db.TryEventClaim(k.RunKey, player, claim)) return;
            boards.MailHeld(player, title, body, band.rewards);
        }
        var players = db.KnockoutPlayers(k.RunKey);
        string champion = boards.NameOf(players.First(p => p.Place == 1).PlayerId);
        foreach (var p in players)
        {
            Gift(k, c, p.PlayerId, true);
            Letter(p.PlayerId, "place", p.Place == 1 ? $"{k.Name}: you are the champion!" : $"{k.Name}: place {p.Place}", $"{players.Count} players fought. " + (p.Place == 1 ? "Nobody could beat you!" : $"{champion} is the champion."), Band(c.places!, p.Place));
        }
        // only who really won laurels is a prophet
        foreach (var (who, rank) in db.EventScores(k.RunKey + Prophets).Where(s => s.score > 0).Select((s, i) => (s, i + 1)))
            Letter(who.owner, "prophet", $"{k.Name}: prophet #{rank}", $"You won {who.score:N0} laurels with your bets.", Band(c.prophets!, rank));
    }

    // ---------------------------------------------------------------- laurels

    /// <summary>The laurels everybody gets when the bracket opens, once.</summary>
    void Gift(Knockout k, KnockoutConfig c, string playerId, bool signed)
    {
        if (!Open(k) || playerId.StartsWith(EventBoards.Rival) || !signed && Town.BuildingLevel(db, playerId, Town.TownHall) < c.townHall) return;
        if (db.TryEventClaim(k.RunKey, playerId, "gift")) db.AddLaurels(playerId, c.gift + (signed ? c.signGift : 0));
    }

    /// <summary>Puts laurels on a player in a match, or more of them. Null when done, else why not.</summary>
    public string? Bet(string playerId, int round, int slot, string? side, int amount, DateTime now)
    {
        Upkeep(now);
        lock (Gate)
        {
            if (Run(now) is not { } run || db.GetKnockout(run.Key) is not { } k) return "The knockout is over";
            var c = Config(k);
            if (c.betting != true) return "There are no bets this time";
            if (!Open(k) || round != k.Round || now >= Locks(k, c, round)) return "Bets on this match are closed";
            if (db.KnockoutMatches(k.RunKey).FirstOrDefault(m => m.Round == round && m.Slot == slot) is not { Winner: "" } match) return "Bets on this match are closed";
            // the game knows no ids: the side is the player's seed
            var players = db.KnockoutPlayers(k.RunKey);
            string on = players.FirstOrDefault(p => p.Seed.ToString() == side)?.PlayerId ?? "";
            if (on == "" || on != match.A && on != match.B) return "Choose who wins";
            if (playerId == match.A || playerId == match.B) return "You can't bet on your own match";
            var had = db.KnockoutBets(k.RunKey).FirstOrDefault(b => b.Round == round && b.Slot == slot && b.PlayerId == playerId);
            if (had != null && had.Side != on) return "You bet on the other one already";
            int total = (had?.Amount ?? 0) + Math.Clamp(amount, 0, c.maxBet + 1);
            if (amount <= 0 || total < c.minBet) return $"Bet at least {c.minBet} laurels";
            if (total > c.maxBet) return $"At most {c.maxBet} laurels on a match";
            Gift(k, c, playerId, players.Any(p => p.PlayerId == playerId));
            if (!db.SpendLaurels(playerId, amount)) return "Not enough laurels";
            db.AddKnockoutBet(k.RunKey, new KnockoutBet(round, slot, playerId, on, amount));
            return null;
        }
    }

    // ---------------------------------------------------------------- the shop, open all the time

    static List<TokenItem> Items(DateTime now) => (EventSchedule.Runs(now).FirstOrDefault(r => r.Type == Type) is { } run ? Config(run) : Default).shop!;
    string StockKey => "laurelshop@" + db.LastKnockout();
    bool HasFrame(string playerId, TokenItem i) => i.rewards.All(r => r.kind == "frame" && db.EventClaims(EventBoards.Frames, playerId).Contains(r.id));

    public object Shop(string playerId, DateTime now)
    {
        var bought = db.EventClaims(StockKey, playerId);
        return new
        {
            laurels = db.Laurels(playerId),
            items = Items(now).Select(i => new { i.id, i.name, i.price, i.stock, i.icon, i.rewards, owned = HasFrame(playerId, i), left = HasFrame(playerId, i) ? 0 : Enumerable.Range(1, i.stock).Count(n => !bought.Contains($"{i.id}#{n}")) }),
        };
    }

    public (List<EventReward>? given, string? error) Buy(string playerId, string? id, DateTime now)
    {
        lock (Gate)
        {
            if (Items(now).FirstOrDefault(i => i.id == id) is not { } item) return (null, "The shop has changed. Look again.");
            if (HasFrame(playerId, item)) return (null, "You have this already");
            string key = StockKey;
            var bought = db.EventClaims(key, playerId);
            int n = Enumerable.Range(1, item.stock).FirstOrDefault(x => !bought.Contains($"{item.id}#{x}"));
            if (n == 0) return (null, "Sold out until the next knockout");
            if (!db.SpendLaurels(playerId, item.price)) return (null, "Not enough laurels");
            db.TryEventClaim(key, playerId, $"{item.id}#{n}");
            return (boards.Give(playerId, item.rewards), null);
        }
    }

    // ---------------------------------------------------------------- what the game shows

    public object? State(string playerId, DateTime now)
    {
        Upkeep(now);
        if (Run(now) is not { } run) return null;
        var k = Of(run);
        var c = Config(k);
        var players = db.KnockoutPlayers(k.RunKey);
        var by = players.ToDictionary(p => p.PlayerId);
        var me = by.GetValueOrDefault(playerId);
        Gift(k, c, playerId, me != null);
        bool open = Open(k);
        var matches = db.KnockoutMatches(k.RunKey);
        var bets = db.KnockoutBets(k.RunKey);
        object? Seat(string id)
        {
            if (!by.TryGetValue(id, out var p)) return null;
            var castle = id.StartsWith(EventBoards.Rival) ? null : db.GetPlayerCastle(id);
            var team = p.Heroes.Split(',', StringSplitOptions.RemoveEmptyEntries);
            return new { name = castle?.Name is { Length: > 0 } n ? n : boards.NameOf(id), tag = castle?.Tag ?? "", hero = castle?.Avatar is { Length: > 0 } a ? a : team.FirstOrDefault() ?? "", seed = p.Seed, power = p.Power, heroes = team, me = id == playerId };
        }
        object Show(KnockoutMatch m)
        {
            var on = bets.Where(b => b.Round == m.Round && b.Slot == m.Slot).ToList();
            var mine = on.FirstOrDefault(b => b.PlayerId == playerId);
            return new
            {
                round = m.Round, slot = m.Slot, title = MatchName(m), atUtc = At(k, c, m.Round).ToString("O"), a = Seat(m.A), b = Seat(m.B), winner = by.GetValueOrDefault(m.Winner)?.Seed ?? 0, replay = m.ReplayId,
                betA = c.house + on.Where(x => x.Side == m.A).Sum(x => x.Amount), betB = c.house + on.Where(x => x.Side == m.B).Sum(x => x.Amount),
                mySide = mine == null ? 0 : by[mine.Side].Seed, myBet = mine?.Amount ?? 0, paid = mine?.Paid ?? -1,
                canBet = c.betting == true && open && m.Winner == "" && m.Round == k.Round && now < Locks(k, c, m.Round) && playerId != m.A && playerId != m.B,
            };
        }
        int first = k.Size > 0 ? (int)Math.Log2(k.Size) : BiggestRound - 1;
        return new
        {
            name = run.Name, phase = k.Size == 0 ? "signup" : k.Round > 0 ? "rounds" : "over", closesUtc = Closes(k, c).ToString("O"), endsUtc = run.End.ToString("O"), c.lockMinutes, c.roundMinutes,
            signed = me != null, c.townHall, canSign = Town.BuildingLevel(db, playerId, Town.TownHall) >= c.townHall, players = players.Count, still = players.Count(p => p.Place == 0),
            round = Math.Max(0, k.Round), roundName = k.Round > 0 ? RoundName(k.Round) : "", nextUtc = k.Round > 0 ? At(k, c, k.Round).ToString("O") : "", locksUtc = k.Round > 0 ? Locks(k, c, k.Round).ToString("O") : "",
            me = Seat(playerId), place = me?.Place ?? 0, team = me?.TeamJson ?? "", open, betting = c.betting == true, c.minBet, c.maxBet, c.gift, c.signGift, laurels = db.Laurels(playerId),
            rounds = Enumerable.Range(1, Math.Max(1, first)).Reverse().Select(r => new { round = r, name = RoundName(r), atUtc = At(k, c, r).ToString("O") }),
            mine = matches.Where(m => m.A == playerId || m.B == playerId).Select(Show), bracket = open ? matches.Where(m => m.Round <= OpenRound).Select(Show) : [],
            places = c.places, prophets = open ? boards.Board(k.RunKey + Prophets, playerId, BoardRows) : null, prophetRewards = c.prophets,
        };
    }

    public (string note, long score, long goal, int claimable) Card(string playerId, EventRun run, DateTime now)
    {
        var k = Of(run);
        var c = Config(k);
        var players = db.KnockoutPlayers(k.RunKey);
        var me = players.FirstOrDefault(p => p.PlayerId == playerId);
        Gift(k, c, playerId, me != null);   // seen here first: the laurels are there when the event is opened
        string note = k.Size == 0 ? (me != null ? $"You are in, with {players.Count - 1} others" : "Sign up your best team")
            : k.Round == 0 ? (me is { Place: > 0 } ? $"You finished in place {me.Place}" : "The champion is found")
            : me is { Place: 0 } ? $"{RoundName(k.Round)}: make your team ready" : Open(k) && c.betting == true ? "Bet laurels on who wins" : $"{players.Count(p => p.Place == 0)} players are still in";
        return (note, 0, 0, 0);
    }

    // ---------------------------------------------------------------- development

    /// <summary>fill: made-up players join, and you with your five highest heroes. next: sign-up closes, or the next round is fought, now. bets: made-up players bet on the open matches.
    /// finish: all rounds. laurels: 500 more. forget: this tournament never was.</summary>
    public string? Debug(string playerId, string action, DateTime now)
    {
        if (action == "laurels") { db.AddLaurels(playerId, 500); return null; }
        if (Run(now) is not { } run) return "not_running";
        if (action == "forget") { db.ForgetKnockout(run.Key, run.Key + Prophets); return null; }
        lock (Gate)
        {
            var k = Of(run);
            var c = Config(k);
            if (action is "fill" or "finish" && k.Size == 0)
            {
                db.StartKnockout(run, k.ConfigJson);
                var top = (db.GetHeroes(playerId)?.Progress ?? []).Where(h => db.OwnsHero(playerId, h.Hero)).OrderByDescending(h => h.Level).ThenByDescending(h => h.Rarity).Take(WorldCastleRules.MaxSimHeroes).ToList();
                if (db.KnockoutPlayers(k.RunKey).All(p => p.PlayerId != playerId) && top.Count > 0) SetTeam(playerId, JsonSerializer.Serialize(top.Select(h => new SquadHeroLoadout { Hero = h.Hero })), now);
                int mine = Math.Max(500, WorldCastleRules.BestFivePower(db, heroes.Catalog, playerId));
                var ids = heroes.Catalog.ListHeroIds().Where(h => heroes.Catalog.TryGet(h, out var e) && e.Playable).ToList();
                for (int i = 0; i < 86; i++)
                {
                    int power = (int)(mine * (0.4 + Random.Shared.NextDouble() * 0.75));
                    db.SaveKnockoutTeam(k.RunKey, EventBoards.Rival + EventCheats.Rivals[i % EventCheats.Rivals.Length] + (i < EventCheats.Rivals.Length ? "" : $" {i / EventCheats.Rivals.Length + 1}"), "[]",
                        string.Join(",", ids.OrderBy(_ => Random.Shared.Next()).Take(5)), power);
                }
                if (action == "fill") return null;
            }
            if (action == "bets")
            {
                if (!Open(k) || k.Round == 0) return "not_open";
                foreach (var m in db.KnockoutMatches(k.RunKey).Where(m => m.Round == k.Round && m.Winner == ""))
                    foreach (string who in EventCheats.Rivals.Where(_ => Random.Shared.Next(2) == 0))
                        if (db.KnockoutBets(k.RunKey).All(b => b.Round != m.Round || b.Slot != m.Slot || b.PlayerId != EventBoards.Rival + who))
                            db.AddKnockoutBet(k.RunKey, new KnockoutBet(m.Round, m.Slot, EventBoards.Rival + who, Random.Shared.Next(3) > 0 ? m.A : m.B, Random.Shared.Next(1, 11) * 10));
                return null;
            }
            if (action is not ("next" or "finish")) return "unknown_action";
            if (k.Round == 0) return "over";
            db.StartKnockout(run, k.ConfigJson);
            var due = action == "finish" ? At(k, c, 1) : k.Size == 0 ? Closes(k, c) : At(k, c, k.Round);
            if (due > now) db.SaveKnockout(k with { Start = k.Start - (due - now) });
        }
        Upkeep(now);
        return null;
    }

    /// <summary>The run is stopped (EventCheats): the rest is fought now.</summary>
    public void Stop(string runKey, DateTime now)
    {
        if (db.GetKnockout(runKey) is not { } k || k.Round == 0) return;
        db.SaveKnockout(k with { Start = k.Start.AddDays(-30) });
        Upkeep(now);
    }
}

sealed record KnockoutBetBody(int round, int slot, string? side, int amount);
