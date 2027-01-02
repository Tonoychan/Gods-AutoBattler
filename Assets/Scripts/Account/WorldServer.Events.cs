using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Events on the world server (Docs/Events.md): what runs, an event's screen, and claims.</summary>
public static partial class WorldServer
{
    [Serializable] public class EventRewardWire
    {
        public string kind, id;
        public int amount;

        public RewardItem Item()
        {
            var cat = GameCatalog.Instance;
            return kind switch
            {
                "heroShards" => RewardItem.HeroShards(cat != null ? cat.Hero(id) : null, amount),
                "skillShards" => RewardItem.SkillShards(cat != null ? cat.Skill(id) : null, amount),
                "hero" => RewardItem.NewHero(cat != null ? cat.Hero(id) : null),
                "skill" => RewardItem.NewSkill(cat != null ? cat.Skill(id) : null),
                "gems" => RewardItem.Gems(amount),
                "tokens" => RewardItem.EventTokens(amount),
                "laurels" => RewardItem.Laurels(amount),
                "dice" => RewardItem.Dice(amount),
                "allianceCoins" => RewardItem.AllianceCoins(amount),
                "chest" => new RewardItem { kind = RewardKind.Chest, id = id, amount = amount },
                "frame" => new RewardItem { kind = RewardKind.Frame, id = id, amount = 1 },
                "heroChoice" => new RewardItem { kind = RewardKind.HeroChoice, amount = 1 },
                "food" => RewardItem.Of(SaveSync.Currency.Food, amount),
                "wood" => RewardItem.Of(SaveSync.Currency.Wood, amount),
                "stone" => RewardItem.Of(SaveSync.Currency.Stone, amount),
                _ => RewardItem.Coins(amount),
            };
        }

        public static List<RewardItem> Items(IEnumerable<EventRewardWire> list) =>
            (list ?? new EventRewardWire[0]).Where(r => r != null).Select(r => r.Item()).ToList();
    }

    [Serializable] public class EventsReply { public string serverTime; public EventWire[] events; public EventMailWire[] mails; public int tokens, daysAhead, blessing; public string[] frames; }
    [Serializable] public class EventWire { public string id, key, type, name, startUtc, endUtc, note, hero; public long score, goal; public int townHall, claimable; }
    /// <summary>held: the prize waits in the letter until the player claims it (ClaimEventMailAsync); else it is in the account already.</summary>
    [Serializable] public class EventMailWire { public string id, title, body; public bool held; public EventRewardWire[] rewards; }
    [Serializable] public class EventMailClaimReply { public EventRewardWire[] given; public string error; }
    [Serializable] class EventMailClaimWire { public string id; }

    /// <summary>Claims a held event letter: the server pays its prize and says what it gave.</summary>
    public static Task<(EventMailClaimReply reply, string error)> ClaimEventMailAsync(string id) =>
        EventCall<EventMailClaimReply>("/events/mail/claim", JsonUtility.ToJson(new EventMailClaimWire { id = id }));

