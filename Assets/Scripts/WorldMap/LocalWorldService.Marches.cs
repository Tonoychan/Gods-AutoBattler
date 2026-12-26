using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>World Map numbers. They move to the server blueprint with step 5.</summary>
public static class WorldRules
{
    public const int MaxSquads = 4;
    /// <summary>Lineup-scene ids for the two defence lineups (march squads are 0..MaxSquads-1).</summary>
    public const int CastleDefence = 10, BuildingDefence = 11;
    /// <summary>The Honor a bot castle holds (shown on its card; the server uses the same rule).</summary>
    public static int BotHonor(int power) => power / 10;
    /// <summary>A squad with a down hero stays home until it is healed or back up.</summary>
    public const string DownHeroMessage = "This squad has a down hero. Heal it on its tile to march.";
    /// <summary>March slots: 1, +1 at Town Hall IV, VII and X.</summary>
    public static int MarchSlots(int townHall) => Mathf.Clamp(1 + (townHall - 1) / 3, 1, MaxSquads);
    /// <summary>Seconds a squad needs per tile (march speed research will lower it).</summary>
    public const float SecondsPerTile = 3f;
    /// <summary>The Hamsa flies 5x faster than a march, always at the same speed.</summary>
    public const float ScoutSpeed = 5f;
    /// <summary>Longest one-way trip, so far targets don't take minutes (match world-server WorldMarchRules).</summary>
    public const float MaxTripSeconds = 60f;
    public const int DownMinutes = 15;
    /// <summary>A squad sent to empty ground camps there until it is sent on or called home, no time limit (user; world-server WorldMarchRules.CampDays:
    /// ten years stand for "forever").</summary>
    public const int CampDays = 3650;
    public const int BeastRespawnMinutes = 10, CoinPointRespawnMinutes = 5;
    public const int BeastCoinsPerLevel = 200, CoinPointCoinsPerLevel = 500;

    // Food / Wood / Stone points: coin points whose look names the resource (world-server WorldPveRules, same numbers)
    public static readonly string[] Resources = { "food", "wood", "stone" };
    public static bool IsResource(string look) => look is "food" or "wood" or "stone";
    public static int ResourcePerLevel(string look) => Mathf.RoundToInt((look == "stone" ? 1200 : 1500) * PlayerResearch.Current.Factor(ResearchEffect.PointLoot));   // server: WorldPveRules
    public static string ResourceName(string look) => look == "food" ? "Food" : look == "wood" ? "Wood" : "Stone";
    public static SaveSync.Currency ResourceCurrency(string look) =>
        look == "food" ? SaveSync.Currency.Food : look == "wood" ? SaveSync.Currency.Wood : SaveSync.Currency.Stone;
    /// <summary>The site's label word: "Coin Point", "Food Point"...</summary>
    public static string PointName(MapSite s) => IsResource(s.look) ? ResourceName(s.look) + " Point" : "Coin Point";
    public const int BeastXpPerLevel = 40;
    /// <summary>A lost fight still gives this share of the XP (as in the campaign).</summary>
    public const float LossXp = 0.25f;
    public const float BeastGemChance = 0.2f;

