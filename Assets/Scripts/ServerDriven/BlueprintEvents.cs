using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>Arena and PvP tuning from server blueprint. Falls back to legacy constants in Arena.cs / Pvp.cs.</summary>
public static class BlueprintEvents
{
    static ServerEventsConfig cfg;

    public static void SetConfig(ServerEventsConfig entry) => cfg = entry;

    public static void Clear() => cfg = null;

    public static bool HasConfig => cfg != null;

    public static bool ArenaLive => !HasConfig || cfg.arena == null || cfg.arena.live;

    public static int ArenaTownHall => Int(cfg?.arena?.townHallUnlock, 3);

    public static int ArenaAttacksPerDay => Int(cfg?.arena?.attacksPerDay, ArenaLegacy.AttacksPerDay);

    public static int ArenaRivalCount => Int(cfg?.arena?.rivalCount, ArenaLegacy.RivalCount);

    public static int ArenaPointsPerFight => Int(cfg?.arena?.pointsPerFight, ArenaLegacy.PointsPerFight);

    public static int ArenaRankWindow => Int(cfg?.arena?.rankWindow, ArenaLegacy.RankWindow);

    public static int ArenaSeasonDays => Int(cfg?.arena?.seasonDays, 7);

    public static bool ArenaRunTownHallTutorial => !HasConfig || cfg.arena == null || cfg.arena.runTownHallTutorial;

    public static string ArenaFeaturedHeroId =>
        HasConfig && !string.IsNullOrWhiteSpace(cfg.arena?.featuredHeroId) ? cfg.arena.featuredHeroId.Trim() : null;

    public static bool ArenaAllowExtraAttack => HasConfig && cfg.arena != null && cfg.arena.allowExtraAttack;

    public static int ArenaExtraAttackGemCost => Int(cfg?.arena?.extraAttackGemCost, 50);

    static bool TryArenaTier(int rank, out ServerEventRewardTier tier) => TryTier(cfg?.arena?.rewardTiers, rank, out tier);

    static bool TryRankedTier(int rank, out ServerEventRewardTier tier) => TryTier(cfg?.ranked?.rewardTiers, rank, out tier);

    static bool TryTier(ServerEventRewardTier[] tiers, int rank, out ServerEventRewardTier tier)
    {
        tier = null;
        if (tiers == null || tiers.Length == 0) return false;
        foreach (var t in tiers)
        {
            if (t != null && rank <= t.rankUpTo) { tier = t; return true; }
        }

        return false;
    }

    static List<RewardItem> PreviewTierRewards(ServerEventRewardTier tier, string arenaFeaturedHeroId = null)
    {
        if (tier?.rewardIds == null || tier.rewardIds.Length == 0) return null;
        if (!BlueprintRewards.HasCatalog) return null;
        return BlueprintRewards.Preview(tier.rewardIds, arenaFeaturedHeroId);
    }

    public static List<RewardItem> ArenaChestItems(int rank, string arenaFeaturedHeroId = null)
    {
        if (TryArenaTier(rank, out var tier))
        {
            var items = PreviewTierRewards(tier, arenaFeaturedHeroId);
            if (items != null && items.Count > 0) return items;
        }

        return Arena.LegacyChestItems(rank, arenaFeaturedHeroId);
    }

    public static List<TierRewards.Tier> ArenaRewardTiers(out int mine)
    {
        var tiers = cfg?.arena?.rewardTiers;
        if (tiers == null || tiers.Length == 0) return Arena.RewardTiersLegacy(out mine);

        var list = new List<TierRewards.Tier>();
        for (int i = 0; i < tiers.Length; i++)
        {
            var t = tiers[i];
            if (t == null) continue;
            var items = PreviewTierRewards(t);
            if (items == null || items.Count == 0) items = Arena.LegacyChestItems(t.rankUpTo);
            list.Add(new TierRewards.Tier
            {
                rank = t.label,
                chest = ChestId(t.chest),
                dim = i == tiers.Length - 1,
                items = items,
            });
        }

        mine = ArenaLegacy.PlayerRankForTiers(tiers);
        return list;
    }

    public static List<RewardItem> RankedSeasonMailItems(int playerRank)
    {
        if (TryRankedTier(playerRank, out var tier))
        {
            var items = PreviewTierRewards(tier);
            if (items != null && items.Count > 0) return items;
        }

        int tierIndex = Pvp.LegacyTierIndex(playerRank);
        return Pvp.LegacySeasonItems(tierIndex, null, null);
    }

    public static bool PvpUseCalendarWindows => !HasConfig || cfg.pvpSeason == null || cfg.pvpSeason.useCalendarRosterWindows;

    public static bool TryManualSeasonRoster(DateTime now, out string[] heroes, out string[] skills)
    {
        heroes = null;
        skills = null;
        var block = ActiveSeasonBlock(now);
        if (block?.heroIds == null || block.heroIds.Length == 0) return false;
        if (!SeasonBlockActive(block, now)) return false;
        heroes = System.Array.FindAll(block.heroIds, id => !GameCatalog.IsSeasonal(id));   // switched-off heroes can't be in it
        if (heroes.Length == 0) return false;
        skills = block.skillIds != null && block.skillIds.Length > 0 ? block.skillIds : null;
        return true;
    }

