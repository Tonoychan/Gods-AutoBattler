using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>Leader and officer tools, shard requests and donations, the alliance shop, lending heroes.</summary>
public partial class LocalAllianceService
{
    partial class State
    {
        public long lastShardRequest;
        public long lastDonation;
        public string shopDay = "";
        public List<AllianceShopItem> shop = new List<AllianceShopItem>();
        public string lent = "";
        public string lendDay = "";
        public int lendUses;
        public string borrowDay = "";
        public int borrowsToday;
        public string researchDay = "";
        public int researchToday;
        public LoanOffer borrowed = new LoanOffer();
    }

    // ================================================================ leader and officer tools

    public AllianceRank MyRank => s.inAlliance ? s.mine.Member(PlayerMemberId)?.rank ?? AllianceRank.Member : AllianceRank.Member;

    public virtual string UpdateSettings(string notice, int emblem, int color, bool approval, int minPower)
    {
        if (!s.inAlliance) return "You are not in an alliance";
        if (MyRank == AllianceRank.Member) return "Only the leader and officers can change settings";
        var a = s.mine;
        if (!string.IsNullOrWhiteSpace(notice)) a.notice = notice.Trim();
        if (MyRank == AllianceRank.Leader)
        {
            a.emblem = emblem;
            a.color = color;
            a.approval = approval;
            a.minPower = Mathf.Max(0, minPower);
            if (!approval && a.applicants.Count > 0) foreach (var ap in a.applicants.ToList()) Accept(ap.id);
        }
        Post("", $"{PlayerProfile.Name} updated the alliance settings");
        Save();
        return null;
    }

    public virtual string Accept(string applicantId)
    {
        if (MyRank == AllianceRank.Member) return "Only the leader and officers can accept members";
        var a = s.mine;
        var ap = a.applicants.Find(m => m.id == applicantId);
        if (ap == null) return "That application is gone";
        if (a.members.Count >= a.MaxMembers) return "The alliance is full";
        a.applicants.Remove(ap);
        ap.lastSeen = Now.Ticks;
        a.members.Add(ap);
        Post("", $"{ap.name} joined the alliance");
        Mail("NEW", $"{ap.name} joined the alliance", "Say hello in Alliance chat!");
        Post(ap.id, Pick(Greetings));
        Save();
        return null;
    }

    public virtual string Reject(string applicantId)
    {
        if (MyRank == AllianceRank.Member) return "Only the leader and officers can reject applications";
        if (s.mine.applicants.RemoveAll(m => m.id == applicantId) == 0) return "That application is gone";
        Save();
        return null;
    }

    string CanManage(string memberId, out AllianceMember m)
    {
        m = s.inAlliance ? s.mine.Member(memberId) : null;
        if (m == null) return "That member is gone";
        if (m.isPlayer) return "That's you";
        if (MyRank <= m.rank) return "You can only manage members below your rank";
        return null;
    }

    public virtual string Promote(string memberId)
    {
        var err = CanManage(memberId, out var m);
        if (err != null) return err;
        if (m.rank == AllianceRank.Member)
        {
            if (MyRank != AllianceRank.Leader) return "Only the leader can promote";
            m.rank = AllianceRank.Officer;
            Post("", $"{m.name} is now an Officer");
        }
        else if (m.rank == AllianceRank.Officer && MyRank == AllianceRank.Leader)
        {
            // handing over leadership: the player steps down to Officer
            m.rank = AllianceRank.Leader;
            s.mine.Member(PlayerMemberId).rank = AllianceRank.Officer;
            Post("", $"{m.name} is the new Leader");
        }
        else return "Can't promote further";
        Save();
        return null;
    }

    public virtual string Demote(string memberId)
    {
        var err = CanManage(memberId, out var m);
        if (err != null) return err;
        if (MyRank != AllianceRank.Leader) return "Only the leader can demote";
        if (m.rank != AllianceRank.Officer) return "Already a Member";
        m.rank = AllianceRank.Member;
        Post("", $"{m.name} is now a Member");
        Save();
        return null;
    }