    // Player-Castles
    /// <summary>A castle win takes this share of the loser's coins, at most CastleCoinCap.</summary>
    public const float CastleCoinSlice = 0.03f;
    public const int CastleCoinCap = 15000;
    /// <summary>Bots have no coin balance: they count as holding this many coins per point of power.</summary>
    public const int BotCoinsPerPower = 5;
    /// <summary>No bot castle goes past this: a player with everything maxed has about 525,000 (world-server WorldCastleRules).</summary>
    public const int MaxBotPower = 500000;
    /// <summary>A bot's Food and Wood (Stone: BotStonePerPower) above its raid-safe amount, per point of power.</summary>
    public const int BotResourcePerPower = 10, BotStonePerPower = 8;
    /// <summary>What beating a bot castle gives (world-server WorldCastleRules.BotLoot).</summary>
    public static (int coins, int food, int wood, int stone) BotLoot(int power)
    {
        int Take(int have) => Mathf.Min(Buildings.RaidCap, Mathf.RoundToInt(have * Buildings.RaidSlice));
        int food = Take(power * BotResourcePerPower);
        return (Mathf.Min(CastleCoinCap, Mathf.RoundToInt(power * BotCoinsPerPower * CastleCoinSlice)), food, food, Take(power * BotStonePerPower));
    }
    /// <summary>A burning castle loses this share of its Food, Wood and Stone over a full hour, minute by minute.</summary>
    public const float BurnPerHour = 0.1f;
    public static int BurnLoss(int have, int minutes) => Mathf.RoundToInt(have * (1f - Mathf.Pow(1f - BurnPerHour, minutes / 60f)));
    public const int CastleXp = 300;
    public const int HonorPerWin = 10, PowerPerExtraHonor = 1000;
    public const int DefencePointsPerHold = 5;
    public const int HitsToTeleport = 3;
    public const int ShieldHours = 8;
    /// <summary>A new player's castle is shielded this long from the moment they first open the World Map.</summary>
    public const int NewcomerShieldHours = 24;
    /// <summary>Chance each minute that some bot attacks the player.</summary>
    public const double BotAttacksPerMinute = 1.0 / 30.0;
    /// <summary>Bot attacks are caught up for at most this long after the game was closed.</summary>
    public const int OfflineAttackHours = 12;
}

/// <summary>What happened at a target, for the popup.</summary>
public class WorldReport
{
    public string title;
    public bool won, noFight;
    /// <summary>About a caravan: it may come at any time, so no panel over an open screen.</summary>
    public bool caravan;
    /// <summary>A rally: the player's heroes that died in it (faded in the report).</summary>
    public List<string> fallen = new List<string>();
    /// <summary>The fight, for Replays.Watch.</summary>
    public string replay = "";
    /// <summary>The player's march that fought (its tile is where the outcome shows); null = not from a march.</summary>
    public March march;
    public List<RewardItem> rewards = new List<RewardItem>();
    public List<string> lines = new List<string>();
}

public partial class LocalWorldService
{
    static long Now => DateTime.UtcNow.Ticks;

    public int MarchSlots => WorldRules.MarchSlots(PlayerBuildings.Current.Level(Buildings.TownHall));

    public Squad Squad(int index)
    {
        if (index == WorldRules.CastleDefence) return s.castleDefence ??= new Squad();
        if (index == WorldRules.BuildingDefence) return s.buildingDefence ??= new Squad();
        while (s.squads.Count < WorldRules.MaxSquads) s.squads.Add(new Squad());
        return s.squads[index];
    }

    public void SaveSquad(int index, PlayerLineup lineup)
    {
        // a hero is in one march squad only; the defence lineups are separate setups, like campaign and Unranked
        var others = index >= WorldRules.MaxSquads ? new HashSet<string>()
            : new HashSet<string>(Enumerable.Range(0, WorldRules.MaxSquads).Where(i => i != index).SelectMany(i => Squad(i).team).Select(e => e.hero));
        lineup.Sanitize();
        Squad(index).team = lineup.entries.Where(e => !others.Contains(e.hero)).Select(e => new LineupEntry
        {
            hero = e.hero, cell = e.cell, equipped = e.equipped != null ? (string[])e.equipped.Clone() : new string[SkillLoadout.EquipSlotCount],
        }).ToList();
        Save();
    }

    public long DownUntil(string hero)
    {
        var d = s.down.FirstOrDefault(x => x.hero == hero);
        return d != null && d.until > Now ? d.until : 0;
    }

    public List<LineupEntry> Ready(int index)
    {
        var copy = new PlayerLineup { entries = Squad(index).team.ToList() };
        copy.Sanitize();   // heroes sold or skills lost since the squad was saved
        // a squad can be changed while it is out: a hero moved to another one is still on the first march
        var away = new HashSet<string>(s.marches.Where(m => m.squad != index).SelectMany(m => m.heroes));
        return copy.entries.Where(e => DownUntil(e.hero) == 0 && !away.Contains(e.hero) && !HeroDuties.IsBusy(e.hero)).ToList();
    }

    public int SquadPower(int index) => Pvp.LineupPower(Squad(index).team);