    static ServerPvpSeasonBlock ActiveSeasonBlock(DateTime now)
    {
        if (!HasConfig || cfg.pvpSeason == null) return null;
        if (SeasonBlockActive(cfg.pvpSeason.current, now)) return cfg.pvpSeason.current;
        return null;
    }

    static bool SeasonBlockActive(ServerPvpSeasonBlock block, DateTime now)
    {
        if (block == null || block.heroIds == null || block.heroIds.Length == 0) return false;
        if (!TryParseDate(block.startDate, out var start)) return true;
        if (!TryParseDate(block.endDate, out var end)) return now.Date >= start.Date;
        return now.Date >= start.Date && now.Date <= end.Date;
    }

    static bool TryParseDate(string raw, out DateTime d)
    {
        d = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        return DateTime.TryParse(raw.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out d);
    }

    public static bool UnrankedLive => !HasConfig || cfg.unranked == null || cfg.unranked.live;

    public static int UnrankedTownHall => Int(cfg?.unranked?.townHallUnlock, 4);

    public static bool UnrankedQuickMatch => !HasConfig || cfg.unranked == null || cfg.unranked.quickMatchEnabled;

    public static bool UnrankedTournament => !HasConfig || cfg.unranked == null || cfg.unranked.tournamentEnabled;

    public static int UnrankedHeroXpPerWin => Int(cfg?.unranked?.heroXpPerWin, 25);

    public static int UnrankedHeroXpPerLoss => Int(cfg?.unranked?.heroXpPerLoss, 10);

    public static int UnrankedTournamentGems => Int(cfg?.unranked?.tournamentGemPrize, 15);

    public static bool RankedLive => !HasConfig || cfg.ranked == null || cfg.ranked.live;

    public static int RankedTownHall => Int(cfg?.ranked?.townHallUnlock, 4);

    public static bool RankedQuickMatch => !HasConfig || cfg.ranked == null || cfg.ranked.quickMatchEnabled;

    public static bool RankedTournament => !HasConfig || cfg.ranked == null || cfg.ranked.tournamentEnabled;

    public static int RankedLadderPlayers => Int(cfg?.ranked?.ladderPlayers, PvpLegacy.LadderPlayers);

    public static int RankedEloWinMin => Int(cfg?.ranked?.eloWinMin, 5);

    public static int RankedEloWinMax => Int(cfg?.ranked?.eloWinMax, 10);

    public static int RankedEloLossMin => Int(cfg?.ranked?.eloLossMin, -7);

    public static int RankedEloLossMax => Int(cfg?.ranked?.eloLossMax, -1);

    public static int RankedCoinsPerWin => Int(cfg?.ranked?.coinsPerWin, 200);

    public static int RankedTournamentGems => Int(cfg?.ranked?.tournamentGemPrize, 40);

    public static int ClampRankedWin(int delta) => Mathf.Clamp(delta, RankedEloWinMin, RankedEloWinMax);

    public static int ClampRankedLoss(int delta) => Mathf.Clamp(delta, RankedEloLossMin, RankedEloLossMax);

    public static List<TierRewards.Tier> RankedSeasonTiers(out int mine) => PvpLegacy.BuildSeasonTiersFromBlueprint(cfg?.ranked?.rewardTiers, out mine);

    static int Int(int? value, int legacy)
    {
        if (!value.HasValue || value.Value <= 0) return legacy;
        return value.Value;
    }

    static int ChestId(string chest) => chest switch
    {
        "podium" or "divine" => TierRewards.Divine,
        "gold" or "epic" => TierRewards.Epic,
        "silver" or "rare" => TierRewards.Rare,
        _ => TierRewards.Common,
    };

    static class ArenaLegacy
    {
        public const int AttacksPerDay = 5;
        public const int RivalCount = 3;
        public const int PointsPerFight = 5;
        public const int RankWindow = 8;

        public static int PlayerRankForTiers(ServerEventRewardTier[] tiers)
        {
            int rank = Arena.PlayerRank();
            if (rank <= 0) return -1;
            for (int i = 0; i < tiers.Length; i++)
                if (tiers[i] != null && rank <= tiers[i].rankUpTo) return i;
            return -1;
        }
    }

    static class PvpLegacy
    {
        public const int LadderPlayers = 1000;

        public static List<TierRewards.Tier> BuildSeasonTiersFromBlueprint(ServerEventRewardTier[] tiers, out int mine)
        {
            if (tiers == null || tiers.Length == 0) return Pvp.SeasonTiersLegacy(out mine);
            var list = new List<TierRewards.Tier>();
            for (int i = 0; i < tiers.Length; i++)
            {
                var t = tiers[i];
                if (t == null) continue;
                var items = BlueprintRewards.HasCatalog && t.rewardIds != null && t.rewardIds.Length > 0
                    ? BlueprintRewards.Preview(t.rewardIds)
                    : Pvp.LegacySeasonItems(i, null, null);
                list.Add(new TierRewards.Tier
                {
                    rank = t.label,
                    chest = ChestId(t.chest),
                    dim = i == tiers.Length - 1,
                    items = items,
                });
            }

            mine = RankIndex(tiers, Pvp.PlayerRank());
            return list;
        }

        static int RankIndex(ServerEventRewardTier[] tiers, int rank)
        {
            if (rank <= 0) return -1;
            for (int i = 0; i < tiers.Length; i++)
                if (tiers[i] != null && rank <= tiers[i].rankUpTo) return i;
            return -1;
        }
    }
}