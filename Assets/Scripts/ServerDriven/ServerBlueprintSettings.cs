using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Serialization;

/// <summary>
/// Server Driven Data fetch settings (Resources/ServerBlueprintSettings).
/// </summary>
[CreateAssetMenu(fileName = "ServerBlueprintSettings", menuName = "Gods/Server Blueprint Settings")]
public class ServerBlueprintSettings : ScriptableObject
{
    public const string ResourcePath = "ServerBlueprintSettings";

    [Header("Base Url + Environment: ignored. Tools > Environment decides")]
    [Tooltip("Blueprint server root, no trailing slash. Example: http://localhost:3000")]
    public string baseUrl = "http://localhost:3000";

    [Tooltip("Production = Live players (optional version below pins a prod_* snapshot). Staging/Development require a version.")]
    public BlueprintEnvironment environment = BlueprintEnvironment.Development;

    [FormerlySerializedAs("workspace")]
    [Tooltip("Admin version name (e.g. dev_1.0, prod_5.4). Empty on Production = server's active version.")]
    public string blueprintVersion = "dev1.1";

    [Tooltip("Fetch blueprint when the Town scene loads (Play mode).")]
    public bool fetchOnPlay = true;

    [Min(1)] public int timeoutSeconds = 8;

    /// <summary>The environment and server of the build's stage (GameEnvironment); the fields above when it has none.</summary>
    BlueprintEnvironment Environment => GameEnvironment.Instance != null ? GameEnvironment.Blueprint : environment;
    string BaseUrl => GameEnvironment.BlueprintServerUrl.Length > 0 ? GameEnvironment.BlueprintServerUrl : baseUrl.TrimEnd('/');

    public string ResolvedVersionLabel()
    {
        var environment = Environment;
        if (environment == BlueprintEnvironment.Production)
            return "Production";
        var v = blueprintVersion?.Trim();
        return string.IsNullOrEmpty(v) ? environment.ToString() : $"{environment}/{v}";
    }

    public string BuildBlueprintUrl()
    {
        var environment = Environment;
        var url = BaseUrl + "/blueprint?environment=" + UnityWebRequest.EscapeURL(environment.ToString());
        var v = blueprintVersion?.Trim();
        if (environment != BlueprintEnvironment.Production || !string.IsNullOrEmpty(v))
        {
            if (!string.IsNullOrEmpty(v))
                url += "&version=" + UnityWebRequest.EscapeURL(v);
        }
        return url;
    }

    static ServerBlueprintSettings instance;
    public static ServerBlueprintSettings Instance =>
        instance != null ? instance : instance = Resources.Load<ServerBlueprintSettings>(ResourcePath);
}