    // a plain loop: the map asks every frame for every squad (LINQ's closure was garbage each call; profiler 2026-12-27)
    public March MarchOf(int squad)
    {
        for (int i = 0; i < s.marches.Count; i++) if (s.marches[i].squad == squad) return s.marches[i];
        return null;
    }

    public IEnumerable<March> OtherMarches => s.botMarches;

    /// <summary>Travel time between two tiles (the same for everyone).</summary>
    public static long Trip(int fx, int fy, int tx, int ty) =>
        TimeSpan.FromSeconds(Mathf.Clamp(Vector2.Distance(new Vector2(fx, fy), new Vector2(tx, ty)) * WorldRules.SecondsPerTile, 3f, WorldRules.MaxTripSeconds)).Ticks;

    public string StartMarch(int squad, string siteId) => StartMarch(squad, siteId, null);

    /// <summary>origin: where it sets off when it isn't the castle (a squad sent on from its camp); it walks home to the castle.</summary>
    string StartMarch(int squad, string siteId, Vector2Int? origin)
    {
        var gate = ValidateMarchStart(squad, siteId);
        if (gate != null) return gate;
        var me = Player;
        var castle = Castle(siteId);
        var site = Site(siteId);
        bool camp = World.TryTile(siteId, out var tile);
        int toX, toY;
        if (camp) { toX = tile.x; toY = tile.y; }
        else if (castle != null) { toX = castle.x; toY = castle.y; }
        else { toX = site.x; toY = site.y; }
        var ready = Ready(squad);
        int fromX = origin?.x ?? me.x, fromY = origin?.y ?? me.y;
        long trip = TripTicks(fromX, fromY, toX, toY), home = origin == null ? trip : TripTicks(toX, toY, me.x, me.y);
        long now = Now;
        bool rally = site != null && site.kind == SiteKind.Boss;
        long setOff = rally ? now + TimeSpan.FromSeconds(RallyRules.GatherSeconds).Ticks : now;   // a rally gathers at your castle first
        s.marches.Add(new March
        {
            squad = squad, target = siteId, fromX = fromX, fromY = fromY, toX = toX, toY = toY, returnTicks = origin == null ? 0 : home,
            start = setOff, arrive = setOff + trip, back = setOff + trip + home + (camp ? TimeSpan.FromDays(WorldRules.CampDays).Ticks : 0), heroes = ready.Select(e => e.hero).ToList(),
            rally = rally, joined = rally ? Joiners(site, now, setOff) : new List<RallyMember>(),
        });
        if (castle != null) me.shieldUntil = 0;   // attacking a castle breaks your own shield
        Save();
        return null;
    }

    static long TripTicks(int fromX, int fromY, int toX, int toY) => TimeSpan.FromSeconds(Mathf.Clamp(
        Vector2.Distance(new Vector2(fromX, fromY), new Vector2(toX, toY)) * WorldRules.SecondsPerTile, 3f, WorldRules.MaxTripSeconds)).Ticks;

    /// <summary>Why a camping squad can't be sent there, or null (a rally boss needs a rally from the castle).</summary>
    public string ValidateOrderTarget(string targetId) =>
        Site(targetId) is { } site && site.NeedsRally ? "A rally starts from your castle" : null;

    /// <summary>A camping squad's new order: march on to targetId from its camp, or "" = come home now. Null = done.</summary>
    public string Order(int squad, string targetId)
    {
        var m = MarchOf(squad);
        long now = Now;
        if (m == null || !World.TryTile(m.target, out _) || m.rally || now < m.arrive || now >= m.HomeFrom) return "That squad isn't camping any more";
        if (string.IsNullOrEmpty(targetId)) { m.back = now + m.ReturnTicks; Save(); return null; }
        if (ValidateOrderTarget(targetId) is { } no) return no;
        s.marches.Remove(m);   // the squad leaves its camp: the new march takes its place
        var err = StartMarch(squad, targetId, new Vector2Int(m.toX, m.toY));
        if (err != null) { s.marches.Add(m); Save(); }
        return err;
    }

    public List<WorldReport> Tick() => TickCore(true);

    /// <summary>When false, marches are resolved on the World Map server instead.</summary>
    public List<WorldReport> Tick(bool simulateMarches) => TickCore(simulateMarches);