    public virtual string Kick(string memberId)
    {
        var err = CanManage(memberId, out var m);
        if (err != null) return err;
        var a = s.mine;
        a.members.Remove(m);
        a.requests.RemoveAll(r => r.memberId == m.id);
        a.shardRequests.RemoveAll(r => r.memberId == m.id);
        Post("", $"{m.name} was removed from the alliance");
        Save();
        return null;
    }

    static readonly string[] Greetings = { "Thanks for having me!", "Hi everyone!", "Ready to help!", "Hello gods, glad to be here" };

    // ================================================================ shard requests and donations

    public double ShardRequestCooldown => Math.Max(0, (new DateTime(s.lastShardRequest).AddHours(Alliance.ShardRequestHours) - Now).TotalSeconds);
    public double DonateCooldown => Math.Max(0, (new DateTime(s.lastDonation).AddHours(Alliance.DonateHours) - Now).TotalSeconds);

    public virtual string RequestShards(string item, bool skill)
    {
        if (!s.inAlliance) return "You are not in an alliance";
        if (ShardRequestCooldown > 0) return $"Next request in {Buildings.Duration(ShardRequestCooldown)}";
        var cat = GameCatalog.Instance;
        if (skill ? cat.Skill(item) == null : cat.Hero(item) == null) return "Unknown item";
        if (!(skill ? PlayerInventory.Current.OwnsSkill(item) : PlayerInventory.Current.OwnsHero(item))) return $"You can only ask for shards of {(skill ? "skills" : "heroes")} you own";
        s.mine.shardRequests.RemoveAll(r => r.memberId == PlayerMemberId);
        s.mine.shardRequests.Add(new ShardRequest
        {
            id = "s" + s.nextId++, memberId = PlayerMemberId, item = item, skill = skill, max = Alliance.ShardRequestSize, created = Now.Ticks,
        });
        s.lastShardRequest = Now.Ticks;
        Save();
        return null;
    }

    public virtual string Donate(string requestId)
    {
        if (!s.inAlliance) return "You are not in an alliance";
        var r = s.mine.shardRequests.Find(x => x.id == requestId);
        if (r == null) return "That request is gone";
        if (r.memberId == PlayerMemberId) return "That's your own request";
        if (r.got >= r.max) return "That request is complete";
        if (DonateCooldown > 0) return $"Next donation in {Buildings.Duration(DonateCooldown)}";
        var inv = PlayerInventory.Current;
        bool paid = r.skill ? inv.SpendSkillShards(r.item, 1) : inv.SpendHeroShards(r.item, 1);
        if (!paid) return "You have no shards of that to spare";
        r.got++;
        r.donors.Add(PlayerMemberId);
        if (r.got >= r.max) s.mine.shardRequests.Remove(r);
        RewardDonation();
        return null;
    }

    /// <summary>The device side of one donation: the clock, alliance coins, points, xp and the quest.</summary>
    protected void RewardDonation()
    {
        s.lastDonation = Now.Ticks;
        s.coins += Alliance.CoinsPerDonation;
        var me = s.mine.Member(PlayerMemberId);
        if (me != null) me.weeklyPoints += Alliance.PointsPerDonation;
        if (!s.serverOwned) AddXp(5);   // online the server counts alliance xp
        QuestProgress("donations", 1);
        Save();
    }