    [Serializable] public class SurgeReply { public SurgeState state; public EventRewardWire[] rewards; }
    [Serializable] public class SurgeState
    {
        public string name, dayEndsUtc, endsUtc;
        public int day;
        public bool results;
        public SurgeDay[] days;
        public SurgeTier[] tiers;
        public EventBoardWire today, total;
        public RankBandWire[] dailyRanks, totalRanks;
    }
    [Serializable] public class SurgeDay { public string name, tab; public SurgeItem[] items; public long score; }
    [Serializable] public class SurgeItem { public string kind, text, unit; public int points; }
    [Serializable] public class SurgeTier { public string label; public int points; public bool claimed; public EventRewardWire[] rewards; }
    [Serializable] public class EventBoardWire { public string text; public BoardRowWire[] rows; public long score; public int rank; }
    [Serializable] public class BoardRowWire { public int rank; public string name, text; public long score; public bool me; }
    [Serializable] public class RankBandWire { public int rankUpTo; public EventRewardWire[] rewards; }
    [Serializable] public class TokenShopReply { public TokenShopState state; public EventRewardWire[] rewards; }
    [Serializable] public class TokenShopState { public int tokens, coinsPerToken; public string weekEndsUtc; public TokenItemWire[] items; }
    [Serializable] public class TokenItemWire { public string id, name, icon; public int price, stock, left; public EventRewardWire[] rewards; }
    [Serializable] public class KnockoutReply { public KnockoutState state; }
    /// <summary>world-server KingdomKnockout.State. phase: signup, rounds or over. round: how many rounds are left (1 = the final). team: the lineup signed up.</summary>
    [Serializable] public class KnockoutState
    {
        public string name, phase, closesUtc, endsUtc, roundName, nextUtc, locksUtc, team;
        public int lockMinutes, roundMinutes, townHall, players, still, round, place, minBet, maxBet, gift, signGift, laurels;
        public bool signed, canSign, open, betting;
        public KnockoutSeat me;
        public KnockoutRound[] rounds;
        public KnockoutMatch[] mine, bracket;
        public RankBandWire[] places, prophetRewards;
        public EventBoardWire prophets;
    }
    [Serializable] public class KnockoutRound { public int round; public string name, atUtc; }
    /// <summary>seed 0 = nobody (JsonUtility makes an empty one of a missing one).</summary>
    [Serializable] public class KnockoutSeat { public string name, tag, hero; public int seed, power; public string[] heroes; public bool me; }
    /// <summary>winner, mySide: a seed, 0 = none. paid: -1 = the bet is still open.</summary>
    [Serializable] public class KnockoutMatch { public int round, slot, winner, betA, betB, mySide, myBet, paid; public string title, atUtc, replay; public KnockoutSeat a, b; public bool canBet; }
    [Serializable] public class LaurelShopReply { public LaurelShopState state; public EventRewardWire[] rewards; }
    [Serializable] public class LaurelShopState { public int laurels; public LaurelItemWire[] items; }
    [Serializable] public class LaurelItemWire { public string id, name; public int price, stock, left; public bool owned; public EventRewardWire[] rewards; }
    [Serializable] public class WarReply { public WarState state; public EventRewardWire[] rewards; }
    /// <summary>world-server KingdomWar.State. day: 1 to 7. picked and pick: 0 no, 1 fighter, 2 substitute.</summary>
    [Serializable] public class WarState
    {
        public string name, dayEndsUtc, endsUtc, kingdom, foe, today, electionUtc, myVote;
        public int day, points, foePoints, dayPoints, battlePoints, top, voteCounts, signCount, townHall, seats, substitutes, picked, myPlace, bestPlaces, blessing;
        public long myWeek;
        public bool isKing, over, won, paid, electing, canVote, signed, canSign, choosing, setsHour, hourOpen;
        public WarWho king, foeKing;
        public WarDay[] days;
        public EventBoardWire best;
        public SurgeTier[] tiers;
        public WarCandidate[] candidates;
        public WarHour[] slots;
        public WarSign[] signups;
        public WarBattleWire battle;
        public BoardRowWire[] week;
        public EventRewardWire[] win, lose, bestRewards;
    }
    [Serializable] public class WarWho { public string name, avatar; }
    /// <summary>points: -1 = the day is still to come.</summary>
    [Serializable] public class WarDay { public string type, name; public long mine, foe; public int points, foePoints; }
    [Serializable] public class WarCandidate { public string id, alliance, tag; public long power; public int votes; public WarWho who; }
    [Serializable] public class WarHour { public string startsUtc; public bool set; }
    [Serializable] public class WarSign { public string id, name, avatar, tag; public int power, pick; }
    /// <summary>mine: the player is a fighter or a substitute.</summary>
    [Serializable] public class WarBattleWire { public string id, startsUtc, opensUtc; public bool over, mine; public long score, foeScore; public int points, foePoints; }
    [Serializable] public class WarWire { public string candidate; public string[] fighters, subs; public int slot = -1, points; public bool join = true; }
    [Serializable] class KnockoutBetWire { public int round, slot, amount; public string side; }
    [Serializable] class TokenBuyWire { public string id; }
    [Serializable] public class NewPlayerReply { public NewPlayerState state; public EventRewardWire[] rewards; }
    [Serializable] public class NewPlayerState { public int day, points; public string endsUtc, nextDayUtc; public NewPlayerDay[] days; public SurgeTier[] chests; }
    [Serializable] public class NewPlayerDay { public string name, opensUtc; public bool open; public NewPlayerTask[] tasks; }
    [Serializable] public class NewPlayerTask { public string id, kind, text; public int goal, points; public long progress; public bool claimed; }
    [Serializable] public class QuizReply { public QuizState state; public EventRewardWire[] rewards; }
    [Serializable] public class QuizState { public string text, fact, heroId, nextUtc; public string[] answers; public bool answered; public int choice, correct; public EventRewardWire[] right, wrong; }
    [Serializable] public class GovardhanReply { public GovardhanState state; }
    [Serializable] public class GovardhanState { public string name, endsUtc; public long total, goal, mine; public int percent, helperPoints; public SurgeTier[] tiers; public EventRewardWire[] helper; }
    [Serializable] public class HonorsReply { public HonorsState state; public EventRewardWire[] rewards; }
    [Serializable] public class HonorsState
    {
        public string name, endsUtc, weak, note;
        public HonorItem[] items;
        public SurgeTier[] tiers;
        public EventBoardWire players, alliances;
        public HonorFight[] fights;
        public RankBandWire[] ranks, allianceRanks;
    }
    [Serializable] public class AsuraReply { public AsuraState state; public EventRewardWire[] rewards; }
    [Serializable] public class AsuraState
    {
        public string name, note, liveEndsUtc;
        public bool canChoose, inAlliance;
        public int hours, aheadMinutes, smallCamps, bigCamps, needed, lordMinutes, cleared;
        public long score;
        public AsuraDay[] days;
        public SurgeTier[] tiers;
        public EventBoardWire alliances;
        public RankBandWire[] ranks;
    }
    [Serializable] public class AsuraDay { public string key, startUtc, endUtc, chosenUtc; public bool over; }
    [Serializable] public class DragonReply { public DragonState state; }
    [Serializable] public class DragonState
    {
        public string name, startsUtc, endsUtc, hero, dragonName;
        public bool on;
        public int level, rounds, attacks, left;
        public long best;
        public DragonAttack[] made;
        public SurgeTier[] tiers;
        public EventBoardWire board;
        public RankBandWire[] ranks;
        public DragonWire map;
    }
    /// <summary>damage -1: still on its way.</summary>
    [Serializable] public class DragonAttack { public string hero; public long damage; public bool best; }
    /// <summary>The dragon on the map, from its warning (on = false) until it flies away.</summary>
    [Serializable] public class DragonWire { public string startsUtc, endsUtc, hero, name; public bool on; public int x, y, level, rounds, attacks, left; public long best; public float speed; }
    /// <summary>What an attack on it did. aboveBy: how much more would pass the next player.</summary>
    [Serializable] public class DragonHit { public string hero, name, aboveName; public bool best; public long damage, before, aboveBy; public int rank, rankBefore, left, rounds; public SurgeTier nextTier; }
    [Serializable] public class SiegeReply { public SiegeState state; public EventRewardWire[] rewards; }
    [Serializable] public class SiegeState
    {
        public string name, note;
        public bool canChoose, inAlliance;
        /// <summary>held: the last wave of today's siege; last: of the latest siege, -1 = none yet. A tier's points are its wave.</summary>
        public int waves, seconds, minutes, aheadMinutes, coinsPerWave, held, last;
        public AsuraDay[] days;
        public SurgeTier[] tiers;
        public EventBoardWire board;
        public RankBandWire[] ranks;
        public SiegeWire live;
    }
    /// <summary>A siege whose camp stands. On the map also only startsUtc, while it is still to come.</summary>
    [Serializable] public class SiegeWire
    {
        public string startsUtc, nextUtc;
        public bool on, inIt, fallen;
        /// <summary>wave: how many have hit. hp: percent left of the own team after the last one it held.</summary>
        public int wave, waves, x, y, standing, total, coins, held, hp, nextPower, nextLevel, defencePower;
        public string[] nextHeroes, defence;
        public SiegeMemberWire[] members;
    }
    [Serializable] public class SiegeMemberWire { public string name, hero; public int x, y, held; public bool fallen, me; }
    [Serializable] class InvasionChooseWire { public string day, startUtc; }
    /// <summary>The alliance's invasion in the map's news: only startsUtc while it is still to come.</summary>
    [Serializable] public class InvasionWire { public string startsUtc, endsUtc, lordUtc; public bool late, lordBeaten; public int cleared, needed; public CampWire[] camps; public InvasionTopWire[] top; }
    /// <summary>kind: 0 small, 1 big, 2 the Demon Lord.</summary>
    [Serializable] public class CampWire { public string id, name; public int kind, x, y, level, power, points; public long hp, maxHp; public string[] heroes; }
    [Serializable] public class DuelReply { public DuelState state; public EventRewardWire[] rewards; }
    [Serializable] public class DuelState
    {
        public string name, dayEndsUtc, endsUtc, note;
        public int day, wins, foeWins;
        public bool results, inAlliance, weekWon;
        public DuelSide mine, foe;
        public DuelDay[] days;
        public SurgeItem[] items;
        public long score, cap;
        public SurgeTier[] tiers;
        public EventRewardWire[] dayWon, weekWonPays, weekLostPays;
    }
    [Serializable] public class DuelSide { public string name, tag; public int emblem, color; public long score; }
    [Serializable] public class DuelDay { public string weekday, name, tab; public long mine, foe; }
    [Serializable] public class BrawlReply { public BrawlState state; public FightResult fight; public EventRewardWire[] rewards; }
    [Serializable] public class BrawlState
    {
        public string name, endsUtc, resetUtc;
        public string[] heroes, skills;
        public int level, star, points, rank, fights, fightsPerDay, held, lost;
        public long rating, wins;
        public BrawlHero[] team;
        public BrawlFoeWire[] foes;
        public SurgeTier[] tiers;
        public EventBoardWire board;
        public RankBandWire[] ranks;
    }
    /// <summary>x: 0 = the front; skills: one for each slot, "" = empty. In a draft: those they have, and star.</summary>
    [Serializable] public class BrawlHero { public string hero; public int x, y, star; public string[] skills; }
    [Serializable] public class BrawlFoeWire { public string id, name, avatar; public long rating; }
    [Serializable] class BrawlFightWire { public string foe; }
    [Serializable] public class DraftReply { public DraftState state; public FightResult fight; public EventRewardWire[] rewards; }
    /// <summary>stage: none (no run), pick, run, shop or over.</summary>
    [Serializable] public class DraftState
    {
        public string name, endsUtc, resetUtc, stage, foeName, foeAvatar;
        public int level, star, runsLeft, tokenPrice, wins, losses, maxWins, maxLosses;
        public long best;
        public bool free, heroPrize;
        public string[] offer;
        public DraftUpgrade[] shop;
        public BrawlHero[] team;
        public DraftPrize[] prizes;
    }
    /// <summary>kind: hero, skill (id says which) or star.</summary>
    [Serializable] public class DraftUpgrade { public string kind, id; }
    [Serializable] public class DraftPrize { public int wins; public EventRewardWire[] rewards; }
    [Serializable] public class LabyrinthReply { public LabyrinthState state; public FightResult fight; public EventRewardWire[] rewards; }
    /// <summary>stage: none (no run), map, fight, relic, shop or over. steps: the start, then every floor's, each floor ends with its boss.
    /// path: every room the team went to, in order, as step * 2 + room (a room in it is cleared); open: the rooms it can go to now.</summary>
    [Serializable] public class LabyrinthState
    {
        public string name, endsUtc, resetUtc, stage;
        public bool canStart;
        public int maxHeroes, cleared, gold, earned, fights, winGold, healOnePrice, healAllPrice, shopHeal, shrineHeal;
        public long best;
        public LabyrinthStep[] steps;
        public int[] path, open;
        public LabyrinthFloor[] floors;
        public LabyrinthHero[] heroes, foes;
        public LabyrinthRelic[] relics, offer, shop;
        public EventRewardWire[] prize;
    }
    [Serializable] public class LabyrinthStep { public string[] rooms; }
    [Serializable] public class LabyrinthFloor { public string boss; public EventRewardWire[] rewards; }
    /// <summary>hp: the share of its health it has left; power: at full health.</summary>
    [Serializable] public class LabyrinthHero { public string hero; public float hp; public int power, level; }
    [Serializable] public class LabyrinthRelic { public string id, name, text, rarity, icon; public int price; public bool sold; }
    [Serializable] class LabyrinthWire { public int index; public string hero; public string[] heroes; public string heroesLoadout; }
    [Serializable] public class ManthanReply { public ManthanState state; public EventRewardWire[] rewards; }
    /// <summary>open: sign-up still runs. max: seats of a side; early: seconds the battlefield opens before the start.</summary>
    [Serializable] public class ManthanState
    {
        public string name, closesUtc, endsUtc, note;
        public bool open, inAlliance, leader;
        public int min, max, minutes, early;
        public ManthanPays pays;
        public ManthanBattle[] battles;
    }
    [Serializable] public class ManthanPays { public EventRewardWire[] win, lose, took; public int[] best; public int minPoints; }
    [Serializable] public class ManthanBattle { public ManthanSlot[] slots; public string setBy; public bool joined, missed; public int power; public ManthanMember[] team; public ManthanFight fight; }
    [Serializable] public class ManthanSlot { public string startsUtc; public int votes; public bool mine, set; }
    [Serializable] public class ManthanMember { public string name, avatar; public int power; public bool me, leader; }
    [Serializable] public class ManthanSide { public string id, name, tag; public int emblem, color; }
    /// <summary>A battle that was made; no id = there is none. came: the player has a seat. here: seats taken.</summary>
    [Serializable] public class ManthanFight
    {
        public string id, startsUtc, endsUtc, opensUtc;
        public bool started, over, came, won, paid;
        public ManthanSide mine, foe;
        public ManthanMember[] best, foeBest;
        public int seats, here, foesHere, players, foes, power, foePower, score, foeScore, place, xp;
        public EventRewardWire[] rewards;
        public bool Made => !string.IsNullOrEmpty(id);
    }
    [Serializable] public class ManthanFieldReply { public ManthanField field; }
    /// <summary>The battlefield at second t (below 0: before the start). Times are seconds of the battle, places are tiles.</summary>
    [Serializable] public class ManthanField
    {
        public string id, name, me;
        public int t, length, doubleAt, map, maxTrip, slots, hits, share, winsPerTemple, side, moveAt, points, fromPots, held, beaten, took, castles;
        public float secondsPerTile;
        public bool over;
        public ManthanSide[] sides;
        public int[] score;
        public ManthanTemple[] temples;
        public ManthanPot[] pots;
        public ManthanPlayer[] players;
        public ManthanSquad[] squads;
        public ManthanNews[] news;
        public ManthanLine[] chat;
    }
    /// <summary>wins: squads the player has beaten in it.</summary>
    [Serializable] public class ManthanTemple { public string id, name, size; public int x, y, opens, minute, wins; }
    [Serializable] public class ManthanPot { public int id, x, y, value; public string size; }
    /// <summary>home: squads that defend the castle now.</summary>
    [Serializable] public class ManthanPlayer { public string id, name, avatar; public int side, x, y, points, fromPots, hits, home, squads; public bool burns, me; }
    /// <summary>heroes: who still stands in it (the field shows them walking).</summary>
    [Serializable] public class ManthanSquad { public string id, name, avatar, stage, at, hero; public string[] heroes; public int n, side, depart, arrive, until, since, power; public bool me; public float x, y, toX, toY, hp; }
    [Serializable] public class ManthanNews { public int n, t, side; public string text; }
    /// <summary>A line of the own side's chat; x, y: a shared place, or -1.</summary>
    [Serializable] public class ManthanLine { public int n, t, x, y; public string name, avatar, text; public bool me; }
    [Serializable] public class ManthanWire { public string id, target, heroesLoadout, text; public int battle, slot, squad, x = -1, y = -1; public string[] loadouts; }
    [Serializable] class DraftWire { public int index; public string hero; }
    [Serializable] public class WheelReply { public WheelState state; public WheelSpinWire[] spins; public EventRewardWire[] rewards; }
    [Serializable] public class WheelState
    {
        public string name, endsUtc, dayEndsUtc;
        public long spins;
        public bool free;
        public int paidLeft, paidPerDay, tokenPrice;
        public WheelPrizeWire[] prizes;
        public WheelChestWire[] chests;
    }
    [Serializable] public class WheelPrizeWire { public string name; public float chance; public EventRewardWire[] rewards; public bool oneOf; }
    [Serializable] public class WheelChestWire { public int points; public EventRewardWire[] rewards; public bool claimed; }
    [Serializable] public class WheelSpinWire { public int slice; public EventRewardWire[] rewards; }
    [Serializable] class WheelCountWire { public int count; }

