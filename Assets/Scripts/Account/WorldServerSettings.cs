using UnityEngine;

/// <summary>World Map API base URL (Resources/WorldServerSettings). Step 5.2: point at hosted HTTPS.</summary>
[CreateAssetMenu(fileName = "WorldServerSettings", menuName = "Gods/World Server Settings")]
public class WorldServerSettings : ScriptableObject
{
    public const string ResourcePath = "WorldServerSettings";

    [Tooltip("World server root, no trailing slash. Dev: http://localhost:5080. Hosted: https://your-domain")]
    public string baseUrl = "http://localhost:5080";

    [Min(1)] public int timeoutSeconds = 8;

    [Header("World Map (5.9)")]
    [Tooltip("When off, World.Service is LocalWorldService only.")]
    public bool useOnlineWorld = true;

    [Tooltip("Auto: server when reachable. OfflineOnly: local sim. OnlineRequired: no local fight fallback when signed in.")]
    public WorldConnectivityMode connectivityMode = WorldConnectivityMode.Auto;

    public string BaseUrl => string.IsNullOrWhiteSpace(baseUrl)
        ? "http://localhost:5080"
        : baseUrl.Trim().TrimEnd('/');

    static WorldServerSettings instance;
    public static WorldServerSettings Instance =>
        instance != null ? instance : instance = Resources.Load<WorldServerSettings>(ResourcePath);
}