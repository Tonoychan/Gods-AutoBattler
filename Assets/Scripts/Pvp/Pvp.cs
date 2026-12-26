using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

/// <summary>
/// Local stand-in for the PvP server. Unranked and Ranked ask this for a season roster, a match, a bracket,
/// the board, and the score. Screens never tell a bot from a player. A later server can answer the same calls.
/// The month is the season (ELO returns to 0 on the 1st). The legal 10 heroes and 30 skills change on the 1st,
/// 11th, and 21st, from the calendar, so every player would share one list.
/// </summary>
public static class Pvp
{
    public enum Mode { None, Unranked, Ranked }

    public const int BotCount = 49;
    public static int LadderPlayers => ServerMode && server?.board != null ? server.board.Length : BlueprintEvents.RankedLadderPlayers;   // everyone on the season ladder (the server's players later), bots included
    public const int BotFightsPerDay = 8;
    public const int RosterHeroes = 10;
    public const int RosterSkills = 30;

    public const string YouId = "you";
    /// <summary>A tournament left unfinished this long is forfeited, so a player can't park in a bracket.</summary>
    public const int TournamentMinutes = 15;

    public static Mode Editing;
    public static Mode Reopen;
    /// <summary>The Town should open the bracket screen after a tournament fight.</summary>
    public static bool ShowBracket;
    public static Mode LastMode { get; private set; }

    const string Key = "pvp.local";
    const string DayFormat = "yyyy-MM-dd";

    static State state;
    static bool busy;
    static float nextTick;
    static string pendingId;
    static bool pendingRanked, pendingTourney;
    static int pendingMyPower, pendingTheirPower, pendingTeam, pendingEnemy;
    static List<string> pendingHeroes = new List<string>();

    // ---------------------------------------------------------------- the server's PvP (Docs/ServerRewards.md step 3b)
    /// <summary>Signed in: PvP is the server's (one ladder per kingdom a month). Its answer is copied into the state below,
    /// so the roster, ELO, logs and the bracket read as before; offline, the device's own season runs.</summary>
    public static bool ServerMode => Account.SignedIn && SaveSync.ServerReachable;
    static WorldServer.PvpReply server;
    static float serverAt = -999f;
    static bool fetching, rankedSent, unrankedSent;
    /// <summary>The server's PvP answered: screens refresh.</summary>
    public static event Action Changed;
    public static int ChestsWaiting => ServerMode && server?.chests != null ? server.chests.Length : 0;

    static WorldServer.PvpReply afterBattle;
    /// <summary>A fight's new state, taken once the Battle scene that shows the fight is closed (see Tick; as Arena).</summary>
    public static void TakeServerAfterBattle(WorldServer.PvpReply r) => afterBattle = r;

    public static void TakeServer(WorldServer.PvpReply r)
    {
        if (r == null) return;
        server = r;
        serverAt = Time.unscaledTime;
        if (state == null) Load();
        string me = r.board?.FirstOrDefault(x => x.player)?.id ?? "";
        string Mine(string id) => id == me ? YouId : id ?? "";
        state.month = r.month ?? "";
        state.heroes = r.heroes != null ? new List<string>(r.heroes) : new List<string>();
        state.skills = r.skills != null ? new List<string>(r.skills) : new List<string>();
        state.playerElo = r.elo;
        state.playerWins = r.wins;
        state.rankedLog = r.rankedLog != null ? new List<string>(r.rankedLog) : new List<string>();
        state.unrankedLog = r.unrankedLog != null ? new List<string>(r.unrankedLog) : new List<string>();
        state.fighters = new List<Fighter>();
        if (r.board != null)
            foreach (var x in r.board)
                if (!x.player) state.fighters.Add(new Fighter { id = x.id, name = x.name, hero = x.hero, elo = x.elo, wins = x.wins, power = x.power });
        var t = r.tourney;
        state.tourneyOpen = t != null && t.open;
        state.tourneyRanked = t != null && t.ranked;
        state.tourneyRound = t?.round ?? 0;
        state.tourneyDeadline = t != null && DateTime.TryParse(t.deadlineUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d) ? d.Ticks : 0;
        state.bracketIds = t?.ids != null ? t.ids.Select(Mine).ToList() : new List<string>();
        state.bracketWinners = t?.winners != null ? t.winners.Select(Mine).ToList() : new List<string>();
        // the server fights with its lineups: the device shows those (as Arena.TakeServer)
        if (SquadLoadoutWrap.Team(r.ranked) is { Count: > 0 } ranked) state.ranked = ranked;
        if (SquadLoadoutWrap.Team(r.unranked) is { Count: > 0 } unranked) state.unranked = unranked;
        KeepLegal(state.ranked);
        KeepLegal(state.unranked);
        Save();
        // lineups kept only on this device before PvP moved to the server: the server gets them once
        if (string.IsNullOrEmpty(r.ranked) && !rankedSent && state.ranked.Count > 0) { rankedSent = true; _ = SendLineup(true, state.ranked); }
        if (string.IsNullOrEmpty(r.unranked) && !unrankedSent && state.unranked.Count > 0) { unrankedSent = true; _ = SendLineup(false, state.unranked); }
        Changed?.Invoke();
    }

    /// <summary>Asks the server now: when the PvP screen opens and after the player's own action (a fight, claim,
    /// lineup, reroll). No timer: otherwise the last answer stands (the first read asks once, for the Town's badges).</summary>
    public static void RefreshServer() { serverAt = askedAt = -999f; Fetch(); }
    static float askedAt = -999f;

    static void Fetch()
    {
        // not asked yet, or the last ask failed (no answer): again no sooner than 30 s, so reads don't hammer an unreachable server
        if (fetching || serverAt >= 0f || Time.unscaledTime - askedAt < 30f) return;
        askedAt = Time.unscaledTime;
        fetching = true;
        _ = FetchAsync();
    }
    static async System.Threading.Tasks.Task FetchAsync()
    {
        try
        {
            var (r, error) = await WorldServer.PvpStateAsync();
            if (r != null) TakeServer(r);
            else if (error != "offline") serverAt = Time.unscaledTime;   // a refusal ("not open yet") is an answer too
        }
        finally { fetching = false; }
    }
    static async System.Threading.Tasks.Task SendLineup(bool ranked, List<LineupEntry> team)
    {
        var (r, e) = await WorldServer.PvpLineupAsync(ranked, SquadLoadoutWrap.Json(team));
        if (r != null) TakeServer(r); else Debug.LogWarning("PvP lineup: " + e);
    }

    public static void Tick()
    {
        if (afterBattle != null && !SceneTransition.Busy && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != GameScenes.Battle)
        {
            var r = afterBattle;
            afterBattle = null;
            TakeServer(r);
        }
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 1f;
        Ensure();
    }

    public static void Ensure()
    {
        if (state == null) Load();
        if (ServerMode) { Fetch(); return; }
        var cat = GameCatalog.Instance;
        if (cat == null || cat.heroes == null || cat.heroes.Count == 0) return;
        if (busy) return;
        busy = true;
        try
        {
            var now = GameClock.Now;
            string month = now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            string key = month + ":" + Window(now);
            if (state.month != month) RollMonth(now, key);
            else if (state.rosterKey != key || state.heroes.Exists(GameCatalog.IsSeasonal)) RollRoster(now, key);   // also when heroes were switched off
            string today = DayKey(now);
            if (state.simDay != today) CatchUp(now);
            if (state.tourneyOpen && !BracketReady()) ClearBracket();
            if (state.tourneyOpen && string.IsNullOrEmpty(pendingId))   // a fight already under way still counts
            {
                if (state.tourneyDeadline <= 0) { state.tourneyDeadline = DateTime.UtcNow.AddMinutes(TournamentMinutes).Ticks; Save(); }
                else if (DateTime.UtcNow.Ticks >= state.tourneyDeadline) ForfeitTourney("Time ran out: you forfeited the tournament.");
            }
        }
        finally { busy = false; }
    }