    [Serializable] public class MokshaReply { public MokshaState state; public MokshaRollWire roll; }
    [Serializable] public class MokshaState
    {
        public string name, endsUtc;
        public int place, lap, dice, questDice, questDicePerDay, dicePerChest, tokenPrice, gemPrice, tokensPerDie;
        public MokshaSquareWire[] squares;
        public EventRewardWire[] viceGift;
        public MokshaLapWire[] lapChests;
    }
    /// <summary>move: 0 = pays its reward; more = a virtue, squares forward; less = a vice, squares back.</summary>
    [Serializable] public class MokshaSquareWire { public EventRewardWire reward; public int move; public string name; }
    [Serializable] public class MokshaLapWire { public int lap; public bool last, now; public EventRewardWire[] rewards; }
    /// <summary>From `from` to `land` with the dice, then to `to` with a virtue or vice; lap: the lap chest when Start was passed.</summary>
    [Serializable] public class MokshaRollWire { public int die, from, land, to; public EventRewardWire[] rewards, lap; public bool chest; }
    [Serializable] class MokshaBuyWire { public string with; }
    [Serializable] public class HuntReply { public HuntWire state; }
    /// <summary>The Treasure Hunt on the map (world-server TreasureHunt.State); no endsUtc = none runs.</summary>
    [Serializable] public class HuntWire { public string name, endsUtc, nextUtc; public int used, perDay, digMinutes, left, nextSites; public HuntFindWire[] poor, rich, guarded; public HuntSiteWire[] sites; }
    [Serializable] public class HuntFindWire { public string kind; public int min, max, percent; }
    /// <summary>hint: -1 not scouted, 0 poor, 1 rich, 2 guarded.</summary>
    [Serializable] public class HuntSiteWire { public string id, digEndsUtc; public int x, y, hint, level, power; public bool mine; public string[] heroes; }
    [Serializable] public class InvasionTopWire { public string name, hero; public long score; public bool me; }
    [Serializable] public class HonorItem { public string kind, text, sub; public int points; }
    [Serializable] public class HonorFight { public string text; public int points; }
    [Serializable] public class FightReply { public FightState state; public FightResult fight; public EventRewardWire[] rewards; }
    [Serializable] public class FightResult { public MatchRecord record; public string head, text; public bool best, won; public EventRewardWire[] rewards; }
    [Serializable] public class FightState
    {
        public string name, title, rule, about, next, endsUtc, resetUtc, bestText, sub, toNext;
        public int rounds;            // Tandava: of the best win
        public long[] trials;         // Boss Rush: today's damage, in order
        public FightDay[] coming;
        public FightFoe[] enemies;
        public int tries, triesPerDay;   // tries -1: no limit
        public long best;
        public SurgeTier[] tiers;
        public EventBoardWire board;
        public RankBandWire[] ranks;
    }
    [Serializable] public class FightDay { public string hero, day; }
    [Serializable] public class TowerReply { public TowerState state; public FightResult fight; public EventRewardWire[] rewards; }
    [Serializable] public class TowerState
    {
        public int top, all, next, bossFloor, climbed;
        public bool done;
        public string twist, resetUtc;
        public TowerFloor[] floors;
        public EventRewardWire[] firstWin, bossWin;
        public TowerSection[] sections;
        public SurgeTier[] chests;
        /// <summary>Once per player, by the highest floor reached (points = the floor): claimed with ClaimTowerAsync too.</summary>
        public SurgeTier[] milestones;
    }
    [Serializable] public class TowerFloor { public int floor, level; public bool boss; public string[] enemies; }
    [Serializable] public class TowerSection { public string name, hero, text; public int from, to, done; }
    [Serializable] public class PassReply { public PassState state; public EventRewardWire[] rewards; }
    [Serializable] public class PassState
    {
        public string name, season, endsUtc, price;
        public int level, levels, points, pointsPerLevel, extraReady, questDaily, questWeekly, eventChestPoints;
        public bool owned;
        public PassLevel[] free, divine;
        public EventRewardWire extra;
        public PassHero[] choice;
    }
    [Serializable] public class PassLevel { public int level; public EventRewardWire reward; public bool claimed; }
    [Serializable] public class PassHero { public string id, name; public bool owned; }
    [Serializable] class PassClaimWire { public int level; public bool divine; public string hero; }
    [Serializable] public class FightFoe { public string hero; public int level, rarity; }
    [Serializable] class LoadoutWire { public string heroesLoadout; }
    [Serializable] class QuizAnswerWire { public int choice; }
    [Serializable] class NewPlayerClaimWire { public string task; public int chest; }
    /// <summary>The main quest line's current goal (RetentionPlan 5b).</summary>
    [Serializable] public class MainQuestState { public int index, total, goal, skipGems; public long progress; public bool finished, ready; public string kind, text; public EventRewardWire[] rewards; }
    [Serializable] public class MainQuestReply { public MainQuestState state; public EventRewardWire[] rewards; }
    [Serializable] class MainQuestClaimWire { public int index; }
    [Serializable] class ActionWire { public string action; }
    [Serializable] class PointsWire { public int points; }
    [Serializable] class PullsWire { public int pulls; }