    List<WorldReport> TickCore(bool simulateMarches)
    {
        var reports = new List<WorldReport>();
        long now = Now;
        // the World Map only ticks while it is open, so the first tick is the player joining: nothing that happened
        // before counts against them, and their castle starts under a newcomer shield
        if (s.joined == 0)
        {
            s.joined = now;
            s.lastSim = now;
            s.botMarches.Clear();
            Player.shieldUntil = Math.Max(Player.shieldUntil, now + TimeSpan.FromHours(WorldRules.NewcomerShieldHours).Ticks);
            Save();
        }
        bool changed = s.down.RemoveAll(d => d.until <= now) > 0;
        long simFrom = Math.Max(s.lastSim == 0 || s.lastSim > now ? now : s.lastSim, now - TimeSpan.FromHours(WorldRules.OfflineAttackHours).Ticks);
        var buildings = SimulateBuildings(simFrom, now, simulateMarches);
        if (buildings != null) { buildings.title = "Neutral-Buildings"; reports.Add(buildings); }
        SimulateBosses(simFrom, now);
        changed |= TickScout(now);
        var defence = SimulateBots(now);
        if (defence != null) { reports.Add(defence); changed = true; }
        Burn();
        changed |= s.lastSim == now;
        if (simulateMarches)
        {
            foreach (var m in s.marches.Where(m => m.rally && !m.fought && m.start <= now && Alone(m)).ToList())
            {
                s.marches.Remove(m);
                var off = RallyCancelled(m);
                MailOutcome(off);
                reports.Add(off);
                changed = true;
            }
            foreach (var m in s.marches.Where(m => !m.fought && m.arrive <= now).OrderBy(m => m.arrive).ToList())
            {
                m.fought = true;
                if (!World.TryTile(m.target, out _)) reports.Add(ResolveMarchFight(m));
                changed = true;
            }
            changed |= s.marches.RemoveAll(m => m.fought && m.back <= now) > 0;
        }
        foreach (var site in s.sites.Where(x => x.respawnAt != 0 && x.respawnAt <= now)) { site.respawnAt = 0; changed = true; }
        if (changed) Save();
        return reports;
    }

    public WorldReport ResolveMarchFight(March m)
    {
        var rep = Fight(m);
        rep.march = m;
        if (rep.noFight || Site(m.target)?.kind is SiteKind.Building) MailOutcome(rep);
        return rep;
    }

    /// <summary>Keeps a fight this device decided, for the report's replay. Returns its id.</summary>
    static string KeepReplay(QuickBattle.Result res, string title, string foe, string who = null)
    {
        if (res?.record == null) return "";
        res.record.title = title;
        res.record.leftName = who ?? PlayerProfile.Name;
        res.record.rightName = foe;
        return Replays.Save(res.record);
    }

    /// <summary>The mail of a march without a battle report: a Neutral-Building, or nothing to fight. The rewards are
    /// only shown: the player already has them.</summary>
    static void MailOutcome(WorldReport rep) =>
        PlayerMail.SendReceived(MailKind.System, rep.title, string.Join("\n", rep.lines), "World Map", rep.rewards);

    public void ReplaceMarches(List<March> fromServer)
    {
        s.marches = fromServer ?? new List<March>();
        Save();
    }