    public static int PlayerXp() { Ensure(); return state != null ? state.playerXp : 0; }
    public static int PlayerElo() { Ensure(); return state != null ? state.playerElo : 0; }

    public static string MonthLeft()
    {
        var now = GameClock.Now;
        var next = new DateTime(now.Year, now.Month, 1).AddMonths(1);
        return Span(next - now);
    }

    public static string RosterLeft()
    {
        var now = GameClock.Now;
        DateTime end = now.Day <= 10 ? new DateTime(now.Year, now.Month, 11)
            : now.Day <= 20 ? new DateTime(now.Year, now.Month, 21)
            : new DateTime(now.Year, now.Month, 1).AddMonths(1);
        return Span(end - now);
    }

    public static List<HeroDefinition> Roster()
    {
        Ensure();
        var list = new List<HeroDefinition>();
        var cat = GameCatalog.Instance;
        if (cat == null || state == null || state.heroes == null) return list;
        for (int i = 0; i < state.heroes.Count; i++)
        {
            var h = cat.Hero(state.heroes[i]);
            if (h != null) list.Add(h);
        }
        return list;
    }

    public static bool OwnsRosterHero()
    {
        Ensure();
        var inv = PlayerInventory.Current;
        if (inv == null || state == null || state.heroes == null) return false;
        for (int i = 0; i < state.heroes.Count; i++)
            if (inv.OwnsHero(state.heroes[i])) return true;
        return false;
    }

    public static bool HeroLegal(string id)
    {
        Ensure();
        var inv = PlayerInventory.Current;
        return state != null && OnRoster(id) && inv != null && inv.OwnsHero(id);
    }

    /// <summary>Every skill on this season's roster, owned or not.</summary>
    public static List<SkillDefinition> SeasonSkills()
    {
        Ensure();
        var list = new List<SkillDefinition>();
        var cat = GameCatalog.Instance;
        if (cat == null || state == null || state.skills == null) return list;
        for (int i = 0; i < state.skills.Count; i++)
        {
            var s = cat.Skill(state.skills[i]);
            if (s != null) list.Add(s);
        }
        return list;
    }

    public static List<SkillDefinition> LegalSkills()
    {
        Ensure();
        var list = new List<SkillDefinition>();
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;
        if (cat == null || inv == null || state == null || state.skills == null) return list;
        for (int i = 0; i < state.skills.Count; i++)
        {
            if (!inv.OwnsSkill(state.skills[i])) continue;
            var s = cat.Skill(state.skills[i]);
            if (s != null) list.Add(s);
        }
        return list;
    }

    public static int LineupCount(bool ranked)
    {
        Ensure();
        var src = Line(ranked);
        return src != null ? src.Count : 0;
    }

    public static bool TournamentOpen(bool ranked)
    {
        Ensure();
        return state != null && state.tourneyOpen && state.tourneyRanked == ranked;
    }

    public static string TournamentLabel()
    {
        Ensure();
        if (!BracketReady()) return "";
        string left = TournamentLeft();
        return left.Length > 0 ? StatusText() + " · " + left : StatusText();
    }

    /// <summary>"12:04 left" while a tournament is open, else "".</summary>
    public static string TournamentLeft()
    {
        if (state == null || !state.tourneyOpen || state.tourneyDeadline <= 0) return "";
        var left = new TimeSpan(Math.Max(0L, state.tourneyDeadline - DateTime.UtcNow.Ticks));
        return $"{(int)left.TotalMinutes}:{left.Seconds:00} left";
    }

    /// <summary>The sideways bracket, or null when no tournament has been built.</summary>
    public static BracketPicture Picture()
    {
        Ensure();
        if (!BracketReady()) return null;
        var p = new BracketPicture();
        p.ranked = state.tourneyRanked;
        p.inProgress = state.tourneyOpen;
        p.title = state.tourneyRanked ? "Ranked tournament" : "Unranked tournament";
        p.status = StatusText();
        p.cards = new BracketCard[15];
        for (int i = 0; i < 8; i++)
        {
            var card = Person(state.bracketIds[i], state.tourneyRanked);
            int match = i / 2;
            PaintResult(card, state.bracketIds[i], state.bracketWinners[match]);
            if (state.tourneyOpen && state.tourneyRound <= 0 && match == 0) card.current = true;
            p.cards[i] = card;
        }
        FillAdvanced(p, 8, 0, 4, state.tourneyOpen && state.tourneyRound == 1);
        FillAdvanced(p, 9, 1, 4, state.tourneyOpen && state.tourneyRound == 1);
        FillAdvanced(p, 10, 2, 5, false);
        FillAdvanced(p, 11, 3, 5, false);
        FillAdvanced(p, 12, 4, 6, state.tourneyOpen && state.tourneyRound >= 2);
        FillAdvanced(p, 13, 5, 6, state.tourneyOpen && state.tourneyRound >= 2);
        string champId = state.bracketWinners[6];
        if (string.IsNullOrEmpty(champId))
            p.cards[14] = new BracketCard { waiting = true, name = "Champion" };
        else
        {
            var champ = Person(champId, state.tourneyRanked);
            champ.won = true;
            p.cards[14] = champ;
        }
        return p;
    }

    /// <summary>The last <paramref name="n"/> log lines of a mode, oldest first.</summary>
    public static List<string> RecentLines(bool ranked, int n)
    {
        Ensure();
        var list = new List<string>();
        var log = state == null ? null : ranked ? state.rankedLog : state.unrankedLog;
        if (log == null) return list;
        for (int i = Mathf.Max(0, log.Count - n); i < log.Count; i++) list.Add(log[i]);
        return list;
    }

    /// <summary>Hero ids of a mode's lineup.</summary>
    public static List<string> TeamHeroes(bool ranked)
    {
        Ensure();
        var list = new List<string>();
        var line = Line(ranked);
        if (line != null)
            for (int i = 0; i < line.Count; i++)
                if (line[i] != null && !string.IsNullOrEmpty(line[i].hero)) list.Add(line[i].hero);
        return list;
    }

    public static int TeamPower(bool ranked) { Ensure(); return LineupPower(Line(ranked)); }

    public static string Recent(bool ranked)
    {
        Ensure();
        var log = state == null ? null : ranked ? state.rankedLog : state.unrankedLog;
        if (log == null || log.Count == 0) return ranked ? "No ranked fights yet this month." : "No unranked fights yet.";
        int start = Mathf.Max(0, log.Count - 3);
        string text = log[start];
        for (int i = start + 1; i < log.Count; i++) text += "\n" + log[i];
        return text;
    }

    public static List<Rival> Board()
    {
        Ensure();
        if (ServerMode)   // the server's ladder, already in order
        {
            var list = new List<Rival>();
            if (server?.board != null)
                foreach (var x in server.board)
                    list.Add(new Rival { id = x.player ? YouId : x.id, name = x.name, hero = x.hero, elo = x.elo, wins = x.wins, power = x.power, player = x.player });
            return list;
        }
        return Board(MonthProgress(GameClock.Now));
    }

    static List<Rival> Board(float progress)
    {
        var list = new List<Rival>();
        if (state == null) return list;
        if (state.fighters != null)
            for (int i = 0; i < state.fighters.Count; i++)
            {
                var f = state.fighters[i];
                if (f == null) continue;
                list.Add(new Rival { id = f.id, name = f.name, hero = f.hero, elo = f.elo, wins = f.wins, power = f.power, player = false });
            }
        list.Add(new Rival
        {
            id = "you",
            name = SafeName(),
            hero = PlayerFace(),
            elo = state.playerElo,
            wins = state.playerWins,
            power = LineupPower(state.ranked),
            player = true,
        });
        list.AddRange(Crowd(state.month, progress));
        list.Sort(Compare);
        return list;
    }

    /// <summary>The player's place on the season ladder (1 = top).</summary>
    public static int PlayerRank()
    {
        var board = Board();
        for (int i = 0; i < board.Count; i++) if (board[i].player) return i + 1;
        return board.Count;
    }

