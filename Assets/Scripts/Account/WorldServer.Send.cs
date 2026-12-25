using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Sending a change the device has already made, without blocking the game: the server either accepts it (its reply
/// is the truth), refuses it (the device and the server disagree: SaveSync shows the error popup), or can't be reached
/// (the change stays queued for later).
/// </summary>
public static partial class WorldServer
{
    public enum Sent { Ok, Refused, Offline }

    public static async Task<(Sent sent, string text)> SendAsync(string path, string json)
    {
        if (!Account.SignedIn) return (Sent.Offline, null);
        using var req = AuthPost(path, json);
        var op = req.SendWebRequest();
        while (!op.isDone) await Task.Yield();
        long code = req.responseCode;
        if (code == 200) return (Sent.Ok, req.downloadHandler.text);
        // 400 / 409 / 422: the server read the change and said no. Anything else (no connection, 401 old token,
        // 404 player not set up yet, 5xx) is not an answer about the change, so it is tried again later.
        if (code == 400 || code == 409 || code == 422)
        {
            Debug.LogWarning($"WorldServer: {path} refused ({code} {req.downloadHandler.text})");
            return (Sent.Refused, req.downloadHandler.text);
        }
        Debug.LogWarning($"WorldServer: {path} not sent ({code} {req.error})");
        return (Sent.Offline, null);
    }

    public static Task<(Sent sent, string text)> WalletChangeAsync(bool grant, string kind, int amount, string reason) =>
        SendAsync(grant ? "/wallet/grant" : "/wallet/spend",
            JsonUtility.ToJson(new WalletChangeBody { kind = kind, amount = amount, reason = reason ?? "" }));

    public static Task<(Sent sent, string text)> HeroOpAsync(string op, string heroId, int amount) => op switch
    {
        "grant" => SendAsync("/heroes/grant", JsonUtility.ToJson(new HeroIdWire { heroId = heroId })),
        "grant_shards" => SendAsync("/heroes/grant-shards", JsonUtility.ToJson(new HeroShardWire { heroId = heroId, count = amount })),
        "spend_shards" => SendAsync("/heroes/spend-shards", JsonUtility.ToJson(new HeroShardWire { heroId = heroId, count = amount })),
        "combine" => SendAsync("/heroes/combine", JsonUtility.ToJson(new HeroIdWire { heroId = heroId })),
        "add_xp" => SendAsync("/heroes/add-xp", JsonUtility.ToJson(new HeroXpWire { heroId = heroId, amount = amount })),
        "star_up" => SendAsync("/heroes/star-up", JsonUtility.ToJson(new HeroIdWire { heroId = heroId })),
        "skill_grant" => SendAsync("/skills/grant", JsonUtility.ToJson(new SkillShardWire { skillId = heroId })),
        "skill_combine" => SendAsync("/skills/combine", JsonUtility.ToJson(new SkillShardWire { skillId = heroId })),
        "skill_grant_shards" => SendAsync("/skills/grant-shards", JsonUtility.ToJson(new SkillShardWire { skillId = heroId, count = amount })),
        "skill_spend_shards" => SendAsync("/skills/spend-shards", JsonUtility.ToJson(new SkillShardWire { skillId = heroId, count = amount })),
        "skill_upgrade" => SendAsync("/skills/upgrade", JsonUtility.ToJson(new SkillShardWire { skillId = heroId })),
        _ => Task.FromResult((Sent.Refused, $"unknown op {op}")),
    };

    public static Task<(Sent sent, string text)> PushProgressAsync(ProgressSnapWire body) =>
        SendAsync("/progress/push", JsonUtility.ToJson(body));
}
