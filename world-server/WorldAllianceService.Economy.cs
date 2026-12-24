using System.Globalization;

/// <summary>
/// Step 6.3: the alliance economy on the server. Same rules as Unity LocalAllianceService (Social / Activities):
/// alliance coins and weekly points per player, daily check-in, a daily shop per player (rewards land in the server
/// wallet / inventories), weekly alliance quests, alliance research paid with coins (alliance coins are the thanks for it), gift chests.
/// Helps and donations pay their alliance coins here too.
/// </summary>
sealed partial class WorldAllianceService
{
    // Unity Alliance constants
    public const int CoinsPerHelp = 10, PointsPerHelp = 10, CheckInCoins = 50, CheckInPoints = 50;
    public const int CoinsPerDonation = 15, PointsPerDonation = 20, QuestCoins = 200, QuestPoints = 100;
    // every feature opens at alliance level 1 (user 2026-12-18; was boss 2, expedition 3, research 4, wars 5, temples 6)
    public const int BossLevel = 1, ExpeditionLevel = 1, ResearchLevel = 1, WarLevel = 1, TempleLevel = 1;
    public const int WinsPerDay = 40;   // campaign wins the quest counts from one player a day (the game reports them)
    static readonly (string id, string name, int maxLevel)[] Researches =
        { ("might", "United Might", 5), ("vitality", "United Vitality", 5), ("guard", "United Guard", 5), ("swift", "Swift Hands", 5), ("veins", "Golden Veins", 5) };
    static int ResearchCost(int toLevel) => GameRules.ResearchCostPerLevel * toLevel;
    /// <summary>The least coins to put into research at once.</summary>
    const int ResearchLeast = 1000;
    static int ShopSlots(int level) => level >= TempleLevel ? 8 : level >= ExpeditionLevel ? 6 : 4;

    static string Week
    {
        get
        {
            var now = EventClock.Now;   // same as Unity LocalAllianceService.Week
            return $"{now.Year}-{CultureInfo.InvariantCulture.Calendar.GetWeekOfYear(now, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday)}";
        }
    }

    // ---------------------------------------------------------------- state

    /// <summary>The player's own economy, with the weekly points reset when the week turned.</summary>
    AlliancePlayerState Player(string playerId)
    {
        var p = db.GetAlliancePlayer(playerId);
        if (p.week != Week) { p.week = Week; p.weeklyPoints = 0; }
        return p;
    }

    /// <summary>The alliance's shared state after the weekly resets (quests, expedition, boss).</summary>
    AllianceSharedState Shared(GameDatabase.AllianceRow a)
    {
        var sh = db.GetAllianceShared(a.Id);
        bool changed = false;
        if (sh.questWeek != Week)
        {
            sh.questWeek = Week;
            sh.expeditionStage = 1;
            sh.expeditionWins = 0;
            int n = Math.Max(4, db.ListAllianceMembers(a.Id).Count);   // goals grow with the alliance
            sh.quests =
            [
                new() { kind = "helps", goal = n * 6 },
                a.Level >= BossLevel ? new() { kind = "boss", goal = n * 2500 } : new() { kind = "donations", goal = n * 3 },
                new() { kind = "wins", goal = n * 6 },
                new() { kind = "checkins", goal = n * 4 },
            ];
            changed = true;
        }
        changed |= BossUpkeep(a, sh);
        changed |= WarUpkeep(a, sh);
        if (changed) db.SetAllianceShared(a.Id, sh);
        return sh;
    }

    static void Quest(AllianceSharedState sh, string kind, long amount)
    {
        if (amount <= 0) return;
        foreach (var q in sh.quests)
            if (q.kind == kind) q.progress = (int)Math.Min(q.goal, (long)q.progress + amount);
    }

    // ---- one alliance per player (user, 2026-12-22): the first alliance a player takes part with keeps their part until
    // that activity ends. In another alliance they can't go on with it; back in the first one they can.

    const string QuestsTie = "quests", BossTie = "boss", ExpeditionTie = "expedition", WarTie = "war";
    static readonly (string activity, string label)[] Ties = [(QuestsTie, "this week's quests"), (BossTie, "this week's boss"), (ExpeditionTie, "this week's expedition"), (WarTie, "a war")];

