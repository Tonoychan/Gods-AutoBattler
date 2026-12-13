using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() => _ = SignIn();

    /// <summary>Signs in as a Guest (the session is remembered on the device, so it is the same account each launch). Safe to call again to retry.</summary>
    public static Task SignIn() => signing != null && !signing.IsCompleted ? signing : signing = DoSignIn();

    static async Task DoSignIn()
    {
        try
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            var auth = AuthenticationService.Instance;
            if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync();
            PlayerId = auth.PlayerId;
            Error = null;
            Debug.Log($"Account: signed in as {PlayerId}");
            _ = SaveSync.SyncWalletAsync();
        }
        catch (Exception e)   // no network, services down: play offline, retry later
        {
            Error = e is RequestFailedException r ? $"{r.ErrorCode}: {r.Message}" : e.Message;
            Debug.LogWarning($"Account: sign-in failed, playing offline ({Error})");
        }
        Changed?.Invoke();
    }
}
