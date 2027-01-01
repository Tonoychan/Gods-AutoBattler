using System.Linq;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The Boot scene (first in the build): the loading screen stays up while everything the game needs is set up
/// (game data from the blueprint server, sign-in, a pending server reset, the save sync), then the Town loads.
/// Every step can fail: the game then starts offline.
/// </summary>
public class Bootstrap : MonoBehaviour
{
    public const string Scene = "Boot";
    const float SyncWaitSeconds = 10f;   // a slow server never holds the game for long; the sync carries on in the background

    /// <summary>True once the Boot scene has set things up: the Town then skips its own blueprint fetch.</summary>
    public static bool Done { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Done = false;   // the editor keeps statics between Plays (domain reload is off)

    LoadingView loading;
    float shown;   // the bar only moves forward

    IEnumerator Start()
    {
        var canvas = (RectTransform)FindObjectsByType<Canvas>().First(c => c.isRootCanvas && c.gameObject.scene == gameObject.scene).transform;
        if (UiScreens.Instance != null && UiScreens.Instance.loading != null)
        {
            loading = Instantiate(UiScreens.Instance.loading, canvas, false);
            UiKit.Stretch((RectTransform)loading.transform);
            loading.bar.SetInstant(0f);
        }

        Status("Connecting to the gods…");
        var bp = ServerBlueprintSettings.Instance;
        if (bp != null && bp.fetchOnPlay)
        {
            bool fetched = false;
            StartCoroutine(Fetch(bp, () => fetched = true));
            for (float t = 0f; !fetched; t += Time.unscaledDeltaTime) { Bar(0.4f * Mathf.Min(1f, t / Mathf.Max(1, bp.timeoutSeconds))); yield return null; }
        }
        else LiveGameData.UseOfflineDefaults();
        Bar(0.4f);

        Status("Signing in…");
        // a restart (server error, debug reset): signed in already, so only fetch the server's data again; at launch the
        // sign-in Account started itself may already be done, so that case still just waits for it
        if (Done && Account.SignedIn) Account.Resync();   // Done: Boot already ran this session
        else yield return Wait(Account.SignIn(), 0.4f, 0.6f, float.MaxValue);   // has its own timeouts; failing means offline
        if (Account.SignedIn)
        {
            Status("Syncing your progress…");
            yield return Wait(Account.Syncing ?? Task.CompletedTask, 0.6f, 0.8f, SyncWaitSeconds);
        }

        // a new account picks its civilization before the Town is built: the Town will show the civ's art (phase 2,
        // Docs/Civilizations.md). The Town still asks if this was skipped (the editor started in the Town scene).
        if (Account.SignedIn)
        {
            Status("Consulting the pantheons…");
            var asked = CivClient.Refresh();
            for (float t = 0f; !asked.IsCompleted && t < 10f; t += Time.unscaledDeltaTime) yield return null;
            if (CivClient.NeedsChoice)
            {
                bool chosen = false;
                new CivChoiceScreen(canvas, null).Open(false, () => chosen = true);
                while (!chosen) yield return null;
            }
        }

        Done = true;
        Status("Entering the town…");
        Bar(0.85f);
        // the Town builds all its screens in its first frame (no fetch left to wait for), so it never shows half-made
        var op = SceneManager.LoadSceneAsync(GameScenes.Town);
        while (!op.isDone) { Bar(0.85f + 0.15f * op.progress); yield return null; }
    }

    IEnumerator Wait(Task task, float from, float to, float cap)
    {
        for (float t = 0f; !task.IsCompleted && t < cap; t += Time.unscaledDeltaTime)
        {
            Bar(Mathf.Lerp(from, to, 1f - 1f / (1f + t)));   // creeps toward the end of its share
            yield return null;
        }
        Bar(to);
    }

    static IEnumerator Fetch(ServerBlueprintSettings s, System.Action done)
    {
        yield return ServerBlueprintLoader.Fetch(s);
        done();
    }

    void Status(string text) { if (loading != null) loading.status.text = text; }

    void Bar(float k)
    {
        shown = Mathf.Max(shown, k);
        if (loading != null) loading.bar.SetInstant(shown);
    }
}
