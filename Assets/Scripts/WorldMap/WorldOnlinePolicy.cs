/// <summary>When the World Map uses the server vs pure local sim (step 5.9).</summary>
public static class WorldOnlinePolicy
{
    public static WorldConnectivityMode Mode =>
        WorldServerSettings.Instance != null
            ? WorldServerSettings.Instance.connectivityMode
            : WorldConnectivityMode.Auto;

    public static bool UseOnlineWorld =>
        WorldServerSettings.Instance == null || WorldServerSettings.Instance.useOnlineWorld;

    /// <summary>Player chose online world (not offline-only / not raw LocalWorldService).</summary>
    public static bool WantsServerWorld =>
        UseOnlineWorld && Mode != WorldConnectivityMode.OfflineOnly;

    /// <summary>Marches and arrive fights go through the world-server this session.</summary>
    public static bool UseAuthoritativeWorld =>
        WantsServerWorld && Account.SignedIn && SaveSync.ServerReachable;

    public static bool AllowOfflineFallback => Mode != WorldConnectivityMode.OnlineRequired;

    public static bool RequireServerForMarches =>
        WantsServerWorld && Mode == WorldConnectivityMode.OnlineRequired && Account.SignedIn;
}

public enum WorldConnectivityMode
{
    /// <summary>Signed in + reachable → server; else local fights and marches.</summary>
    Auto = 0,
    /// <summary>Always device <see cref="LocalWorldService"/> (debug / no server).</summary>
    OfflineOnly = 1,
    /// <summary>No local march/fight fallback when signed in (server must be up).</summary>
    OnlineRequired = 2,
}