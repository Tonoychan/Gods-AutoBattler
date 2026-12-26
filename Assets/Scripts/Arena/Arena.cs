using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Local Arena season (same idea as the alliance bots): 50 fighters, a 7-day week on the local clock, 5 attacks a
/// day. One lineup is used for attack and defence, and it is never written into the campaign lineup or its skill loadouts.
/// A missing lineup loses automatically. Bot fights are not shown; the player's attacks are real battles.
/// </summary>
public static class Arena
{
    public enum Team { None, Lineup }

    public const int PoolSize = 50;
    public static int AttacksPerDay => BlueprintEvents.ArenaAttacksPerDay;
    public static int PointsPerFight => BlueprintEvents.ArenaPointsPerFight;
    public static int RankWindow => BlueprintEvents.ArenaRankWindow;
    public static int RivalCount => BlueprintEvents.ArenaRivalCount;

    /// <summary>Set while the Lineup scene is editing an Arena team. Cleared when that screen closes.</summary>
    public static Team Editing;

    const string Key = "arena.season";
    const string DayFormat = "yyyy-MM-dd";
    const int BotCount = PoolSize - 1;
    // Weeks are 7 local days from this Monday, same midnight the daily sign-in uses (DateTime.Now).
    static readonly DateTime Epoch = new DateTime(2026, 1, 5);

    static ArenaState state;
    static string pendingFight;
    static float nextTick;
    static bool busy;

    // ---------------------------------------------------------------- the server's Arena (Docs/ServerRewards.md step 3a)
    /// <summary>Signed in: the Arena is the server's (one ladder per kingdom); this keeps its last answer. Offline, the
    /// device's own season below as before.</summary>
    public static bool ServerMode => Account.SignedIn && SaveSync.ServerReachable;
    static WorldServer.ArenaReply server;
    static float serverAt = -999f;
    static bool fetching, lineupSent;
    /// <summary>The server's Arena answered: screens refresh.</summary>
    public static event Action Changed;

    static WorldServer.ArenaReply afterBattle;
    /// <summary>A fight's new state, taken once the Battle scene that shows the fight is closed (see Tick).</summary>
    public static void TakeServerAfterBattle(WorldServer.ArenaReply r) => afterBattle = r;

    public static void TakeServer(WorldServer.ArenaReply r)
    {
        if (r == null) return;
        server = r;
        serverAt = Time.unscaledTime;
        // the server fights with its lineup: the device shows and keeps that one (user: 5 here, 3 in the fight; a lineup saved on another server or device)
        if (state != null && SquadLoadoutWrap.Team(r.lineup) is { Count: > 0 } kept && SquadLoadoutWrap.Json(state.lineup ?? new List<LineupEntry>()) != r.lineup)
        {
            state.lineup = kept;
            Save();
        }
        // a lineup set on this device before the Arena moved to the server: the server gets it once
        if (string.IsNullOrEmpty(r.lineup) && !lineupSent && state?.lineup != null && state.lineup.Count > 0)
        {
            lineupSent = true;
            _ = SendLineup(SquadLoadoutWrap.Json(state.lineup));
        }
        Changed?.Invoke();
    }

