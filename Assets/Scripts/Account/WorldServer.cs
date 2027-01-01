#nullable enable annotations   // its replies use T? for "no answer"
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Talks to the World Map server (world-server/, run with "dotnet run"). Every call carries the UGS access token,
/// which the server checks against Unity's keys.
/// </summary>
public static partial class WorldServer
{
    public static string Url => GameEnvironment.WorldServerUrl.Length > 0 ? GameEnvironment.WorldServerUrl
        : WorldServerSettings.Instance != null ? WorldServerSettings.Instance.BaseUrl
        : "http://localhost:5080";

    static int TimeoutSec => WorldServerSettings.Instance != null
        ? Mathf.Max(1, WorldServerSettings.Instance.timeoutSeconds)
        : 8;

    /// <summary>Asks the server who we are. Returns the player id it read from our token, or null (with a warning) when it can't.</summary>
    public static async Task<string> Me()
    {
        if (!Account.SignedIn) await Account.SignIn();
        if (!Account.SignedIn) return null;
        using var req = AuthGet("/me");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: /me failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<MeReply>(req.downloadHandler.text).playerId;
    }

    public static async Task<WalletReply?> GetWalletAsync()
    {
        if (!Account.SignedIn) await Account.SignIn();
        if (!Account.SignedIn) return null;
        using var req = AuthGet("/wallet");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.responseCode == 404 || req.responseCode == 204)
            return new WalletReply { coins = 0, gems = 0, seeded = false };
        if (req.result != UnityWebRequest.Result.Success && req.responseCode != 200)
        {
            Debug.LogWarning($"WorldServer: GET /wallet failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<WalletReply>(req.downloadHandler.text);
    }

    public static async Task<WalletReply?> BootstrapWalletAsync(int coins, int gems, int food = 0, int wood = 0, int stone = 0)
    {
        if (!Account.SignedIn) return null;
        using var req = AuthPost("/wallet/bootstrap", JsonUtility.ToJson(new WalletBootstrapBody { coins = coins, gems = gems, food = food, wood = wood, stone = stone }));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.responseCode == 409)
            return null;   // already seeded — caller should GET /wallet
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: bootstrap failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<WalletReply>(req.downloadHandler.text);
    }

    static UnityWebRequest AuthGet(string path)
    {
        var req = UnityWebRequest.Get(Url + path);
        req.SetRequestHeader("Authorization", "Bearer " + AuthenticationService.Instance.AccessToken);
        req.timeout = TimeoutSec;
        return req;
    }

