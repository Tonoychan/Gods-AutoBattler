using System.Linq;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;

public static class PerfProbe
{
    /// <summary>Records `seconds` of frames: fps, main-thread ms (avg / 95th / worst), GC per frame, batches, set-pass, objects.</summary>
    public static async Task<string> Measure(string label, float seconds = 4f)
    {
        const int cap = 2000;
        var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", cap);
        var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", cap);
        var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", cap);
        var setpass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", cap);
        int f0 = Time.frameCount; float t0 = Time.realtimeSinceStartup;
        await Task.Delay((int)(seconds * 1000));
        int frames = Time.frameCount - f0; float dt = Time.realtimeSinceStartup - t0;
        double[] ms = Samples(main).Select(v => v / 1e6).OrderBy(v => v).ToArray();
        double gcKb = Samples(gc).DefaultIfEmpty(0).Average() / 1024.0;
        double b = Samples(batches).DefaultIfEmpty(0).Average(), sp = Samples(setpass).DefaultIfEmpty(0).Average();
        main.Dispose(); gc.Dispose(); batches.Dispose(); setpass.Dispose();
        int objs = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length;
        int sprites = Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Count(r => r.isVisible);
        string P(double q) => ms.Length == 0 ? "-" : ms[Mathf.Clamp((int)(q * (ms.Length - 1)), 0, ms.Length - 1)].ToString("0.0");
        return $"{label}: {frames / dt:0} fps | main thread avg {(ms.Length > 0 ? ms.Average() : 0):0.0} ms, p95 {P(0.95)}, worst {P(1)} | GC {gcKb:0.0} KB/frame | batches {b:0}, setpass {sp:0} | transforms {objs}, visible sprites {sprites}";
    }

    static long[] Samples(ProfilerRecorder r)
    {
        var a = new long[r.Count];
        for (int i = 0; i < r.Count; i++) a[i] = r.GetSample(i).Value;
        return a;
    }
}
