using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Talks to the World Map server (world-server/, run with "dotnet run"). Every call carries the UGS access token,
/// which the server checks against Unity's keys.
/// </summary>
public static class WorldServer
{
    // shortcut: this PC only (user decision 2026-12-13); becomes a setting when hosting is picked at step 5
    public const string Url = "http://localhost:5080";

    /// <summary>Asks the server who we are. Returns the player id it read from our token, or null (with a warning) when it can't.</summary>
    public static async Task<string> Me()
    {
        if (!Account.SignedIn) await Account.SignIn();
        if (!Account.SignedIn) return null;
        using var req = UnityWebRequest.Get(Url + "/me");
        req.SetRequestHeader("Authorization", "Bearer " + AuthenticationService.Instance.AccessToken);
        req.timeout = 5;
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"WorldServer: /me failed ({req.responseCode} {req.error})");
            return null;
        }
        return JsonUtility.FromJson<MeReply>(req.downloadHandler.text).playerId;
    }

    [System.Serializable] class MeReply { public string playerId; }
}