    static UnityWebRequest AuthPost(string path, string json)
    {
        var req = new UnityWebRequest(Url + path, "POST");
        req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json));
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        req.SetRequestHeader("Authorization", "Bearer " + AuthenticationService.Instance.AccessToken);
        req.timeout = TimeoutSec;
        return req;
    }

    [System.Serializable]
    public struct WalletReply
    {
        public int coins;
        public int gems;
        public bool seeded;
        public int food, wood, stone;
        /// <summary>The server knows Food / Wood / Stone (an older one leaves them out: the game keeps its own).</summary>
        public bool resources;
    }

    public static async Task<HeroesReply?> GetHeroesAsync()
    {
        if (!Account.SignedIn) await Account.SignIn();
        if (!Account.SignedIn) return null;
        using var req = AuthGet("/heroes");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.responseCode == 404) return new HeroesReply { seeded = false };
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: GET /heroes failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<HeroesReply>(req.downloadHandler.text);
    }

    public static async Task BootstrapHeroesAsync(HeroesBootstrapBody body)
    {
        if (!Account.SignedIn) return;
        using var req = AuthPost("/heroes/bootstrap", JsonUtility.ToJson(body));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.responseCode == 409 || req.result != UnityWebRequest.Result.Success)
            Debug.LogWarning($"WorldServer: heroes bootstrap ({req.responseCode} {req.error})");
    }

    public static async Task<SkillsReply?> GetSkillsAsync()
    {
        if (!Account.SignedIn) await Account.SignIn();
        if (!Account.SignedIn) return null;
        using var req = AuthGet("/skills");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.responseCode == 404) return new SkillsReply { seeded = false };
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: GET /skills failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<SkillsReply>(req.downloadHandler.text);
    }

    public static async Task BootstrapSkillsAsync(SkillsBootstrapBody body)
    {
        if (!Account.SignedIn) return;
        using var req = AuthPost("/skills/bootstrap", JsonUtility.ToJson(body));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.responseCode == 409 || req.result != UnityWebRequest.Result.Success)
            Debug.LogWarning($"WorldServer: skills bootstrap ({req.responseCode} {req.error})");
    }

    /// <summary><c>GET /world/replay/{id}</c>: a kept fight's JSON (MatchRecord), or null.</summary>
    public static async Task<string> GetReplayAsync(string id)
    {
        if (!Account.SignedIn) return null;
        using var req = AuthGet("/world/replay/" + UnityWebRequest.EscapeURL(id));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        return req.result == UnityWebRequest.Result.Success ? req.downloadHandler.text : null;
    }

    public static async Task<ProgressReply?> GetProgressAsync()
    {
        if (!Account.SignedIn) await Account.SignIn();
        if (!Account.SignedIn) return null;
        using var req = AuthGet("/progress");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.responseCode == 404) return new ProgressReply { seeded = false };
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: GET /progress failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<ProgressReply>(req.downloadHandler.text);
    }

    public static async Task BootstrapProgressAsync(ProgressSnapWire body)
    {
        if (!Account.SignedIn) return;
        using var req = AuthPost("/progress/bootstrap", JsonUtility.ToJson(body));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.responseCode == 409 || req.result != UnityWebRequest.Result.Success)
            Debug.LogWarning($"WorldServer: progress bootstrap ({req.responseCode} {req.error})");
    }

    [System.Serializable]
    public class ProgressReply
    {
        public bool seeded;
        public int highestCleared;
        public int selectedLevel;
        public string stars;
        public string buildings;
        public string research;
        public string quests;
        public string profile;   // ProfileWire JSON (SaveSync.Profile); "{}" = never sent
    }

    [System.Serializable]
    public class ProgressSnapWire
    {
        public int highestCleared;
        public int selectedLevel;
        public string stars;
        public string buildings;
        public string research;
        public string quests;
        public string profile;
    }

    public static async Task<GachaSummonReply?> GachaSummonAsync(int pulls, int coinCost, int shrineLevel,
        string forcedHero, string forcedHeroShards, string forcedSkillShards)
    {
        if (!Account.SignedIn) return null;
        var body = new GachaSummonWire
        {
            pulls = pulls,
            coinCost = coinCost,
            shrineLevel = shrineLevel,
            forcedHero = forcedHero ?? "",
            forcedHeroShards = forcedHeroShards ?? "",
            forcedSkillShards = forcedSkillShards ?? ""
        };
        using var req = AuthPost("/gacha/summon", JsonUtility.ToJson(body));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();   // not blocking: the portal animation covers the wait
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: gacha summon failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<GachaSummonReply>(req.downloadHandler.text);
    }

    public static async Task<SkillsReply> BootstrapSkillLevelsAsync(List<SkillLevelWire> levels)
    {
        using var req = AuthPost("/skills/bootstrap-levels", JsonUtility.ToJson(new SkillLevelsBody { levels = levels }));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success) return null;
        return JsonUtility.FromJson<SkillsReply>(req.downloadHandler.text);
    }

    [System.Serializable] class SkillShardWire { public string skillId; public int count; }
    [System.Serializable] class SkillLevelsBody { public List<SkillLevelWire> levels; }

    [System.Serializable]
    public class SkillLevelWire
    {
        public string id;
        public int level;
    }

    [System.Serializable]
    public class SkillUpgradeReply
    {
        public string error;
        public SkillsReply skills;
        public WalletReply wallet;
    }

    [System.Serializable]
    public class HeroesReply
    {
        public bool seeded;
        public List<string> owned;
        public List<ItemCount> shards;
        public List<HeroProgressWire> progress;
    }

    [System.Serializable]
    public class HeroesBootstrapBody
    {
        public List<string> owned;
        public List<ItemCount> shards;
        public List<HeroProgressWire> progress;
    }

    [System.Serializable]
    public class HeroProgressWire
    {
        public string hero;
        public int level;
        public int xp;
        public int rarity;
    }

    [System.Serializable]
    public class SkillsReply
    {
        public bool seeded;
        public List<string> owned;
        public List<ItemCount> shards;
        public List<SkillLevelWire> levels;
        public bool levelsSeeded;
    }

    [System.Serializable]
    public class SkillsBootstrapBody
    {
        public List<string> owned;
        public List<ItemCount> shards;
        public List<SkillLevelWire> levels;
    }

    [System.Serializable]
    public class GachaSummonReply
    {
        public WalletReply wallet;
        public HeroesReply heroes;
        public SkillsReply skills;
        public GachaResultWire[] results;
    }

    [System.Serializable]
    public class GachaResultWire
    {
        public string kind;
        public string heroId;
        public string skillId;
        public int amount;
        public bool isNew;
        public bool duplicate;
    }

    [System.Serializable]
    class GachaSummonWire
    {
        public int pulls;
        public int coinCost;
        public int shrineLevel;
        public string forcedHero;
        public string forcedHeroShards;
        public string forcedSkillShards;
    }

    [System.Serializable] class HeroIdWire { public string heroId; }
    [System.Serializable] class HeroShardWire { public string heroId; public int count; }
    [System.Serializable] class HeroXpWire { public string heroId; public int amount; }

    /// <summary><c>GET /world/map</c>: the shard's map as the server holds it (the server generates it).</summary>
    public static async Task<WorldMapReply> GetWorldMapAsync()
    {
        if (!Account.SignedIn) return null;
        using var req = AuthGet("/world/map");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: GET /world/map failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<WorldMapReply>(req.downloadHandler.text);
    }

    /// <summary><c>POST /world/teleport</c>, paid on the server. Returns the server's error code, or null.</summary>
    public static async Task<string> TeleportAsync(int x, int y, int index)
    {
        if (!Account.SignedIn) return "not_signed_in";
        using var req = AuthPost("/world/teleport", JsonUtility.ToJson(new TeleportWire { x = x, y = y, index = index }));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result == UnityWebRequest.Result.Success) return null;
        return TryError(req.downloadHandler.text) ?? req.error ?? "failed";
    }

    [System.Serializable] class TeleportWire { public int x, y, index; }

    [System.Serializable] class ShopBuyWire { public int index; }

    [System.Serializable]
    public class ShopBuyReply
    {
        public int honor;
        public string shieldUntilUtc;
        public string heroId;
        public int shards;
        public int coins;
    }

    /// <summary><c>POST /world/shop/buy</c>: an Honor-shop item paid and given on the server.</summary>
    public static async Task<(ShopBuyReply reply, string error)> ShopBuyAsync(int index)
    {
        if (!Account.SignedIn) return (null, "not_signed_in");
        using var req = AuthPost("/world/shop/buy", JsonUtility.ToJson(new ShopBuyWire { index = index }));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success) return (null, TryError(req.downloadHandler.text) ?? req.error ?? "failed");
        return (JsonUtility.FromJson<ShopBuyReply>(req.downloadHandler.text), null);
    }

    /// <summary><c>POST /world/building/defend</c>: places the Building Defence lineup; returns the building's lineups or the error code.</summary>
    public static Task<(BuildingDefendersReply reply, string error)> BuildingDefendAsync(string buildingId, CastleDefenceWire[] lineup, int power) =>
        PostDefendersAsync("/world/building/defend", JsonUtility.ToJson(new BuildingDefendWire { buildingId = buildingId, lineup = lineup, power = power }));

    /// <summary><c>POST /world/building/remove</c>: takes a lineup off the alliance's building.</summary>
    public static Task<(BuildingDefendersReply reply, string error)> BuildingRemoveAsync(string buildingId, int index) =>
        PostDefendersAsync("/world/building/remove", JsonUtility.ToJson(new BuildingRemoveWire { buildingId = buildingId, index = index }));

    static async Task<(BuildingDefendersReply, string)> PostDefendersAsync(string path, string json)
    {
        if (!Account.SignedIn) return (null, "not_signed_in");
        using var req = AuthPost(path, json);
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success) return (null, TryError(req.downloadHandler.text) ?? req.error ?? "failed");
        return (JsonUtility.FromJson<BuildingDefendersReply>(req.downloadHandler.text), null);
    }

    [System.Serializable] public class BuildingDefendersReply { public BuildingDefenderWire[] defenders; }
    [System.Serializable] class BuildingDefendWire { public string buildingId; public CastleDefenceWire[] lineup; public int power; }
    [System.Serializable] class BuildingRemoveWire { public string buildingId; public int index; }
    [System.Serializable] class HealWire { public string hero; }

    /// <summary><c>POST /world/heal</c>: gems for every down hero (or just <paramref name="hero"/>), on the server. Returns the error code or null.</summary>
    public static async Task<string> HealAsync(string hero = null)
    {
        if (!Account.SignedIn) return "not_signed_in";
        using var req = AuthPost("/world/heal", hero == null ? "{}" : JsonUtility.ToJson(new HealWire { hero = hero }));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        return req.result == UnityWebRequest.Result.Success ? null : TryError(req.downloadHandler.text) ?? req.error ?? "failed";
    }

    /// <summary><c>POST /world/castle/douse</c>: the player put their castle's fire out (paid from the wallet already).</summary>
    public static async Task DouseAsync()
    {
        if (!Account.SignedIn) return;
        using var req = AuthPost("/world/castle/douse", "{}");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();   // a miss is sent again at the next map load
    }

    [System.Serializable]
    public class WorldMapReply
    {
        public string shardId;
        public CastleSyncEntry[] castles;
        public SiteSyncEntry[] sites;
        public BuildingSyncEntry[] buildings;
        public BossSyncEntry[] bosses;
    }

    /// <summary>Non-blocking world tick (yield while waiting so taps/UI stay responsive).</summary>
    public static async Task<WorldTickReply?> TickWorldAsync()
    {
        if (!Account.SignedIn) return null;
        using var req = AuthPost("/world/tick", "{}");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: POST /world/tick failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<WorldTickReply>(req.downloadHandler.text);
    }

    /// <summary><c>POST /world/scout</c>: another player's Castle Defence lineup as the server holds it (null if it failed).</summary>
    public static async Task<WorldScoutReply> ScoutAsync(string targetId)
    {
        if (!Account.SignedIn) return null;
        using var req = AuthPost("/world/scout", JsonUtility.ToJson(new WorldScoutBody { targetId = targetId }));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: POST /world/scout failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<WorldScoutReply>(req.downloadHandler.text);
    }

    [System.Serializable] public class WorldScoutBody { public string targetId; }
    [System.Serializable] public class WorldScoutUnitWire { public string hero; public int column, level, rarity, power; public string[] skills; }
    [System.Serializable] public class WorldScoutReply { public string name, tag; public WorldScoutUnitWire[] units; public WorldLootWire loot; }
    [System.Serializable] public class WorldLootWire { public int coins, food, wood, stone; }
    [System.Serializable] public class WorldNoticeWire { public string title, body, createdUtc, replayId; }

    public static async Task<(WorldMarchWire march, string error)> StartMarchAsync(WorldMarchStartBody body)
    {
        if (!Account.SignedIn) return (null, "not_signed_in");
        string json = JsonUtility.ToJson(body);
        Tracking.Event("march_send", ("target", (body.targetId ?? "").Split(':')[0]), ("squad", body.squad));
        using var req = AuthPost("/world/march/start", json);
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success)
        {
            var err = TryError(req.downloadHandler.text) ?? req.error ?? "failed";
            Debug.LogWarning($"WorldServer: POST /world/march/start ({req.responseCode}) {err}");
            return (null, err);
        }
        return (JsonUtility.FromJson<WorldMarchWire>(req.downloadHandler.text), null);
    }

    static string TryError(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        var e = JsonUtility.FromJson<ErrorWire>(json);
        return string.IsNullOrEmpty(e?.error) ? null : e.error;
    }

    [System.Serializable]
    public class WorldMarchStartBody
    {
        public int squad;
        public string targetId;
        public int fromX, fromY, toX, toY;
        public int townHallLevel = 1;
        public int squadPower;
        public int accountPower;
        public string allianceTag;
        public string joinedJson, rallyOf;
        public bool rally;
        public string[] heroes;
        public string heroesLoadout;
    }

    [System.Serializable]
    public class WorldMarchWire
    {
        public string id;
        public int squad;
        public string targetId;
        public int fromX, fromY, toX, toY;
        public string start, arrive, back;
        public bool fought, rally;
        public string[] heroes;
        public string joinedJson, rallyOf;
        /// <summary>The walk home in seconds; 0 = as long as the way out.</summary>
        public double returnSeconds;
    }

    [System.Serializable]
    public class WorldTickReply
    {
        public string serverTime;
        public WorldMarchWire[] marches;
        public WorldMarchEventWire[] events;
        public WorldCastleFightWire[] castleFights;
        public WorldPveFightWire[] pveFights;
        public WorldBuildingFightWire[] buildingFights;
        public WorldRallyFightWire[] rallyFights;
        public WorldOtherMarchWire[] others;
        public WorldNoticeWire[] notices;
        public InvasionWire invasion;
        public SiegeWire siege;
        public DragonWire dragon;
        public CaravansWire caravans;
    }

    /// <summary>used of perDay won raids on points (0 = no limit); load: a caravan's share of the loot, 0 = none are sent.</summary>
    [System.Serializable] public class CaravansWire { public int used, perDay; public float load; public CaravanWire[] list; }
    [System.Serializable]
    public class CaravanWire
    {
        public string id, name, tag, kind, startUtc, homeUtc;
        public int amount, fromX, fromY, toX, toY, guardPower, honor;
        public bool mine, ally;
    }

    [System.Serializable]
    public class WorldOtherMarchWire
    {
        public WorldMarchWire march;
        public string owner, ownerTag;
        public bool hostile;
    }

    [System.Serializable] public class WorldRallySquadWire { public string name; public bool me; public int power; public long damage; public string replayId; }
    [System.Serializable] public class WorldMarchIdBody { public string marchId; }
    [System.Serializable] public class WorldMarchOrderBody { public string marchId, targetId; }

    /// <summary>A camping squad's new order: march on to targetId from its camp, or "" = come home now. The march as it is now, or why not.</summary>
    public static async Task<(WorldMarchWire march, string error)> MarchOrderAsync(string marchId, string targetId)
    {
        var (sent, text) = await SendAsync("/world/march/order", JsonUtility.ToJson(new WorldMarchOrderBody { marchId = marchId, targetId = targetId ?? "" }));
        if (sent == Sent.Ok) return (JsonUtility.FromJson<WorldMarchWire>(text), null);
        return (null, sent == Sent.Offline ? "offline" : TryError(text) ?? "failed");
    }

    /// <summary><c>POST /world/march/cancel-rally</c>: null = called off, else the server's error code.</summary>
    public static async Task<string> CancelRallyAsync(string marchId)
    {
        var (sent, text) = await SendAsync("/world/march/cancel-rally", JsonUtility.ToJson(new WorldMarchIdBody { marchId = marchId }));
        return sent == Sent.Ok ? null : sent == Sent.Offline ? "offline" : TryError(text) ?? "failed";
    }

    [System.Serializable]
    public class WorldRallyFightWire
    {
        public string marchId;
        public string targetId;
        public bool resolvedOnServer;
        public bool noFight;
        public bool won;
        public string title;
        public string[] lines;
        public string[] damageLines;
        public WorldRallySquadWire[] squads;
        public long bossHp;
        public long bossMaxHp;
        public string respawnUntilUtc;
        public int coins;
        public int gems;
        public int shardCount;
        public string shardHeroId;
        public int xpPerHero;
        public string[] downHeroes;
        public RewardLineWire[] rewards;
    }

    [System.Serializable]
    public class WorldBuildingFightWire
    {
        public string replayId;
        public string marchId;
        public string targetId;
        public bool resolvedOnServer;
        public bool noFight;
        public bool won;
        public bool captured;
        public string title;
        public string[] lines;
        public int coins;
        public int gems;
        public int memberCoins;
        public int xpPerHero;
        public int lineupsLeft;
        public string ownerTag;
        public string shieldUntilUtc;
        public string lockUntilUtc;
        public string attackerTag;
        public bool playerBeat;
        public string[] downHeroes;
        public RewardLineWire[] rewards;
        public BuildingDefenderWire[] defenders;
    }

    [System.Serializable]
    public class BuildingDefenderWire
    {
        public string name;
        public string tag;
        public bool isPlayer;
        public bool stationed;
        public int power;
    }

    [System.Serializable]
    public class WorldPveFightWire
    {
        public string[] foes; public int foeLevel;   // a dig site's guards
        public DragonHit dragon;
        public string replayId;
        public string marchId;
        public string targetId;
        public string siteKind;
        public bool resolvedOnServer;
        public bool noFight;
        public bool won;
        public string title;
        public string[] lines;
        public int coins;
        public int gems;
        public int xpPerHero;
        public string shardHeroId;
        public int shardCount;
        public int siteSpawn;
        public string respawnUntilUtc;
        public string[] downHeroes;
        public RewardLineWire[] rewards;
    }

    [System.Serializable]
    public class WorldMarchEventWire
    {
        public string kind;
        public string marchId;
        public string targetId;
        public int squad;
        public WorldCastleFightWire castleFight;
    }

    [System.Serializable]
    public class WorldCastleFightWire
    {
        public string replayId;
        public string marchId;
        public string targetId;
        public bool resolvedOnServer;
        public bool noFight;
        public bool won;
        public string title;
        public string[] lines;
        public int coins;
        public int honor;
        public int xpPerHero;
        public string[] downHeroes;
        public bool targetTeleported;
        public int targetX;
        public int targetY;
        public RewardLineWire[] rewards;
    }

    [System.Serializable]
    public class RewardLineWire
    {
        public string kind;
        public int amount;
        public string heroId;
    }

    [System.Serializable]
    public class SiteSyncEntry
    {
        public string id;
        public int kind;
        public string name;
        public int level;
        public int x;
        public int y;
        public string look;
        public int spawn;
        public string respawnUntilUtc;
    }

    [System.Serializable]
    public class BossSyncEntry
    {
        public string id;
        public string name;
        public int level;
        public int x;
        public int y;
        public string look;
        public int spawn;
        public long hp;
        public long maxHp;
        public string leaveUntilUtc;
        public string respawnUntilUtc;
    }

    [System.Serializable]
    public class BuildingSyncEntry
    {
        public string id;
        public string name;
        public int size;
        public int x;
        public int y;
        public string ownerTag;
        public string shieldUntilUtc;
        public string lockUntilUtc;
        public string attackerTag;
        public bool playerBeat;
        public string defendersJson;
    }

    [System.Serializable]
    public class CastleSyncEntry
    {
        public string id;
        public string name;
        public int power;
        public int x;
        public int y;
        public string tag;
        public string shieldUntilUtc;
        public string hitsJson, dousedUtc;
        public bool isPlayer;
        public string avatar;
        /// <summary>Another real player's castle (id "u:" + their player id).</summary>
        public bool realPlayer;
        public int honor;
        /// <summary>Their Player card (level, Town Hall, most used heroes...) as JSON; empty for bots.</summary>
        public string cardJson;
    }

    [System.Serializable]
    public class CastleProfileWire
    {
        public string name, avatar, tag;
        public int power;
        public CastleDefenceWire[] defence;
        public PlayerCardInfo card;
    }

    [System.Serializable] public class CastleDefenceWire { public string hero; public string[] equipped; public int x = -1, y = -1; }

    /// <summary><c>POST /world/castle/profile</c>: how other players see the castle, and its defence lineup.</summary>
    public static async Task<string> PushCastleProfileAsync(CastleProfileWire body)
    {
        if (!Account.SignedIn) return "not_signed_in";
        using var req = AuthPost("/world/castle/profile", JsonUtility.ToJson(body));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result == UnityWebRequest.Result.Success) return null;
        var err = TryError(req.downloadHandler.text) ?? req.error ?? "failed";
        Debug.LogWarning($"WorldServer: castle profile refused ({err})");
        return err;
    }

    [System.Serializable] class ErrorWire { public string error; }

    public static async Task<ShardChatFeedWire?> GetShardChatAsync(string shardId, string channel, string allianceTag, long sinceId)
    {
        if (!Account.SignedIn) return null;
        string q = $"/world/chat?shardId={UnityWebRequest.EscapeURL(shardId ?? "dev-1")}&channel={UnityWebRequest.EscapeURL(channel ?? "global")}&sinceId={sinceId}";
        if (!string.IsNullOrEmpty(allianceTag))
            q += $"&allianceTag={UnityWebRequest.EscapeURL(allianceTag)}";
        using var req = AuthGet(q);
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: GET /world/chat failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<ShardChatFeedWire>(req.downloadHandler.text);
    }

    public static async Task<ShardChatMessageWire?> SendShardChatAsync(string shardId, string channel, string allianceTag, string senderName, string text)
    {
        if (!Account.SignedIn) return null;
        var body = new ShardChatSendBody
        {
            shardId = shardId,
            channel = channel,
            allianceTag = allianceTag ?? "",
            senderName = senderName,
            text = text,
        };
        using var req = AuthPost("/world/chat/send", JsonUtility.ToJson(body));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: POST /world/chat/send failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<ShardChatMessageWire>(req.downloadHandler.text);
    }

    /// <summary>The 7-day beginner login (RetentionPlan step 4): how far the player is.</summary>
    public static async Task<BeginnerStateWire?> GetBeginnerAsync()
    {
        if (!Account.SignedIn) return null;
        using var req = AuthGet($"/rewards/beginner?tzMinutes={TzMinutes}");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success) { Debug.LogWarning($"WorldServer: GET /rewards/beginner failed ({req.responseCode} {req.error})"); return null; }
        return JsonUtility.FromJson<BeginnerStateWire>(req.downloadHandler.text);
    }

    /// <summary>Claims today's beginner gift: the server pays it (reply shaped like a summon).</summary>
    public static async Task<(BeginnerClaimWire? reply, string? error)> ClaimBeginnerAsync()
    {
        if (!Account.SignedIn) return (null, "offline");
        using var req = AuthPost("/rewards/beginner", $"{{\"day\":0,\"tzMinutes\":{TzMinutes}}}");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success) return (null, req.downloadHandler?.text ?? req.error ?? "failed");
        return (JsonUtility.FromJson<BeginnerClaimWire>(req.downloadHandler.text), null);
    }

    [System.Serializable]
    public class BeginnerStateWire
    {
        public int claimed, days;
        public bool canClaim, done;
        public string[] rewardIds;
        public ServerRewardCatalogEntry[] rewards;   // the days' catalog entries (shown even if the game's catalog copy lacks them)
    }

    [System.Serializable]
    public class BeginnerClaimWire
    {
        public GachaSummonReply claim;
        public BeginnerStateWire state;
    }

    /// <summary>The idle chest (RetentionPlan step 2): how full it is.</summary>
    public static async Task<IdleStateWire?> GetIdleAsync()
    {
        if (!Account.SignedIn) return null;
        using var req = AuthGet("/idle");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success) { Debug.LogWarning($"WorldServer: GET /idle failed ({req.responseCode} {req.error})"); return null; }
        return JsonUtility.FromJson<IdleStateWire>(req.downloadHandler.text);
    }

    /// <summary>Opens the idle chest: the server pays it. error = "too_soon" when it has barely started filling.</summary>
    public static async Task<(IdleClaimWire? reply, string? error)> ClaimIdleAsync()
    {
        if (!Account.SignedIn) return (null, "offline");
        using var req = AuthPost("/idle/claim", "{}");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success)
        {
            string err = req.downloadHandler?.text ?? "";
            return (null, err.Contains("too_soon") ? "too_soon" : err.Contains("claimed") ? "claimed" : (req.error ?? "failed"));
        }
        return (JsonUtility.FromJson<IdleClaimWire>(req.downloadHandler.text), null);
    }

    [System.Serializable]
    public class IdleRewardsWire { public int coins, gems, food, wood, stone; }

    [System.Serializable]
    public class IdleStateWire
    {
        public double hours, capHours;
        public bool full;
        public IdleRewardsWire rewards;
        public string since;
    }

    [System.Serializable]
    public class IdleClaimWire
    {
        public IdleStateWire paid, next;
        public WalletReply wallet;
    }

    /// <summary>The player's private messages (sent and received) after sinceId; 0 = the newest ones.</summary>
    public static async Task<PrivateChatFeedWire?> GetPrivateChatAsync(long sinceId)
    {
        if (!Account.SignedIn) return null;
        using var req = AuthGet($"/world/dm?sinceId={sinceId}");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: GET /world/dm failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<PrivateChatFeedWire>(req.downloadHandler.text);
    }

    public static async Task<PrivateChatMessageWire?> SendPrivateChatAsync(string toPlayerId, string senderName, string text)
    {
        if (!Account.SignedIn) return null;
        using var req = AuthPost("/world/dm/send", JsonUtility.ToJson(new PrivateChatSendBody { to = toPlayerId, senderName = senderName, text = text }));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: POST /world/dm/send failed ({req.responseCode} {req.error} {req.downloadHandler?.text})");
            return null;
        }
        return JsonUtility.FromJson<PrivateChatMessageWire>(req.downloadHandler.text);
    }

    [System.Serializable]
    public class PrivateChatFeedWire
    {
        public PrivateChatMessageWire[] messages;
    }

    [System.Serializable]
    public class PrivateChatMessageWire
    {
        public long id;
        public string fromId;
        public string toId;
        public string fromName;
        public string toName;
        public string text;
        public string createdUtc;
    }

    [System.Serializable]
    class PrivateChatSendBody
    {
        public string to;
        public string senderName;
        public string text;
    }

    [System.Serializable]
    public class ShardChatFeedWire
    {
        public ShardChatMessageWire[] messages;
    }

    [System.Serializable]
    public class ShardChatMessageWire
    {
        public long id;
        public string playerId;
        public string senderName;
        public string text;
        public string createdUtc;
    }

    [System.Serializable]
    class ShardChatSendBody
    {
        public string shardId;
        public string channel;
        public string allianceTag;
        public string senderName;
        public string text;
    }

    public static async Task<WorldShardReply?> GetWorldShardAsync()
    {
        if (!Account.SignedIn) await Account.SignIn();
        if (!Account.SignedIn) return null;
        using var req = AuthGet("/world/shard");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: GET /world/shard failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<WorldShardReply>(req.downloadHandler.text);
    }

    [System.Serializable]
    public class WorldShardReply
    {
        public string shardId;
        public string kingdom;   // "Kingdom 2"
        public string serverTime;
        public string playerId;
        public bool online;
        public WorldShardCastleWire castle;
        public DownHeroWire[] down;
    }

    [System.Serializable] public class DownHeroWire { public string hero; public string untilUtc; }

    [System.Serializable]
    public class WorldShardCastleWire
    {
        public int honor;
        public int defencePoints;
        public int x;
        public int y;
        public string shieldUntilUtc;
        public string hitsJson, dousedUtc;
    }

    [System.Serializable] class MeReply { public string playerId; }
    [System.Serializable] class WalletBootstrapBody { public int coins; public int gems; public int food, wood, stone; }
    [System.Serializable] class WalletChangeBody { public string kind; public int amount; public string reason; }
}