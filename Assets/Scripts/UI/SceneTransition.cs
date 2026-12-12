using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Every scene change goes through <see cref="Load"/>: clouds slide in from both sides, the scene loads behind them
/// ("Loading...." + a random hero running, bottom-right), then the clouds slide back out. They stay closed until the new
/// scene is ready, including the Town's blueprint fetch. Lives across scenes; falls back to a plain load without its prefab.
/// </summary>
public class SceneTransition : MonoBehaviour
{
    const float Slide = 0.45f, MinHold = 0.4f;

    static SceneTransition inst;
    SceneTransitionView v;
    bool busy;

    string queued;

    public static void Load(string scene)
    {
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
        TownController town = null;
        while (!op.isDone || Time.unscaledTime - t0 < MinHold || (town != null && !town.Booted))
        {
            if (op.isDone && town == null) town = FindFirstObjectByType<TownController>();
            Tick(run, Time.unscaledTime - t0);
            yield return null;
        }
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
