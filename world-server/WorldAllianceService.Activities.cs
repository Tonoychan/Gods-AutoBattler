/// <summary>
/// Step 6.4: alliance boss, expedition and hero lending on the server. Same rules as Unity LocalAllianceService
/// (Boss / Activities / Social). The fights themselves still run on the device: the game starts a fight here (which
/// spends the attack), runs it, and reports the result once.
/// </summary>
sealed partial class WorldAllianceService
{
    public const int BossAttacksPerDay = 3, BossDefeatCoins = 500, ExpeditionStages = 10, ExpeditionWinsPerStage = 10;
    public const int LendCoins = 10, LendUsesPerDay = 5, BorrowsPerDay = 2;
    static long BossHp(int tier) => (long)(60000 * Math.Pow(1.6, tier - 1));    // Unity Alliance.BossHp
    static int BossCoins(long damage) => (int)Math.Min(300, 20 + damage / 10);  // Unity Alliance.BossCoins
    static readonly string[] BossNames = { "Rakshasa", "Naga", "Cyclops", "Minotaur", "Draugr", "Troll", "Ammit", "Scorpion Man", "Oni" };
    static string BossName(int tier) => $"{BossNames[(tier - 1) % BossNames.Length]} · Tier {tier}";

    bool BossUpkeep(GameDatabase.AllianceRow a, AllianceSharedState sh)
    {
        if (a.Level < BossLevel || sh.boss.week == Week) return false;
        sh.boss = new AllianceBossDto { week = Week, tier = 1, hp = BossHp(1), maxHp = BossHp(1) };
        return true;
    }

    /// <summary>Marks a fight as started (the attack is spent); its report must name the same fight.</summary>
    static void StartFight(AlliancePlayerState p, string fight) { p.fight = fight; p.fightUtc = DateTime.UtcNow.ToString("O"); }

    static bool TakeFight(AlliancePlayerState p, string prefix)
    {
        if (!p.fight.StartsWith(prefix, StringComparison.Ordinal)) return false;
        p.fight = "";
        return true;
    }

    // ---------------------------------------------------------------- boss