    /// <summary>Bots donate to the player's request and post requests of their own.</summary>
    partial void SimulatePhase2(DateTime t, AllianceInfo a, List<AllianceMember> bots)
    {
        var mine = a.shardRequests.Find(r => r.memberId == PlayerMemberId);
        if (mine != null && mine.got < mine.max)
            foreach (var b in bots)
            {
                if (mine.got >= mine.max) break;
                if (Random.value >= 0.012f * b.activity) continue;
                mine.got++;
                mine.donors.Add(b.id);
                QuestProgress("donations", 1);
                b.weeklyPoints += Alliance.PointsPerDonation;
                b.lastSeen = t.Ticks;
                if (mine.skill) PlayerInventory.Current.AddSkillShards(mine.item, 1);
                else PlayerInventory.Current.AddHeroShards(mine.item, 1);
            }

        // bots ask for shards now and then, and fill each other's requests slowly
        a.shardRequests.RemoveAll(r => r.memberId != PlayerMemberId && ((t - new DateTime(r.created)).TotalHours > 8 || r.got >= r.max));
        if (a.shardRequests.Count(r => r.memberId != PlayerMemberId) < 6 && Random.value < 0.03f)
        {
            var b = Weighted(bots);
            var cat = GameCatalog.Instance;
            bool skill = Random.value < 0.35f;
            string item = skill ? cat.equipSkills.Where(x => x != null).OrderBy(_ => Random.value).First().name
                                : cat.heroes.Where(x => x != null).OrderBy(_ => Random.value).First().name;
            if (!a.shardRequests.Any(r => r.memberId == b.id))
                a.shardRequests.Add(new ShardRequest { id = "s" + s.nextId++, memberId = b.id, item = item, skill = skill, max = Alliance.ShardRequestSize, got = Random.Range(0, 4), created = t.Ticks });
        }
        foreach (var r in a.shardRequests)
            if (r.memberId != PlayerMemberId && r.got < r.max && Random.value < 0.01f) { r.got++; QuestProgress("donations", 1); }

        // someone uses the hero the player lends
        if (!string.IsNullOrEmpty(s.lent))
        {
            if (s.lendDay != t.ToString("yyyy-MM-dd")) { s.lendDay = t.ToString("yyyy-MM-dd"); s.lendUses = 0; }
            if (s.lendUses < Alliance.LendUsesPerDay && Random.value < 0.006f * bots.Count(b => b.activity > 0.5f))
            {
                s.lendUses++;
                s.coins += Alliance.LendCoins;
            }
        }
    }

    // ================================================================ alliance shop

    public virtual IReadOnlyList<AllianceShopItem> Shop()
    {
        if (!s.inAlliance) return new List<AllianceShopItem>();
        if (s.shopDay != Today) RollShop();
        int slots = Alliance.ShopSlots(s.mine.level);
        return s.shop.Select((x, i) => { x.unlockLevel = i < 4 ? 1 : i < 6 ? Alliance.ExpeditionLevel : Alliance.TempleLevel; return x; })
                     .Take(8).ToList();
    }

    protected IReadOnlyList<AllianceShopItem> ServerShop() => s.inAlliance ? s.shop : new List<AllianceShopItem>();

    void RollShop()
    {
        s.shopDay = Today;
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;
        // the "chosen" items: what the player is collecting (most shards, not owned yet), else random
        var hero = cat.heroes.Where(h => h != null).OrderBy(h => inv.OwnsHero(h.name)).ThenByDescending(h => inv.HeroShards(h.name)).ThenBy(_ => Random.value).First();
        var skill = cat.equipSkills.Where(x => x != null).OrderBy(x => inv.OwnsSkill(x.name)).ThenByDescending(x => inv.SkillShards(x.name)).ThenBy(_ => Random.value).First();
        AllianceShopItem I(string kind, string item, string name, string note, int amount, int price, int stock) => new AllianceShopItem
        { id = "i" + s.nextId++, kind = kind, item = item, name = name, note = note, amount = amount, price = price, stock = stock };
        s.shop = new List<AllianceShopItem>
        {
            I("heroShards", "", "Hero shards x5", "A random hero", 5, 300, 2),
            I("skillShards", "", "Skill shards x5", "A random skill", 5, 250, 2),
            I("heroShards", hero.name, $"{hero.displayName} shard", "A hero you're collecting", 1, 120, 3),
            I("coins", "", "2,000 coins", "Coins for summons and skills", 2000, 100, 5),
            I("skillShards", skill.name, $"{skill.displayName} shard", "A skill you're collecting", 1, 150, 3),
            I("coins", "", "5,000 coins", "Coins for summons and skills", 5000, 220, 3),
            I("heroShards", hero.name, $"{hero.displayName} shards x5", "A hero you're collecting", 5, 550, 1),
            I("heroShards", "", "Hero shards x15", "A random hero", 15, 800, 1),
        };
        Save(false);
    }