    static float MonthProgress(DateTime now)
    {
        var start = new DateTime(now.Year, now.Month, 1);
        return Mathf.Clamp01((float)((now - start).TotalHours / (start.AddMonths(1) - start).TotalHours));
    }

    static List<Rival> crowd;
    static string crowdKey;

    // shortcut: the ladder players past the 49 fighting bots are made up from the month's seed (not simulated or
    // saved) so the ladder has the server's size; a real server sends the actual players instead.
    static List<Rival> Crowd(string month, float progress)
    {
        string key = month + ":" + Mathf.RoundToInt(progress * 500f);
        if (crowd != null && crowdKey == key) return crowd;
        crowdKey = key;
        crowd = new List<Rival>();
        var cat = GameCatalog.Instance;
        int seed = 0;
        foreach (char c in month) seed = seed * 31 + c;
        var rng = new System.Random(seed);
        int n = LadderPlayers - BotCount - 1;
        for (int i = 0; i < n; i++)
        {
            float skill = Mathf.Pow((float)rng.NextDouble(), 2.2f);   // most players sit low, a few climb high
            int elo = Mathf.RoundToInt(skill * 600f * progress * (0.85f + 0.3f * (float)rng.NextDouble()));
            string hero = state.heroes != null && state.heroes.Count > 0 ? state.heroes[rng.Next(state.heroes.Count)]
                        : cat != null && cat.heroes.Count > 0 ? cat.heroes[rng.Next(cat.heroes.Count)].name : "";
            crowd.Add(new Rival
            {
                id = "crowd-" + i,
                name = Names[rng.Next(Names.Length)] + rng.Next(10, 999),
                hero = hero,
                elo = elo,
                wins = elo / 6 + rng.Next(3),
                power = 800 + Mathf.RoundToInt(skill * 12000f) + rng.Next(300),
            });
        }
        return crowd;
    }

    // ---------------------------------------------------------------- season ladder rewards (mailed on the 1st)

    static readonly int[] RewardTop = { 1, 3, 10, 50, 200, LadderPlayers };
    static readonly string[] RewardLabel = { "#1", "#2 – 3", "#4 – 10", "#11 – 50", "#51 – 200", "#201+" };
    static readonly int[] RewardChest = { TierRewards.Divine, TierRewards.Epic, TierRewards.Rare, TierRewards.Common, TierRewards.Common, TierRewards.Common };
    static readonly int[] RewardCoins = { 10000, 6000, 4000, 2000, 1000, 500 };
    static readonly int[] RewardGems = { 100, 60, 40, 20, 0, 0 };
    static readonly int[] RewardShards = { 40, 25, 15, 10, 5, 0 };

    static int TierOf(int rank) => Mathf.Max(0, Array.FindIndex(RewardTop, t => rank <= t));

    internal static int LegacyTierIndex(int rank) => TierOf(rank);

    internal static List<RewardItem> LegacySeasonItems(int tier, HeroDefinition hero, SkillDefinition skill) => SeasonItems(tier, hero, skill);

    static List<RewardItem> SeasonItems(int tier, HeroDefinition hero, SkillDefinition skill)
    {
        var items = new List<RewardItem> { RewardItem.Coins(RewardCoins[tier]) };
        if (RewardGems[tier] > 0) items.Add(RewardItem.Gems(RewardGems[tier]));
        if (RewardShards[tier] > 0)
        {
            items.Add(RewardItem.HeroShards(hero, RewardShards[tier]));
            items.Add(RewardItem.SkillShards(skill, RewardShards[tier]));
        }
        return items;
    }

    /// <summary>The ladder reward tiers for the Rewards panel (shards shown without a hero: one is picked when it's sent).</summary>
    public static List<TierRewards.Tier> SeasonTiers(out int mine) => BlueprintEvents.RankedSeasonTiers(out mine);

    internal static List<TierRewards.Tier> SeasonTiersLegacy(out int mine)
    {
        var tiers = new List<TierRewards.Tier>();
        for (int i = 0; i < RewardTop.Length; i++)
            tiers.Add(new TierRewards.Tier { rank = RewardLabel[i], chest = RewardChest[i], dim = i == RewardTop.Length - 1, items = SeasonItems(i, null, null) });
        mine = TierOf(PlayerRank());
        return tiers;
    }

    /// <summary>The month is over: the player's ladder reward goes to the mail (only if they played ranked).</summary>
    static void MailSeason()
    {
        var board = Board(1f);   // the old month's ladder as it ended
        int rank = board.FindIndex(r => r.player) + 1;
        int tier = TierOf(rank);
        var cat = GameCatalog.Instance;
        var hero = cat != null && state.heroes != null && state.heroes.Count > 0 ? cat.Hero(state.heroes[UnityEngine.Random.Range(0, state.heroes.Count)]) : null;
        var skill = cat != null && state.skills != null && state.skills.Count > 0 ? cat.Skill(state.skills[UnityEngine.Random.Range(0, state.skills.Count)]) : null;
        PlayerMail.Send(MailKind.System, "Ranked season rewards",
            $"The season is over! You finished the ladder at rank #{rank} of {board.Count}. Your rewards are attached.", "Ranked",
            BlueprintEvents.RankedSeasonMailItems(rank));
    }

    public static bool Fight1v1(bool ranked, out string error)
    {
        error = null;
        if (ranked ? !BlueprintEvents.RankedQuickMatch : !BlueprintEvents.UnrankedQuickMatch)
        {
            error = "Quick match is turned off.";
            return false;
        }

        Ensure();
        if (state != null && state.tourneyOpen) { error = "Finish or forfeit the tournament first."; return false; }
        if (!OwnsRosterHero()) { error = "You don't own a season hero yet."; return false; }
        if (LineupCount(ranked) <= 0) { error = "Set a lineup from the season heroes you own."; return false; }
        var foe = PickOne(ranked);
        if (foe == null) { error = "No opponent is ready."; return false; }
        return Launch(ranked, foe, false);
    }

    /// <summary>Builds the bracket, or reopens the one already running. Does not start the fight.</summary>
    public static bool OpenTournament(bool ranked, out string error)
    {
        error = null;
        if (ranked ? !BlueprintEvents.RankedTournament : !BlueprintEvents.UnrankedTournament)
        {
            error = "Tournaments are turned off.";
            return false;
        }

        Ensure();
        if (state == null) { error = "PvP is not ready."; return false; }
        if (state.tourneyOpen && state.tourneyRanked != ranked)
        {
            error = "Finish or forfeit the tournament first.";
            return false;
        }
        if (state.tourneyOpen && BracketReady()) return true;
        if (!OwnsRosterHero()) { error = "You don't own a season hero yet."; return false; }
        if (LineupCount(ranked) <= 0) { error = "Set a lineup from the season heroes you own."; return false; }
        var seven = PickSeven(ranked);
        if (seven.Count < 7) { error = "Not enough fighters for a tournament."; return false; }
        var left = Sim(seven[3], seven[4], ranked);
        var right = Sim(seven[5], seven[6], ranked);
        state.bracketIds = new List<string>
        {
            YouId, seven[0].id, seven[1].id, seven[2].id, seven[3].id, seven[4].id, seven[5].id, seven[6].id,
        };
        state.bracketWinners = new List<string>
        {
            "",
            Sim(seven[1], seven[2], ranked).id,
            left.id,
            right.id,
            "",
            Sim(left, right, ranked).id,
            "",
        };
        state.tourneyOpen = true;
        state.tourneyRanked = ranked;
        state.tourneyRound = 0;
        state.tourneyDeadline = DateTime.UtcNow.AddMinutes(TournamentMinutes).Ticks;
        Save();
        return true;
    }

