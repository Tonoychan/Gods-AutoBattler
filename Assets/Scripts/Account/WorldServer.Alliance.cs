using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Step 6.1: the alliance endpoints (world-server WorldAllianceService). Errors come back as sentences for the player.</summary>
public static partial class WorldServer
{

    [System.Serializable] public class AllianceMemberWire { public string id, name, hero, lastSeenUtc; public int rank, power, weeklyPoints; }
    [System.Serializable]
    public class AllianceWire
    {
        public string id, name, tag, motto, notice;
        public int emblem, color, level, xp, minPower, memberCount, totalPower;
        public bool approval;
        public AllianceMemberWire[] members, applicants;
        public HelpRequest[] requests;          // step 6.2: only on the player's own alliance
        public int[] held;                       // Neutral-Buildings it holds, by size (own alliance only)
        public ShardRequest[] shardRequests;
        // steps 6.3-6.5: shared state on the player's own alliance; ranking totals on every alliance
        public AllianceQuest[] quests;
        public string questWeek;
        public AllianceBoss boss;
        public AllianceResearchLevel[] research;
        public int expeditionStage, expeditionWins;
        public AllianceWar war;
        public LoanOffer[] loans;
        public long bossDamageTotal;
        public int warWins, warLosses;
    }
    /// <summary>The player's part (LocalAllianceService.State fields of the same names).</summary>
    [System.Serializable] public class AllianceMeWire
    {
        public int coins, bossAttacks, lendUses, borrowsToday, researchToday, warAttacks;
        public string checkInDay, questClaimWeek, shopDay, expeditionDay, bossDay, lent, lendDay, borrowDay, researchDay;
        public int[] questClaimed;
        public AllianceShopItem[] shop;
        public AllianceGift[] gifts;
        public AllianceTieWire[] ties;
    }
    /// <summary>"quests", "boss", "expedition" or "war" the player began with another alliance; text says which.</summary>
    [System.Serializable] public class AllianceTieWire { public string activity, text; }
    [System.Serializable] public class AllianceRewardWire { public string kind, item; public int amount; }
    [System.Serializable] public class AllianceStateWire { public AllianceWire mine; public AllianceMeWire me; public AllianceRewardWire reward; public int rank, helpsLeft; public double joinCooldown, shardRequestCooldown, donateCooldown; public string pending; }
    [System.Serializable] public class AllianceBrowseWire { public AllianceWire[] alliances; }
    [System.Serializable] class AllianceErrorWire { public string error; public AllianceStateWire state; }
    [System.Serializable] public class AllianceCreateBody { public string name, tag, notice; public int emblem, color, minPower; public bool approval; }
    [System.Serializable] public class AllianceSettingsBody { public string notice; public int emblem, color, minPower; public bool approval; }
    [System.Serializable] public class AlliancePlayerBody { public string playerId, allianceId; }
    [System.Serializable] public class AllianceHelpAskBody { public string kind, target, label; public int maxHelps; }
    [System.Serializable] public class AllianceShardAskBody { public string item; public bool skill; }
    [System.Serializable] public class AllianceRequestBody { public string id; }
    [System.Serializable] public class AllianceAmountBody { public string id; public int index, coins; }
    /// <summary>heroes: who fought (the lineup), for their Hero XP on the server.</summary>
    [System.Serializable] public class AllianceFightBody { public long damage; public bool won; public int stars; public string id; public string[] heroes; }

    public static async Task<AllianceStateWire> GetAllianceAsync() => await GetJson<AllianceStateWire>("/alliance");
    public static async Task<AllianceBrowseWire> BrowseAlliancesAsync() => await GetJson<AllianceBrowseWire>("/alliance/browse");

    static async Task<T> GetJson<T>(string path) where T : class
    {
        if (!Account.SignedIn) return null;
        using var req = AuthGet(path);
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: GET {path} failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<T>(req.downloadHandler.text);
    }

    /// <summary>
    /// One alliance action, awaited in the background (the blocking version froze the game on every tap): the
    /// player's alliance state after it, and the refusal sentence or "offline" when the server didn't answer.
    /// </summary>
    public static async Task<(AllianceStateWire state, string error)> AllianceCallAsync(string path, object body)
    {
        if (!Account.SignedIn) return (null, "offline");
        using var req = AuthPost(path, body == null ? "{}" : JsonUtility.ToJson(body));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        long status = req.responseCode;
        string text = req.downloadHandler?.text ?? "";
        if (status == 400 && text.Length > 0)
        {
            var e = JsonUtility.FromJson<AllianceErrorWire>(text);
            return (e.state, string.IsNullOrEmpty(e.error) ? "Refused" : e.error);
        }
        if (status < 200 || status >= 300)
        {
            Debug.LogWarning($"WorldServer: POST {path} failed ({status} {req.error})");
            return (null, "offline");
        }
        return (JsonUtility.FromJson<AllianceStateWire>(text), null);
    }

    /// <summary>An alliance action nobody waits for (closing a finished help request during a poll).</summary>
    /// <summary>Debug "Reset all game data": the server (development builds) forgets this player too. Null when done.</summary>

    /// <summary>The same without blocking (sign-in): null when done, else why not.</summary>
    public static async Task<string> ResetMyServerDataAsync()
    {
        if (!Account.SignedIn) return "offline";
        using var req = AuthPost("/debug/reset-me", "{}");
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result == UnityWebRequest.Result.Success) return null;
        Debug.LogWarning($"WorldServer: POST /debug/reset-me failed ({req.responseCode} {req.error})");
        return "offline";
    }

    public static async Task AllianceActionAsync(string path, object body)
    {
        if (!Account.SignedIn) return;
        using var req = AuthPost(path, body == null ? "{}" : JsonUtility.ToJson(body));
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success && req.responseCode != 400)
            Debug.LogWarning($"WorldServer: POST {path} failed ({req.responseCode} {req.error})");
    }
}
