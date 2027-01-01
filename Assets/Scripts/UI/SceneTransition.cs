using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>A scene's controller that needs time after loading (a server fetch, building the map): the loading clouds
/// stay closed until <see cref="SceneReady"/> is true.</summary>
public interface ISceneReady
{
    bool SceneReady { get; }
}

/// <summary>
/// Every scene change goes through <see cref="Load"/>: clouds slide in from both sides, the scene loads behind them
/// ("Loading...." + a random hero running, bottom-right), then the clouds slide back out. They stay closed until the new
/// scene is ready (its <see cref="ISceneReady"/>: the Town's blueprint fetch, the World Map's build). Lives across scenes; falls back to a plain load without its prefab.
/// </summary>
public class SceneTransition : MonoBehaviour
{
    const float Slide = 0.45f, MinHold = 0.4f;
    /// <summary>Never hold longer than this for a scene that doesn't get ready (a failed fetch): open the clouds anyway.</summary>
    const float MaxHold = 20f;

    static SceneTransition inst;
    SceneTransitionView v;
    bool busy;

    string queued;

    /// <summary>True while the clouds close, the scene loads or the clouds open again.</summary>
    public static bool Busy => inst != null && inst.busy;

    public static void Load(string scene)
    {
        Tracking.Event("screen_view", ("screen_name", scene));
        if (inst == null)
        {
            var prefab = UiScreens.Instance != null ? UiScreens.Instance.sceneTransition : null;
            if (prefab == null) { SceneManager.LoadScene(scene); return; }
            var view = Instantiate(prefab);
            DontDestroyOnLoad(view.gameObject);
            inst = view.gameObject.AddComponent<SceneTransition>();
            inst.v = view;
        }
        if (!inst.busy) inst.StartCoroutine(inst.Run(scene));
        else inst.queued = scene;   // asked for while the clouds are still moving: go as soon as they're done
    }

    IEnumerator Run(string scene)
    {
        busy = true;
        v.canvas.enabled = true;
        Canvas.ForceUpdateCanvases();
        float w = ((RectTransform)v.transform).rect.width;
        var run = PickRun();

        yield return SlideClouds(w, 0f, true);
        v.loading.SetActive(true);
        float t0 = Time.unscaledTime;
        var op = SceneManager.LoadSceneAsync(scene);
        ISceneReady scene0 = null;
        bool looked = false;
        while (!op.isDone || Time.unscaledTime - t0 < MinHold || (scene0 != null && !scene0.SceneReady && Time.unscaledTime - t0 < MaxHold))
        {
            if (op.isDone && !looked)
            {
                looked = true;
                scene0 = FindObjectsByType<MonoBehaviour>().OfType<ISceneReady>().FirstOrDefault();
            }
            Tick(run, Time.unscaledTime - t0);
            yield return null;
        }
        // a few frames for the first full picture (labels, sprites placed in Update) before the clouds open
        for (int i = 0; i < 3; i++) { Tick(run, Time.unscaledTime - t0); yield return null; }
        v.loading.SetActive(false);
        yield return SlideClouds(0f, w, false);
        v.canvas.enabled = false;
        busy = false;
        if (queued != null) { var next = queued; queued = null; StartCoroutine(Run(next)); }
    }

    IEnumerator SlideClouds(float from, float to, bool closing)
    {
        for (float t = 0f; ; t += Time.unscaledDeltaTime)   // unscaled: battles change the time scale
        {
            float k = Mathf.Clamp01(t / Slide);
            k = closing ? 1f - (1f - k) * (1f - k) : k * k;   // ease out when closing, ease in when opening
            float x = Mathf.Lerp(from, to, k);
            v.left.anchoredPosition = new Vector2(-x, 0f);
            v.right.anchoredPosition = new Vector2(x, 0f);
            if (t >= Slide) yield break;
            yield return null;
        }
    }

    void Tick(HeroAnimationFrames run, float t)
    {
        v.label.text = "Loading" + new string('.', 1 + (int)(t * 3f) % 4);
        if (run == null) return;
        int f = run.FrameAtLoopTime(t * run.fps / Mathf.Max(1, run.TotalTicks));
        if (f >= 0) v.hero.sprite = run.frames[f].sprite;
    }

    static HeroAnimationFrames PickRun()
    {
        var runs = GameCatalog.Instance == null ? null : GameCatalog.Instance.heroes
            .Where(h => h != null).Select(h => h.GetAnimation(HeroAnimation.Run)).Where(a => a != null && a.HasFrames).ToList();
        return runs == null || runs.Count == 0 ? null : runs[Random.Range(0, runs.Count)];
    }
}