    public static bool ContinueTournament(out string error)
    {
        error = null;
        Ensure();
        if (state == null || !state.tourneyOpen || !BracketReady()) { error = "No tournament is open."; return false; }
        if (!OwnsRosterHero()) { error = "You don't own a season hero yet."; return false; }
        if (LineupCount(state.tourneyRanked) <= 0) { error = "Set a lineup from the season heroes you own."; return false; }
        var foe = Find(OpponentId());
        if (foe == null) { error = "That opponent is gone."; ClearBracket(); return false; }
        return Launch(state.tourneyRanked, foe, true);
    }

    public static void ForfeitRun()
    {
        Ensure();
        ForfeitTourney("You forfeited the tournament.");
    }

    static void ForfeitTourney(string line)
    {
        if (state == null || !state.tourneyOpen) return;
        bool ranked = state.tourneyRanked;
        var foe = Find(OpponentId());
        if (ranked && foe != null)
        {
            int mine = LineupPower(Line(true));
            GivePlayer(LossAmount(0, Mathf.Max(1, LineupCount(true)), 1, 30, mine, foe.power));
            GiveFighter(foe, WinAmount(foe.team != null ? foe.team.Count : 1, foe.team != null ? foe.team.Count : 1, 20, 30, foe.power, mine));
        }
        if (BracketReady()) SetWinner(PlayerMatch(), OpponentId());
        Log(ranked, line);
        EndTourney();
        Save();
    }

    /// <summary>Back on a finished bracket drops it. An in-progress bracket stays saved.</summary>
    public static void DismissBracket()
    {
        ShowBracket = false;
        if (state != null && !state.tourneyOpen && BracketReady()) ClearBracket();
    }

    /// <summary>Leaving the battle early counts as a loss for this match.</summary>
    public static void Forfeit()
    {
        if (string.IsNullOrEmpty(pendingId)) return;
        var res = new CustomBattle.Result
        {
            won = false,
            survivors = 0,
            teamSize = Mathf.Max(1, pendingTeam),
            enemySurvivors = pendingEnemy,
            round = 1,
            maxRounds = 30,
        };
        Finish(res);
    }

    /// <summary>The Unranked or Ranked team.</summary>
    public static List<LineupEntry> Lineup(bool ranked) { if (state == null) Load(); return Line(ranked) ?? new List<LineupEntry>(); }

    public static PlayerLineup LoadTeam()
    {
        Ensure();
        var lineup = new PlayerLineup();
        var src = Line(Editing == Mode.Ranked);
        if (src != null)
            for (int i = 0; i < src.Count; i++) lineup.entries.Add(Clone(src[i]));
        lineup.Sanitize();
        KeepLegal(lineup.entries);
        return lineup;
    }

    public static void SaveTeam(PlayerLineup lineup)
    {
        if (lineup == null || Editing == Mode.None || state == null) return;
        lineup.Sanitize();
        KeepLegal(lineup.entries);
        var copy = new List<LineupEntry>();
        for (int i = 0; i < lineup.entries.Count; i++) copy.Add(Clone(lineup.entries[i]));
        if (Editing == Mode.Ranked) state.ranked = copy;
        else state.unranked = copy;
        Save();
        if (ServerMode) _ = SendLineup(Editing == Mode.Ranked, copy);   // the server fights with this one
    }

    // ---------------------------------------------------------------- season

    static void RollMonth(DateTime now, string key)
    {
        if (!string.IsNullOrEmpty(state.month) && (state.playerWins > 0 || state.playerElo > 0)) MailSeason();
        int xp = state.playerXp;
        var unranked = state.unranked;
        var ranked = state.ranked;
        state = new State();
        Prepare(state);
        state.playerXp = xp;
        state.unranked = unranked ?? new List<LineupEntry>();
        state.ranked = ranked ?? new List<LineupEntry>();
        state.month = now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        FillRoster(now, key);
        state.fighters = MakeBots(now);
        state.simDay = DayKey(now.Date.AddDays(-1));
        Log(false, "A new month started.");
        Log(true, "A new month started. ELO is 0.");
        Save();
    }

    static void RollRoster(DateTime now, string key)
    {
        if (state.tourneyOpen) Log(state.tourneyRanked, "The roster changed. The tournament was cleared.");
        ClearBracket();
        FillRoster(now, key);
        RebuildBotTeams(now);
        Log(false, "The season roster changed.");
        Log(true, "The season roster changed.");
        Save();
    }

    static void FillRoster(DateTime now, string key)
    {
        if (BlueprintEvents.TryManualSeasonRoster(now, out var heroIds, out var skillIds))
        {
            state.heroes = new List<string>(heroIds);
            state.skills = skillIds != null && skillIds.Length > 0
                ? new List<string>(skillIds)
                : Pick(SkillNames(), RosterSkills, now.Year * 1000);
        }
        else if (BlueprintEvents.PvpUseCalendarWindows)
        {
            int seed = now.Year * 1000 + now.Month * 10 + Window(now);
            state.heroes = Pick(HeroNames(), RosterHeroes, seed);
            state.skills = Pick(SkillNames(), RosterSkills, seed + 17);
        }
        else
        {
            int seed = now.Year * 1000 + now.Month * 10 + Window(now);
            state.heroes = Pick(HeroNames(), RosterHeroes, seed);
            state.skills = Pick(SkillNames(), RosterSkills, seed + 17);
        }

        state.rosterKey = key;
        KeepLegal(state.unranked);
        KeepLegal(state.ranked);
    }

    static void CatchUp(DateTime now)
    {
        var today = now.Date;
        DateTime from;
        if (!TryDay(state.simDay, out from)) from = today.AddDays(-1);
        int guard = 0;
        for (var d = from.Date.AddDays(1); d <= today && guard < 7; d = d.AddDays(1), guard++)
            SimDay();
        state.simDay = DayKey(today);
        Save();
    }

    static void SimDay()
    {
        if (state.fighters == null || state.fighters.Count == 0) return;
        int held = 0, broke = 0, empty = 0;
        var bag = new List<int>();
        for (int i = 0; i < state.fighters.Count; i++)
        {
            var atk = state.fighters[i];
            if (atk == null) continue;
            for (int n = 0; n < BotFightsPerDay; n++)
            {
                bool player;
                var other = PickTarget(atk, bag, out player);
                if (player) HitPlayer(atk, ref held, ref broke, ref empty);
                else if (other != null) HitBots(atk, other);
            }
        }
        if (empty > 0) Log(true, empty == 1 ? "A fighter beat your empty lineup." : empty + " fighters beat your empty lineup.");
        if (held + broke > 0) Log(true, $"Defence: {held} held, {broke} lost");
    }

    /// <summary>A battle report in the mail (Reports tab). Without a result it is a fight that ran while you were away.</summary>
    static void Report(Fighter foe, string mode, MailReport.Outcome outcome, string delta, CustomBattle.Result res, int myPower)
    {
        var r = new MailReport { mode = mode, outcome = outcome, opponent = foe.name, opponentHero = foe.hero, delta = delta };
        r.theirs = new ReportSide { name = foe.name, power = foe.power };
        r.mine = new ReportSide { name = PlayerProfile.Name, power = myPower };
        if (res != null)
        {
            r.round = res.round;
            r.maxRounds = res.maxRounds;
            r.replay = Replays.Save(res.record);
            r.mine.heroes = res.mine;
            r.theirs.heroes = res.theirs;
        }
        else
        {
            r.simulated = true;
            if (state.ranked != null)
                foreach (var e in state.ranked)
                    if (e != null && !string.IsNullOrEmpty(e.hero))
                        r.mine.heroes.Add(new ReportHero { hero = e.hero, level = PlayerHeroes.Current.Hero(e.hero).level });
            if (foe.team != null)
                foreach (var u in foe.team)
                    if (u != null) r.theirs.heroes.Add(new ReportHero { hero = u.hero, level = u.level });
        }
        string title = outcome switch
        {
            MailReport.Outcome.Win => $"You beat {foe.name}",
            MailReport.Outcome.Loss => $"{foe.name} beat you",
            MailReport.Outcome.Draw => $"Draw against {foe.name}",
            MailReport.Outcome.DefenceHeld => $"{foe.name} attacked you: your lineup held",
            _ => $"{foe.name} beat your lineup",
        };
        PlayerMail.SendReport(title, r);
    }