    [Serializable] public class FestivalReply { public FestivalState state; public GachaSummonReply summon; public EventRewardWire[] rewards; }
    [Serializable] public class FestivalState
    {
        public string name, endsUtc, hero, heroName;
        public bool owned;
        /// <summary>guarantee: the hero comes with this summon at the latest; left: how many until then; count: made in this festival.</summary>
        public int guarantee, left, price;
        public long count;
        public FestivalChance[] chances;
        public SurgeTier[] tiers;
    }
    /// <summary>In percent, in the festival and in a normal summon. count: how many other heroes; of hero shards, the percent that are the festival hero's.</summary>
    [Serializable] public class FestivalChance { public string kind; public float festival, normal; public int count; }
    [Serializable] class EventErrorWire { public string error; }
    [Serializable] class ActivityWire { public string kind; public int amount; }

    /// <summary>Scouting still happens on the device: the server counts it for quests and events (its Activity.Reported).
    /// Every other action is counted by the server where it carries it out.</summary>
    // shortcut: not sent again when the server can't be reached: those points are lost
    public static void ReportScout()
    {
        if (Account.SignedIn && SaveSync.ServerReachable) _ = SendAsync("/activity/report", JsonUtility.ToJson(new ActivityWire { kind = "scout", amount = 1 }));
    }

