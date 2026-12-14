using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Step 6.1: the alliance endpoints (world-server WorldAllianceService). Errors come back as sentences for the player.</summary>
public static partial class WorldServer
{
    [System.Serializable] public class AllianceMemberWire { public string id, name, hero, lastSeenUtc; public int rank, power; }
    [System.Serializable]
    public class AllianceWire
    {
        public string id, name, tag, motto, notice;
        public int emblem, color, level, xp, minPower, memberCount, totalPower;
        public bool approval;
        public AllianceMemberWire[] members, applicants;
    }
    [System.Serializable] public class AllianceStateWire { public AllianceWire mine; public int rank; public double joinCooldown; public string pending; }
    [System.Serializable] public class AllianceBrowseWire { public AllianceWire[] alliances; }
    [System.Serializable] class AllianceErrorWire { public string error; public AllianceStateWire state; }
    [System.Serializable] public class AllianceCreateBody { public string name, tag, notice; public int emblem, color, minPower; public bool approval; }
    [System.Serializable] public class AllianceSettingsBody { public string notice; public int emblem, color, minPower; public bool approval; }
    [System.Serializable] public class AlliancePlayerBody { public string playerId, allianceId; }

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
        using var req = AuthPost(path, body == null ? "{}" : JsonUtility.ToJson(body));
        var op = req.SendWebRequest();
        while (!op.isDone) { }
        string text = req.downloadHandler?.text ?? "";
        if (req.responseCode == 400 && text.Length > 0)
        {
            var e = JsonUtility.FromJson<AllianceErrorWire>(text);
            return (e.state, string.IsNullOrEmpty(e.error) ? "Refused" : e.error);
        }
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: POST {path} failed ({req.responseCode} {req.error})");
            return (null, "offline");
        }
        return (JsonUtility.FromJson<AllianceStateWire>(text), null);
    }
}
