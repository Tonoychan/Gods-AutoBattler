using System;
using System.Collections.Generic;

/// <summary>What stands on a World Map tile (besides Player-Castles).</summary>
public enum SiteKind { Beast, CoinPoint, Building, Boss, Camp, Dig, Caravan }   // saved as numbers: only add at the end

/// <summary>Neutral-Building sizes (10 small, 6 medium, 4 big, 1 Throne per server).</summary>
public enum BuildingSize { Small, Medium, Big, Throne }

/// <summary>A Player-Castle: the player's own or another player's (bots offline).</summary>
[Serializable]
public class MapCastle
{
    public string id;
    public string name;
    /// <summary>Alliance tag without brackets; empty = no alliance.</summary>
    public string tag;
    public int power;
    public int x, y;
    public bool isPlayer;
    /// <summary>Hero whose face is the player's avatar (bots: a random hero).</summary>
    public string avatar;
    /// <summary>UTC ticks until the shield ends (0 = no shield).</summary>
    public long shieldUntil;
    /// <summary>When it was attacked lately (UTC ticks): enough hits in an hour teleport it away under a shield.</summary>
    public List<long> hits = new List<long>();
    /// <summary>Honor it holds (from the server; -1 = not known, bots show WorldRules.BotHonor).</summary>
    public int honor = -1;
    /// <summary>A real player's <see cref="PlayerCardInfo"/> as JSON (from the server); empty = a bot (made up on open).</summary>
    public string cardJson = "";
    public bool Shielded(long now) => shieldUntil > now;
    /// <summary>When its owner last put the fire out (UTC ticks): hits before it don't burn.</summary>
    public long doused;

    /// <summary>A castle burns for an hour after its latest hit, unless shielded: the ticks left, 0 = not burning.</summary>
    public long BurnLeft(long now)
    {
        long left = 0;
        if (!Shielded(now))
            foreach (long h in hits) if (h > doused && h <= now) left = Math.Max(left, h + TimeSpan.TicksPerHour - now);
        return left;
    }
}

/// <summary>A beast, coin point or Neutral-Building on the map.</summary>
[Serializable]
public class MapSite
{
    public string id;
    public SiteKind kind;
    public string name;
    public int level = 1;
    public int x, y;
    public BuildingSize size;
    /// <summary>Beasts: the hero whose look the beast uses until beast art exists.</summary>
    public string look;
    /// <summary>Neutral-Buildings: owning alliance tag (empty = still held by bots).</summary>
    public string owner = "";
    /// <summary>Beasts and coin points: UTC ticks when a beaten one comes back (0 = on the map).</summary>
    public long respawnAt;
    /// <summary>Times it has been beaten: a respawned beast gets a fresh lineup.</summary>
    public int spawn;
    public bool Gone(long now) => respawnAt > now;
    /// <summary>A demon camp of the Asura Invasion (<see cref="Invasion"/>, never saved), or a dig site's guards once known; null for anything else.</summary>
    [NonSerialized] public CampInfo camp;
    /// <summary>A dig site of the Treasure Hunt (<see cref="TreasureHunt"/>, never saved); null for anything else.</summary>
    [NonSerialized] public DigInfo dig;
    /// <summary>Only a rally may march here.</summary>
    public bool NeedsRally => kind == SiteKind.Boss || camp != null && camp.rally;

    // Neutral-Buildings
    /// <summary>Up to 5 lineups: the holder's defence lineups, plus squads that took a slot during a fight window.</summary>
    public List<BuildingDefender> defenders = new List<BuildingDefender>();
    /// <summary>End of the 2 h fight window started by the first hit (0 = no fight).</summary>
    public long lockUntil;
    /// <summary>The 1-day shield after a fight window ends.</summary>
    public long shieldUntil;
    /// <summary>The player beat a lineup in the current window (exclusive capture rewards).</summary>
    public bool playerBeat;
    /// <summary>The player took part in the current window (gets the result mail).</summary>
    public bool playerIn;
    /// <summary>Server only; kept for the sync.</summary>
    public string attacker = "";
    /// <summary>Current window: ticks each alliance held slots (the tie-break of an unowned building).</summary>
    public List<KeyCount> held = new List<KeyCount>();
    /// <summary>Current window: lineups each player beat ("me" = the player), at most BuildingRules.MaxDefeatsPerLock.</summary>
    public List<KeyCount> beats = new List<KeyCount>();
    public bool Shielded(long now) => shieldUntil > now;
    public bool Locked(long now) => lockUntil > now;

    // Rally bosses
    /// <summary>The boss's shared HP: damage stays until it leaves (heals) or dies.</summary>
    public long hp, maxHp;
    /// <summary>When an unbeaten boss heals back to full (its despawn timer).</summary>
    public long leaveAt;
}

/// <summary>A defence lineup on a Neutral-Building: a snapshot, so its heroes stay free.</summary>
[Serializable]
public class BuildingDefender
{
    public string name;
    /// <summary>Its alliance ("" = the bot guards of an unowned building).</summary>
    public string tag = "";
    public bool isPlayer;
    /// <summary>A squad that took the slot in a fight window (its march waits there); false = a defence lineup.</summary>
    public bool stationed;
    /// <summary>When it took the slot, or when the window started (hold time).</summary>
    public long since;
    public int power;
    public List<CustomBattle.Unit> team = new List<CustomBattle.Unit>();
}

[Serializable]
public class KeyCount
{
    public string key;
    public long n;
}

