using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Step 6.1: the alliance endpoints (world-server WorldAllianceService). Errors come back as sentences for the player.</summary>
public static partial class WorldServer
{
    static readonly System.Net.Http.HttpClient Http = new System.Net.Http.HttpClient();

    [System.Serializable] public class AllianceMemberWire { public string id, name, hero, lastSeenUtc; public int rank, power, weeklyPoints; }
    [System.Serializable]
    public class AllianceWire
    {
        public string id, name, tag, motto, notice;
        public int emblem, color, level, xp, minPower, memberCount, totalPower;
        public bool approval;
        public AllianceMemberWire[] members, applicants;
        public HelpRequest[] requests;          // step 6.2: only on the player's own alliance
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
        public int coins, bossAttacks, lendUses, borrowsToday, warAttacks;
        public string checkInDay, questClaimWeek, shopDay, expeditionDay, bossDay, lent, lendDay, borrowDay;
        public int[] questClaimed;
        public AllianceShopItem[] shop;
        public AllianceGift[] gifts;
    }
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
    [System.Serializable] public class AllianceFightBody { public long damage; public bool won; public int stars; public string id; }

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
    /// One alliance action, waited for (a tap the player expects an answer to, like <see cref="StartMarch"/>).
    /// Returns the player's alliance state after it, and the refusal sentence or "offline" when the server didn't answer.
    /// </summary>
    public static (AllianceStateWire state, string error) AllianceAction(string path, object body)
    {
        if (!Account.SignedIn) return (null, "offline");
        string url = Url + path, json = body == null ? "{}" : JsonUtility.ToJson(body), token = AuthenticationService.Instance.AccessToken;
        int status;
        string text;
        try
        {
            // HttpClient on a worker thread: spinning on a UnityWebRequest stalled whenever another request was in flight
            (status, text) = Task.Run(async () =>
            {
                using var cts = new System.Threading.CancellationTokenSource(System.TimeSpan.FromSeconds(TimeoutSec));
                using var msg = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, url)
                    { Content = new System.Net.Http.StringContent(json, System.Text.Encoding.UTF8, "application/json") };
                msg.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
                using var res = await Http.SendAsync(msg, cts.Token).ConfigureAwait(false);
                return ((int)res.StatusCode, await res.Content.ReadAsStringAsync().ConfigureAwait(false));
            }).GetAwaiter().GetResult();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"WorldServer: POST {path} failed ({e.GetBaseException().Message})");
            return (null, "offline");
        }
        if (status == 400 && text.Length > 0)
        {
            var e = JsonUtility.FromJson<AllianceErrorWire>(text);
            return (e.state, string.IsNullOrEmpty(e.error) ? "Refused" : e.error);
        }
        if (status < 200 || status >= 300)
        {
            Debug.LogWarning($"WorldServer: POST {path} failed ({status})");
            return (null, "offline");
        }
        return (JsonUtility.FromJson<AllianceStateWire>(text), null);
    }

    /// <summary>An alliance action nobody waits for (closing a finished help request during a poll).</summary>
    /// <summary>Debug "Reset all game data": the server (development builds) forgets this player too. Null when done.</summary>
    public static string ResetMyServerData() => AllianceAction("/debug/reset-me", null).error;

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