    /// <summary>The events running now and in the next 7 days, or null when the server can't be asked.</summary>
    public static async Task<EventsReply> GetEventsAsync()
    {
        if (!Account.SignedIn) await Account.SignIn();
        if (!Account.SignedIn) return null;
        using var req = AuthGet("/events/active");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result == UnityWebRequest.Result.Success) return JsonUtility.FromJson<EventsReply>(req.downloadHandler.text);
        Debug.LogWarning($"WorldServer: GET /events/active failed ({req.responseCode} {req.error})");
        return null;
    }

    static async Task<(T reply, string error)> EventCall<T>(string path, string json) where T : class
    {
        var (sent, text) = await SendAsync(path, json);
        if (sent == Sent.Offline) return (null, "The server didn't answer. Try again in a moment.");
        if (sent == Sent.Refused) return (null, JsonUtility.FromJson<EventErrorWire>(text)?.error ?? "Refused");
        return (string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<T>(text), null);
    }

    public static Task<(SurgeReply reply, string error)> PowerSurgeAsync() => EventCall<SurgeReply>("/events/power-surge", "{}");
    public static Task<(SurgeReply reply, string error)> ClaimPowerSurgeAsync(int points) =>
        EventCall<SurgeReply>("/events/power-surge/claim", JsonUtility.ToJson(new PointsWire { points = points }));

    public static Task<(TokenShopReply reply, string error)> TokenShopAsync() => EventCall<TokenShopReply>("/events/token-shop", "{}");
    public static Task<(TokenShopReply reply, string error)> BuyWithTokensAsync(string id) =>
        EventCall<TokenShopReply>("/events/token-shop/buy", JsonUtility.ToJson(new TokenBuyWire { id = id }));

    public static async Task<MainQuestState> MainQuestAsync()
    {
        var (sent, text) = await SendAsync("/quests/main", "{}");
        return sent == Sent.Ok && !string.IsNullOrEmpty(text) ? JsonUtility.FromJson<MainQuestState>(text) : null;
    }
    /// <summary>Finishes the current goal now for its gems (MainQuestState.skipGems) and pays it.</summary>
    public static Task<(MainQuestReply reply, string error)> SkipMainQuestAsync(int index) =>
        EventCall<MainQuestReply>("/quests/main/skip", JsonUtility.ToJson(new MainQuestClaimWire { index = index }));
    public static Task<(MainQuestReply reply, string error)> ClaimMainQuestAsync(int index) =>
        EventCall<MainQuestReply>("/quests/main/claim", JsonUtility.ToJson(new MainQuestClaimWire { index = index }));

    /// <summary>The tutorial is finished: the first seven days start (once per account).</summary>
    public static async Task<Sent> StartNewPlayerAsync() => (await SendAsync("/events/new-player/start", "{}")).sent;
    public static Task<(NewPlayerReply reply, string error)> NewPlayerAsync() => EventCall<NewPlayerReply>("/events/new-player", "{}");
    /// <summary>Claims a task (its id) or a chest (its points).</summary>
    public static Task<(NewPlayerReply reply, string error)> ClaimNewPlayerAsync(string task, int chest) =>
        EventCall<NewPlayerReply>("/events/new-player/claim", JsonUtility.ToJson(new NewPlayerClaimWire { task = task, chest = chest }));

    public static Task<(QuizReply reply, string error)> MythQuizAsync() => EventCall<QuizReply>("/events/quiz", "{}");
    public static Task<(QuizReply reply, string error)> AnswerQuizAsync(int choice) =>
        EventCall<QuizReply>("/events/quiz/answer", JsonUtility.ToJson(new QuizAnswerWire { choice = choice }));

    public static Task<(GovardhanReply reply, string error)> GovardhanAsync() => EventCall<GovardhanReply>("/events/govardhan", "{}");

    public static Task<(HonorsReply reply, string error)> BattleHonorsAsync() => EventCall<HonorsReply>("/events/battleHonors", "{}");
    public static Task<(HonorsReply reply, string error)> ClaimBattleHonorsAsync(int points) =>
        EventCall<HonorsReply>("/events/battleHonors/claim", JsonUtility.ToJson(new PointsWire { points = points }));

    public static Task<(AsuraReply reply, string error)> AsuraInvasionAsync() => EventCall<AsuraReply>("/events/asuraInvasion", "{}");
    public static Task<(AsuraReply reply, string error)> ChooseInvasionAsync(string day, string startUtc) =>
        EventCall<AsuraReply>("/events/asuraInvasion/choose", JsonUtility.ToJson(new InvasionChooseWire { day = day, startUtc = startUtc }));
    public static Task<(AsuraReply reply, string error)> ClaimInvasionAsync(int points) =>
        EventCall<AsuraReply>("/events/asuraInvasion/claim", JsonUtility.ToJson(new PointsWire { points = points }));

    public static Task<(DragonReply reply, string error)> DragonFeastAsync() => EventCall<DragonReply>("/events/dragonFeast", "{}");

    public static Task<(KnockoutReply reply, string error)> KnockoutAsync() => EventCall<KnockoutReply>("/events/kingdomKnockout", "{}");
    /// <summary>Signs up with this lineup, or changes the team.</summary>
    public static Task<(KnockoutReply reply, string error)> KnockoutTeamAsync(string loadout) => EventCall<KnockoutReply>("/events/kingdomKnockout/team", JsonUtility.ToJson(new LoadoutWire { heroesLoadout = loadout }));
    public static Task<(KnockoutReply reply, string error)> KnockoutBetAsync(int round, int slot, int seed, int amount) =>
        EventCall<KnockoutReply>("/events/kingdomKnockout/bet", JsonUtility.ToJson(new KnockoutBetWire { round = round, slot = slot, side = seed.ToString(), amount = amount }));
    public static Task<(LaurelShopReply reply, string error)> LaurelShopAsync() => EventCall<LaurelShopReply>("/events/laurel-shop", "{}");
    public static Task<(LaurelShopReply reply, string error)> BuyWithLaurelsAsync(string id) => EventCall<LaurelShopReply>("/events/laurel-shop/buy", JsonUtility.ToJson(new TokenBuyWire { id = id }));

    /// <summary>step: "", /vote, /sign, /pick, /claim or /reward.</summary>
    public static Task<(WarReply reply, string error)> KingdomWarAsync(string step, WarWire body = null) => EventCall<WarReply>("/events/kingdomWar" + step, JsonUtility.ToJson(body ?? new WarWire()));

    public static Task<(SiegeReply reply, string error)> BarbarianSiegeAsync() => EventCall<SiegeReply>("/events/barbarianSiege", "{}");
    public static Task<(SiegeReply reply, string error)> ChooseSiegeAsync(string day, string startUtc) =>
        EventCall<SiegeReply>("/events/barbarianSiege/choose", JsonUtility.ToJson(new InvasionChooseWire { day = day, startUtc = startUtc }));
    public static Task<(SiegeReply reply, string error)> ClaimSiegeAsync(int wave) => EventCall<SiegeReply>("/events/barbarianSiege/claim", JsonUtility.ToJson(new PointsWire { points = wave }));

    public static Task<(DuelReply reply, string error)> AllianceDuelAsync() => EventCall<DuelReply>("/events/allianceDuel", "{}");
    public static Task<(DuelReply reply, string error)> ClaimAllianceDuelAsync(int points) =>
        EventCall<DuelReply>("/events/allianceDuel/claim", JsonUtility.ToJson(new PointsWire { points = points }));

    public static Task<(BrawlReply reply, string error)> MirrorBrawlAsync() => EventCall<BrawlReply>("/events/mirrorBrawl", "{}");
    public static Task<(BrawlReply reply, string error)> RerollBrawlAsync() => EventCall<BrawlReply>("/events/mirrorBrawl/reroll", "{}");
    public static Task<(BrawlReply reply, string error)> SaveBrawlTeamAsync(string loadout) => EventCall<BrawlReply>("/events/mirrorBrawl/team", JsonUtility.ToJson(new LoadoutWire { heroesLoadout = loadout }));
    public static Task<(BrawlReply reply, string error)> FightBrawlAsync(string foe) => EventCall<BrawlReply>("/events/mirrorBrawl/fight", JsonUtility.ToJson(new BrawlFightWire { foe = foe }));
    public static Task<(BrawlReply reply, string error)> ClaimBrawlAsync(int wins) => EventCall<BrawlReply>("/events/mirrorBrawl/claim", JsonUtility.ToJson(new PointsWire { points = wins }));

    static Task<(LabyrinthReply reply, string error)> LabyrinthCall(string step, LabyrinthWire body) => EventCall<LabyrinthReply>("/events/relicLabyrinth" + step, JsonUtility.ToJson(body));
    /// <summary>"" = how it is; /enter, /relic and /buy take an index, /buy also a hero; /leave, /stop, /reward.</summary>
    public static Task<(LabyrinthReply reply, string error)> LabyrinthAsync(string step, int index = 0, string hero = null) => LabyrinthCall(step, new LabyrinthWire { index = index, hero = hero });
    public static Task<(LabyrinthReply reply, string error)> StartLabyrinthAsync(string[] heroes) => LabyrinthCall("/start", new LabyrinthWire { heroes = heroes });
    public static Task<(LabyrinthReply reply, string error)> FightLabyrinthAsync(string loadout) => LabyrinthCall("/fight", new LabyrinthWire { heroesLoadout = loadout });

    /// <summary>"" = how it is; /join and /leave a battle, /vote and (the leader) /time with a slot.</summary>
    public static Task<(ManthanReply reply, string error)> ManthanAsync(string step, int battle = 0, int slot = 0) =>
        EventCall<ManthanReply>("/events/samudraManthan" + step, JsonUtility.ToJson(new ManthanWire { battle = battle, slot = slot }));
    public static Task<(ManthanReply reply, string error)> ManthanRewardAsync(string id) => EventCall<ManthanReply>("/events/samudraManthan/reward", JsonUtility.ToJson(new ManthanWire { id = id }));
    /// <summary>"" = how it is; /enter takes a seat; /squads, /send, /recall, /teleport, /chat (world-server SamudraManthan.Field).</summary>
    public static Task<(ManthanFieldReply reply, string error)> ManthanFieldAsync(string step, ManthanWire body) => EventCall<ManthanFieldReply>("/events/samudraManthan/field" + step, JsonUtility.ToJson(body));

    public static Task<(FestivalReply reply, string error)> SummonFestivalAsync() => EventCall<FestivalReply>("/events/summonFestival", "{}");
    public static Task<(FestivalReply reply, string error)> SummonAtFestivalAsync(int pulls) => EventCall<FestivalReply>("/events/summonFestival/summon", JsonUtility.ToJson(new PullsWire { pulls = pulls }));
    public static Task<(FestivalReply reply, string error)> ClaimFestivalAsync(int summons) => EventCall<FestivalReply>("/events/summonFestival/claim", JsonUtility.ToJson(new PointsWire { points = summons }));

    static Task<(DraftReply reply, string error)> DraftCall(string step, object body = null) => EventCall<DraftReply>("/events/kurukshetraDraft" + step, body == null ? "{}" : JsonUtility.ToJson(body));
    public static Task<(DraftReply reply, string error)> KurukshetraDraftAsync() => DraftCall("");
    public static Task<(DraftReply reply, string error)> StartDraftAsync() => DraftCall("/start");
    public static Task<(DraftReply reply, string error)> PickDraftAsync(int index) => DraftCall("/pick", new DraftWire { index = index });
    public static Task<(DraftReply reply, string error)> PlaceDraftAsync(string loadout) => DraftCall("/place", new LoadoutWire { heroesLoadout = loadout });
    public static Task<(DraftReply reply, string error)> FightDraftAsync() => DraftCall("/fight");
    public static Task<(DraftReply reply, string error)> UpgradeDraftAsync(int index, string hero) => DraftCall("/upgrade", new DraftWire { index = index, hero = hero });
    public static Task<(DraftReply reply, string error)> StopDraftAsync() => DraftCall("/stop");
    public static Task<(DraftReply reply, string error)> RewardDraftAsync(string hero) => DraftCall("/reward", new DraftWire { hero = hero });

    public static Task<(WheelReply reply, string error)> WheelAsync() => EventCall<WheelReply>("/events/kuberasWheel", "{}");
    public static Task<(WheelReply reply, string error)> SpinWheelAsync(int count) => EventCall<WheelReply>("/events/kuberasWheel/spin", JsonUtility.ToJson(new WheelCountWire { count = count }));
    public static Task<(WheelReply reply, string error)> ClaimWheelAsync(int spins) => EventCall<WheelReply>("/events/kuberasWheel/claim", JsonUtility.ToJson(new PointsWire { points = spins }));
    public static Task<(MokshaReply reply, string error)> MokshaPatamAsync() => EventCall<MokshaReply>("/events/mokshaPatam", "{}");
    public static Task<(MokshaReply reply, string error)> RollMokshaAsync() => EventCall<MokshaReply>("/events/mokshaPatam/roll", "{}");
    /// <summary>One of the dice for "tokens" or "gems".</summary>
    public static Task<(MokshaReply reply, string error)> BuyDiceAsync(string with) => EventCall<MokshaReply>("/events/mokshaPatam/buy", JsonUtility.ToJson(new MokshaBuyWire { with = with }));

    public static Task<(HuntReply reply, string error)> TreasureHuntAsync() => EventCall<HuntReply>("/events/treasureHunt", "{}");
    /// <summary>The Hamsa flies to a dig site: the server tells what it is once it is there.</summary>
    public static Task<(HuntReply reply, string error)> ScoutDigAsync(string siteId) => EventCall<HuntReply>("/events/treasureHunt/scout", JsonUtility.ToJson(new WorldScoutBody { targetId = siteId }));

    public static Task<(TowerReply reply, string error)> TowerAsync() => EventCall<TowerReply>("/events/tower", "{}");
    public static Task<(TowerReply reply, string error)> FightTowerAsync(string loadout) => EventCall<TowerReply>("/events/tower/fight", JsonUtility.ToJson(new LoadoutWire { heroesLoadout = loadout }));
    public static Task<(TowerReply reply, string error)> ClaimTowerAsync(int points) => EventCall<TowerReply>("/events/tower/claim", JsonUtility.ToJson(new PointsWire { points = points }));

    public static Task<(PassReply reply, string error)> DivinePathAsync() => EventCall<PassReply>("/events/divinePath", "{}");
    /// <summary>level 0: everything that is ready. hero: for the level with the hero choice.</summary>
    public static Task<(PassReply reply, string error)> ClaimDivinePathAsync(int level, bool divine, string hero) =>
        EventCall<PassReply>("/events/divinePath/claim", JsonUtility.ToJson(new PassClaimWire { level = level, divine = divine, hero = hero }));
    public static Task<(PassReply reply, string error)> BuyDivinePathAsync() => EventCall<PassReply>("/events/divinePath/buy", "{}");

    // events that are one fight: type is the event's (bossRush, tandava)
    public static Task<(FightReply reply, string error)> EventFightAsync(string type) => EventCall<FightReply>("/events/" + type, "{}");
    public static Task<(FightReply reply, string error)> FightEventAsync(string type, string loadout) =>
        EventCall<FightReply>($"/events/{type}/fight", JsonUtility.ToJson(new LoadoutWire { heroesLoadout = loadout }));
    public static Task<(FightReply reply, string error)> ClaimEventFightAsync(string type, int points) =>
        EventCall<FightReply>($"/events/{type}/claim", JsonUtility.ToJson(new PointsWire { points = points }));

    // Development servers only (the debug menu)
    public static Task<(EventsReply reply, string error)> DebugNewPlayerAsync(string action) =>
        EventCall<EventsReply>("/debug/new-player", JsonUtility.ToJson(new ActionWire { action = action }));
    /// <summary>What it can do: world-server/EventCheats.cs.</summary>
    public static async Task<(EventsReply reply, string error)> DebugEventsAsync(string action)
    {
        var (reply, error) = await EventCall<EventsReply>("/debug/events", JsonUtility.ToJson(new ActionWire { action = action }));
        if (reply != null) GameClock.DaysAhead = reply.daysAhead;
        return (reply, error);
    }
    public static Task<(EventsReply reply, string error)> DebugTowerAsync(int floors) => EventCall<EventsReply>("/debug/tower", JsonUtility.ToJson(new PointsWire { points = floors }));
    /// <summary>start, lord, end, forget or points (world-server AsuraInvasion.Debug).</summary>
    public static Task<(EventsReply reply, string error)> DebugInvasionAsync(string action) => EventCall<EventsReply>("/debug/invasion", JsonUtility.ToJson(new ActionWire { action = action }));
    /// <summary>reveal, finish or again (world-server TreasureHunt.Debug).</summary>
    public static Task<(EventsReply reply, string error)> DebugTreasureHuntAsync(string action) => EventCall<EventsReply>("/debug/treasure-hunt", JsonUtility.ToJson(new ActionWire { action = action }));
    /// <summary>again or mine (world-server Caravans.Debug).</summary>
    public static Task<(EventsReply reply, string error)> DebugCaravanAsync(string action) => EventCall<EventsReply>("/debug/caravan", JsonUtility.ToJson(new ActionWire { action = action }));
    public static Task<(EventsReply reply, string error)> DebugAllianceDuelAsync(int points) => EventCall<EventsReply>("/debug/alliance-duel", JsonUtility.ToJson(new PointsWire { points = points }));
    /// <summary>win, heal or finish (world-server RelicLabyrinth.Debug).</summary>
    public static Task<(EventsReply reply, string error)> DebugLabyrinthAsync(string action) => EventCall<EventsReply>("/debug/labyrinth", JsonUtility.ToJson(new ActionWire { action = action }));
    /// <summary>again or hit (world-server DragonFeast.Debug).</summary>
    public static Task<(EventsReply reply, string error)> DebugDragonAsync(string action) => EventCall<EventsReply>("/debug/dragon", JsonUtility.ToJson(new ActionWire { action = action }));
    /// <summary>start, points, king, battle, lobby, finish or forget (world-server KingdomWar.Debug).</summary>
    public static Task<(EventsReply reply, string error)> DebugKingdomWarAsync(string action) => EventCall<EventsReply>("/debug/kingdom-war", JsonUtility.ToJson(new ActionWire { action = action }));
    /// <summary>new: opens another kingdom and puts the player there; first: back to Kingdom 1. Leaves the alliance.</summary>
    public static Task<(EventsReply reply, string error)> DebugKingdomAsync(string action) => EventCall<EventsReply>("/debug/kingdom", JsonUtility.ToJson(new ActionWire { action = action }));
    /// <summary>fill, next, bets, finish, laurels or forget (world-server KingdomKnockout.Debug).</summary>
    public static Task<(EventsReply reply, string error)> DebugKnockoutAsync(string action) => EventCall<EventsReply>("/debug/knockout", JsonUtility.ToJson(new ActionWire { action = action }));
    /// <summary>camp, start, waves, end, forget or held (world-server BarbarianSiege.Debug).</summary>
    public static Task<(EventsReply reply, string error)> DebugSiegeAsync(string action) => EventCall<EventsReply>("/debug/siege", JsonUtility.ToJson(new ActionWire { action = action }));
    /// <summary>next or summons (world-server SummonFestival.Debug).</summary>
    public static Task<(EventsReply reply, string error)> DebugFestivalAsync(string action) => EventCall<EventsReply>("/debug/festival", JsonUtility.ToJson(new ActionWire { action = action }));
    /// <summary>lobby, start, skip, points or finish (world-server SamudraManthan.Debug).</summary>
    public static Task<(EventsReply reply, string error)> DebugManthanAsync(string action) => EventCall<EventsReply>("/debug/manthan", JsonUtility.ToJson(new ActionWire { action = action }));
    /// <summary>win, lose or finish: the next fight, or all, without them.</summary>
    public static Task<(EventsReply reply, string error)> DebugDraftAsync(string action) => EventCall<EventsReply>("/debug/draft", JsonUtility.ToJson(new ActionWire { action = action }));
    public static Task<(EventsReply reply, string error)> DebugWheelAsync(string action) => EventCall<EventsReply>("/debug/wheel", JsonUtility.ToJson(new ActionWire { action = action }));
    public static Task<(EventsReply reply, string error)> DebugMokshaAsync(int dice) => EventCall<EventsReply>("/debug/moksha", JsonUtility.ToJson(new PointsWire { points = dice }));
    public static Task<(EventsReply reply, string error)> DebugBattleHonorsAsync(int points) => EventCall<EventsReply>("/debug/battle-honors", JsonUtility.ToJson(new PointsWire { points = points }));
    public static Task<(EventsReply reply, string error)> DebugDivinePathAsync(int points) => EventCall<EventsReply>("/debug/divine-path", JsonUtility.ToJson(new PointsWire { points = points }));
    public static Task<(EventsReply reply, string error)> DebugGovardhanAsync(int points) =>
        EventCall<EventsReply>("/debug/govardhan", JsonUtility.ToJson(new PointsWire { points = points }));
    [Serializable] class DebugActionWire { public string action; }
    /// <summary>The cheat menu's hero and collection buttons on a Development server: max, reset-collection, reset-progress.</summary>
    public static async Task<string> DebugHeroesAsync(string action)
    {
        var (sent, text) = await SendAsync("/debug/heroes", JsonUtility.ToJson(new DebugActionWire { action = action }));
        return sent == Sent.Ok ? null : sent == Sent.Offline ? "offline" : string.IsNullOrEmpty(text) ? "refused" : text;
    }

    public static Task<(EventsReply reply, string error)> DebugTokensAsync(int tokens) =>
        EventCall<EventsReply>("/debug/tokens", JsonUtility.ToJson(new PointsWire { points = tokens }));
    public static Task<(EventsReply reply, string error)> DebugEventPointsAsync(int points) =>
        EventCall<EventsReply>("/debug/event-points", JsonUtility.ToJson(new PointsWire { points = points }));
}
