using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>The weekly alliance boss: members attack it in real battles; all damage comes off one shared HP bar.</summary>
public partial class LocalAllianceService
{
    partial class State
    {
        public string bossDay = "";
        public int bossAttacks;
    }

    /// <summary>Bots deal this much damage per point of power in one attack (matched to a real fight's damage).</summary>
    const float BotDamagePerPower = 0.16f;

    public int BossAttacksLeft => Alliance.BossAttacksPerDay - (s.bossDay == Today ? s.bossAttacks : 0);

    /// <summary>Debug: the alliance gains a level (and the features it opens).</summary>
    public void DebugLevelUp()
    {
        if (!s.inAlliance) return;
        AddXp(s.mine.XpToNext - s.mine.xp);
        Save();
    }

    partial void Upkeep3(ref bool changed)
    {
        var a = s.mine;
        if (a.level < Alliance.BossLevel || a.boss.week == Week) return;
        a.boss = NewBoss(1);
        a.boss.week = Week;
        Post("", $"A new boss appears: {BossName(a.boss.tier)}!", "boss");
        changed = true;
    }

    static AllianceBoss NewBoss(int tier) => new AllianceBoss { tier = tier, hp = Alliance.BossHp(tier), maxHp = Alliance.BossHp(tier) };

    public static string BossName(int tier) => $"{Alliance.BossNames[(tier - 1) % Alliance.BossNames.Length]} · Tier {tier}";
    public static string BossLook(int tier) => Alliance.BossLooks[(tier - 1) % Alliance.BossLooks.Length];

    public virtual string StartBossAttack()
    {
        if (!s.inAlliance) return "You are not in an alliance";
        var a = s.mine;
        if (a.level < Alliance.BossLevel) return $"The boss opens at alliance level {Alliance.BossLevel}";
        if (BossAttacksLeft <= 0) return "No attacks left today";
        if (PlayerLineup.Load().entries.Count == 0) return "Set up your Lineup first";
        if (s.bossDay != Today) { s.bossDay = Today; s.bossAttacks = 0; }
        s.bossAttacks++;
        var me = a.Member(PlayerMemberId);
        var hit = a.boss.hits.Find(h => h.memberId == PlayerMemberId);
        if (hit == null) a.boss.hits.Add(hit = new BossHit { memberId = PlayerMemberId });
        hit.attacks++;
        Save();

        CustomBattle.Pending = BossRequest(a.boss.tier, a.boss.hp, BossAttackDone);
        return null;
    }

    protected static CustomBattle.Request BossRequest(int tier, long hp, Action<CustomBattle.Result> onDone) => new CustomBattle.Request
    {
        kind = "boss",
        title = BossName(tier),
        enemyName = Alliance.BossNames[(tier - 1) % Alliance.BossNames.Length],
        maxRounds = Alliance.BossRounds,
        damageMode = true,
        backdropLevel = 39 + 10 * ((tier - 1) % 5),
        enemies = new List<CustomBattle.Unit>
        {
            new CustomBattle.Unit
            {
                hero = BossLook(tier), cell = new Vector2Int(1, 1), level = Alliance.BossLevelFor(tier), rarity = Mathf.Min(5, tier / 2),
                displayName = Alliance.BossNames[(tier - 1) % Alliance.BossNames.Length], hp = (int)Math.Min(int.MaxValue, hp),
                power = 1.6f, scale = 1.45f, tint = new Color(1f, 0.72f, 0.72f), skillLevel = Mathf.Min(11, tier * 2),
            },
        },
        onDone = onDone,
    };

    void BossAttackDone(CustomBattle.Result res)
    {
        if (!s.inAlliance) return;
        var a = s.mine;
        long dmg = Math.Min(res.damage, a.boss.hp);
        var hit = a.boss.hits.Find(h => h.memberId == PlayerMemberId);
        if (hit != null) hit.damage += dmg;
        int coins = Alliance.BossCoins(dmg);
        s.coins += coins;
        var me = a.Member(PlayerMemberId);
        if (me != null) me.weeklyPoints += (int)Math.Min(500, dmg / 200);
        res.lines.Add($"+{coins} alliance coins  ·  {Math.Max(0, a.boss.hp - dmg):N0} HP left");
        QuestProgress("boss", (int)Math.Min(int.MaxValue, dmg));
        if (DamageBoss(dmg, PlayerMemberId)) res.lines.Add($"<color=#8dff9a>You defeated it! +{Alliance.BossDefeatCoins} alliance coins. Tier {a.boss.tier} is next.</color>");
        else res.lines.Add($"Attacks left today: {BossAttacksLeft}");
        Save();
    }

    /// <summary>Takes damage off the shared HP; on a defeat everyone who hit it is rewarded and the next tier starts.</summary>
    bool DamageBoss(long dmg, string by)
    {
        var a = s.mine;
        a.boss.hp -= dmg;
        a.bossDamageTotal += dmg;
        AddXp((int)Math.Min(50, dmg / 500));
        if (a.boss.hp > 0) return false;
        bool playerHit = a.boss.hits.Any(h => h.memberId == PlayerMemberId && h.damage > 0);
        if (playerHit) s.coins += Alliance.BossDefeatCoins;
        var name = a.Member(by)?.name ?? "Someone";
        Post("", $"{name} landed the final blow on {BossName(a.boss.tier)}!", "boss");
        if (playerHit) BossDefeatedGift(BossName(a.boss.tier));
        long mine = a.boss.hits.Where(h => h.memberId == PlayerMemberId).Sum(h => h.damage);
        Mail("BOSS", $"{BossName(a.boss.tier)} defeated",
             $"{name} landed the final blow. " + (playerHit ? $"You dealt {mine:N0} damage: {Alliance.BossDefeatCoins} alliance coins and a gift chest are yours."
                                                          : "You didn't hit it this time. The next boss is already here."));
        AddXp(300);
        var week = a.boss.week;
        var hits = a.boss.hits;
        int defeats = a.boss.defeats + 1;
        a.boss = NewBoss(a.boss.tier + 1);
        a.boss.week = week;
        a.boss.defeats = defeats;
        a.boss.hits = hits;             // damage counts for the whole week, across tiers
        return true;
    }

    /// <summary>Phase 4 turns a boss defeat into a gift chest.</summary>
    partial void BossDefeatedGift(string bossName);

    partial void SimulatePhase3(DateTime t, AllianceInfo a, List<AllianceMember> bots)
    {
        if (a.level < Alliance.BossLevel || a.boss.maxHp <= 0) return;
        foreach (var b in bots)
        {
            // about three attacks a day for an active bot
            if (Random.value >= 0.0021f * b.activity) continue;
            var hit = a.boss.hits.Find(h => h.memberId == b.id);
            if (hit == null) a.boss.hits.Add(hit = new BossHit { memberId = b.id });
            long dmg = (long)(b.power * BotDamagePerPower * Random.Range(0.6f, 1.4f));
            dmg = Math.Min(dmg, a.boss.hp);
            hit.damage += dmg;
            hit.attacks++;
            b.lastSeen = t.Ticks;
            QuestProgress("boss", (int)dmg);
            DamageBoss(dmg, b.id);
        }
    }
}
