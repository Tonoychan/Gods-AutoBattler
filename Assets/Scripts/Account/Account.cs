using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using UnityEngine;

/// <summary>
/// The player's online account (UGS Authentication). Signs in as a Guest in the background at launch; the game keeps
/// working offline when it can't. Google / Apple sign-in link to this same account later (step 3 continued).
/// </summary>
public static class Account
{
    /// <summary>The UGS player id, or null until signed in.</summary>
    public static string PlayerId { get; private set; }
    public static bool SignedIn => PlayerId != null;
    /// <summary>Why the last sign-in failed (shown in Profile), or null.</summary>
    public static string Error { get; private set; }
    public static event Action Changed;

    static Task signing;
    /// <summary>The save sync started by the last sign-in (the Boot scene waits for it), or null.</summary>
    public static Task Syncing { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() => _ = SignIn();

    /// <summary>Already signed in (a restart after a server error): pull the server's data again.</summary>
    public static Task Resync() => Syncing = SignedIn ? SaveSync.SyncAllAsync() : Task.CompletedTask;

    /// <summary>After a debug reset: the server forgets the player, then the fresh device save sets it up there again
    /// (without that the server answers "not_ready" and pays no tutorial gift). <see cref="Ready"/> waits for both.</summary>
    public static Task ResetServerThenSync() => Syncing = SignedIn ? ResetThenSync() : Task.CompletedTask;

    static async Task ResetThenSync()
    {
        await GameSave.FinishPendingServerResetAsync();
        await SaveSync.SyncAllAsync();
    }

    /// <summary>
    /// Waits (at most maxMs) until sign-in and the first sync are done, so a reward the server must pay isn't given on
    /// the device in the seconds after launch (the hosted server refuses device grants). Signs in if it never got through.
    /// </summary>
    public static async Task Ready(int maxMs = 10000)
    {
        async Task Work()
        {
            if (!SignedIn) await SignIn();
            if (Syncing != null) await Syncing;
        }
        await Task.WhenAny(Work(), Task.Delay(maxMs));
    }

    /// <summary>Signs in as a Guest (the session is remembered on the device, so it is the same account each launch). Safe to call again to retry.</summary>
    public static Task SignIn() => signing != null && !signing.IsCompleted ? signing : signing = DoSignIn();

    static async Task DoSignIn()
    {
        try
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                // the build's stage picks the UGS environment (players, cloud save) unless it is left empty
                var options = new InitializationOptions();
                if (GameEnvironment.UgsEnvironment.Length > 0) options.SetEnvironmentName(GameEnvironment.UgsEnvironment);
                await UnityServices.InitializeAsync(options);
            }
            var auth = AuthenticationService.Instance;
            if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync();
            PlayerId = auth.PlayerId;
            Error = null;
            Debug.Log($"Account: signed in as {PlayerId}");
            await GameSave.FinishPendingServerResetAsync();   // before syncing, so the old server data doesn't come back
            Syncing = SaveSync.SyncAllAsync();
        }
        catch (Exception e)   // no network, services down: play offline, retry later
        {
            Error = e is RequestFailedException r ? $"{r.ErrorCode}: {r.Message}" : e.Message;
            Debug.LogWarning($"Account: sign-in failed, playing offline ({Error})");
        }
        Changed?.Invoke();
    }
}