    static void HitPlayer(Fighter atk, ref int held, ref int broke, ref int empty)
    {
        int mine = LineupPower(state.ranked);
        int theirs = Mathf.Max(1, atk.power);
        if (state.ranked == null || state.ranked.Count == 0)
        {
            empty++;
            GivePlayer(LossAmount(0, 1, 1, 30, 0, theirs));
            GiveFighter(atk, WinAmount(5, 5, 20, 30, theirs, 0));
            return;
        }
        bool botWins = UnityEngine.Random.value < theirs / (float)(theirs + Mathf.Max(1, mine));
        if (botWins)
        {
            broke++;
            int before = state.playerElo;
            GivePlayer(LossAmount(0, 5, 20, 30, mine, theirs));
            Report(atk, "Ranked", MailReport.Outcome.DefenceLost, (state.playerElo - before) + " ELO", null, mine);
            GiveFighter(atk, WinAmount(5, 5, 20, 30, theirs, mine));
        }
        else
        {
            held++;
            int before = state.playerElo;
            GivePlayer(WinAmount(5, 5, 20, 30, mine, theirs));
            Report(atk, "Ranked", MailReport.Outcome.DefenceHeld, "+" + (state.playerElo - before) + " ELO", null, mine);
            GiveFighter(atk, LossAmount(0, 5, 20, 30, theirs, mine));
        }
    }

    static void HitBots(Fighter a, Fighter b)
    {
        int ap = Mathf.Max(1, a.power), bp = Mathf.Max(1, b.power);
        bool aWins = UnityEngine.Random.value < ap / (float)(ap + bp);
        if (aWins)
        {
            GiveFighter(a, WinAmount(5, 5, 20, 30, ap, bp));
            GiveFighter(b, LossAmount(0, 5, 20, 30, bp, ap));
        }
        else
        {
            GiveFighter(b, WinAmount(5, 5, 20, 30, bp, ap));
            GiveFighter(a, LossAmount(0, 5, 20, 30, ap, bp));
        }
    }

    static Fighter PickTarget(Fighter atk, List<int> bag, out bool player)
    {
        player = false;
        bag.Clear();
        int best = int.MaxValue;
        for (int i = 0; i < state.fighters.Count; i++)
        {
            var f = state.fighters[i];
            if (f == null || f == atk) continue;
            int dist = Mathf.Abs(f.elo - atk.elo);
            if (dist < best) best = dist;
        }
        int playerDist = Mathf.Abs(state.playerElo - atk.elo);
        int band = best;
        if (playerDist < band) band = playerDist;
        band += 1;
        for (int i = 0; i < state.fighters.Count; i++)
        {
            var f = state.fighters[i];
            if (f == null || f == atk) continue;
            if (Mathf.Abs(f.elo - atk.elo) <= band) bag.Add(i);
        }
        bool playerIn = playerDist <= band;
        int choices = bag.Count + (playerIn ? 1 : 0);
        if (choices <= 0) return null;
        int roll = UnityEngine.Random.Range(0, choices);
        if (playerIn && roll == bag.Count) { player = true; return null; }
        return state.fighters[bag[roll]];
    }

    static bool Launch(bool ranked, Fighter foe, bool tourney)
    {
        LastMode = ranked ? Mode.Ranked : Mode.Unranked;
        if (tourney) ShowBracket = true;
        pendingId = foe.id;
        pendingRanked = ranked;
        pendingTourney = tourney;
        pendingMyPower = LineupPower(Line(ranked));
        pendingTheirPower = Mathf.Max(1, foe.power);
        var src = Line(ranked);
        pendingTeam = src != null ? src.Count : 0;
        pendingEnemy = foe.team != null ? foe.team.Count : 0;
        pendingHeroes.Clear();
        var team = new List<LineupEntry>();
        if (src != null)
            for (int i = 0; i < src.Count; i++)
            {
                team.Add(Clone(src[i]));
                if (src[i] != null) pendingHeroes.Add(src[i].hero);
            }
        var enemies = new List<CustomBattle.Unit>();
        if (foe.team != null)
            for (int i = 0; i < foe.team.Count; i++)
            {
                var u = foe.team[i];
                enemies.Add(new CustomBattle.Unit
                {
                    hero = u.hero,
                    cell = u.cell,
                    level = Mathf.Max(1, u.level),
                    rarity = u.rarity,
                    skillLevel = Mathf.Max(1, u.skillLevel),
                    skills = u.skills ?? new string[0],
                    useUnique = true,
                    uniqueLevel = Progression.SignatureLevel(Mathf.Max(1, u.level)),   // like the player's own heroes
                });
            }
        string title = tourney ? (ranked ? "Ranked tournament" : "Unranked tournament") : (ranked ? "Ranked" : "Unranked");
        CustomBattle.Pending = new CustomBattle.Request
        {
            kind = ranked ? "ranked" : "unranked",
            title = title,
            enemyName = foe.name,
            enemies = enemies,
            maxRounds = 30,
            backdropLevel = ranked ? 59 : 29,
            playerTeam = team,
            onDone = Finish,
        };
        Save();
        return true;
    }

    static void Finish(CustomBattle.Result res)
    {
        if (string.IsNullOrEmpty(pendingId)) return;
        string id = pendingId;
        bool ranked = pendingRanked;
        bool tourney = pendingTourney;
        int myPower = pendingMyPower, theirPower = pendingTheirPower;
        int team = pendingTeam, enemy = pendingEnemy;
        var heroes = new List<string>(pendingHeroes);
        pendingId = null;
        if (state == null) Load();
        var foe = Find(id);
        string name = foe != null ? foe.name : "opponent";
        bool draw = res != null && res.neutral;
        bool won = res != null && res.won && !draw;
        int round = res != null && res.round > 0 ? res.round : 1;
        int maxRounds = res != null && res.maxRounds > 0 ? res.maxRounds : 30;
        int alive = res != null ? res.survivors : 0;
        int foeAlive = res != null ? res.enemySurvivors : 0;
        int size = res != null && res.teamSize > 0 ? res.teamSize : Mathf.Max(1, team);

        int before = state.playerElo;
        if (!draw && ranked)
        {
            if (won)
            {
                GivePlayer(WinAmount(alive, size, round, maxRounds, myPower, theirPower));
                if (foe != null) GiveFighter(foe, LossAmount(foeAlive, Mathf.Max(1, enemy), round, maxRounds, theirPower, myPower));
            }
            else
            {
                GivePlayer(LossAmount(alive, size, round, maxRounds, myPower, theirPower));
                if (foe != null) GiveFighter(foe, WinAmount(foeAlive, Mathf.Max(1, enemy), round, maxRounds, theirPower, myPower));
            }
        }
        int delta = state.playerElo - before;

        if (!draw) Grant(ranked, won, heroes, res);
        if (ranked && delta != 0 && res != null && res.lines != null)
            res.lines.Add(delta > 0 ? $"+{delta} ELO" : delta + " ELO");
        string gain = ranked && delta != 0 ? (delta > 0 ? " +" + delta + " ELO" : " " + delta + " ELO") : "";
        if (draw) Log(ranked, $"Draw against {name}.");
        else if (won) Log(ranked, $"You beat {name}.{gain}");
        else Log(ranked, $"{name} won.{gain}");
        if (foe != null)
        {
            var outcome = draw ? MailReport.Outcome.Draw : won ? MailReport.Outcome.Win : MailReport.Outcome.Loss;
            string d = ranked && delta != 0 ? (delta > 0 ? "+" + delta : delta.ToString()) + " ELO" : "";
            string mode = tourney ? (ranked ? "Ranked tournament" : "Unranked tournament") : ranked ? "Ranked" : "Unranked";
            Report(foe, mode, outcome, d, res, myPower);
        }

        if (tourney && !draw)
        {
            if (BracketReady()) SetWinner(PlayerMatch(), won ? YouId : OpponentId());
            if (won && state.tourneyRound < 2) state.tourneyRound++;
            else
            {
                if (won)
                {
                    int gemPrize = ranked ? BlueprintEvents.RankedTournamentGems : BlueprintEvents.UnrankedTournamentGems;
                    PlayerInventory.Current.AddGems(gemPrize);
                    Log(ranked, $"You won the tournament. +{gemPrize} gems");
                }
                EndTourney();
            }
        }
        Save();
    }