    /// <summary>When <see cref="Week"/> changes: Monday, or New Year.</summary>
    static DateTime WeekEnds
    {
        get
        {
            var today = EventClock.Now.Date;
            DateTime monday = today.AddDays(7 - ((int)today.DayOfWeek + 6) % 7), newYear = new(today.Year + 1, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            return monday < newYear ? monday : newYear;
        }
    }

    /// <summary>Null when the player's part is free or belongs to this alliance, else the sentence that says where it is.</summary>
    string? TiedElsewhere(string playerId, GameDatabase.AllianceRow a, string activity) =>
        db.AllianceTie(playerId, activity, TieNow(activity)) is { } t && t.id != a.Id
            ? $"You took part in {Ties.First(x => x.activity == activity).label} with {t.name}. You can only go on with it there." : null;

    bool Tie(string playerId, GameDatabase.AllianceRow a, string activity, DateTime until) => db.TieAlliance(playerId, activity, a, until, TieNow(activity));
    static DateTime TieNow(string activity) => activity == WarTie ? DateTime.UtcNow : EventClock.Now;   // a war goes by the real time

    /// <summary>A player's action adds to the alliance's weekly quests, unless their part belongs to another alliance.</summary>
    void Quest(string playerId, GameDatabase.AllianceRow a, string kind, long amount)
    {
        if (amount <= 0 || !Tie(playerId, a, QuestsTie, WeekEnds)) return;
        var sh = Shared(a);
        Quest(sh, kind, amount);
        db.SetAllianceShared(a.Id, sh);
    }

    /// <summary>Alliance coins and weekly points for one player.</summary>
    void Pay(string playerId, int coins, int points)
    {
        var p = Player(playerId);
        p.coins += coins;
        p.weeklyPoints += points;
        db.SetAlliancePlayer(playerId, p);
    }

    /// <summary>What the game copies into its alliance save: this player's part.</summary>
    AllianceMeDto Me(string playerId, GameDatabase.AllianceRow? a, AllianceSharedState? sh)
    {
        var p = Player(playerId);
        if (a != null && p.shopDay != Today) { RollShop(playerId, p); db.SetAlliancePlayer(playerId, p); }
        for (int i = 0; i < p.shop.Count; i++) p.shop[i].unlockLevel = i < 4 ? 1 : i < 6 ? ExpeditionLevel : TempleLevel;
        return new AllianceMeDto
        {
            coins = p.coins, checkInDay = p.checkInDay, questClaimWeek = p.questClaimWeek, questClaimed = p.questClaimed,
            shopDay = p.shopDay, shop = p.shop, gifts = p.gifts, expeditionDay = p.expeditionDay, bossDay = p.bossDay,
            bossAttacks = p.bossAttacks, lent = p.lent, lendDay = p.lendDay, lendUses = p.lendUses, borrowDay = p.borrowDay,
            ties = a == null ? [] : Ties.Select(t => new AllianceTieDto { activity = t.activity, text = TiedElsewhere(playerId, a, t.activity) ?? "" }).Where(t => t.text.Length > 0).ToList(),
            borrowsToday = p.borrowsToday, researchDay = p.researchDay, researchToday = p.researchToday, warAttacks = a != null && sh != null && p.warKey == WarKey(a, sh) ? p.warAttacks : 0,
        };
    }

    // ---------------------------------------------------------------- check-in

    public string? CheckIn(string playerId)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            var p = Player(playerId);
            if (p.checkInDay == Today) return "Already checked in today";
            p.checkInDay = Today;
            p.coins += CheckInCoins;
            p.weeklyPoints += CheckInPoints;
            db.SetAlliancePlayer(playerId, p);
            Quest(playerId, a, "checkins", 1);
            AddXp(a, 20);
            return null;
        }
    }

    /// <summary>The game won a campaign battle (alliance quest "wins"); capped a day.</summary>
    public string? ReportWin(string playerId)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return null;
            var p = Player(playerId);
            if (p.winsDay != Today) { p.winsDay = Today; p.winsToday = 0; }
            if (p.winsToday >= WinsPerDay) return null;
            p.winsToday++;
            db.SetAlliancePlayer(playerId, p);
            Quest(playerId, a, "wins", 1);
            return null;
        }
    }

    // ---------------------------------------------------------------- quests

    public string? ClaimQuest(string playerId, int index)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            var qs = Shared(a).quests;
            if (index < 0 || index >= qs.Count) return "No such quest";
            if (TiedElsewhere(playerId, a, QuestsTie) is { } tied) return tied;
            if (qs[index].progress < qs[index].goal) return "Not finished yet";
            var p = Player(playerId);
            if (p.questClaimWeek != Week) { p.questClaimWeek = Week; p.questClaimed.Clear(); }
            if (p.questClaimed.Contains(index)) return "Already claimed";
            Tie(playerId, a, QuestsTie, WeekEnds);
            p.questClaimed.Add(index);
            p.coins += QuestCoins;
            p.weeklyPoints += QuestPoints;
            db.SetAlliancePlayer(playerId, p);
            return null;
        }
    }

    // ---------------------------------------------------------------- shop

    void RollShop(string playerId, AlliancePlayerState p)
    {
        p.shopDay = Today;
        var heroes = pool.Heroes;
        var skills = pool.Skills;
        var hs = db.GetHeroes(playerId);
        var ss = db.GetSkills(playerId);
        // the "chosen" items: what the player is collecting (not owned, most shards), else random
        string hero = heroes.OrderBy(h => hs?.Owned.Contains(h) ?? false).ThenByDescending(h => hs?.Shards.FirstOrDefault(x => x.Id == h).Count ?? 0)
            .ThenBy(_ => Random.Shared.Next()).FirstOrDefault() ?? "";
        string skill = skills.OrderBy(x => ss?.Owned.Contains(x) ?? false).ThenByDescending(x => ss?.Shards.FirstOrDefault(y => y.Id == x).Count ?? 0)
            .ThenBy(_ => Random.Shared.Next()).FirstOrDefault() ?? "";
        AllianceShopItemDto I(string kind, string item, string name, string note, int amount, int price, int stock) =>
            new() { id = "i" + p.nextId++, kind = kind, item = item, name = name, note = note, amount = amount, price = price, stock = stock };
        // names with a hero / skill id: the game swaps in the display name
        p.shop =
        [
            I("heroShards", "", "Hero shards x5", "A random hero", 5, 300, 2),
            I("skillShards", "", "Skill shards x5", "A random skill", 5, 250, 2),
            I("heroShards", hero, $"{hero} shard", "A hero you're collecting", 1, 120, 3),
            I("coins", "", "2,000 coins", "Coins for summons and skills", 2000, 100, 5),
            I("skillShards", skill, $"{skill} shard", "A skill you're collecting", 1, 150, 3),
            I("coins", "", "5,000 coins", "Coins for summons and skills", 5000, 220, 3),
            I("heroShards", hero, $"{hero} shards x5", "A hero you're collecting", 5, 550, 1),
            I("heroShards", "", "Hero shards x15", "A random hero", 15, 800, 1),
        ];
    }

    public string? Buy(string playerId, string itemId)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            var p = Player(playerId);
            if (p.shopDay != Today) return "The shop changed: have a look again";
            int index = p.shop.FindIndex(x => x.id == itemId);
            if (index < 0) return "That item is gone";
            var it = p.shop[index];
            int unlock = index < 4 ? 1 : index < 6 ? ExpeditionLevel : TempleLevel;
            if (a.Level < unlock) return $"Opens at alliance level {unlock}";
            if (it.bought >= it.stock) return "Sold out today";
            if (p.coins < it.price) return $"Needs {it.price:N0} alliance coins";
            bool shards = it.kind == "heroShards" || it.kind == "skillShards";
            if (shards && !db.ShardsReady(playerId, it.kind == "skillShards")) return "Still connecting to the server: try again in a moment";
            p.coins -= it.price;
            it.bought++;
            db.SetAlliancePlayer(playerId, p);
            Give(playerId, it.kind, it.item, it.amount);
            return null;
        }
    }

    /// <summary>Puts coins or shards (a chosen item, or random ones) into the player's server wallet / inventory.</summary>
    void Give(string playerId, string kind, string item, int amount)
    {
        switch (kind)
        {
            case "coins": db.Grant(playerId, "coins", amount); break;
            case "heroShards":
                for (int i = 0; i < (item.Length > 0 ? 1 : amount); i++)
                    db.GrantShards(playerId, item.Length > 0 ? item : pool.Heroes[Random.Shared.Next(pool.Heroes.Count)], item.Length > 0 ? amount : 1);
                break;
            case "skillShards":
                for (int i = 0; i < (item.Length > 0 ? 1 : amount); i++)
                    db.GrantSkillShards(playerId, item.Length > 0 ? item : pool.Skills[Random.Shared.Next(pool.Skills.Count)], item.Length > 0 ? amount : 1);
                break;
        }
    }

    // ---------------------------------------------------------------- research

    /// <summary>Puts a player's own coins into a research; every 100 give one alliance coin back.</summary>
    public string? FundResearch(string playerId, string id, int coins)
    {
        int paid = 0;
        string? error = Fund(playerId, id, coins, ref paid);
        if (paid > 0) Activity.Report(db, playerId, Activity.CoinsSpent, paid);   // outside the lock: events count it
        return error;
    }

    string? Fund(string playerId, string id, int coins, ref int paid)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            if (a.Level < ResearchLevel) return $"Alliance research opens at alliance level {ResearchLevel}";
            var def = Researches.FirstOrDefault(x => x.id == id);
            if (def.id == null) return "Unknown research";
            var sh = Shared(a);
            var r = sh.research.Find(x => x.id == id);
            if (r == null) sh.research.Add(r = new AllianceResearchDto { id = id });
            if (r.level >= def.maxLevel) return "Already at max level";
            var p = Player(playerId);
            if (coins < ResearchLeast) return $"At least {ResearchLeast:N0} coins";
            int left = Enumerable.Range(r.level + 1, def.maxLevel - r.level).Sum(ResearchCost) - r.funded;
            coins = Math.Min(coins, left);   // never more than the last level needs
            int today = p.researchDay == Today ? p.researchToday : 0, more = GameRules.ResearchPerDay - today;   // in whatever alliance
            if (coins > more) return more <= 0 ? $"You gave {today:N0} coins today: come back tomorrow" : $"You can give {more:N0} more coins today";
            if (!db.Spend(playerId, "coins", coins).ok) return $"Needs {coins:N0} coins";
            paid = coins;
            p.researchDay = Today;
            p.researchToday = today + coins;
            p.coins += coins / GameRules.ResearchCoinsPerAllianceCoin;
            p.weeklyPoints += coins / 200;
            db.SetAlliancePlayer(playerId, p);
            r.funded += coins;
            int levels = 0;
            while (r.level < def.maxLevel && r.funded >= ResearchCost(r.level + 1)) { r.funded -= ResearchCost(r.level + 1); r.level++; levels++; }
            if (r.level >= def.maxLevel) r.funded = 0;
            db.SetAllianceShared(a.Id, sh);
            if (levels > 0) AddXp(a, 100 * levels);
            return null;
        }
    }

    // ---------------------------------------------------------------- gifts

    /// <summary>A gift chest for every member (expedition stage) or for the given players (boss, war).</summary>
    void GiftTo(IEnumerable<string> playerIds, string from, string reason)
    {
        foreach (var id in playerIds)
        {
            var p = Player(id);
            p.gifts.Add(new AllianceGiftDto { id = "g" + p.nextId++, from = from, reason = reason, time = DateTime.UtcNow.Ticks });
            if (p.gifts.Count > 20) p.gifts.RemoveAt(0);
            db.SetAlliancePlayer(id, p);
        }
    }

    public string? OpenGift(string playerId, string giftId, out AllianceRewardDto? reward)
    {
        reward = null;
        lock (Lock)
        {
            var p = Player(playerId);
            var g = p.gifts.Find(x => x.id == giftId);
            if (g == null) return "That gift is gone";
            double roll = Random.Shared.NextDouble();
            if (roll >= 0.85 && (!db.ShardsReady(playerId, false) || pool.Heroes.Count == 0)) roll = 0;   // shards not synced yet: coins instead
            p.gifts.Remove(g);
            if (roll < 0.55)
            {
                int c = Random.Shared.Next(4, 17) * 50;
                db.Grant(playerId, "coins", c);
                reward = new() { kind = "coins", amount = c };
            }
            else if (roll < 0.85)
            {
                int c = Random.Shared.Next(3, 11) * 10;
                p.coins += c;
                reward = new() { kind = "allianceCoins", amount = c };
            }
            else
            {
                string h = pool.Heroes[Random.Shared.Next(pool.Heroes.Count)];
                int n = Random.Shared.Next(1, 3);
                db.GrantShards(playerId, h, n);
                reward = new() { kind = "heroShards", item = h, amount = n };
            }
            db.SetAlliancePlayer(playerId, p);
            return null;
        }
    }
}

