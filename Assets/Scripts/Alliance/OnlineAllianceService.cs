using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Step 6.1: when the world-server is reachable it owns who is in which alliance (create, join, apply, leave,
/// ranks, settings). Step 6.2: help requests and shard requests / donations. Steps 6.3-6.5: alliance coins, check-in,
/// shop, quests, research, gifts, boss, expedition, lending and wars (fights run here and report their result once).
/// Once the server has owned the membership, the device's bot alliances are gone for good and every alliance action
/// waits for the server. Never online at all = the offline bot prototype.
/// </summary>
public class OnlineAllianceService : LocalAllianceService
{
    const float PollSeconds = 15f;
    const string Offline = "The alliance server can't be reached. Try again in a moment.";

    static bool Online => WorldOnlinePolicy.UseAuthoritativeWorld;
    float nextPoll;
    bool polling, profileSent;
    List<LoanOffer> loans = new List<LoanOffer>();
    WorldServer.AllianceTieWire[] ties = new WorldServer.AllianceTieWire[0];

    public override string TiedElsewhere(string activity) => ties.FirstOrDefault(t => t.activity == activity)?.text;

    public override void Tick()
    {
        base.Tick();
        if (Online && !polling && Time.unscaledTime >= nextPoll) _ = Poll();
    }

    /// <summary>Fetches membership and the browse list (members see joins, kicks and rank changes within a poll).</summary>
    async Task Poll()
    {
        polling = true;
        nextPoll = Time.unscaledTime + PollSeconds;
        try
        {
            if (!profileSent && World.Online != null)
            {
                // the server lists members by their castle profile (name, face, power): make sure it has ours
                var refused = await World.Online.PushCastleProfileAsync();
                profileSent = refused == null;   // refused (e.g. heroes still syncing at boot): try again next poll
                if (refused != null) Debug.LogWarning("Alliance: castle profile refused: " + refused);
            }
            var state = await WorldServer.GetAllianceAsync();
            var browse = state == null ? null : await WorldServer.BrowseAlliancesAsync();
            if (state != null) Apply(state, browse);
        }
        catch (Exception e) { Debug.LogWarning("Alliance poll failed: " + e.Message); }
        finally { polling = false; }
    }

    /// <summary>Asks for a fresh poll soon (e.g. when the alliance screen opens).</summary>
    public void PollSoon() => nextPoll = 0f;

    void Apply(WorldServer.AllianceStateWire st, WorldServer.AllianceBrowseWire browse)
    {
        string me = Account.PlayerId;
        ApplyServer(Info(st.mine), me, (AllianceRank)st.rank, st.joinCooldown, st.pending,
            browse?.alliances?.Select(Info).Where(a => a != null).ToList());
        var close = new List<string>();
        bool shards = ApplyServerRequests((st.mine?.requests ?? new HelpRequest[0]).ToList(), (st.mine?.shardRequests ?? new ShardRequest[0]).ToList(),
            me, st.helpsLeft, st.shardRequestCooldown, st.donateCooldown, close);
        foreach (var id in close) _ = WorldServer.AllianceActionAsync("/alliance/help/close", new WorldServer.AllianceRequestBody { id = id });
        if (shards) PullShards();   // allies donated: the shards are on the server
        loans = (st.mine?.loans ?? new LoanOffer[0]).ToList();
        ties = st.me?.ties ?? new WorldServer.AllianceTieWire[0];   // before ApplyServerMe: it redraws the screens
        ApplyServerMe(st.me);
        if (Info(st.mine) == null) WorldBonus.SetHeld(new int[0]);   // no alliance, no buildings
        else if (st.mine.held != null && st.mine.held.Length > 0) WorldBonus.SetHeld(st.mine.held);
    }

    static void PullShards() { _ = SaveSync.SyncHeroesAsync(); _ = SaveSync.SyncSkillsAsync(); }

    /// <summary>JsonUtility fills a missing object with an empty one: no id = no alliance.</summary>
    static AllianceInfo Info(WorldServer.AllianceWire w)
    {
        if (w == null || string.IsNullOrEmpty(w.id)) return null;
        return new AllianceInfo
        {
            id = w.id, name = w.name, tag = w.tag, motto = w.motto, notice = w.notice, emblem = w.emblem, color = w.color,
            level = Math.Max(1, w.level), xp = w.xp, approval = w.approval, minPower = w.minPower,
            members = (w.members ?? new WorldServer.AllianceMemberWire[0]).Select(Member).ToList(),
            applicants = (w.applicants ?? new WorldServer.AllianceMemberWire[0]).Select(Member).ToList(),
            quests = (w.quests ?? new AllianceQuest[0]).ToList(), questWeek = w.questWeek ?? "",
            research = (w.research ?? new AllianceResearchLevel[0]).ToList(),
            expeditionStage = Math.Max(1, w.expeditionStage), expeditionWins = w.expeditionWins,
            boss = w.boss ?? new AllianceBoss(), bossDamageTotal = w.bossDamageTotal,
            war = WithRecord(w.war ?? new AllianceWar(), w.warWins, w.warLosses),
        };
    }

    static AllianceWar WithRecord(AllianceWar war, int wins, int losses) { war.wins = wins; war.losses = losses; return war; }

    static AllianceMember Member(WorldServer.AllianceMemberWire m) => new AllianceMember
    {
        id = m.id, name = m.name, hero = m.hero, rank = (AllianceRank)m.rank, power = m.power, activity = 0f, weeklyPoints = m.weeklyPoints,
        lastSeen = DateTime.TryParse(m.lastSeenUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t.ToUniversalTime().Ticks : 0,
    };

    /// <summary>
    /// One action on the server, sent in the background: the game doesn't wait (it froze on every tap). The reply's
    /// state redraws the screens; a refusal is shown as a toast (Alliance.Refused) and the state is fetched again.
    /// <paramref name="ok"/> runs once the server accepted it. Returns null at once (the server's answer comes later).
    /// </summary>
    string Act(string path, object body, Action ok = null)
    {
        _ = ActAsync(path, body, ok);
        return null;
    }

    async Task<string> ActAsync(string path, object body, Action ok = null)
    {
        var (state, error) = await WorldServer.AllianceCallAsync(path, body);
        if (state != null) Apply(state, null);
        PollSoon();   // the browse list too
        if (error == "offline") { Alliance.RaiseRefused("The server didn't answer. Try again in a moment."); return Offline; }
        if (error != null && error.StartsWith("Still connecting")) profileSent = false;   // the server has no castle profile: send it again
        if (error != null)
        {
            if (path == "/alliance/help/ask") _ = SaveSync.RefreshTownAsync();   // the job isn't running there: take the server's Town
            Alliance.RaiseRefused(error);
            return error;
        }
        try { ok?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        return null;
    }

    /// <summary>Online: the server. Offline after the server owned the membership: wait. Never online: the bot prototype.</summary>
    string Route(Func<string> server, Func<string> local) => Online ? server() : ServerOwned ? Offline : local();

    static string ServerId(string memberId) => memberId == "player" ? Account.PlayerId : memberId;

    public override string Join(string allianceId) =>
        Route(() => TownFeatures.IsUnlocked(TownFeatures.Alliances)
                ? Act("/alliance/join", new WorldServer.AlliancePlayerBody { allianceId = allianceId })
                : $"Alliances open at Town Hall {TownFeatures.RequiredTownHall(TownFeatures.Alliances)}",
            () => base.Join(allianceId));

    public override string Create(string name, string tag, int emblem, int color, string notice, bool approval, int minPower) =>
        Route(() =>
        {
            if (!TownFeatures.IsUnlocked(TownFeatures.Alliances)) return $"Alliances open at Town Hall {TownFeatures.RequiredTownHall(TownFeatures.Alliances)}";
            var err = Act("/alliance/create", new WorldServer.AllianceCreateBody { name = name, tag = tag, emblem = emblem, color = color, notice = notice, approval = approval, minPower = minPower }, () =>
            {
                _ = SaveSync.SyncWalletAsync();   // the server took the coins: pull the wallet
                Quests.Report(Quests.Spend, Alliance.CreateCost);
            });
            return err;
        }, () => base.Create(name, tag, emblem, color, notice, approval, minPower));

    public override string Leave() => Route(() => Act("/alliance/leave", null), base.Leave);

    public override string UpdateSettings(string notice, int emblem, int color, bool approval, int minPower) =>
        Route(() => Act("/alliance/settings", new WorldServer.AllianceSettingsBody { notice = notice, emblem = emblem, color = color, approval = approval, minPower = minPower }),
            () => base.UpdateSettings(notice, emblem, color, approval, minPower));

    public override string Accept(string id) => Route(() => Act("/alliance/accept", Who(id)), () => base.Accept(id));
    public override string Reject(string id) => Route(() => Act("/alliance/reject", Who(id)), () => base.Reject(id));
    public override string Promote(string id) => Route(() => Act("/alliance/promote", Who(id)), () => base.Promote(id));
    public override string Demote(string id) => Route(() => Act("/alliance/demote", Who(id)), () => base.Demote(id));
    public override string Kick(string id) => Route(() => Act("/alliance/kick", Who(id)), () => base.Kick(id));

    // ---------------------------------------------------------------- step 6.2: help and shards

    public override bool AskForHelp(string kind, string target)
    {
        if (!Online) return !ServerOwned && base.AskForHelp(kind, target);
        if (!CanAskForHelp(kind, target)) return false;
        return Act("/alliance/help/ask", new WorldServer.AllianceHelpAskBody
            { kind = kind, target = target, label = HelpLabel(kind, target), maxHelps = Alliance.MaxHelps(TowerLevel) }) == null;
    }

    public override int AskForHelp()
    {
        if (!Online) return ServerOwned ? 0 : base.AskForHelp();
        int n = 0;
        foreach (var id in Buildings.All) if (CanAskForHelp("build", id) && AskForHelp("build", id)) n++;
        var pr = PlayerResearch.Current;
        if (pr.IsBusy && AskForHelp("research", pr.busy)) n++;
        return n;
    }

    public override string Help(string requestId) => Route(() =>
    {
        return Act("/alliance/help", new WorldServer.AllianceRequestBody { id = requestId },
            () => Quests.Report(Quests.Help));   // alliance coins and points come from the server
    }, () => base.Help(requestId));

    public override int HelpAll()
    {
        if (!Online) return ServerOwned ? 0 : base.HelpAll();
        if (Mine == null) return 0;
        // the count the server will help (shown at once); quests count it when the server agrees
        int n = Math.Min(HelpsLeftToday, Mine.requests.Count(r => r.memberId != PlayerId && !r.helpers.Contains(PlayerId)));
        Act("/alliance/help/all", null, () => { if (n > 0) Quests.Report(Quests.Help, n); });
        return n;
    }

    public override string RequestShards(string item, bool skill) => Route(() =>
    {
        var cat = GameCatalog.Instance;
        if (skill ? cat.Skill(item) == null : cat.Hero(item) == null) return "Unknown item";
        return Act("/alliance/shards/ask", new WorldServer.AllianceShardAskBody { item = item, skill = skill });
    }, () => base.RequestShards(item, skill));

    public override string Donate(string requestId) => Route(() =>
    {
        return Act("/alliance/shards/donate", new WorldServer.AllianceRequestBody { id = requestId },
            PullShards);   // the server moved the shard and paid the alliance coins
    }, () => base.Donate(requestId));

    // ---------------------------------------------------------------- steps 6.3-6.5: economy, fights, lending

    public override string CheckIn() => Route(() => Act("/alliance/checkin", null), () => base.CheckIn());

    public override void ReportCampaignWin()
    {
        if (Online) _ = WorldServer.AllianceActionAsync("/alliance/win", null);
        else if (!ServerOwned) base.ReportCampaignWin();
    }

    public override string ClaimQuest(int index) =>
        Route(() => Act("/alliance/quest/claim", new WorldServer.AllianceAmountBody { index = index }), () => base.ClaimQuest(index));

    public override string FundResearch(string id, int coins) =>
        Route(() => Act("/alliance/research/fund", new WorldServer.AllianceAmountBody { id = id, coins = coins }, () =>
        {
            _ = SaveSync.SyncWalletAsync();   // the server took the coins: pull the wallet
            Quests.Report(Quests.Spend, coins);
        }), () => base.FundResearch(id, coins));

    /// <summary>Online the server rolls the shop each day; the device shows what it sent.</summary>
    public override IReadOnlyList<AllianceShopItem> Shop() => ServerOwned || Online ? ServerShop() : base.Shop();

    public override string Buy(string itemId) => Route(() =>
    {
        return Act("/alliance/shop/buy", new WorldServer.AllianceAmountBody { id = itemId },
            () => { _ = SaveSync.SyncWalletAsync(); PullShards(); });   // the reward is on the server
    }, () => base.Buy(itemId));

    public override string OpenGift(string giftId, out RewardItem reward)
    {
        reward = null;
        if (!Online) return ServerOwned ? Offline : base.OpenGift(giftId, out reward);
        return "Please wait";   // online the screens use OpenGiftAsync
    }

    /// <summary>Online: the chest opens on the server without blocking; the reward comes with its answer.</summary>
    public override async Task<(string error, RewardItem reward)> OpenGiftAsync(string giftId)
    {
        if (!Online) { var e = base.OpenGift(giftId, out var rw0); return (ServerOwned ? Offline : e, rw0); }
        var (state, error) = await WorldServer.AllianceCallAsync("/alliance/gift/open", new WorldServer.AllianceAmountBody { id = giftId });
        if (error == "offline") return (Offline, null);
        if (state != null) Apply(state, null);
        if (error != null) return (error, null);
        RewardItem reward = null;
        var r = state.reward;
        switch (r?.kind)
        {
            case "coins": reward = RewardItem.Coins(r.amount); _ = SaveSync.SyncWalletAsync(); break;
            case "allianceCoins": reward = RewardItem.AllianceCoins(r.amount); break;
            case "heroShards":
                var h = GameCatalog.Instance.Hero(r.item);
                if (h != null) reward = RewardItem.HeroShards(h, r.amount);
                PullShards();
                break;
        }
        return (null, reward);
    }

    public override string Lend(string hero) =>
        Route(() => Act("/alliance/lend", new WorldServer.AllianceAmountBody { id = hero }), () => base.Lend(hero));

    public override IReadOnlyList<LoanOffer> LoanOffers() => ServerOwned || Online ? loans : base.LoanOffers();

    public override string Borrow(string memberId) => Route(() =>
    {
        var offer = loans.Find(o => o.memberId == memberId);
        if (offer == null) return "That hero isn't available";
        return Act("/alliance/borrow", new WorldServer.AlliancePlayerBody { playerId = memberId }, () => SetBorrowed(offer));
    }, () => base.Borrow(memberId));

    /// <summary>Online, wars fight the World Map Castle Defence lineup (the server has it).</summary>
    public override IReadOnlyList<DefenceUnit> Defence => ServerOwned || Online ? CastleDefence() : base.Defence;

    public override string SaveDefence() => ServerOwned || Online
        ? "Online, other alliances fight your Castle Defence lineup: change it on the World Map"
        : base.SaveDefence();

    static List<DefenceUnit> CastleDefence()
    {
        var ph = PlayerHeroes.Current;
        return World.Service.Defence().Where(e => !string.IsNullOrEmpty(e.hero)).Select(e => new DefenceUnit
        {
            hero = e.hero, cell = e.cell, level = ph.Level(e.hero), rarity = (int)ph.RarityOf(e.hero),
            skills = (e.equipped ?? new string[0]).Where(x => !string.IsNullOrEmpty(x)).ToArray(),
        }).ToList();
    }

    /// <summary>Who fights an alliance fight: the lineup (the requests set no team of their own). The server gives them Hero XP.</summary>
    static string[] Fought() => PlayerLineup.Load().entries.Select(e => e.hero).Where(h => !string.IsNullOrEmpty(h)).ToArray();

    public override string StartBossAttack() => Route(() =>
    {
        if (PlayerLineup.Load().entries.Count == 0) return "Set up your Lineup first";
        var err = TiedElsewhere("boss") ?? Act("/alliance/boss/start", null);
        if (err != null) return err;
        var boss = Mine.boss;
        CustomBattle.Pending = BossRequest(boss.tier, boss.hp, res =>
        {
            int coins = Coins, tier = boss.tier;
            res.pending = Report("/alliance/boss/report", new WorldServer.AllianceFightBody { damage = res.damage, won = res.won, heroes = Fought() }, res, () =>
            {
                if (Mine.boss.tier > tier) res.lines.Add($"<color=#8dff9a>You defeated it! +{Coins - coins} alliance coins. Tier {Mine.boss.tier} is next.</color>");
                else res.lines.Add($"+{Coins - coins} alliance coins  ·  {Mine.boss.hp:N0} HP left  ·  attacks left today: {BossAttacksLeft}");
            });
        });
        return null;
    }, () => base.StartBossAttack());

    public override string StartExpedition() => Route(() =>
    {
        if (PlayerLineup.Load().entries.Count == 0) return "Set up your Lineup first";
        var err = TiedElsewhere("expedition") ?? Act("/alliance/expedition/start", null);
        if (err != null) return err;
        int stage = Mine.expeditionStage;
        CustomBattle.Pending = ExpeditionRequest(stage, res =>
        {
            int coins = Coins;
            res.pending = Report("/alliance/expedition/report", new WorldServer.AllianceFightBody { won = res.won, heroes = Fought() }, res, () =>
            {
                res.lines.Add($"+{Coins - coins} alliance coins");
                if (!res.won) res.lines.Add("No win this time. Try again tomorrow.");
                else if (Mine.expeditionStage > stage) res.lines.Add($"<color=#8dff9a>Stage {stage} cleared! Everyone gets a gift chest.</color>");
                else res.lines.Add($"Stage {stage}: {Mine.expeditionWins} / {Alliance.ExpeditionWinsPerStage} wins");
            });
        });
        return null;
    }, () => base.StartExpedition());

    public override string StartWarAttack(string defenderId) => Route(() =>
    {
        if (PlayerLineup.Load().entries.Count == 0) return "Set up your Lineup first";
        var err = TiedElsewhere("war") ?? Act("/alliance/war/start", new WorldServer.AllianceFightBody { id = defenderId });
        if (err != null) return err;
        var d = Mine.war.enemies.Find(x => x.memberId == defenderId);
        if (d == null) return "That defender is gone";
        CustomBattle.Pending = WarRequest(d, Mine.war.enemyTag, res =>
        {
            int before = Mine?.war.ourStars ?? 0;
            res.pending = Report("/alliance/war/report", new WorldServer.AllianceFightBody { stars = res.won ? res.stars : 0, heroes = Fought() }, res, () =>
            {
                var w = Mine.war;
                int gained = w.ourStars - before;
                res.lines.Add(!res.won ? $"No stars this time  ·  {w.ourStars} to {w.theirStars}"
                    : gained > 0 ? $"+{gained} star{(gained == 1 ? "" : "s")} for the alliance  ·  {w.ourStars} to {w.theirStars}"
                    : $"No new stars on {d.name}  ·  {w.ourStars} to {w.theirStars}");
                res.lines.Add($"Attacks left in this war: {WarAttacksLeft}");
            });
        });
        return null;
    }, () => base.StartWarAttack(defenderId));

    /// <summary>A battle's result sent in the background; the result panel waits for it (CustomBattle.Result.pending).</summary>
    async Task Report(string path, object body, CustomBattle.Result res, Action lines)
    {
        var e = await ActAsync(path, body);
        if (e != null || Mine == null) { res.lines.Add(e ?? "You left the alliance"); return; }
        lines();
    }

    static WorldServer.AlliancePlayerBody Who(string memberId) => new WorldServer.AlliancePlayerBody { playerId = ServerId(memberId) };
}