    static void Grant(bool ranked, bool won, List<string> heroes, CustomBattle.Result res)
    {
        int pxp = won ? global::PlayerXp.FightWin : global::PlayerXp.FightLoss;
        global::PlayerXp.Add(pxp);
        int hxp = won ? BlueprintEvents.UnrankedHeroXpPerWin : BlueprintEvents.UnrankedHeroXpPerLoss;
        if (hxp > 0 && heroes != null)
        {
            var ph = PlayerHeroes.Current;
            for (int i = 0; i < heroes.Count; i++)
                if (!string.IsNullOrEmpty(heroes[i])) ph.AddXp(heroes[i], hxp, false);
            if (heroes.Count > 0) ph.Save();
        }
        if (ranked && won) PlayerInventory.Current.AddCoins(BlueprintEvents.RankedCoinsPerWin);
        if (res != null && res.lines != null)
        {
            if (ranked && won) res.lines.Add("+" + BlueprintEvents.RankedCoinsPerWin + " coins");
            if (hxp > 0) res.lines.Add($"+{hxp} Hero XP");
            res.lines.Add($"+{pxp} Player XP");
        }
    }

    static int WinAmount(int survivors, int team, int round, int maxRounds, int myPower, int theirPower)
    {
        int score = 5;
        if (team > 0 && survivors >= team) score += 2;
        else if (team > 0 && survivors * 2 >= team) score += 1;
        int third = Mathf.Max(1, maxRounds / 3);
        int half = Mathf.Max(1, maxRounds / 2);
        if (round <= third) score += 2;
        else if (round <= half) score += 1;
        if (myPower <= 0) { if (theirPower > 0) score += 1; }
        else if (theirPower >= myPower * 5 / 4) score += 2;
        else if (theirPower >= myPower) score += 1;
        return BlueprintEvents.ClampRankedWin(Mathf.Clamp(score, 5, 10));
    }

    static int LossAmount(int survivors, int team, int round, int maxRounds, int myPower, int theirPower)
    {
        int score = 1;
        if (team <= 0 || survivors <= 0) score += 2;
        else if (survivors * 2 < team) score += 1;
        int third = Mathf.Max(1, maxRounds / 3);
        int half = Mathf.Max(1, maxRounds / 2);
        if (round <= third) score += 2;
        else if (round <= half) score += 1;
        if (myPower > theirPower) score += 2;
        return BlueprintEvents.ClampRankedLoss(-Mathf.Clamp(score, 1, 7));
    }

    static void GivePlayer(int delta)
    {
        int next = state.playerElo + delta;
        if (next < 0) next = 0;
        if (delta > 0 && next > state.playerElo) state.playerWins++;
        state.playerElo = next;
    }

    static void GiveFighter(Fighter f, int delta)
    {
        if (f == null) return;
        int next = f.elo + delta;
        if (next < 0) next = 0;
        if (delta > 0 && next > f.elo) f.wins++;
        f.elo = next;
    }

    static Fighter Sim(Fighter a, Fighter b, bool ranked)
    {
        int ap = Mathf.Max(1, a.power), bp = Mathf.Max(1, b.power);
        bool aWins = UnityEngine.Random.value < ap / (float)(ap + bp);
        if (ranked)
        {
            if (aWins)
            {
                GiveFighter(a, WinAmount(5, 5, 20, 30, ap, bp));
                GiveFighter(b, LossAmount(0, 5, 20, 30, bp, ap));
            }
            else
            {
                GiveFighter(b, WinAmount(5, 5, 20, 30, bp, ap));
                GiveFighter(a, LossAmount(0, 5, 20, 30, ap, bp));
            }
        }
        return aWins ? a : b;
    }

    // ---------------------------------------------------------------- opponents

    static Fighter PickOne(bool ranked)
    {
        var near = new List<Fighter>();
        Closest(ranked, 5, near);
        if (near.Count == 0) return null;
        return near[UnityEngine.Random.Range(0, near.Count)];
    }

    static List<Fighter> PickSeven(bool ranked)
    {
        var near = new List<Fighter>();
        Closest(ranked, 7, near);
        return near;
    }

    static void Closest(bool ranked, int count, List<Fighter> into)
    {
        into.Clear();
        if (state.fighters == null) return;
        int elo = state.playerElo;
        int power = LineupPower(Line(ranked));
        var order = new List<Fighter>();
        for (int i = 0; i < state.fighters.Count; i++)
            if (state.fighters[i] != null) order.Add(state.fighters[i]);
        order.Sort((a, b) =>
        {
            int da = ranked ? Mathf.Abs(a.elo - elo) : Mathf.Abs(a.power - power);
            int db = ranked ? Mathf.Abs(b.elo - elo) : Mathf.Abs(b.power - power);
            int c = da.CompareTo(db);
            if (c != 0) return c;
            return Mathf.Abs(a.power - power).CompareTo(Mathf.Abs(b.power - power));
        });
        for (int i = 0; i < order.Count && into.Count < count; i++) into.Add(order[i]);
    }

    static List<Fighter> MakeBots(DateTime now)
    {
        var list = new List<Fighter>(BotCount);
        for (int i = 0; i < BotCount; i++)
        {
            var f = new Fighter
            {
                id = "pvp-" + i,
                name = i < Names.Length ? Names[i] : "Fighter " + (i + 1),
                team = new List<Unit>(),
            };
            FillBot(f, now, i);
            list.Add(f);
        }
        return list;
    }

    static void RebuildBotTeams(DateTime now)
    {
        if (state.fighters == null) state.fighters = MakeBots(now);
        for (int i = 0; i < state.fighters.Count; i++)
            if (state.fighters[i] != null) FillBot(state.fighters[i], now, i);
    }

    static void FillBot(Fighter f, DateTime now, int index)
    {
        var heroes = state.heroes;
        var skills = state.skills;
        if (heroes == null || heroes.Count == 0) return;
        int seed = now.Year * 1000 + now.Month * 10 + Window(now);
        var rng = new System.Random(seed * 100 + index + 3);
        float t = BotCount <= 1 ? 0.5f : index / (float)(BotCount - 1);
        int level = 1 + Mathf.RoundToInt(t * 20f);
        int rarity = Mathf.Min(4, Mathf.FloorToInt(t * 5f));
        int skillLevel = 1 + Mathf.RoundToInt(t * 6f);
        var cells = new[]
        {
            new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(1, 0), new Vector2Int(1, 3), new Vector2Int(2, 1),
        };
        int count = Mathf.Min(cells.Length, 3 + (index % 3));
        f.team = new List<Unit>();
        int power = 0;
        var cat = GameCatalog.Instance;
        var used = new HashSet<int>();
        for (int k = 0; k < count; k++)
        {
            int hi = rng.Next(heroes.Count);
            int guard = 0;
            while (!used.Add(hi) && guard < heroes.Count) { hi = (hi + 1) % heroes.Count; guard++; }
            var def = cat != null ? cat.Hero(heroes[hi]) : null;
            var skillsOn = new List<string>();
            if (skills != null && skills.Count > 0 && k < 3)
            {
                int n = rng.Next(0, 3);
                var taken = new HashSet<int>();
                for (int s = 0; s < n && s < SkillLoadout.EquipSlotCount; s++)
                {
                    int si = rng.Next(skills.Count);
                    if (!taken.Add(si)) continue;
                    skillsOn.Add(skills[si]);
                }
            }
            f.team.Add(new Unit
            {
                hero = heroes[hi],
                cell = cells[k],
                level = level,
                rarity = rarity,
                skillLevel = skillLevel,
                skills = skillsOn.ToArray(),
            });
            if (def != null) power += UnitPower(def, level, rarity) + skillsOn.Count * PlayerPower.SkillPower(skillLevel);   // with its skills, as the player's LineupPower
        }
        f.power = Mathf.Max(1, power);
        f.hero = heroes[index % heroes.Count];
    }