// ---------------------------------------------------------------- stored state (JSON rows)

sealed class AlliancePlayerState
{
    public int coins { get; set; }
    /// <summary>The hero borrowed for the next campaign fight (it fights once): kept here, so a changed game can't add one.</summary>
    public LoanOfferDto? borrowed { get; set; }
    public string week { get; set; } = "";
    public int weeklyPoints { get; set; }
    public string checkInDay { get; set; } = "";
    public string questClaimWeek { get; set; } = "";
    public List<int> questClaimed { get; set; } = [];
    public string shopDay { get; set; } = "";
    public List<AllianceShopItemDto> shop { get; set; } = [];
    public List<AllianceGiftDto> gifts { get; set; } = [];
    public string winsDay { get; set; } = "";
    public int winsToday { get; set; }
    public string expeditionDay { get; set; } = "";
    public string bossDay { get; set; } = "";
    public int bossAttacks { get; set; }
    public string lent { get; set; } = "";
    public string lendDay { get; set; } = "";
    public int lendUses { get; set; }
    public string borrowDay { get; set; } = "";
    public int borrowsToday { get; set; }
    public string researchDay { get; set; } = "";
    public int researchToday { get; set; }
    public string warKey { get; set; } = "";
    public int warAttacks { get; set; }
    public string fight { get; set; } = "";        // the boss / expedition / war fight started and not reported yet
    public string fightUtc { get; set; } = "";
    public int nextId { get; set; } = 1;
}

