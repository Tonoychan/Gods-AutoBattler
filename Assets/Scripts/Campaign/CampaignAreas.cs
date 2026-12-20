using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The campaign's areas (10 levels each, in LevelDatabase order: area 1 = levels 0-9, area 2 = 10-19 ...).
/// Each area has a name, a card picture for the Area select and an optional map picture; empty pictures use
/// a drawn placeholder. Lives at Resources/Campaign/CampaignAreas.
/// </summary>
[CreateAssetMenu(menuName = "Gods/Campaign Areas", fileName = "CampaignAreas")]
public class CampaignAreas : ScriptableObject
{
    public const string ResourcePath = "Campaign/CampaignAreas";
    public static int LevelsPerArea => BlueprintLiveOps.LevelsPerArea;

    [Serializable]
    public class Area
    {
        public string name = "New Area";
        [Tooltip("Background of this area's card in the Area select (shown cropped to fill a tall card).")]
        public Sprite cardArt;
        [Tooltip("The area's map (shown under the level path). Empty: a drawn parchment.")]
        public Sprite mapArt;
        [Tooltip("Background of this area's battles. Empty: uses the map art, then the card art.")]
        public Sprite battleArt;
        [Tooltip("Placeholder colour of the card when it has no art.")]
        public Color tint = new Color(0.35f, 0.25f, 0.6f);
        [Tooltip("Where the 10 level markers sit on the map, 0-1 from the bottom-left. Empty: the default winding path.")]
        public List<Vector2> nodes = new List<Vector2>();
    }

    public List<Area> areas = new List<Area>();

    static CampaignAreas instance;
    public static CampaignAreas Instance => instance != null ? instance : instance = Resources.Load<CampaignAreas>(ResourcePath);

    public Area Get(int i) => i >= 0 && i < areas.Count ? areas[i] : null;

    /// <summary>The area a level belongs to.</summary>
    public static int AreaOf(int levelIndex) => Mathf.Max(0, levelIndex) / LevelsPerArea;

    /// <summary>The picture behind a level's battle (battle art, else map art, else card art), or null.</summary>
    public Sprite BattleArt(int levelIndex)
    {
        var a = Get(AreaOf(levelIndex));
        if (a == null) return null;
        return a.battleArt != null ? a.battleArt : a.mapArt != null ? a.mapArt : a.cardArt;
    }

    /// <summary>The default winding path (from the design), 0-1 from the bottom-left.</summary>
    public static readonly Vector2[] DefaultNodes =
    {
        new Vector2(0.12f, 0.12f), new Vector2(0.26f, 0.22f), new Vector2(0.185f, 0.39f), new Vector2(0.34f, 0.52f),
        new Vector2(0.49f, 0.43f), new Vector2(0.62f, 0.28f), new Vector2(0.76f, 0.36f), new Vector2(0.71f, 0.56f),
        new Vector2(0.84f, 0.69f), new Vector2(0.935f, 0.82f),
    };

    public Vector2 Node(int area, int level)
    {
        var a = Get(area);
        if (a != null && a.nodes != null && a.nodes.Count == LevelsPerArea) return a.nodes[level];
        return DefaultNodes[Mathf.Clamp(level, 0, DefaultNodes.Length - 1)];
    }

    // ---------------------------------------------------------------- progress helpers

    public static int FirstLevel(int area) => area * LevelsPerArea;

    /// <summary>How many of the area's levels exist in the level database.</summary>
    public static int LevelCount(int area)
    {
        var db = LevelDatabase.Instance;
        return db == null ? 0 : Mathf.Clamp(db.Count - FirstLevel(area), 0, LevelsPerArea);
    }

    public static int Cleared(int area) => Mathf.Clamp(PlayerProgress.HighestCleared + 1 - FirstLevel(area), 0, LevelsPerArea);

    /// <summary>Open when it has levels and the previous area is fully cleared.</summary>
    public static bool IsOpen(int area) => LevelCount(area) > 0 && FirstLevel(area) <= PlayerProgress.HighestUnlocked;
}