    public static int UnitPower(HeroDefinition h, int level, int rarity)
    {
        var r = (Rarity)rarity;
        var s = Progression.Stats(h.baseStats, level, r);
        int hp = Progression.MaxHealth(h.maxHealth, level, r);
        return hp + PlayerPower.HeroStatWeight * (s.attack + s.defense + s.speed + s.armour + s.intelligence + s.luck);
    }

    /// <summary>A data unit's power (an enemy, bot or boss): its hero at level and rarity (attack side x power), plus each
    /// equipped skill at the unit's skill level and its signature skill's levels, on the same scale as <see cref="LineupPower"/>.</summary>
    public static int UnitPower(CustomBattle.Unit u)
    {
        var h = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(u.hero) : null;
        if (h == null) return 0;
        int bare = UnitPower(h, u.level, u.rarity);
        // a boss brings its own HP (a map boss 3,500 and up): that counts, not what the hero would have
        int power = u.hp > 0 ? u.hp + Mathf.RoundToInt((bare - Progression.MaxHealth(h.maxHealth, u.level, (Rarity)u.rarity)) * u.power)
            : Mathf.RoundToInt(bare * u.power);
        if (u.useUnique) power += PlayerPower.SkillPerLevel * (Mathf.Max(1, u.uniqueLevel) - 1);
        if (u.skills != null)
            foreach (var s in u.skills)
                if (!string.IsNullOrEmpty(s)) power += PlayerPower.SkillPower(u.skillLevel);
        return power;
    }

