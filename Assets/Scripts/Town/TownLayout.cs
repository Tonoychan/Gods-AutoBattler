using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Town's map (Docs/TownResources.md, "Town map"): the background art, the plot each building stands on and the
/// stone paths the walkers follow. Places are fractions of the art (0,0 = top-left, 1,1 = bottom-right, as read off
/// the picture), so the layout still fits if the art is redrawn at another size. Applied by TownController at boot,
/// so the Town scene itself doesn't change. Resources/TownLayout (made by Tools > Gods > Town Layout).
/// </summary>
[CreateAssetMenu(menuName = "Gods/Town Layout")]
public class TownLayout : ScriptableObject
{
    [Serializable]
    public class Plot
    {
        [Tooltip("A Buildings id (TownHall, Farm...).")] public string id;
        [Tooltip("Where the building's footprint centre goes, as a fraction of the art (x right, y down).")] public Vector2 at;
    }

    public Sprite background;
    public List<Plot> plots = new List<Plot>();
    [Tooltip("Path points for the walkers, as fractions of the art (x right, y down).")]
    public List<Vector2> pathPoints = new List<Vector2>();
    [Tooltip("Which path points are joined: index pairs.")]
    public List<Vector2Int> pathLinks = new List<Vector2Int>();

    static TownLayout instance;
    public static TownLayout Instance => instance != null ? instance : instance = Resources.Load<TownLayout>("TownLayout");

    /// <summary>A fraction of the art to a world position on a background with these bounds.</summary>
    public static Vector2 ToWorld(Vector2 f, Bounds art) =>
        new Vector2(art.min.x + f.x * art.size.x, art.max.y - f.y * art.size.y);

    public bool TryGetPlot(string id, out Vector2 at)
    {
        foreach (var p in plots)
            if (p.id == id) { at = p.at; return true; }
        at = default;
        return false;
    }
}