sealed class AllianceSharedState
{
    public string questWeek { get; set; } = "";
    public List<AllianceQuestDto> quests { get; set; } = [];
    public int expeditionStage { get; set; } = 1;
    public int expeditionWins { get; set; }
    public List<AllianceResearchDto> research { get; set; } = [];
    public AllianceBossDto boss { get; set; } = new();
    public long bossDamageTotal { get; set; }
    public AllianceWarDto war { get; set; } = new();
}

sealed class AllianceShopItemDto
{
    public string id { get; set; } = "";
    public string name { get; set; } = "";
    public string note { get; set; } = "";
    public string kind { get; set; } = "";
    public string item { get; set; } = "";
    public int amount { get; set; }
    public int price { get; set; }
    public int stock { get; set; }
    public int bought { get; set; }
    public int unlockLevel { get; set; }
}

sealed class AllianceGiftDto
{
    public string id { get; set; } = "";
    public string from { get; set; } = "";
    public string reason { get; set; } = "";
    public long time { get; set; }
}

sealed class AllianceQuestDto
{
    public string kind { get; set; } = "";
    public int goal { get; set; }
    public int progress { get; set; }
}

sealed class AllianceResearchDto
{
    public string id { get; set; } = "";
    public int level { get; set; }
    public int funded { get; set; }
}

