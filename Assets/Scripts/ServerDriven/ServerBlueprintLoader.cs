using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Downloads blueprint JSON from the Node server.</summary>
public static class ServerBlueprintLoader
{
    public static IEnumerator Fetch(ServerBlueprintSettings settings)
    {
        if (settings == null)
        {
            LiveGameData.UseOfflineDefaults();
            yield break;
        }

        var url = settings.BuildBlueprintUrl();
        using var req = UnityWebRequest.Get(url);
        req.timeout = Mathf.Max(1, settings.timeoutSeconds);
        yield return req.SendWebRequest();

#if UNITY_2020_2_OR_NEWER
        bool ok = req.result == UnityWebRequest.Result.Success;
#else
        bool ok = !req.isNetworkError && !req.isHttpError;
#endif
        if (!ok)
        {
            Debug.LogWarning($"Server Driven Data: fetch failed ({req.error}). URL: {url}. Using offline defaults.");
            LiveGameData.UseOfflineDefaults();
            yield break;
        }

        var json = req.downloadHandler.text;
        var file = JsonUtility.FromJson<ServerBlueprintFile>(json);
        if (file == null || file.heroes == null || file.heroes.Length == 0)
        {
            Debug.LogWarning("Server Driven Data: invalid blueprint JSON. Using offline defaults.");
            LiveGameData.UseOfflineDefaults();
            yield break;
        }

        NormalizeMissingFeatureFlags(file, json);
        var label = settings.ResolvedVersionLabel();
        LiveGameData.Apply(file, label);
        int roster = 0;
        int skillUi = 0;
        var cat = GameCatalog.Instance;
        if (cat != null)
        {
            foreach (var h in cat.heroes)
                if (h != null && LiveGameData.ShowInRoster(h.name))
                    roster++;
            foreach (var s in cat.equipSkills)
                if (s != null && LiveGameData.ShowInSkills(s.name))
                    skillUi++;
        }
        Debug.Log($"Server Driven Data: {label} revision={file.version} — {roster} heroes, {skillUi} skills in UI ({url})");
    }

    /// <summary>JsonUtility sets omitted booleans to false; keep tutorials on until blueprint includes allowTutorial.</summary>
    static void NormalizeMissingFeatureFlags(ServerBlueprintFile file, string rawJson)
    {
        if (file?.featureFlags == null || string.IsNullOrEmpty(rawJson)) return;
        if (rawJson.Contains("\"allowTutorial\"")) return;
        file.featureFlags.allowTutorial = true;
    }
}