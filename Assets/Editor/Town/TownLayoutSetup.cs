using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Writes Resources/TownLayout.asset for the bigger Town background (Assets/Art/Town/TownBackground2.png): each
/// building's plot and the walkers' path graph, as fractions of the art read off the picture (x right, y down).
/// The 5 buildings of today sit in the middle garden (Town Hall on the round plaza, the others on the four "petals");
/// the 9 planned ones (Docs/TownResources.md) get the outer plots, the producers by their landscape.
/// Tools > Gods > Town Layout.
/// </summary>
public static class TownLayoutSetup
{
    const string AssetPath = "Assets/Resources/TownLayout.asset";
    const string ArtPath = "Assets/Art/Town/TownBackground2.png";

    [MenuItem("Tools/Gods/Town Layout", false, 60)]
    public static void Build()
    {
        var layout = AssetDatabase.LoadAssetAtPath<TownLayout>(AssetPath);
        if (layout == null)
        {
            layout = ScriptableObject.CreateInstance<TownLayout>();
            AssetDatabase.CreateAsset(layout, AssetPath);
        }
        layout.background = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath);
        layout.plots = new List<TownLayout.Plot>
        {
            // the middle garden
            P("TownHall", 0.520f, 0.500f),       // the round plaza
            P("CoinMine", 0.520f, 0.315f),       // top petal
            P("SummonShrine", 0.345f, 0.505f),   // left petal
            P("AllianceTower", 0.700f, 0.505f),  // right petal
            P("Academy", 0.515f, 0.700f),        // bottom petal
            // the outer plots, for the planned buildings
            P("Farm", 0.215f, 0.400f),           // by the wheat fields (left)
            P("LumberMill", 0.320f, 0.195f),     // by the forest and the stream (top left)
            P("Quarry", 0.790f, 0.220f),         // by the rocks (top right)
            P("Workshop", 0.530f, 0.140f),       // top
            P("Storehouse", 0.665f, 0.185f),     // top right, inside the wall
            P("KuberaMarket", 0.860f, 0.405f),         // right, by the flowers
            P("Gurukul", 0.305f, 0.745f),        // bottom left
            P("YagnaAltar", 0.700f, 0.835f),     // bottom right
            P("TirthaHall", 0.200f, 0.585f),     // left, by the wall's corner tower
        };
        // the stone paths: a ring round the plaza, four diagonal spokes, the big outer loop and the gate
        var pts = new List<Vector2>
        {
            new Vector2(0.450f, 0.410f), new Vector2(0.600f, 0.410f), new Vector2(0.600f, 0.600f), new Vector2(0.450f, 0.600f), // 0-3 plaza ring
            new Vector2(0.335f, 0.285f), new Vector2(0.710f, 0.285f), new Vector2(0.710f, 0.720f), new Vector2(0.335f, 0.720f), // 4-7 spoke ends
            new Vector2(0.520f, 0.225f), new Vector2(0.800f, 0.500f), new Vector2(0.520f, 0.800f), new Vector2(0.250f, 0.500f), // 8-11 outer loop
            new Vector2(0.520f, 0.900f),                                                                                        // 12 gate
        };
        var links = new List<Vector2Int>
        {
            new Vector2Int(0, 1), new Vector2Int(1, 2), new Vector2Int(2, 3), new Vector2Int(3, 0),
            new Vector2Int(0, 4), new Vector2Int(1, 5), new Vector2Int(2, 6), new Vector2Int(3, 7),
            new Vector2Int(4, 8), new Vector2Int(8, 5), new Vector2Int(5, 9), new Vector2Int(9, 6),
            new Vector2Int(6, 10), new Vector2Int(10, 7), new Vector2Int(7, 11), new Vector2Int(11, 4),
            new Vector2Int(10, 12),
        };
        layout.pathPoints = pts;
        layout.pathLinks = links;
        EditorUtility.SetDirty(layout);
        AssetDatabase.SaveAssets();
        Debug.Log($"Town layout written: {layout.plots.Count} plots, {pts.Count} path points.");
    }

    static TownLayout.Plot P(string id, float x, float y) => new TownLayout.Plot { id = id, at = new Vector2(x, y) };
}