/// <summary>Another squad in the player's rally: an alliance member's, or (Development) a bot's.</summary>
[Serializable]
public class RallyMember
{
    public string name;
    public int power;
    public long joinAt;
    /// <summary>A bot: gives its place to a real member.</summary>
    public bool bot;
    /// <summary>The ally's castle, where their squad walks from to join.</summary>
    public int fromX, fromY;
    public List<CustomBattle.Unit> team = new List<CustomBattle.Unit>();
}

/// <summary>A World Map squad: a lineup of up to 5 heroes (a hero is in one squad only). Skills are a snapshot, like Arena teams.</summary>
[Serializable]
public class Squad
{
    public List<LineupEntry> team = new List<LineupEntry>();
}

/// <summary>A squad on the move. No interception: only from, to and the times are stored.</summary>
[Serializable]
public class March
{
    /// <summary>Server march id when using online authoritative marches (step 5.3).</summary>
    public string marchId;
    public int squad;
    public string target;
    public int fromX, fromY, toX, toY;
    public long start, arrive, back;
    /// <summary>The fight at the target is done; the squad is walking home.</summary>
    public bool fought;
    /// <summary>The heroes that went (down heroes stay home).</summary>
    public List<string> heroes = new List<string>();
    /// <summary>A rally on a boss: the squad waits at the castle until start (the gather), allies join meanwhile.</summary>
    public bool rally;
    public List<RallyMember> joined = new List<RallyMember>();
    /// <summary>The leader's march, when this squad joined an ally's rally; "" = the squad's own march.</summary>
    public string rallyOf = "";
    /// <summary>Someone else's march (a bot or another player): its owner's name and alliance tag. Empty = the player's.</summary>
    public string owner = "", ownerTag = "";
    /// <summary>Heading for the player's castle.</summary>
    public bool hostile;
    /// <summary>Ticks of the walk home when it isn't the way out (a squad sent on from its camp); 0 = the way out.</summary>
    public long returnTicks;
    public long ReturnTicks => returnTicks > 0 ? returnTicks : arrive - start;
    /// <summary>When the squad starts walking home.</summary>
    public long HomeFrom => back - ReturnTicks;
}

/// <summary>One hero a Hamsa saw: where it stands (x = column, 0 = front), level, stars and skills.</summary>
[Serializable]
public class ScoutUnit
{
    public string hero;
    public int x, y, level, rarity, skillLevel, power;
    public string[] skills = new string[0];
}

/// <summary>One lineup in a scout report (a building has up to 5).</summary>
[Serializable]
public class ScoutLineup
{
    public string title, placedBy;
    public bool beaten;
    public int power;
    public List<ScoutUnit> units = new List<ScoutUnit>();
}

/// <summary>What the Hamsa saw at the target. An empty target = none.</summary>
[Serializable]
public class ScoutReport
{
    public string target = "", kind = "", name = "", tag = "", info = "", hpLine = "";
    public float hp;
    public int x, y;
    public long taken;
    /// <summary>A castle: what winning would take, for LootView ("+1,200 coins, +900 Food, ..."); "" = not known.</summary>
    public string loot = "";
    public List<ScoutLineup> lineups = new List<ScoutLineup>();
    public bool Has => !string.IsNullOrEmpty(target);
}

/// <summary>The player's one Hamsa: out to a target and back. An empty target = at home.</summary>
[Serializable]
public class ScoutTrip
{
    public string target = "";
    public int fromX, fromY, toX, toY;
    public long start, arrive, back;
    public ScoutReport report = new ScoutReport();
    public bool Out => !string.IsNullOrEmpty(target);
}

/// <summary>A hero that lost a fight and is down until a time.</summary>
[Serializable]
public class DownHero
{
    public string hero;
    public long until;
}

/// <summary>One server's map, as the offline service keeps it.</summary>
[Serializable]
public class WorldState
{
    public int version = 1;
    public int seed;
    public int server = 1;
    /// <summary>The map is size x size tiles.</summary>
    public int size;
    public List<MapCastle> castles = new List<MapCastle>();
    public List<MapSite> sites = new List<MapSite>();
    public List<Squad> squads = new List<Squad>();
    /// <summary>The castle's own defence lineup (separate from the campaign and the squads).</summary>
    public Squad castleDefence = new Squad();
    /// <summary>The one lineup the player may place on a Neutral-Building (a snapshot is taken when placed).</summary>
    public Squad buildingDefence = new Squad();
    /// <summary>Where the player's building lineup stands (site id; empty = nowhere).</summary>
    public string defendingAt = "";
    /// <summary>Building coin income has been paid up to this UTC tick.</summary>
    public long lastIncome;
    public List<March> marches = new List<March>();
    /// <summary>Bots marching on the player's castle; the fight happens when they arrive.</summary>
    public List<March> botMarches = new List<March>();
    /// <summary>The Hamsa scouting a target (one at a time).</summary>
    public ScoutTrip scout = new ScoutTrip();
    public List<DownHero> down = new List<DownHero>();
    /// <summary>Earned by beating Player-Castles; spent in the Honor shop (later).</summary>
    public int honor;
    /// <summary>Earned when your castle holds against an attack.</summary>
    public int defencePoints;
    /// <summary>Won raids on Coin, Food, Wood and Stone Points on a day (Caravans).</summary>
    public string depotDay = "";
    public int depotWins;
    /// <summary>Bot attacks have been simulated up to this UTC tick.</summary>
    public long lastSim;
    /// <summary>When the player first opened the World Map (UTC ticks), 0 before: no attacks until then.</summary>
    public long joined;
    /// <summary>The fire's losses have been taken up to this UTC tick.</summary>
    public long burnedTo;
}
