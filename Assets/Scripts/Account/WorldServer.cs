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

    public static async Task<WalletReply?> BootstrapWalletAsync(int coins, int gems)
    {
        if (!Account.SignedIn) return null;
        using var req = AuthPost("/wallet/bootstrap", JsonUtility.ToJson(new WalletBootstrapBody { coins = coins, gems = gems }));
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

    /// <summary>Server must accept the spend. Blocks the calling thread briefly.</summary>
    public static WalletReply? SpendWallet(string kind, int amount, string reason)
    {
        using var req = AuthPost("/wallet/spend", JsonUtility.ToJson(new WalletChangeBody { kind = kind, amount = amount, reason = reason ?? "" }));
        var op = req.SendWebRequest();
        while (!op.isDone) { }
        if (req.result != UnityWebRequest.Result.Success)
        {
            if (req.responseCode == 409) return null;
            Debug.LogWarning($"WorldServer: spend failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<WalletReply>(req.downloadHandler.text);
    }

    public static WalletReply? GrantWallet(string kind, int amount, string reason)
    {
        using var req = AuthPost("/wallet/grant", JsonUtility.ToJson(new WalletChangeBody { kind = kind, amount = amount, reason = reason ?? "" }));
        var op = req.SendWebRequest();
        while (!op.isDone) { }
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: grant failed ({req.responseCode} {req.error})");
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

    public static HeroesReply? HeroGrant(string heroId) =>
        PostHeroes("/heroes/grant", JsonUtility.ToJson(new HeroIdWire { heroId = heroId }));

    public static HeroesReply? HeroGrantShards(string heroId, int count) =>
        PostHeroes("/heroes/grant-shards", JsonUtility.ToJson(new HeroShardWire { heroId = heroId, count = count }));

    public static HeroesReply? HeroSpendShards(string heroId, int count) =>
        PostHeroes("/heroes/spend-shards", JsonUtility.ToJson(new HeroShardWire { heroId = heroId, count = count }));

    public static HeroesReply? HeroCombine(string heroId) =>
        PostHeroes("/heroes/combine", JsonUtility.ToJson(new HeroIdWire { heroId = heroId }));

    public static HeroesReply? HeroAddXp(string heroId, int amount) =>
        PostHeroes("/heroes/add-xp", JsonUtility.ToJson(new HeroXpWire { heroId = heroId, amount = amount }));

    public static HeroesReply? HeroStarUp(string heroId) =>
        PostHeroes("/heroes/star-up", JsonUtility.ToJson(new HeroIdWire { heroId = heroId }));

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

    /// <summary>Server spends coins, rolls, and applies rewards. Returns null when offline or the call fails.</summary>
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

    public static ProgressReply? PushProgress(ProgressSnapWire body)
    {
        if (!Account.SignedIn) return null;
        using var req = AuthPost("/progress/push", JsonUtility.ToJson(body));
        var op = req.SendWebRequest();
        while (!op.isDone) { }
        if (req.result != UnityWebRequest.Result.Success) return null;
        return JsonUtility.FromJson<ProgressReply>(req.downloadHandler.text);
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
    }

    public static GachaSummonReply? GachaSummon(int pulls, int coinCost, int shrineLevel,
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
        while (!op.isDone) { }
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: gacha summon failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<GachaSummonReply>(req.downloadHandler.text);
    }

    public static SkillsReply? SkillGrant(string skillId) =>
        PostSkills("/skills/grant", JsonUtility.ToJson(new SkillShardWire { skillId = skillId }));

    public static SkillsReply? SkillGrantShards(string skillId, int count) =>
        PostSkills("/skills/grant-shards", JsonUtility.ToJson(new SkillShardWire { skillId = skillId, count = count }));

    public static SkillsReply? SkillSpendShards(string skillId, int count) =>
        PostSkills("/skills/spend-shards", JsonUtility.ToJson(new SkillShardWire { skillId = skillId, count = count }));

    /// <summary>The server pays the shards and coins and raises the level. Null when unreachable; a refusal comes back
    /// with an error and the server's skills and wallet (the truth to apply).</summary>
    public static SkillUpgradeReply SkillUpgrade(string skillId)
    {
        using var req = AuthPost("/skills/upgrade", JsonUtility.ToJson(new SkillShardWire { skillId = skillId }));
        var op = req.SendWebRequest();
        while (!op.isDone) { }
        if (req.responseCode != 200 && req.responseCode != 409) return null;
        return JsonUtility.FromJson<SkillUpgradeReply>(req.downloadHandler.text);
    }

    public static async Task<SkillsReply> BootstrapSkillLevelsAsync(List<SkillLevelWire> levels)
    {
        using var req = AuthPost("/skills/bootstrap-levels", JsonUtility.ToJson(new SkillLevelsBody { levels = levels }));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success) return null;
        return JsonUtility.FromJson<SkillsReply>(req.downloadHandler.text);
    }

    static SkillsReply PostSkills(string path, string json)
    {
        using var req = AuthPost(path, json);
        var op = req.SendWebRequest();
        while (!op.isDone) { }
        if (req.responseCode == 409 || req.result != UnityWebRequest.Result.Success)
            return null;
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

    static HeroesReply? PostHeroes(string path, string json)
    {
        using var req = AuthPost(path, json);
        var op = req.SendWebRequest();
        while (!op.isDone) { }
        if (req.responseCode == 409 || req.result != UnityWebRequest.Result.Success)
            return null;
        return JsonUtility.FromJson<HeroesReply>(req.downloadHandler.text);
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
    public static string Teleport(int x, int y, int index)
    {
        if (!Account.SignedIn) return "not_signed_in";
        using var req = AuthPost("/world/teleport", JsonUtility.ToJson(new TeleportWire { x = x, y = y, index = index }));
        var op = req.SendWebRequest();
        while (!op.isDone) { }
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
    public static (ShopBuyReply reply, string error) ShopBuy(int index)
    {
        if (!Account.SignedIn) return (null, "not_signed_in");
        using var req = AuthPost("/world/shop/buy", JsonUtility.ToJson(new ShopBuyWire { index = index }));
        var op = req.SendWebRequest();
        while (!op.isDone) { }
        if (req.result != UnityWebRequest.Result.Success) return (null, TryError(req.downloadHandler.text) ?? req.error ?? "failed");
        return (JsonUtility.FromJson<ShopBuyReply>(req.downloadHandler.text), null);
    }

    /// <summary><c>POST /world/building/defend</c>: places the Building Defence lineup; returns the building's lineups or the error code.</summary>
    public static (BuildingDefendersReply reply, string error) BuildingDefend(string buildingId, CastleDefenceWire[] lineup, int power) =>
        PostDefenders("/world/building/defend", JsonUtility.ToJson(new BuildingDefendWire { buildingId = buildingId, lineup = lineup, power = power }));

    /// <summary><c>POST /world/building/remove</c>: takes a lineup off the alliance's building.</summary>
    public static (BuildingDefendersReply reply, string error) BuildingRemove(string buildingId, int index) =>
        PostDefenders("/world/building/remove", JsonUtility.ToJson(new BuildingRemoveWire { buildingId = buildingId, index = index }));

    static (BuildingDefendersReply, string) PostDefenders(string path, string json)
    {
        if (!Account.SignedIn) return (null, "not_signed_in");
        using var req = AuthPost(path, json);
        var op = req.SendWebRequest();
        while (!op.isDone) { }
        if (req.result != UnityWebRequest.Result.Success) return (null, TryError(req.downloadHandler.text) ?? req.error ?? "failed");
        return (JsonUtility.FromJson<BuildingDefendersReply>(req.downloadHandler.text), null);
    }

    [System.Serializable] public class BuildingDefendersReply { public BuildingDefenderWire[] defenders; }
    [System.Serializable] class BuildingDefendWire { public string buildingId; public CastleDefenceWire[] lineup; public int power; }
    [System.Serializable] class BuildingRemoveWire { public string buildingId; public int index; }
    [System.Serializable] class HealWire { public string hero; }

    /// <summary><c>POST /world/heal</c>: gems for every down hero (or just <paramref name="hero"/>), on the server. Returns the error code or null.</summary>
    public static string Heal(string hero = null)
    {
        if (!Account.SignedIn) return "not_signed_in";
        using var req = AuthPost("/world/heal", hero == null ? "{}" : JsonUtility.ToJson(new HealWire { hero = hero }));
        var op = req.SendWebRequest();
        while (!op.isDone) { }
        return req.result == UnityWebRequest.Result.Success ? null : TryError(req.downloadHandler.text) ?? req.error ?? "failed";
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
    [System.Serializable] public class WorldScoutReply { public string name, tag; public WorldScoutUnitWire[] units; }
    [System.Serializable] public class WorldNoticeWire { public string title, body, createdUtc; }

    public static (WorldMarchWire march, string error) StartMarch(WorldMarchStartBody body)
    {
        if (!Account.SignedIn) return (null, "not_signed_in");
        string json = JsonUtility.ToJson(body);
        using var req = AuthPost("/world/march/start", json);
        var op = req.SendWebRequest();
        while (!op.isDone) { }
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
        public string joinedJson;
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
        public string joinedJson;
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
    }

    [System.Serializable]
    public class WorldOtherMarchWire
    {
        public WorldMarchWire march;
        public string owner, ownerTag;
        public bool hostile;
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
        public string hitsJson;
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

    [System.Serializable] public class CastleDefenceWire { public string hero; public string[] equipped; }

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

    public static ShardChatFeedWire? GetShardChat(string shardId, string channel, string allianceTag, long sinceId)
    {
        if (!Account.SignedIn) return null;
        string q = $"/world/chat?shardId={UnityWebRequest.EscapeURL(shardId ?? "dev-1")}&channel={UnityWebRequest.EscapeURL(channel ?? "global")}&sinceId={sinceId}";
        if (!string.IsNullOrEmpty(allianceTag))
            q += $"&allianceTag={UnityWebRequest.EscapeURL(allianceTag)}";
        using var req = AuthGet(q);
        var op = req.SendWebRequest();
        while (!op.isDone) { }
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: GET /world/chat failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<ShardChatFeedWire>(req.downloadHandler.text);
    }

    public static ShardChatMessageWire? SendShardChat(string shardId, string channel, string allianceTag, string senderName, string text)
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
        while (!op.isDone) { }
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: POST /world/chat/send failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<ShardChatMessageWire>(req.downloadHandler.text);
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
    }

    [System.Serializable] class MeReply { public string playerId; }
    [System.Serializable] class WalletBootstrapBody { public int coins; public int gems; }
    [System.Serializable] class WalletChangeBody { public string kind; public int amount; public string reason; }
}