sealed class AllianceRewardDto
{
    public string kind { get; set; } = "";
    public string item { get; set; } = "";
    public int amount { get; set; }
}

/// <summary>An activity the player can't go on with here: their part belongs to another alliance. text says which.</summary>
sealed class AllianceTieDto
{
    public string activity { get; set; } = "";
    public string text { get; set; } = "";
}

/// <summary>The player's part of the alliance state (Unity LocalAllianceService.State fields of the same names).</summary>
sealed class AllianceMeDto
{
    public int coins { get; set; }
    public string checkInDay { get; set; } = "";
    public string questClaimWeek { get; set; } = "";
    public List<int> questClaimed { get; set; } = [];
    public string shopDay { get; set; } = "";
    public List<AllianceShopItemDto> shop { get; set; } = [];
    public List<AllianceGiftDto> gifts { get; set; } = [];
    public string expeditionDay { get; set; } = "";
    public string bossDay { get; set; } = "";
    public int bossAttacks { get; set; }
    public string lent { get; set; } = "";
    public string lendDay { get; set; } = "";
    public int lendUses { get; set; }
    public string borrowDay { get; set; } = "";
    public int borrowsToday { get; set; }
    public string researchDay { get; set; } = "";
    public int researchToday { get; set; }
    public int warAttacks { get; set; }
    public List<AllianceTieDto> ties { get; set; } = [];
}

sealed class AllianceAmountBody
{
    public string? id { get; set; }
    public int index { get; set; }
    public int coins { get; set; }
}
