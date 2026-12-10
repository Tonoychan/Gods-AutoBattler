using System.Reflection;
using UnityEngine;

/// <summary>Opens Town screens for UI screenshots (agent tooling, not game code).</summary>
public static class UiTour
{
    const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

    public static object Field(string name)
    {
        var tc = Object.FindFirstObjectByType<TownController>();
        return typeof(TownController).GetField(name, F).GetValue(tc);
    }

    /// <summary>Closes every screen field that has Close(), then calls method on the named one.</summary>
    public static string Open(string field, string method = "Open", object[] args = null)
    {
        var tc = Object.FindFirstObjectByType<TownController>();
        foreach (var f in typeof(TownController).GetFields(F))
        {
            var v = f.GetValue(tc);
            if (v == null || f.FieldType.IsPrimitive) continue;
            var close = v.GetType().GetMethod("Close", F, null, System.Type.EmptyTypes, null);
            if (close != null && f.Name != field) { try { close.Invoke(v, null); } catch { } }
        }
        if (field == null) return "closed";
        var s = typeof(TownController).GetField(field, F).GetValue(tc);
        var m = s.GetType().GetMethod(method, F);
        m.Invoke(s, args ?? new object[m.GetParameters().Length]);
        return "ok";
    }

    public static object Call(string field, string method, params object[] args)
    {
        var s = Field(field);
        return s.GetType().GetMethod(method, F).Invoke(s, args);
    }
}