    public string? StartBoss(string playerId)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            if (a.Level < BossLevel) return $"The boss opens at alliance level {BossLevel}";
            var sh = Shared(a);
            var p = Player(playerId);
            if (p.bossDay != Today) { p.bossDay = Today; p.bossAttacks = 0; }
            if (p.bossAttacks >= BossAttacksPerDay) return "No attacks left today";
            if (!Tie(playerId, a, BossTie, WeekEnds)) return TiedElsewhere(playerId, a, BossTie);
            p.bossAttacks++;
            StartFight(p, "boss:" + sh.boss.tier);
            db.SetAlliancePlayer(playerId, p);
            var hit = sh.boss.hits.Find(h => h.memberId == playerId);
            if (hit == null) sh.boss.hits.Add(hit = new AllianceBossHitDto { memberId = playerId });
            hit.attacks++;
            db.SetAllianceShared(a.Id, sh);
            return null;
        }
    }

    public string? ReportBoss(string playerId, long damage)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            var p = Player(playerId);
            if (TiedElsewhere(playerId, a, BossTie) is { } tied) return tied;
            if (!TakeFight(p, "boss:")) return "No boss fight to report";
            var sh = Shared(a);
            // shortcut: the device runs the fight and reports its damage, capped by the player's power; run the boss fight on the server (battle-sim) to trust it
            int power = db.GetPlayerCastle(playerId)?.Power ?? 0;
            long dmg = Math.Clamp(damage, 0, Math.Min(sh.boss.hp, Math.Max(5000L, power * 5L)));
            p.coins += BossCoins(dmg);
            p.weeklyPoints += (int)Math.Min(500, dmg / 200);
            db.SetAlliancePlayer(playerId, p);
            var hit = sh.boss.hits.Find(h => h.memberId == playerId);
            if (hit == null) sh.boss.hits.Add(hit = new AllianceBossHitDto { memberId = playerId });
            hit.damage += dmg;
            sh.boss.hp -= dmg;
            sh.bossDamageTotal += dmg;
            if (dmg > 0 && Tie(playerId, a, QuestsTie, WeekEnds)) Quest(sh, "boss", dmg);
            int xp = (int)Math.Min(50, dmg / 500);
            if (sh.boss.hp <= 0)
            {
                var winners = sh.boss.hits.Where(h => h.damage > 0).Select(h => h.memberId).ToList();
                string boss = BossName(sh.boss.tier), by = db.GetPlayerCastle(playerId)?.Name ?? "Someone";
                foreach (var id in winners)
                {
                    Pay(id, BossDefeatCoins, 0);
                    db.AddNotice(id, $"{boss} defeated", $"{by} landed the final blow. {BossDefeatCoins} alliance coins and a gift chest are yours.");
                }
                GiftTo(winners, "The alliance", $"{boss} defeated");
                xp += 300;
                sh.boss = new AllianceBossDto
                {
                    week = sh.boss.week, tier = sh.boss.tier + 1, hp = BossHp(sh.boss.tier + 1), maxHp = BossHp(sh.boss.tier + 1),
                    defeats = sh.boss.defeats + 1, hits = sh.boss.hits,   // damage counts for the whole week, across tiers
                };
            }
            db.SetAllianceShared(a.Id, sh);
            AddXp(a, xp);
            return null;
        }
    }

    // ---------------------------------------------------------------- expedition

    public string? StartExpedition(string playerId)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            if (a.Level < ExpeditionLevel) return $"The expedition opens at alliance level {ExpeditionLevel}";
            var sh = Shared(a);
            if (sh.expeditionStage > ExpeditionStages) return "The expedition is complete for this week";
            var p = Player(playerId);
            if (p.expeditionDay == Today) return "You already fought today";
            if (!Tie(playerId, a, ExpeditionTie, WeekEnds)) return TiedElsewhere(playerId, a, ExpeditionTie);
            p.expeditionDay = Today;
            StartFight(p, "exp:" + sh.expeditionStage);
            db.SetAlliancePlayer(playerId, p);
            return null;
        }
    }

    public string? ReportExpedition(string playerId, bool won)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            var p = Player(playerId);
            if (TiedElsewhere(playerId, a, ExpeditionTie) is { } tied) return tied;
            if (!TakeFight(p, "exp:")) return "No expedition fight to report";
            p.coins += won ? 60 : 20;
            db.SetAlliancePlayer(playerId, p);
            var sh = Shared(a);
            if (!won || sh.expeditionStage > ExpeditionStages) return null;
            // shortcut: the device reports the win; run the stage fight on the server (battle-sim) to trust it
            sh.expeditionWins++;
            if (sh.expeditionWins >= ExpeditionWinsPerStage)
            {
                GiftTo(db.ListAllianceMembers(a.Id).Select(m => m.PlayerId).Where(m => TiedElsewhere(m, a, ExpeditionTie) == null), "The expedition", $"stage {sh.expeditionStage} cleared");
                sh.expeditionStage++;
                sh.expeditionWins = 0;
            }
            db.SetAllianceShared(a.Id, sh);
            AddXp(a, 15);
            return null;
        }
    }

    // ---------------------------------------------------------------- lending

    public string? Lend(string playerId, string hero)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            var hs = db.GetHeroes(playerId);
            if (hs == null) return "Still connecting to the server: try again in a moment";
            if (!hs.Value.Owned.Contains(hero ?? "")) return "You don't own that hero";
            var p = Player(playerId);
            p.lent = hero!;
            db.SetAlliancePlayer(playerId, p);
            return null;
        }
    }

    /// <summary>Heroes the other members lend, at their server level and stars.</summary>
    List<LoanOfferDto> Loans(GameDatabase.AllianceRow a, string playerId)
    {
        var castles = db.ListPlayerCastles().ToDictionary(c => c.PlayerId);
        var list = new List<LoanOfferDto>();
        foreach (var m in db.ListAllianceMembers(a.Id))
        {
            if (m.PlayerId == playerId) continue;
            var p = db.GetAlliancePlayer(m.PlayerId);
            if (p.lent.Length == 0) continue;
            var prog = db.GetHeroes(m.PlayerId)?.Progress.FirstOrDefault(x => x.Hero == p.lent);
            if (prog == null || prog.Value.Hero == null) continue;
            list.Add(new LoanOfferDto
            {
                memberId = m.PlayerId, memberName = castles.TryGetValue(m.PlayerId, out var c) ? c.Name : "Player", hero = p.lent,
                level = Math.Max(1, prog.Value.Level), rarity = prog.Value.Rarity,
            });
        }
        return list;
    }

    public string? Borrow(string playerId, string memberId)
    {
        lock (Lock)
        {
            var (_, a) = Mine(playerId);
            if (a == null) return "You are not in an alliance";
            var p = Player(playerId);
            if (p.borrowDay != Today) { p.borrowDay = Today; p.borrowsToday = 0; }
            if (p.borrowsToday >= BorrowsPerDay) return "No borrows left today";
            var offer = Loans(a, playerId).FirstOrDefault(o => o.memberId == memberId);
            if (offer == null) return "That hero isn't available";
            p.borrowsToday++;
            p.borrowed = offer;   // the next campaign fight takes it (CampaignFights)
            db.SetAlliancePlayer(playerId, p);
            // the lender earns alliance coins, a few times a day
            var lender = Player(memberId);
            if (lender.lendDay != Today) { lender.lendDay = Today; lender.lendUses = 0; }
            if (lender.lendUses < LendUsesPerDay) { lender.lendUses++; lender.coins += LendCoins; }
            db.SetAlliancePlayer(memberId, lender);
            return null;
        }
    }
}

sealed class AllianceBossDto
{
    public string week { get; set; } = "";
    public int tier { get; set; } = 1;
    public long hp { get; set; }
    public long maxHp { get; set; }
    public int defeats { get; set; }
    public List<AllianceBossHitDto> hits { get; set; } = [];
}

sealed class AllianceBossHitDto
{
    public string memberId { get; set; } = "";
    public long damage { get; set; }
    public int attacks { get; set; }
}

partial class WorldAllianceService
{
    /// <summary>The hero borrowed for this campaign fight, once (it is gone after), or null.</summary>
    public LoanOfferDto? TakeBorrowed(string playerId)
    {
        lock (Lock)
        {
            var p = Player(playerId);
            var loan = p.borrowed;
            if (loan == null) return null;
            p.borrowed = null;
            db.SetAlliancePlayer(playerId, p);
            return loan;
        }
    }
}

sealed class LoanOfferDto
{
    public string memberId { get; set; } = "";
    public string memberName { get; set; } = "";
    public string hero { get; set; } = "";
    public int level { get; set; }
    public int rarity { get; set; }
}

sealed class AllianceFightBody
{
    public long damage { get; set; }
    public bool won { get; set; }
    /// <summary>Who fought, for their Hero XP (the fight runs on the device, like its damage and stars).</summary>
    public List<string>? heroes { get; set; }
    public int stars { get; set; }
    public string? id { get; set; }
}