    /// <summary>Apply server beast/coin fight (step 5.5).</summary>
    public WorldReport ApplyServerPveFight(WorldServer.WorldPveFightWire fight)
    {
        var rep = new WorldReport
        {
            noFight = fight.noFight,
            won = fight.won,
            title = fight.title,
            replay = fight.replayId ?? "",
            caravan = fight.siteKind == Caravans.Kind,
        };
        if (fight.lines != null) rep.lines.AddRange(fight.lines);

        var site = Site(fight.targetId);
        if (fight.foes != null && fight.foes.Length > 0)   // a dig site's guards, maybe never scouted, or a caravan's
        {
            site ??= fight.siteKind == Caravans.Kind ? new MapSite { id = fight.targetId, kind = SiteKind.Caravan, name = "A caravan" } : new MapSite { id = fight.targetId, kind = SiteKind.Dig, name = TreasureHunt.SiteName };
            TreasureHunt.SetGuards(site, fight.foes, fight.foeLevel, 0);
        }
        if (fight.rewards != null)
        {
            foreach (var rw in fight.rewards)
            {
                if (rw.kind == "coins" && rw.amount > 0) rep.rewards.Add(RewardItem.Coins(rw.amount));
                else if (rw.kind == "gems" && rw.amount > 0) rep.rewards.Add(RewardItem.Gems(rw.amount));
                else if (WorldRules.IsResource(rw.kind) && rw.amount > 0)
                {
                    rep.rewards.Add(RewardItem.Of(WorldRules.ResourceCurrency(rw.kind), rw.amount));
                    _ = SaveSync.SyncWalletAsync();   // the server paid it into the wallet
                }
                else if (rw.kind == "hero_shards" && rw.amount > 0 && !string.IsNullOrEmpty(rw.heroId))
                {
                    var def = GameCatalog.Instance?.Hero(rw.heroId);
                    if (def != null) rep.rewards.Add(RewardItem.HeroShards(def, rw.amount));
                }
            }
        }

        if (fight.won && fight.xpPerHero > 0) rep.rewards.Add(RewardItem.HeroXp(fight.xpPerHero));

        if (site != null && fight.won && !string.IsNullOrEmpty(fight.respawnUntilUtc))
        {
            site.spawn = fight.siteSpawn;
            site.respawnAt = DateTime.Parse(fight.respawnUntilUtc, null, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime().Ticks;
        }

        if (!fight.noFight && !fight.won && fight.downHeroes != null && fight.downHeroes.Length > 0)
            PutDown(fight.downHeroes, DateTime.UtcNow.Ticks);

        if (!fight.noFight && site != null)
        {
            // shortcut: the server sends no rounds or team; the team is ours rebuilt (matches unless it respawned since)
            var march = s.marches.FirstOrDefault(x => !string.IsNullOrEmpty(fight.marchId) && x.marchId == fight.marchId);
            string name = site.kind == SiteKind.Dig ? $"Lv {site.level} Treasure guards" : site.kind == SiteKind.Caravan ? site.name : site.kind == SiteKind.Beast || site.kind == SiteKind.Camp ? $"Lv {site.level} {site.name}" : $"Lv {site.level} {WorldRules.PointName(site)}";
            PveReport(site, name, Enemies(site), rep, march?.heroes ?? (IEnumerable<string>)fight.downHeroes, 0);
        }
        else MailOutcome(rep);

        Save();
        return rep;
    }

    /// <summary>A beast or Coin Point fight in Mail › Reports (delta = the coins or resource won, or the squad down).</summary>
    void PveReport(MapSite site, string name, List<CustomBattle.Unit> foes, WorldReport rep, IEnumerable<string> heroes, int rounds)
    {
        var main = rep.rewards.FirstOrDefault(r => r.kind is RewardKind.Coins or RewardKind.Food or RewardKind.Wood or RewardKind.Stone);
        string face = !string.IsNullOrEmpty(site.look) ? site.look : foes.Count > 0 ? foes[0].hero : null;   // as on its map card
        AttackReport(name, face, foes, EnemyPower(foes), rep.won, heroes, rounds,
            rep.won ? (main != null ? $"+{main.amount:N0} {(main.kind == RewardKind.Coins ? "coins" : main.Label)}" : "Won") : "Squad down", true, rep);
    }

    /// <summary>Local-only march rules (hero down, shields, site gates). Returns null when ok.</summary>
    public string ValidateMarchStart(int squad, string siteId)
    {
        if (squad < 0 || squad >= MarchSlots) return "That march slot is locked";
        if (MarchOf(squad) != null) return "That squad is already marching";
        var me = Player;
        var castle = Castle(siteId);
        var site = Site(siteId);
        if (castle != null)
        {
            if (castle.isPlayer) return "That's your own castle";
            if (IsAlly(castle)) return "You can't attack your own alliance";
            if (castle.Shielded(Now)) return "That castle is shielded";
        }
        else if (World.TryTile(siteId, out var tile))
        {
            if (tile.x < 0 || tile.y < 0 || tile.x >= s.size || tile.y >= s.size) return "That's off the map";
        }
        else
        {
            if (site == null) return "Nothing there";
            if (site.kind == SiteKind.Building) { var why = CanAttackBuilding(site, Now, true); if (why != null) return why; }
            else if (site.NeedsRally) { var why = CanRally(site, Now); if (why != null) return why; }
            else if (site.Gone(Now)) return "It's gone. Wait for it to come back";
            else if (site.kind == SiteKind.CoinPoint && Caravans.RaidsLeft(s) == 0) return Caravans.NoneLeft;
            else if (site.kind == SiteKind.Caravan && !World.AuthoritativeWorld) return "The World Map server can't be reached";
        }
        if (Squad(squad).team.Count == 0) return "This squad has no heroes. Tap Edit";
        if (Squad(squad).team.Any(e => DownUntil(e.hero) > 0)) return WorldRules.DownHeroMessage;
        var busy = Squad(squad).team.FirstOrDefault(e => HeroDuties.IsBusy(e.hero));
        if (busy != null) return $"{GameCatalog.Instance.Hero(busy.hero)?.displayName ?? busy.hero} is away: {HeroDuties.Busy(busy.hero)}";
        var walking = Squad(squad).team.FirstOrDefault(e => s.marches.Any(m => m.squad != squad && m.heroes.Contains(e.hero)));
        if (walking != null) return $"{GameCatalog.Instance.Hero(walking.hero)?.displayName ?? walking.hero} is still out with another squad";
        if (Ready(squad).Count == 0) return "Every hero in this squad is down";
        return null;
    }

    /// <summary>The fight at the end of a march, with the heroes that went, at the moment it arrived.</summary>
    WorldReport Fight(March m)
    {
        var site = Site(m.target);
        var squad = Squad(m.squad).team.Where(e => m.heroes.Contains(e.hero)).ToList();
        var castle = Castle(m.target);
        if (castle != null && squad.Count > 0) return FightCastle(m, castle, squad);
        if (site != null && site.kind == SiteKind.Building && squad.Count > 0) return FightBuilding(m, site, squad);
        if (site != null && site.kind == SiteKind.Boss) return FightRally(m, site, squad);
        var rep = new WorldReport();
        if (site == null || site.Gone(m.arrive) || squad.Count == 0)
        {
            rep.noFight = true;
            rep.title = "Nothing to fight";
            rep.lines.Add(squad.Count == 0 ? "The squad's heroes are gone." : "Someone got there first. Your squad is coming back.");
            return rep;
        }
        bool beast = site.kind == SiteKind.Beast;
        string name = beast ? $"Lv {site.level} {site.name}" : $"Lv {site.level} {WorldRules.PointName(site)}";
        int seed = unchecked((int)(m.arrive ^ (m.arrive >> 32)) ^ m.target.GetHashCode());
        var foes = Enemies(site);
        var res = QuickBattle.Run(new CustomBattle.Request { enemies = foes, playerTeam = squad, enemyName = name, maxRounds = 30 }, seed);
        rep.won = res.LeftWon;
        rep.replay = KeepReplay(res, name, name);
        rep.title = (rep.won ? "Victory · " : "Defeat · ") + name;
        var rng = new System.Random(seed);
        var inv = PlayerInventory.Current;
        var heroes = PlayerHeroes.Current;
        var cat = GameCatalog.Instance;

        if (rep.won)
        {
            site.spawn++;
            site.respawnAt = m.arrive + TimeSpan.FromMinutes(beast ? WorldRules.BeastRespawnMinutes : WorldRules.CoinPointRespawnMinutes).Ticks;
            if (!beast) Caravans.CountWin(s);
            if (!beast && WorldRules.IsResource(site.look))
            {
                // a Food / Wood / Stone point pays its resource instead of coins
                int amount = site.level * WorldRules.ResourcePerLevel(site.look);
                inv.AddResource(WorldRules.ResourceCurrency(site.look), amount, "world_point");
                rep.rewards.Add(RewardItem.Of(WorldRules.ResourceCurrency(site.look), amount));
            }
            else
            {
                int coins = site.level * (beast ? WorldRules.BeastCoinsPerLevel : WorldRules.CoinPointCoinsPerLevel);
                if (beast) coins = Mathf.RoundToInt(coins * BeastTypes.BeastOf(site.name).coinFactor);   // some types pay double
                inv.AddCoins(coins);
                rep.rewards.Add(RewardItem.Coins(coins));
            }
            if (beast)
            {
                var type = BeastTypes.BeastOf(site.name);
                if (type.foodPerLevel > 0)
                {
                    int food = site.level * type.foodPerLevel;   // Rakshasa: Food
                    inv.AddResource(SaveSync.Currency.Food, food, "beast");
                    rep.rewards.Add(RewardItem.Of(SaveSync.Currency.Food, food));
                }
                if (rng.NextDouble() < type.gemChance)
                {
                    int gems = 5 + rng.Next(6);
                    inv.AddGems(gems);
                    rep.rewards.Add(RewardItem.Gems(gems));
                }
                var lucky = cat.Hero(squad[rng.Next(squad.Count)].hero);
                int shards = 1 + site.level / 10 + rng.Next(2) + type.shardBonus;   // some types: +2
                inv.AddHeroShards(lucky.name, shards);
                rep.rewards.Add(RewardItem.HeroShards(lucky, shards));
            }
        }
        else
        {
            PutDown(squad.Select(e => e.hero), m.arrive);
            rep.lines.Add($"{(squad.Count == 1 ? "Your hero is" : $"Your {squad.Count} heroes are")} down for {WorldRules.DownMinutes} min.");
        }
        if (beast)
        {
            int xp = Mathf.RoundToInt(site.level * WorldRules.BeastXpPerLevel * (rep.won ? 1f : WorldRules.LossXp));
            foreach (var e in squad) heroes.AddXp(e.hero, xp, false);
            heroes.Save();
            HeroFights.Count(squad.Select(e => e.hero));
            rep.lines.Add($"+{xp} XP to each hero");
            if (rep.won) rep.rewards.Add(RewardItem.HeroXp(xp));
        }
        PveReport(site, name, foes, rep, squad.Select(e => e.hero), res.rounds);
        return rep;
    }

    /// <summary>Equipped skills for a generated hero, like a player's loadout: without them a team loses to a real lineup of twice its power.</summary>
    static string[] PickSkills(System.Random rng)
    {
        var pool = GameCatalog.Instance.equipSkills.Where(x => x != null).ToList();
        return pool.OrderBy(_ => rng.Next()).Take(Mathf.Min(SkillLoadout.EquipSlotCount, pool.Count)).Select(x => x.name).ToArray();
    }

    static readonly Vector2Int[] EnemyCells = { new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(1, 0), new Vector2Int(1, 3), new Vector2Int(2, 1) };

    /// <summary>Who fights at a site: a beast with villains beside it, a resource point's villains, or a High Beast's team.
    /// Villains bring their own skill and no equipped ones, as on the server.</summary>
    public List<CustomBattle.Unit> Enemies(MapSite site)
    {
        if (site.kind == SiteKind.Dig && site.camp == null) return new List<CustomBattle.Unit>();   // nobody guards it, as far as the player knows
        if (site.kind == SiteKind.Boss || site.camp != null) return RallyTeam(site, site.hp);
        bool beast = site.kind == SiteKind.Beast;
        int count = beast ? Mathf.Clamp(3 + site.level / 10, 3, 5) : 3;
        int level = beast ? Mathf.Clamp(site.level * 2, 1, 60) : Mathf.Clamp(site.level * 4, 1, 60);
        int rarity = Mathf.Min(5, level / 12);
        var villains = BeastTypes.Villains($"{site.id}:{site.spawn}", count);
        var list = new List<CustomBattle.Unit>();
        for (int i = 0; i < count; i++)
        {
            // a beast leads with its own look, bigger and named
            string hero = beast && i == 0 && !string.IsNullOrEmpty(site.look) ? site.look : villains[i];
            list.Add(new CustomBattle.Unit
            {
                hero = hero, cell = EnemyCells[i], level = level, rarity = rarity, skillLevel = 1, skills = new string[0],
                displayName = beast && i == 0 ? site.name : null, scale = beast && i == 0 ? 1.2f : 1f,
            });
        }
        return list;
    }

    /// <summary>A beast's or coin point's power on the squad-power scale.</summary>
    public static int EnemyPower(List<CustomBattle.Unit> units) =>
        units.Sum(Pvp.UnitPower);
}