    /// <summary>Asks the server now: when the Arena screen opens and after the player's own action (a fight, claim,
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
            var (r, error) = await WorldServer.ArenaStateAsync();
            if (r != null) TakeServer(r);
            else if (error != "offline") serverAt = Time.unscaledTime;   // a refusal ("not open yet") is an answer too
        }
        finally { fetching = false; }
    }
    static async System.Threading.Tasks.Task RerollAsync() { var (r, _) = await WorldServer.ArenaRerollAsync(); TakeServer(r); }
    static async System.Threading.Tasks.Task SendLineup(string json) { var (r, e) = await WorldServer.ArenaLineupAsync(json); if (r != null) TakeServer(r); else Debug.LogWarning("Arena lineup: " + e); }

    /// <summary>The week's chests the server keeps for the player.</summary>
    public static int ChestsWaiting => ServerMode && server?.chests != null ? server.chests.Length : 0;

    public static void Tick()
    {
        // not while the clouds close and the Battle scene loads: it isn't the active scene yet then (user saw the result before the fight)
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
            string today = DayKey(GameClock.Now);
            if (!Open) { Wait(today); return; }
            if (state.season != SeasonKey()) Roll();
            else
            {
                if (state.day != today)
                {
                    state.day = today;
                    state.attacksUsed = 0;
                    state.extraAttacksBoughtToday = 0;
                    state.fought.Clear();
                    Save();
                }
                // Finished days only. Today stays open so a defence can be set before bots resolve it.
                if (state.simulatedDay != DayKey(GameClock.Now.Date.AddDays(-1))) CatchUp();
            }
            TouchPlayer();
        }
        finally { busy = false; }
    }

    /// <summary>The Arena opens with the Town Hall (TownFeatures.Arena). Until then the bots wait and the player isn't in the pool.</summary>
    public static bool Open => LiveGameData.AllowArena && BlueprintEvents.ArenaLive && TownFeatures.IsUnlocked(TownFeatures.Arena);

    /// <summary>
    /// Locked: no bot fights, no log, no weekly chest; a new week starts quietly. Days pass as already resolved, so the
    /// player joins on the day the Arena opens without losses for the days before.
    /// </summary>
    static void Wait(string today)
    {
        string yesterday = DayKey(GameClock.Now.Date.AddDays(-1));
        bool changed = false;
        if (state.season != SeasonKey())
        {
            var lineup = state.lineup;
            state = new ArenaState();
            Normalize();
            state.lineup = lineup ?? new List<LineupEntry>();
            state.singleLineup = true;
            state.log = new List<string>();
            state.season = SeasonKey();
            state.featured = PickFeatured();
            state.fighters = MakePool();
            changed = true;
        }
        if (state.day != today)
        {
            state.day = today;
            state.attacksUsed = 0;
            state.extraAttacksBoughtToday = 0;
            state.fought.Clear();
            changed = true;
        }
        if (state.simulatedDay != yesterday) { state.simulatedDay = yesterday; changed = true; }
        if (changed) Save();
    }

    public static int AttacksLeft()
    {
        Ensure();
        if (ServerMode) return server?.attacksLeft ?? 0;
        return state == null ? 0 : Mathf.Max(0, AttackBudget() - state.attacksUsed);
    }

    public static int PlayerPoints()
    {
        Ensure();
        if (ServerMode) return server?.points ?? 0;
        var me = PlayerFighter();
        return me != null ? me.points : 0;
    }

    public static string Countdown()
    {
        var end = SeasonStart(GameClock.Now).AddDays(7);
        var left = end - GameClock.Now;
        if (ServerMode && server != null && DateTime.TryParse(server.endsUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var ends))
            left = ends - DateTime.UtcNow;
        if (left.TotalSeconds < 0) left = TimeSpan.Zero;
        if (left.TotalHours >= 24) return $"{(int)left.TotalDays}d {left.Hours}h";
        return $"{(int)left.TotalHours}h {left.Minutes:00}m";
    }

    public static bool HasBadge()
    {
        Ensure();
        if (ServerMode) return server != null && (server.attacksLeft > 0 || ChestsWaiting > 0);
        return AttacksLeft() > 0 || (state != null && state.rewardPending);
    }

    public static bool DefenceEmpty()
    {
        Ensure();
        return state == null || state.lineup == null || state.lineup.Count == 0;
    }

    public static HeroDefinition FeaturedHero()
    {
        Ensure();
        var cat = GameCatalog.Instance;
        if (ServerMode) return cat != null && server != null ? cat.Hero(server.featured) : null;
        if (cat == null || state == null) return null;
        var hero = cat.Hero(state.featured);
        if (hero != null) return hero;
        state.featured = PickFeatured();
        Save();
        return cat.Hero(state.featured);
    }

    public static string RecentLog()
    {
        Ensure();
        if (state == null || state.log == null || state.log.Count == 0) return "No fights yet this week.";
        int start = Mathf.Max(0, state.log.Count - 3);
        string text = state.log[start];
        for (int i = start + 1; i < state.log.Count; i++) text += "\n" + state.log[i];
        return text;
    }

    /// <summary>The last <paramref name="n"/> log lines, oldest first.</summary>
    public static List<string> RecentLines(int n)
    {
        Ensure();
        var list = new List<string>();
        if (ServerMode) { if (server?.log != null) for (int i = Math.Max(0, server.log.Length - n); i < server.log.Length; i++) list.Add(server.log[i]); return list; }
        if (state == null || state.log == null) return list;
        for (int i = Mathf.Max(0, state.log.Count - n); i < state.log.Count; i++) list.Add(state.log[i]);
        return list;
    }

    /// <summary>Hero ids of the Arena lineup (attack and defence).</summary>
    public static List<string> TeamHeroes()
    {
        Ensure();
        var list = new List<string>();
        if (state != null && state.lineup != null)
            for (int i = 0; i < state.lineup.Count; i++)
                if (state.lineup[i] != null && !string.IsNullOrEmpty(state.lineup[i].hero)) list.Add(state.lineup[i].hero);
        return list;
    }

    public static List<Fighter> Ranked()
    {
        Ensure();
        var board = new List<Fighter>();
        if (ServerMode)   // the server's ladder, already in rank order
        {
            if (server?.board != null)
                foreach (var r in server.board)
                    board.Add(new Fighter { id = r.id, name = r.name, hero = r.hero, points = r.points, wins = r.wins, power = r.power, player = r.player });
            return board;
        }
        if (state != null && state.fighters != null)
            foreach (var f in state.fighters)
                if (f != null && (Open || !f.player)) board.Add(f);   // not in the pool before the Arena opens
        board.Sort(Compare);
        return board;
    }

    /// <summary>Up to <see cref="RivalCount"/> unfought fighters near the player: the ones a reroll brought, then the nearest.</summary>
    public static void Rivals(List<string> into)
    {
        if (ServerMode) { Ensure(); into.Clear(); if (server?.rivals != null) into.AddRange(server.rivals); return; }
        Offer(Ranked(), into);
    }

    static void Offer(List<Fighter> board, List<string> into)
    {
        into.Clear();
        var near = Near(board);
        foreach (string id in state?.rerolled ?? new List<string>())
            if (into.Count < RivalCount && near.Contains(id)) into.Add(id);
        foreach (string id in near)
            if (into.Count < RivalCount && !into.Contains(id)) into.Add(id);
    }

    /// <summary>Everybody unfought within <see cref="RankWindow"/> ranks of the player, the nearest first.</summary>
    static List<string> Near(List<Fighter> board)
    {
        var list = new List<string>();
        int me = IndexOfPlayer(board);
        for (int dist = 1; me >= 0 && dist <= RankWindow; dist++)
        {
            Consider(board, me - dist, list);
            Consider(board, me + dist, list);
        }
        return list;
    }

    /// <summary>Other rivals than the ones offered now; false when nobody else is near.</summary>
    public static bool Reroll()
    {
        if (ServerMode) { _ = RerollAsync(); return false; }   // the answer refreshes the screen
        var board = Ranked();
        var now = new List<string>();
        Offer(board, now);
        var near = Near(board);
        if (near.Count <= now.Count) return false;
        state.rerolled = near.OrderBy(id => now.Contains(id)).ThenBy(_ => UnityEngine.Random.value).Take(RivalCount).ToList();
        Save();
        return true;
    }

    public static bool Fought(string id)
    {
        Ensure();
        return state != null && state.fought != null && state.fought.Contains(id);
    }

    /// <summary>True when a Battle scene was queued. False with a null error is an automatic win (empty defence).</summary>
    public static bool BeginFight(string id, out string error)
    {
        error = null;
        Ensure();
        var me = PlayerFighter();
        var foe = Find(id);
        if (me == null || foe == null || foe.player) { error = "Pick an opponent."; return false; }
        if (state.attacksUsed >= AttackBudget())
        {
            error = BlueprintEvents.ArenaAllowExtraAttack && state.extraAttacksBoughtToday < 1
                ? $"No fights left. Buy one more for {Research.Gems(ResearchEffect.GemArena, BlueprintEvents.ArenaExtraAttackGemCost)} gems from a rival."
                : "No fights left today.";
            return false;
        }
        if (Fought(id)) { error = "You already fought them today."; return false; }
        if (!Offered(id)) { error = "They're too far from your rank."; return false; }
        if (state.lineup == null || state.lineup.Count == 0) { error = "Set a lineup first."; return false; }

        state.attacksUsed++;
        state.fought.Add(id);
        if (foe.team == null || foe.team.Count == 0)
        {
            Give(me, true);
            Give(foe, false);
            Log($"You beat {foe.name}'s empty defence. +{PointsPerFight}");
            Save();
            return false;
        }

        pendingFight = id;
        var team = new List<LineupEntry>();
        for (int i = 0; i < state.lineup.Count; i++) team.Add(Clone(state.lineup[i]));
        var enemies = new List<CustomBattle.Unit>();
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
        string foeId = id;
        CustomBattle.Pending = new CustomBattle.Request
        {
            kind = "arena",
            title = "Arena",
            enemyName = foe.name,
            enemies = enemies,
            maxRounds = 30,
            backdropLevel = 49,
            playerTeam = team,
            onDone = res => Finish(foeId, res),
        };
        Save();
        return true;
    }

    /// <summary>Leaving the battle early spends the attack and counts as a loss.</summary>
    public static void Forfeit()
    {
        if (string.IsNullOrEmpty(pendingFight)) return;
        string id = pendingFight;
        pendingFight = null;
        if (state == null) Load();
        var me = PlayerFighter();
        var foe = Find(id);
        if (me != null && foe != null)
        {
            Give(me, false);
            Give(foe, true);
            Log($"You left the fight against {foe.name}. -{PointsPerFight}");
        }
        Save();
    }

    /// <summary>Grants a stored season chest once. Null when there is nothing to claim.</summary>
    /// <summary>The chest tiers for the Rewards panel: shards shown without a hero (each chest picks one when it's sent).</summary>
    public static List<TierRewards.Tier> RewardTiers(out int mine) => BlueprintEvents.ArenaRewardTiers(out mine);

    internal static List<TierRewards.Tier> RewardTiersLegacy(out int mine)
    {
        var tiers = new List<TierRewards.Tier>();
        int[] top = { 1, 3, 10, 25, 50 };
        string[] label = { "#1", "#2 – 3", "#4 – 10", "#11 – 25", "#26 – 50" };
        int[] chest = { TierRewards.Divine, TierRewards.Epic, TierRewards.Rare, TierRewards.Common, TierRewards.Common };
        var featured = FeaturedHero();
        for (int i = 0; i < top.Length; i++)
        {
            Chest(top[i], out int coins, out int hs, out int ss, out bool hero);
            var items = new List<RewardItem> { RewardItem.Coins(coins) };
            if (top[i] == 1) items.Add(RewardItem.Gems(50));
            else if (top[i] <= 3) items.Add(RewardItem.Gems(25));
            items.Add(RewardItem.HeroShards(null, hs));
            items.Add(RewardItem.SkillShards(null, ss));
            if (hero && featured != null) items.Add(RewardItem.NewHero(featured));
            tiers.Add(new TierRewards.Tier { rank = label[i], chest = chest[i], dim = i == top.Length - 1, items = items });
        }
        int rank = PlayerRank();
        mine = rank <= 0 ? -1 : System.Array.FindIndex(top, t => rank <= t);
        return tiers;
    }

    static int AttackBudget() => AttacksPerDay + (state?.extraAttacksBoughtToday ?? 0);

    /// <summary>Spend gems for one extra fight today (when blueprint allows).</summary>
    public static bool TryBuyExtraAttack(out string error)
    {
        error = null;
        Ensure();
        if (!BlueprintEvents.ArenaAllowExtraAttack) { error = "Extra fights are disabled."; return false; }
        if (state.extraAttacksBoughtToday >= 1) { error = "You already bought an extra fight today."; return false; }
        if (state.attacksUsed < AttacksPerDay) { error = "You still have free fights left."; return false; }
        int cost = Research.Gems(ResearchEffect.GemArena, BlueprintEvents.ArenaExtraAttackGemCost);
        if (!PlayerInventory.Current.SpendGems(cost)) { error = $"Need {cost} gems."; return false; }
        state.extraAttacksBoughtToday++;
        Save();
        return true;
    }

    /// <summary>Someone's place in this week's ranking (1 = top), or 0 when they are not on it.</summary>
    public static int RankOf(string id)
    {
        if (string.IsNullOrEmpty(id)) return 0;
        var board = Ranked();
        for (int i = 0; i < board.Count; i++) if (board[i] != null && board[i].id == id) return i + 1;
        return 0;
    }

    /// <summary>The player's place in this week's ranking (1 = top), or 0 when not on it.</summary>
    public static int PlayerRank()
    {
        var board = Ranked();
        for (int i = 0; i < board.Count; i++) if (board[i] != null && board[i].player) return i + 1;
        return 0;
    }

    public static List<RewardItem> ClaimChest()
    {
        if (ServerMode) return null;   // the server's chests: ArenaBoard claims them (ClaimServerChest)
        Ensure();
        if (state == null || !state.rewardPending) return null;
        state.rewardPending = false;
        MailChest(state.pendingRank, state.pendingFeatured, false);
        state.pendingFeatured = null;
        Save();
        return null;   // the chest is in the mail now
    }

    /// <summary>The weekly chest goes to the mail (System tab); it is given when the player claims it there.</summary>
    static void MailChest(int rank, string featuredId, bool lastWeek)
    {
        var items = ChestItems(rank, featuredId);
        if (items.Count == 0) return;
        PlayerMail.Send(MailKind.System, "Arena weekly rewards",
            $"Well fought, {PlayerProfile.Name}! You finished {(lastWeek ? "last week's" : "an earlier")} Arena at rank #{rank}. Your weekly chest is attached.",
            "Arena", items);
        Log("Your weekly chest is waiting in the mail.");
    }

    /// <summary>What a rank's chest holds, without giving it.</summary>
    static List<RewardItem> ChestItems(int rank, string featuredId) =>
        BlueprintEvents.ArenaChestItems(rank, featuredId);

    internal static List<RewardItem> LegacyChestItems(int rank, string featuredHeroId = null)
    {
        var items = new List<RewardItem>();
        if (rank <= 0) return items;
        Chest(rank, out int coins, out int heroShards, out int skillShards, out bool heroReward);
        var inv = PlayerInventory.Current;
        var cat = GameCatalog.Instance;
        if (coins > 0) items.Add(RewardItem.Coins(coins));
        if (rank == 1) items.Add(RewardItem.Gems(50));
        else if (rank <= 3) items.Add(RewardItem.Gems(25));
        var shardHero = PickShardHero(cat, inv);
        if (shardHero != null && heroShards > 0) items.Add(RewardItem.HeroShards(shardHero, heroShards));
        var shardSkill = PickShardSkill(cat, inv);
        if (shardSkill != null && skillShards > 0) items.Add(RewardItem.SkillShards(shardSkill, skillShards));
        if (heroReward && cat != null)
        {
            var featuredId = !string.IsNullOrEmpty(featuredHeroId) ? featuredHeroId : state?.featured ?? PickFeatured();
            var hero = cat.Hero(featuredId);
            if (hero != null) items.Add(RewardItem.NewHero(hero));
        }
        return items;
    }

    // ---------------------------------------------------------------- reports

    static ReportSide MySide()
    {
        var side = new ReportSide { name = PlayerProfile.Name, power = DefencePower() };
        if (state.lineup != null)
            foreach (var e in state.lineup)
                if (e != null && !string.IsNullOrEmpty(e.hero))
                    side.heroes.Add(new ReportHero { hero = e.hero, level = PlayerHeroes.Current.Hero(e.hero).level });
        return side;
    }

    static ReportSide SideOf(Fighter f)
    {
        var side = new ReportSide { name = f.name, power = f.power };
        if (f.team != null)
            foreach (var u in f.team)
                if (u != null) side.heroes.Add(new ReportHero { hero = u.hero, level = u.level });
        return side;
    }

    static void Report(Fighter foe, MailReport.Outcome outcome, string delta, CustomBattle.Result res)
    {
        var r = new MailReport { mode = "Arena", outcome = outcome, opponent = foe.name, opponentHero = foe.hero, delta = delta };
        if (res != null)
        {
            r.round = res.round;
            r.maxRounds = res.maxRounds;
            r.replay = Replays.Save(res.record);
            r.mine = new ReportSide { name = PlayerProfile.Name, power = DefencePower(), heroes = res.mine };
            r.theirs = new ReportSide { name = foe.name, power = foe.power, heroes = res.theirs };
        }
        else
        {
            r.simulated = true;
            r.mine = MySide();
            r.theirs = SideOf(foe);
        }
        string title = outcome switch
        {
            MailReport.Outcome.Win => $"You beat {foe.name}",
            MailReport.Outcome.Loss => $"{foe.name} beat you",
            MailReport.Outcome.Draw => $"Draw against {foe.name}",
            MailReport.Outcome.DefenceHeld => $"{foe.name} attacked you: defence held",
            _ => $"{foe.name} beat your defence",
        };
        PlayerMail.SendReport(title, r);
    }

    /// <summary>The Arena team (attack and defence).</summary>
    public static List<LineupEntry> Lineup { get { if (state == null) Load(); return state?.lineup ?? new List<LineupEntry>(); } }

    public static PlayerLineup LoadTeam()
    {
        Ensure();
        var lineup = new PlayerLineup();
        if (state.lineup != null)
            for (int i = 0; i < state.lineup.Count; i++) lineup.entries.Add(Clone(state.lineup[i]));
        lineup.Sanitize();
        return lineup;
    }

    /// <summary>Saves the team currently being edited. Does not touch the campaign lineup or its skill loadouts.</summary>
    public static void SaveTeam(PlayerLineup lineup)
    {
        if (lineup == null || Editing == Team.None || state == null) return;
        lineup.Sanitize();
        var copy = new List<LineupEntry>();
        for (int i = 0; i < lineup.entries.Count; i++) copy.Add(Clone(lineup.entries[i]));
        state.lineup = copy;
        state.singleLineup = true;
        TouchPlayer();
        Save();
        if (ServerMode) _ = SendLineup(SquadLoadoutWrap.Json(copy));   // the server fights with this one
    }

    // ---------------------------------------------------------------- season

    static void Roll()
    {
        TouchPlayer();
        bool had = !string.IsNullOrEmpty(state.season) && PlayerFighter() != null;
        var lineup = state.lineup;
        var log = state.log;
        bool pending = state.rewardPending;
        int pendingRank = state.pendingRank;
        string pendingHero = state.pendingFeatured;
        string featured = state.featured;
        if (had)
        {
            CatchUp();
            if (pending) MailChest(pendingRank, pendingHero, false);   // an older chest from a save made before mail
            pendingRank = RankOf(PlayerFighter());
            pendingHero = featured;
            pending = false;
            if (pendingRank > 0) MailChest(pendingRank, featured, true);
        }

        state = new ArenaState();
        Normalize();
        state.lineup = lineup ?? new List<LineupEntry>();
        state.singleLineup = true;
        state.log = log ?? new List<string>();
        state.rewardPending = pending;
        state.pendingRank = pendingRank;
        state.pendingFeatured = pendingHero;
        state.season = SeasonKey();
        state.day = DayKey(GameClock.Now);
        state.featured = PickFeatured();
        state.fighters = MakePool();
        Log("A new Arena week started. Set a lineup before the day ends.");
        CatchUp();
    }

    /// <summary>Resolves bot fights for days that have already ended (up to a week). The current day is still open.</summary>
    static void CatchUp()
    {
        var through = GameClock.Now.Date.AddDays(-1);
        DateTime from;
        if (!TryDay(state.simulatedDay, out from)) from = through;
        int guard = 0;
        for (var d = from.Date.AddDays(1); d <= through && guard < 7; d = d.AddDays(1), guard++)
            SimulateDay();
        state.simulatedDay = DayKey(through);
        Save();
    }

    /// <summary>Each bot spends its daily fights on nearby ranks. Nothing is shown; empty player defence always loses.</summary>
    static void SimulateDay()
    {
        var board = new List<Fighter>(state.fighters);
        board.Sort(Compare);
        int empty = 0, held = 0, broke = 0;
        for (int i = 0; i < board.Count; i++)
        {
            var atk = board[i];
            if (atk == null || atk.player) continue;
            int n = 0;
            for (int dist = 1; dist <= RankWindow && n < AttacksPerDay; dist++)
            {
                if (Hit(board, atk, i - dist, ref empty, ref held, ref broke)) n++;
                if (n >= AttacksPerDay) break;
                if (Hit(board, atk, i + dist, ref empty, ref held, ref broke)) n++;
            }
        }
        if (empty > 0)
            Log(empty == 1 ? "A fighter beat your empty defence." : empty + " fighters beat your empty defence.");
        if (held + broke > 0) Log($"Your defence: {held} held, {broke} lost.");
    }

    static bool Hit(List<Fighter> board, Fighter atk, int index, ref int empty, ref int held, ref int broke)
    {
        if (index < 0 || index >= board.Count) return false;
        var def = board[index];
        if (def == null || def == atk) return false;
        bool atkWins;
        if (def.player)
        {
            if (state.lineup == null || state.lineup.Count == 0) { atkWins = true; empty++; }
            else
            {
                atkWins = UnityEngine.Random.value < Chance(atk.power, DefencePower());
                if (atkWins) broke++; else held++;
                Report(atk, atkWins ? MailReport.Outcome.DefenceLost : MailReport.Outcome.DefenceHeld,
                       atkWins ? "-" + PointsPerFight : "+" + PointsPerFight, null);
            }
        }
        else atkWins = UnityEngine.Random.value < Chance(atk.power, def.power);
        Give(atk, atkWins);
        Give(def, !atkWins);
        return true;
    }

    static float Chance(int attack, int defence)
    {
        int ap = Mathf.Max(1, attack);
        int dp = Mathf.Max(1, defence);
        return ap / (float)(ap + dp);
    }

    static void Finish(string id, CustomBattle.Result res)
    {
        if (pendingFight != id) return;
        pendingFight = null;
        if (state == null) Load();
        var me = PlayerFighter();
        var foe = Find(id);
        if (me == null || foe == null) { Save(); return; }
        if (res != null && res.neutral)
        {
            Log($"Draw against {foe.name}. No points.");
            if (res.lines != null) res.lines.Add("Draw. No points.");
            Report(foe, MailReport.Outcome.Draw, "", res);
        }
        else if (res != null && res.won)
        {
            Give(me, true);
            Give(foe, false);
            Log($"You beat {foe.name}. +{PointsPerFight}");
            if (res.lines != null) res.lines.Add($"+{PointsPerFight} points");
            Report(foe, MailReport.Outcome.Win, "+" + PointsPerFight, res);
        }
        else
        {
            Give(me, false);
            Give(foe, true);
            Log($"{foe.name} won. -{PointsPerFight}");
            if (res != null && res.lines != null) res.lines.Add($"−{PointsPerFight} points");
            Report(foe, MailReport.Outcome.Loss, "-" + PointsPerFight, res);
        }
        if (res != null && res.lines != null) res.lines.Add("Rank " + RankOf(me));
        Save();
    }

    static void Give(Fighter f, bool win)
    {
        if (f == null) return;
        if (win) { f.points += PointsPerFight; f.wins++; }
        else f.points = Mathf.Max(0, f.points - PointsPerFight);
    }

    /// <summary>Rank 1 / 2–3 / 4–10 / 11–25 / 26–50. The hero of the week is only for the top 10.</summary>
    public static void Chest(int rank, out int coins, out int heroShards, out int skillShards, out bool hero)
    {
        if (rank <= 1) { coins = 5000; heroShards = 30; skillShards = 30; hero = true; }
        else if (rank <= 3) { coins = 3000; heroShards = 20; skillShards = 20; hero = true; }
        else if (rank <= 10) { coins = 2000; heroShards = 10; skillShards = 10; hero = true; }
        else if (rank <= 25) { coins = 1000; heroShards = 10; skillShards = 10; hero = false; }
        else { coins = 500; heroShards = 5; skillShards = 5; hero = false; }
    }

    static HeroDefinition PickShardHero(GameCatalog cat, PlayerInventory inv)
    {
        if (cat == null || cat.heroes == null) return null;
        HeroDefinition any = null, missing = null;
        int anyN = 0, missingN = 0;
        for (int i = 0; i < cat.heroes.Count; i++)
        {
            var h = cat.heroes[i];
            if (h == null) continue;
            anyN++;
            if (UnityEngine.Random.Range(0, anyN) == 0) any = h;
            if (!inv.OwnsHero(h.name))
            {
                missingN++;
                if (UnityEngine.Random.Range(0, missingN) == 0) missing = h;
            }
        }
        return missing != null ? missing : any;
    }

    static SkillDefinition PickShardSkill(GameCatalog cat, PlayerInventory inv)
    {
        if (cat == null || cat.equipSkills == null) return null;
        SkillDefinition any = null, missing = null;
        int anyN = 0, missingN = 0;
        for (int i = 0; i < cat.equipSkills.Count; i++)
        {
            var s = cat.equipSkills[i];
            if (s == null) continue;
            anyN++;
            if (UnityEngine.Random.Range(0, anyN) == 0) any = s;
            if (!inv.OwnsSkill(s.name))
            {
                missingN++;
                if (UnityEngine.Random.Range(0, missingN) == 0) missing = s;
            }
        }
        return missing != null ? missing : any;
    }

    // ---------------------------------------------------------------- roster

    static List<Fighter> MakePool()
    {
        var list = new List<Fighter>(PoolSize);
        var heroes = Heroes();
        var me = new Fighter { id = "you", player = true, name = SafeName(), points = 0, wins = 0, team = new List<ArenaUnit>() };
        me.hero = FaceHero(heroes);
        me.power = PlayerPower.Total();
        list.Add(me);

        var cells = new[]
        {
            new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(1, 0), new Vector2Int(1, 3), new Vector2Int(2, 1),
        };
        for (int i = 0; i < BotCount; i++)
        {
            float t = BotCount <= 1 ? 0.5f : i / (float)(BotCount - 1);
            int level = 1 + Mathf.RoundToInt(t * 24f);
            int rarity = Mathf.Min(4, Mathf.FloorToInt(t * 5f));
            int count = Mathf.Min(cells.Length, 3 + (i % 3));
            var team = new List<ArenaUnit>();
            int power = 0;
            string face = heroes.Count > 0 ? heroes[i % heroes.Count].name : "";
            for (int k = 0; k < count && heroes.Count > 0; k++)
            {
                var h = heroes[(i * 3 + k) % heroes.Count];
                power += UnitPower(h, level, rarity);
                team.Add(new ArenaUnit
                {
                    hero = h.name,
                    cell = cells[k],
                    level = level,
                    rarity = rarity,
                    skillLevel = 1 + Mathf.RoundToInt(t * 6f),
                    skills = new string[0],
                });
            }
            list.Add(new Fighter
            {
                id = "bot-" + i,
                name = i < Names.Length ? Names[i] : "Fighter " + (i + 1),
                hero = face,
                points = 0,
                wins = 0,
                power = power,
                team = team,
            });
        }
        return list;
    }

    static int UnitPower(HeroDefinition h, int level, int rarity)
    {
        var r = (Rarity)rarity;
        var s = Progression.Stats(h.baseStats, level, r);
        int hp = Progression.MaxHealth(h.maxHealth, level, r);
        return hp + PlayerPower.HeroStatWeight * (s.attack + s.defense + s.speed + s.armour + s.intelligence + s.luck);
    }

    public static int DefencePower() => Mathf.Max(1, Pvp.LineupPower(state.lineup));   // heroes + their equipped skills

    static void TouchPlayer()
    {
        var me = PlayerFighter();
        if (me == null) return;
        me.name = SafeName();
        me.power = PlayerPower.Total();
        me.hero = FaceHero(Heroes());
    }

    static string FaceHero(List<HeroDefinition> heroes)
    {
        string from = FirstHero(state.lineup);
        if (!string.IsNullOrEmpty(from)) return from;
        var inv = PlayerInventory.Current;
        if (inv != null && heroes != null)
            for (int i = 0; i < heroes.Count; i++)
                if (inv.OwnsHero(heroes[i].name)) return heroes[i].name;
        return heroes != null && heroes.Count > 0 ? heroes[0].name : "";
    }

    static string FirstHero(List<LineupEntry> team)
    {
        if (team == null) return null;
        for (int i = 0; i < team.Count; i++)
            if (team[i] != null && !string.IsNullOrEmpty(team[i].hero)) return team[i].hero;
        return null;
    }

    static List<HeroDefinition> Heroes()
    {
        var list = new List<HeroDefinition>();
        var cat = GameCatalog.Instance;
        if (cat == null || cat.heroes == null) return list;
        for (int i = 0; i < cat.heroes.Count; i++)
            if (cat.heroes[i] != null) list.Add(cat.heroes[i]);
        return list;
    }

    static string PickFeatured()
    {
        var forced = BlueprintEvents.ArenaFeaturedHeroId;
        if (!string.IsNullOrEmpty(forced)) return forced;
        var heroes = Heroes();
        if (heroes.Count == 0) return "";
        return heroes[UnityEngine.Random.Range(0, heroes.Count)].name;
    }

    static string SafeName()
    {
        string n = PlayerProfile.Name;
        return string.IsNullOrEmpty(n) ? "Player" : n;
    }

    static void Consider(List<Fighter> board, int index, List<string> into)
    {
        if (index < 0 || index >= board.Count) return;
        var f = board[index];
        if (f == null || f.player || string.IsNullOrEmpty(f.id)) return;
        if (state.fought != null && state.fought.Contains(f.id)) return;
        into.Add(f.id);
    }

    static bool Offered(string id)
    {
        var offer = new List<string>();
        var board = new List<Fighter>(state.fighters);
        board.Sort(Compare);
        Offer(board, offer);
        return offer.Contains(id);
    }

    static int IndexOfPlayer(List<Fighter> board)
    {
        for (int i = 0; i < board.Count; i++)
            if (board[i] != null && board[i].player) return i;
        return -1;
    }

    static int RankOf(Fighter me)
    {
        if (me == null || state.fighters == null) return 0;
        var board = new List<Fighter>(state.fighters);
        board.Sort(Compare);
        int i = board.IndexOf(me);
        return i < 0 ? 0 : i + 1;
    }

    static int Compare(Fighter a, Fighter b)
    {
        if (a == null) return 1;
        if (b == null) return -1;
        int points = b.points.CompareTo(a.points);
        if (points != 0) return points;
        int wins = b.wins.CompareTo(a.wins);
        if (wins != 0) return wins;
        return b.power.CompareTo(a.power);
    }

    static Fighter PlayerFighter()
    {
        if (state == null || state.fighters == null) return null;
        for (int i = 0; i < state.fighters.Count; i++)
            if (state.fighters[i] != null && state.fighters[i].player) return state.fighters[i];
        return null;
    }

    static Fighter Find(string id)
    {
        if (state == null || state.fighters == null || string.IsNullOrEmpty(id)) return null;
        for (int i = 0; i < state.fighters.Count; i++)
            if (state.fighters[i] != null && state.fighters[i].id == id) return state.fighters[i];
        return null;
    }

    static LineupEntry Clone(LineupEntry e)
    {
        var copy = new LineupEntry { hero = e.hero, cell = e.cell };
        copy.equipped = e.equipped != null ? (string[])e.equipped.Clone() : new string[SkillLoadout.EquipSlotCount];
        return copy;
    }

    static void Log(string line)
    {
        if (state.log == null) state.log = new List<string>();
        state.log.Add(line);
        while (state.log.Count > 20) state.log.RemoveAt(0);
    }

    static DateTime SeasonStart(DateTime day)
    {
        int days = (int)(day.Date - Epoch.Date).TotalDays;
        if (days < 0) days = 0;
        return Epoch.AddDays((days / 7) * 7);
    }

    static string SeasonKey() => DayKey(SeasonStart(GameClock.Now));

    static string DayKey(DateTime day) => day.ToString(DayFormat, CultureInfo.InvariantCulture);

    static bool TryDay(string text, out DateTime day) =>
        DateTime.TryParseExact(text, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    static void Load()
    {
        state = null;
        string json = PlayerPrefs.GetString(Key, "");
        if (!string.IsNullOrEmpty(json))
        {
            try { state = JsonUtility.FromJson<ArenaState>(json); }
            catch (Exception e) { Debug.LogWarning("Arena save could not be read: " + e.Message); }
        }
        if (state == null) state = new ArenaState();
        Normalize();
    }

    static void Normalize()
    {
        if (state.fighters == null) state.fighters = new List<Fighter>();
        if (state.fought == null) state.fought = new List<string>();
        if (state.log == null) state.log = new List<string>();
        if (state.attack == null) state.attack = new List<LineupEntry>();
        if (state.defence == null) state.defence = new List<LineupEntry>();
        if (state.lineup == null) state.lineup = new List<LineupEntry>();
        if (!state.singleLineup)
        {
            var src = state.defence.Count > 0 ? state.defence : state.attack;
            if (state.lineup.Count == 0 && src != null)
                for (int i = 0; i < src.Count; i++) state.lineup.Add(Clone(src[i]));
            state.singleLineup = true;
        }
        for (int i = 0; i < state.fighters.Count; i++)
            if (state.fighters[i] != null && state.fighters[i].team == null)
                state.fighters[i].team = new List<ArenaUnit>();
        ReplaceSeasonal();
    }

    /// <summary>Heroes that were switched off since the save leave the player's team; bots field others in their place.</summary>
    static void ReplaceSeasonal()
    {
        state.lineup.RemoveAll(e => e == null || GameCatalog.IsSeasonal(e.hero));
        if (GameCatalog.IsSeasonal(state.featured)) state.featured = PickFeatured();
        var heroes = Heroes();
        for (int i = 0; i < state.fighters.Count && heroes.Count > 0; i++)
        {
            var f = state.fighters[i];
            if (f == null || f.player) continue;
            if (GameCatalog.IsSeasonal(f.hero)) f.hero = heroes[i % heroes.Count].name;
            if (!f.team.Exists(u => u != null && GameCatalog.IsSeasonal(u.hero))) continue;
            f.power = 0;
            for (int k = 0; k < f.team.Count; k++)
            {
                var u = f.team[k];
                for (int j = 0; GameCatalog.IsSeasonal(u.hero) || f.team.FindIndex(x => x.hero == u.hero) < k; j++) u.hero = heroes[(i * 3 + k + j) % heroes.Count].name;
                f.power += UnitPower(GameCatalog.Instance.Hero(u.hero), u.level, u.rarity);
            }
        }
    }

    static void Save()
    {
        if (state == null) return;
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(state));
        PlayerPrefs.Save();
    }

    /// <summary>Wipes the local Arena season (debug full reset).</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        state = null;
        pendingFight = null;
        Editing = Team.None;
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
    public class ArenaState
    {
        public string season = "";
        public string day = "";
        public string simulatedDay = "";
        public string featured = "";
        public bool rewardPending;
        public int pendingRank;
        public string pendingFeatured;
        public int attacksUsed;
        public int extraAttacksBoughtToday;
        public List<string> fought = new List<string>();
        /// <summary>The rivals the last reroll brought.</summary>
        public List<string> rerolled = new List<string>();
        public List<string> log = new List<string>();
        public List<LineupEntry> attack = new List<LineupEntry>();
        public List<LineupEntry> defence = new List<LineupEntry>();
        public List<LineupEntry> lineup = new List<LineupEntry>();
        public bool singleLineup;
        public List<Fighter> fighters = new List<Fighter>();
    }

    /// <summary>A fighter's Arena team as "most used heroes" for the Player card.</summary>
    public static IEnumerable<HeroUse> Uses(Fighter f) =>
        f?.team == null ? null : f.team.Select(u => new HeroUse { hero = u.hero, level = u.level, rarity = u.rarity });

    [Serializable]
    public class Fighter
    {
        public string id;
        public string name;
        public string hero;
        public int points;
        public int wins;
        public int power;
        public bool player;
        public List<ArenaUnit> team = new List<ArenaUnit>();
    }

    [Serializable]
    public class ArenaUnit
    {
        public string hero;
        public Vector2Int cell;
        public int level = 1;
        public int rarity;
        public int skillLevel = 1;
        public string[] skills = new string[0];
    }
}
