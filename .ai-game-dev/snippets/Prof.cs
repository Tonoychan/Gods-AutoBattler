using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

/// <summary>Agent helper (not game code): records the Editor profiler for some seconds in Play mode and lists the main thread's
/// costliest samples, by self time and GC allocations, averaged per frame.</summary>
public static class Prof
{
    /// <summary>Calls each probe once a frame inside its own profiler sample ("probe:" + name) for some frames, then lists each probe's
    /// GC allocations and time per call, from the recorded frames.</summary>
    public static async Task<string> Probe(int frames, List<(string name, System.Action run)> probes)
    {
        ProfilerDriver.ClearAllFrames();
        ProfilerDriver.enabled = true;
        UnityEngine.Profiling.Profiler.enabled = true;
        for (int f = 0; f < frames; f++)
        {
            foreach (var (name, run) in probes)
            {
                UnityEngine.Profiling.Profiler.BeginSample("probe:" + name);
                try { run(); } catch { }
                UnityEngine.Profiling.Profiler.EndSample();
            }
            await Task.Yield();
        }
        float until = Time.realtimeSinceStartup + 1f;   // the last frames reach the profiler a little later
        while (Time.realtimeSinceStartup < until) await Task.Yield();
        ProfilerDriver.enabled = false;
        UnityEngine.Profiling.Profiler.enabled = false;
        var gc = new Dictionary<string, double>();
        var ms = new Dictionary<string, double>();
        int seen = 0;
        var kids = new List<int>();
        for (int f = ProfilerDriver.firstFrameIndex; f <= ProfilerDriver.lastFrameIndex; f++)
        {
            using var view = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnTotalTime, false);
            if (view == null || !view.valid) continue;
            bool any = false;
            var stack = new Stack<int>();
            stack.Push(view.GetRootItemID());
            while (stack.Count > 0)
            {
                int id = stack.Pop();
                kids.Clear();
                view.GetItemChildren(id, kids);
                foreach (var k in kids) stack.Push(k);
                string name = view.GetItemName(id);
                if (!name.StartsWith("probe:")) continue;
                any = true;
                gc[name] = gc.GetValueOrDefault(name) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory);
                ms[name] = ms.GetValueOrDefault(name) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnTotalTime);
            }
            if (any) seen++;
        }
        if (seen == 0) return "no probe frames";
        return $"frames={seen}\n" + string.Join("\n", gc.OrderByDescending(x => x.Value).Select(x => $"  {x.Value / seen,9:F0} B  {ms[x.Key] / seen,7:F3} ms  {x.Key.Substring(6)}"));
    }

    /// <summary>One line: frame ms avg / max, game-code GC per frame, and the three costliest game scripts (Assembly-CSharp) by self time.</summary>
    public static async Task<string> Summary(float seconds)
    {
        ProfilerDriver.ClearAllFrames();
        ProfilerDriver.enabled = true;
        UnityEngine.Profiling.Profiler.enabled = true;
        float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < seconds) await Task.Yield();
        ProfilerDriver.enabled = false;
        UnityEngine.Profiling.Profiler.enabled = false;
        var self = new Dictionary<string, double>();
        var gc = new Dictionary<string, double>();
        var ms = new List<float>();
        var kids = new List<int>();
        for (int f = ProfilerDriver.firstFrameIndex; f <= ProfilerDriver.lastFrameIndex; f++)
        {
            using var view = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false);
            if (view == null || !view.valid) continue;
            ms.Add(view.frameTimeMs);
            var st = new Stack<int>();
            st.Push(view.GetRootItemID());
            while (st.Count > 0)
            {
                int id = st.Pop();
                kids.Clear();
                view.GetItemChildren(id, kids);
                foreach (var k in kids) st.Push(k);
                string name = view.GetItemName(id);
                if (!name.StartsWith("Assembly-CSharp.dll!")) continue;
                string shortName = name.Substring(name.IndexOf("::") + 2).Replace(" [Invoke]", "").Replace("()", "");
                self[shortName] = self.GetValueOrDefault(shortName) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime);
                gc[shortName] = gc.GetValueOrDefault(shortName) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory);
            }
        }
        if (ms.Count == 0) return "no frames";
        int n = ms.Count;
        double gcTotal = gc.Values.Sum() / n / 1024.0;
        var tops = self.OrderByDescending(x => x.Value).Take(3).Select(x => $"{x.Key} {x.Value / n:F2}ms/{gc.GetValueOrDefault(x.Key) / n / 1024.0:F1}KB");
        var gcTop = gc.OrderByDescending(x => x.Value).Take(2).Where(x => x.Value / n > 512).Select(x => $"{x.Key} {x.Value / n / 1024.0:F1}KB");
        return $"avg {ms.Average():F1}ms max {ms.Max():F0}ms | game GC {gcTotal:F1}KB/f | {string.Join(", ", tops)}" + (gcTop.Any() ? $" | GC: {string.Join(", ", gcTop)}" : "");
    }

    /// <summary>Every frame slower than overMs: its time and its three costliest samples (by self time).</summary>
    public static async Task<string> Spikes(float seconds, float overMs)
    {
        ProfilerDriver.ClearAllFrames();
        ProfilerDriver.enabled = true;
        UnityEngine.Profiling.Profiler.enabled = true;
        float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < seconds) await Task.Yield();
        ProfilerDriver.enabled = false;
        UnityEngine.Profiling.Profiler.enabled = false;
        var lines = new List<string>();
        var kids = new List<int>();
        int n = 0;
        for (int f = ProfilerDriver.firstFrameIndex; f <= ProfilerDriver.lastFrameIndex; f++)
        {
            using var view = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false);
            if (view == null || !view.valid) continue;
            n++;
            if (view.frameTimeMs < overMs) continue;
            var items = new List<(string, float)>();
            var st = new Stack<int>();
            st.Push(view.GetRootItemID());
            while (st.Count > 0)
            {
                int id = st.Pop();
                kids.Clear();
                view.GetItemChildren(id, kids);
                foreach (var k in kids) st.Push(k);
                if (id != view.GetRootItemID()) items.Add((view.GetItemName(id), view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime)));
            }
            lines.Add($"{view.frameTimeMs,6:F1} ms: " + string.Join(" | ", items.OrderByDescending(x => x.Item2).Take(3).Select(x => $"{x.Item1.Replace("Assembly-CSharp.dll!::", "").Replace(" [Invoke]", "")} {x.Item2:F1}")));
        }
        return $"frames={n}, over {overMs} ms: {lines.Count}\n" + string.Join("\n", lines.Take(25));
    }

    public static async Task<string> Record(float seconds, int top)
    {
        ProfilerDriver.ClearAllFrames();
        ProfilerDriver.enabled = true;
        UnityEngine.Profiling.Profiler.enabled = true;
        float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < seconds) await Task.Yield();
        ProfilerDriver.enabled = false;
        UnityEngine.Profiling.Profiler.enabled = false;
        int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
        var self = new Dictionary<string, double>();
        var gc = new Dictionary<string, double>();
        var calls = new Dictionary<string, double>();
        var frameMs = new List<float>();
        int frames = 0;
        var kids = new List<int>();
        for (int f = first; f <= last; f++)
        {
            using var view = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false);
            if (view == null || !view.valid) continue;
            frames++;
            frameMs.Add(view.frameTimeMs);
            var stack = new Stack<int>();
            stack.Push(view.GetRootItemID());
            while (stack.Count > 0)
            {
                int id = stack.Pop();
                kids.Clear();
                view.GetItemChildren(id, kids);
                foreach (var k in kids) stack.Push(k);
                if (id == view.GetRootItemID()) continue;
                string name = view.GetItemName(id);
                self[name] = self.GetValueOrDefault(name) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime);
                gc[name] = gc.GetValueOrDefault(name) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory);
                calls[name] = calls.GetValueOrDefault(name) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnCalls);
            }
        }
        if (frames == 0) return "no frames recorded";
        // the slowest frame: what took its time
        int worst = -1; float worstMs = 0f;
        for (int f = first; f <= last; f++)
        {
            using var v0 = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false);
            if (v0 != null && v0.valid && v0.frameTimeMs > worstMs) (worst, worstMs) = (f, v0.frameTimeMs);
        }
        string worstText = "";
        if (worst >= 0)
        {
            using var wv = ProfilerDriver.GetHierarchyFrameDataView(worst, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false);
            var items = new List<(string, float)>();
            var st = new Stack<int>();
            st.Push(wv.GetRootItemID());
            while (st.Count > 0)
            {
                int id = st.Pop();
                kids.Clear();
                wv.GetItemChildren(id, kids);
                foreach (var k in kids) st.Push(k);
                if (id != wv.GetRootItemID()) items.Add((wv.GetItemName(id), wv.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime)));
            }
            worstText = $"\nslowest frame ({worstMs:F1} ms):\n" + string.Join("\n", items.OrderByDescending(x => x.Item2).Take(8).Select(x => $"  {x.Item2,7:F2} ms  {x.Item1}"));
        }
        frameMs.Sort();
        string head = $"frames={frames} frame ms avg={frameMs.Average():F2} p95={frameMs[(int)(frameMs.Count * 0.95f)]:F2} max={frameMs[^1]:F2}";
        var bySelf = self.OrderByDescending(x => x.Value).Take(top).Select(x => $"  {x.Value / frames,7:F3} ms  {calls[x.Key] / frames,7:F1}x  {x.Key}");
        var byGc = gc.Where(x => x.Value > 0).OrderByDescending(x => x.Value).Take(8).Select(x => $"  {x.Value / frames / 1024f,7:F2} KB  {x.Key}");
        return head + "\nself time per frame:\n" + string.Join("\n", bySelf) + "\nGC alloc per frame:\n" + string.Join("\n", byGc) + worstText;
    }
}
