using System;
using System.Collections.Generic;

/// <summary>What stands on a World Map tile (besides Player-Castles).</summary>
public enum SiteKind { Beast, CoinPoint, Building }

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
}