    public virtual string Buy(string itemId)
    {
        if (!s.inAlliance) return "You are not in an alliance";
        var it = Shop().FirstOrDefault(x => x.id == itemId);
        if (it == null) return "That item is gone";
        if (s.mine.level < it.unlockLevel) return $"Opens at alliance level {it.unlockLevel}";
        if (it.bought >= it.stock) return "Sold out today";
        if (s.coins < it.price) return $"Needs {it.price:N0} alliance coins";
        s.coins -= it.price;
        it.bought++;
        var cat = GameCatalog.Instance;
        var inv = PlayerInventory.Current;
        switch (it.kind)
        {
            case "coins": inv.AddCoins(it.amount); break;
            case "heroShards":
                if (string.IsNullOrEmpty(it.item))
                    for (int i = 0; i < it.amount; i++) inv.AddHeroShards(cat.heroes.Where(h => h != null).OrderBy(_ => Random.value).First().name, 1, i == it.amount - 1);
                else inv.AddHeroShards(it.item, it.amount);
                break;
            case "skillShards":
                if (string.IsNullOrEmpty(it.item))
                    for (int i = 0; i < it.amount; i++) inv.AddSkillShards(cat.equipSkills.Where(x => x != null).OrderBy(_ => Random.value).First().name, 1, i == it.amount - 1);
                else inv.AddSkillShards(it.item, it.amount);
                break;
        }
        Save();
        return null;
    }

    // ================================================================ lend and borrow

    public string LentHero => string.IsNullOrEmpty(s.lent) ? null : s.lent;
    public int LentUsesToday => s.lendDay == Today ? s.lendUses : 0;
    public int BorrowsLeftToday => Alliance.BorrowsPerDay - (s.borrowDay == Today ? s.borrowsToday : 0);
    public LoanOffer Borrowed => string.IsNullOrEmpty(s.borrowed?.hero) ? null : s.borrowed;

    public virtual string Lend(string hero)
    {
        if (!s.inAlliance) return "You are not in an alliance";
        if (!PlayerInventory.Current.OwnsHero(hero)) return "You don't own that hero";
        s.lent = hero;
        Save();
        return null;
    }

    public virtual IReadOnlyList<LoanOffer> LoanOffers()
    {
        if (!s.inAlliance) return new List<LoanOffer>();
        // each ally lends their avatar hero, at a level that matches their power
        return s.mine.members.Where(m => !m.isPlayer && !string.IsNullOrEmpty(m.hero))
            .OrderByDescending(m => m.power).Take(12)
            .Select(m =>
            {
                int level = Mathf.Clamp(m.power / 350, 1, 60);
                int rarity = Mathf.Clamp((level - 1) / 10, 0, 5);
                return new LoanOffer { memberId = m.id, memberName = m.name, hero = m.hero, level = level, rarity = rarity };
            }).ToList();
    }

    public virtual string Borrow(string memberId)
    {
        if (!s.inAlliance) return "You are not in an alliance";
        if (BorrowsLeftToday <= 0) return "No borrows left today";
        var offer = LoanOffers().FirstOrDefault(o => o.memberId == memberId);
        if (offer == null) return "That hero isn't available";
        if (s.borrowDay != Today) { s.borrowDay = Today; s.borrowsToday = 0; }
        s.borrowsToday++;
        SetBorrowed(offer);
        return null;
    }

    protected void SetBorrowed(LoanOffer offer) { s.borrowed = offer; Save(); }

    public LoanOffer TakeBorrowed()
    {
        var b = Borrowed;
        if (b == null) return null;
        s.borrowed = new LoanOffer();
        Save(false);
        return b;
    }
}