    /// <summary>The player's team: each hero's power (level, rarity, research, signature skill) plus its equipped skills at their levels.</summary>
    public static int LineupPower(List<LineupEntry> entries)
    {
        var cat = GameCatalog.Instance;
        if (cat == null || entries == null) return 0;
        var ph = PlayerHeroes.Current;
        int power = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i] == null) continue;
            var h = cat.Hero(entries[i].hero);
            if (h == null) continue;
            power += PlayerPower.HeroPower(h);
            for (int k = 0; k < SkillLoadout.EquipSlotCount; k++)
                if (entries[i].GetEquipped(k) is string s && s != "" && cat.Skill(s) != null) power += PlayerPower.SkillPower(ph.SkillLevel(s));
        }
        return power;
    }

    static List<string> Pick(List<string> names, int count, int seed)
    {
        var list = new List<string>(names);
        var rng = new System.Random(seed);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            string tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
        if (list.Count > count) list.RemoveRange(count, list.Count - count);
        list.Sort(StringComparer.Ordinal);
        return list;
    }

    static List<string> HeroNames()
    {
        var list = new List<string>();
        var cat = GameCatalog.Instance;
        if (cat == null || cat.heroes == null) return list;
        for (int i = 0; i < cat.heroes.Count; i++)
            if (cat.heroes[i] != null) list.Add(cat.heroes[i].name);
        list.Sort(StringComparer.Ordinal);
        return list;
    }

    static List<string> SkillNames()
    {
        var list = new List<string>();
        var cat = GameCatalog.Instance;
        if (cat == null || cat.equipSkills == null) return list;
        for (int i = 0; i < cat.equipSkills.Count; i++)
            if (cat.equipSkills[i] != null) list.Add(cat.equipSkills[i].name);
        list.Sort(StringComparer.Ordinal);
        return list;
    }

    static void KeepLegal(List<LineupEntry> entries)
    {
        if (entries == null || state == null) return;
        var inv = PlayerInventory.Current;
        var usedSkills = new HashSet<string>();
        var usedCells = new HashSet<Vector2Int>();
        var usedHeroes = new HashSet<string>();
        var keep = new List<LineupEntry>();
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (e == null || !OnRoster(e.hero) || inv == null || !inv.OwnsHero(e.hero)) continue;
            if (!FormationGrid.InBounds(e.cell) || !usedCells.Add(e.cell) || !usedHeroes.Add(e.hero)) continue;
            if (keep.Count >= FormationGrid.MaxUnits) continue;
            for (int s = 0; s < SkillLoadout.EquipSlotCount; s++)
            {
                string skill = e.GetEquipped(s);
                if (string.IsNullOrEmpty(skill)) continue;
                bool legal = OnSkillRoster(skill) && inv.OwnsSkill(skill) && usedSkills.Add(skill);
                if (!legal) e.SetEquipped(s, null);
            }
            keep.Add(e);
        }
        entries.Clear();
        for (int i = 0; i < keep.Count; i++) entries.Add(keep[i]);
    }

    static bool OnRoster(string id)
    {
        return !string.IsNullOrEmpty(id) && state.heroes != null && state.heroes.Contains(id);
    }

    static bool OnSkillRoster(string id)
    {
        return !string.IsNullOrEmpty(id) && state.skills != null && state.skills.Contains(id);
    }

    static List<LineupEntry> Line(bool ranked)
    {
        if (state == null) return null;
        return ranked ? state.ranked : state.unranked;
    }

    static bool BracketReady()
    {
        return state != null && state.bracketIds != null && state.bracketIds.Count >= 8
            && state.bracketWinners != null && state.bracketWinners.Count >= 7;
    }

    static int PlayerMatch()
    {
        if (state.tourneyRound <= 0) return 0;
        return state.tourneyRound == 1 ? 4 : 6;
    }

    static string OpponentId()
    {
        if (!BracketReady()) return null;
        if (state.tourneyRound <= 0) return state.bracketIds[1];
        if (state.tourneyRound == 1) return state.bracketWinners[1];
        return state.bracketWinners[5];
    }

    static void SetWinner(int match, string id)
    {
        if (string.IsNullOrEmpty(id) || state.bracketWinners == null) return;
        if (match < 0 || match >= state.bracketWinners.Count) return;
        if (string.IsNullOrEmpty(state.bracketWinners[match])) state.bracketWinners[match] = id;
    }

    static void EndTourney()
    {
        if (state == null) return;
        state.tourneyOpen = false;
    }

    static void ClearBracket()
    {
        if (state == null) return;
        state.tourneyOpen = false;
        state.tourneyRound = 0;
        if (state.bracketIds != null) state.bracketIds.Clear();
        if (state.bracketWinners != null) state.bracketWinners.Clear();
        if (state.tourneyFoes != null) state.tourneyFoes.Clear();
        ShowBracket = false;
        Save();
    }

    static void FillAdvanced(BracketPicture p, int cardIndex, int feeder, int match, bool current)
    {
        string id = state.bracketWinners[feeder];
        if (string.IsNullOrEmpty(id))
        {
            p.cards[cardIndex] = new BracketCard { waiting = true, name = "Waiting" };
            return;
        }
        var card = Person(id, state.tourneyRanked);
        PaintResult(card, id, state.bracketWinners[match]);
        card.current = current;
        p.cards[cardIndex] = card;
    }

    static void PaintResult(BracketCard card, string id, string winner)
    {
        if (card == null || string.IsNullOrEmpty(winner)) return;
        card.won = winner == id;
        card.lost = winner != id;
    }

    static BracketCard Person(string id, bool ranked)
    {
        var card = new BracketCard();
        card.player = id == YouId;
        if (card.player)
        {
            card.name = SafeName();
            card.power = LineupPower(Line(ranked));
            card.hero = First(Line(ranked));
            if (string.IsNullOrEmpty(card.hero) && state.heroes != null && state.heroes.Count > 0)
                card.hero = state.heroes[0];
            return card;
        }
        var f = Find(id);
        card.name = f != null ? f.name : "Fighter";
        card.hero = f != null ? f.hero : "";
        card.power = f != null ? f.power : 0;
        return card;
    }

    static string StatusText()
    {
        if (!BracketReady()) return "";
        if (!state.tourneyOpen)
            return state.bracketWinners[6] == YouId ? "You won the tournament." : "You were knocked out.";
        string vs = "opponent";
        var foe = Find(OpponentId());
        if (foe != null) vs = foe.name;
        if (state.tourneyRound <= 0) return "Quarterfinal · vs " + vs;
        if (state.tourneyRound == 1) return "Semifinal · vs " + vs;
        return "Final · vs " + vs;
    }

    static Fighter Find(string id)
    {
        if (state == null || state.fighters == null || string.IsNullOrEmpty(id)) return null;
        for (int i = 0; i < state.fighters.Count; i++)
            if (state.fighters[i] != null && state.fighters[i].id == id) return state.fighters[i];
        return null;
    }

    static string PlayerFace()
    {
        string from = First(state.ranked);
        if (string.IsNullOrEmpty(from)) from = First(state.unranked);
        if (!string.IsNullOrEmpty(from)) return from;
        if (state.heroes != null && state.heroes.Count > 0) return state.heroes[0];
        return "";
    }

    static string First(List<LineupEntry> team)
    {
        if (team == null) return null;
        for (int i = 0; i < team.Count; i++)
            if (team[i] != null && !string.IsNullOrEmpty(team[i].hero)) return team[i].hero;
        return null;
    }

    static string SafeName()
    {
        string n = PlayerProfile.Name;
        return string.IsNullOrEmpty(n) ? "Player" : n;
    }

    static void Log(bool ranked, string line)
    {
        var log = ranked ? state.rankedLog : state.unrankedLog;
        if (log == null)
        {
            log = new List<string>();
            if (ranked) state.rankedLog = log;
            else state.unrankedLog = log;
        }
        log.Add(line);
        while (log.Count > 12) log.RemoveAt(0);
    }

    static int Compare(Rival a, Rival b)
    {
        int elo = b.elo.CompareTo(a.elo);
        if (elo != 0) return elo;
        int wins = b.wins.CompareTo(a.wins);
        if (wins != 0) return wins;
        return b.power.CompareTo(a.power);
    }

    static int Window(DateTime day) => day.Day <= 10 ? 0 : day.Day <= 20 ? 1 : 2;

    static string Span(TimeSpan left)
    {
        if (left.TotalSeconds < 0) left = TimeSpan.Zero;
        if (left.TotalHours >= 24) return $"{(int)left.TotalDays}d {left.Hours}h";
        return $"{(int)left.TotalHours}h {left.Minutes:00}m";
    }

    static string DayKey(DateTime day) => day.ToString(DayFormat, CultureInfo.InvariantCulture);

    static bool TryDay(string text, out DateTime day) =>
        DateTime.TryParseExact(text, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    static LineupEntry Clone(LineupEntry e)
    {
        if (e == null) return new LineupEntry();
        var copy = new LineupEntry { hero = e.hero, cell = e.cell };
        copy.equipped = e.equipped != null ? (string[])e.equipped.Clone() : new string[SkillLoadout.EquipSlotCount];
        return copy;
    }

    static void Load()
    {
        state = null;
        string json = PlayerPrefs.GetString(Key, "");
        if (!string.IsNullOrEmpty(json))
        {
            try { state = JsonUtility.FromJson<State>(json); }
            catch (Exception e) { Debug.LogWarning("PvP save could not be read: " + e.Message); }
        }
        if (state == null) state = new State();
        Prepare(state);
    }

    static void Prepare(State s)
    {
        if (s.heroes == null) s.heroes = new List<string>();
        if (s.skills == null) s.skills = new List<string>();
        if (s.unranked == null) s.unranked = new List<LineupEntry>();
        if (s.ranked == null) s.ranked = new List<LineupEntry>();
        if (s.fighters == null) s.fighters = new List<Fighter>();
        if (s.unrankedLog == null) s.unrankedLog = new List<string>();
        if (s.rankedLog == null) s.rankedLog = new List<string>();
        if (s.tourneyFoes == null) s.tourneyFoes = new List<string>();
        if (s.bracketIds == null) s.bracketIds = new List<string>();
        if (s.bracketWinners == null) s.bracketWinners = new List<string>();
        for (int i = 0; i < s.fighters.Count; i++)
            if (s.fighters[i] != null && s.fighters[i].team == null) s.fighters[i].team = new List<Unit>();
    }

    static void Save()
    {
        if (state == null) return;
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(state));
        PlayerPrefs.Save();
    }

    /// <summary>Wipes local Unranked / Ranked progress (debug full reset).</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        state = null;
        Editing = Mode.None;
        ShowBracket = false;
    }

    static readonly string[] Names =
    {
        "Garuda-Raj", "Kalika", "LotusQueen", "AgniFang", "VeenaVani", "Bajrang99", "Murli", "Ekadanta", "Nataraja", "Suryaputra",
        "Rudra_X", "Ambika", "Pavan", "Indra77", "Chandni", "Nandi", "Shakti", "Bhima", "Arjun_V", "Devika",
        "Mayura", "Tara", "Yaksha", "Ravi", "Uma", "Vritra", "Shesha", "Bodhi", "Rohini", "Aruna",
        "Dhruva", "Gauri", "Hari", "Jaya", "Kumbha", "Lila", "Meghnad", "Soma", "Agastya", "Bhairav",
        "Chitra", "Daksha", "Hamsa", "Ashoka", "Nalini", "Kesari", "Revati", "Tarak", "Iravan",
    };

    [Serializable]
    public class State
    {
        public string month = "";
        public string rosterKey = "";
        public string simDay = "";
        public int playerXp;
        public int playerElo;
        public int playerWins;
        public List<string> heroes = new List<string>();
        public List<string> skills = new List<string>();
        public List<LineupEntry> unranked = new List<LineupEntry>();
        public List<LineupEntry> ranked = new List<LineupEntry>();
        public List<Fighter> fighters = new List<Fighter>();
        public List<string> unrankedLog = new List<string>();
        public List<string> rankedLog = new List<string>();
        public bool tourneyOpen;
        public bool tourneyRanked;
        public int tourneyRound;
        /// <summary>UTC ticks when the open tournament is forfeited (<see cref="TournamentMinutes"/> after entering).</summary>
        public long tourneyDeadline;
        public List<string> tourneyFoes = new List<string>();
        /// <summary>Eight ids, top to bottom. Index 0 is <see cref="YouId"/>.</summary>
        public List<string> bracketIds = new List<string>();
        /// <summary>Seven winners: four quarterfinals, two semis, the final. Empty until that match is played.</summary>
        public List<string> bracketWinners = new List<string>();
    }

    /// <summary>What the bracket screen draws. Cards: 8 quarterfinalists, 4 semifinalists, 2 finalists, the champion.</summary>
    public class BracketPicture
    {
        public bool ranked;
        public bool inProgress;
        public string title;
        public string status;
        public BracketCard[] cards;
    }

    public class BracketCard
    {
        public string name;
        public string hero;
        public bool player;
        public bool won;
        public bool lost;
        public bool waiting;
        public bool current;
        public int power;
    }

    [Serializable]
    public class Fighter
    {
        public string id;
        public string name;
        public string hero;
        public int elo;
        public int wins;
        public int power;
        public List<Unit> team = new List<Unit>();
    }

    [Serializable]
    public class Unit
    {
        public string hero;
        public Vector2Int cell;
        public int level = 1;
        public int rarity;
        public int skillLevel = 1;
        public string[] skills = new string[0];
    }

    public class Rival
    {
        public string id;
        public string name;
        public string hero;
        public int elo;
        public int wins;
        public int power;
        public bool player;
    }
}
