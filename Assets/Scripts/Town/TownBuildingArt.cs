using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The drawn looks of each Town building (Docs/TownResources.md, "Building looks"): 5 tiers, levels I-V, VI-X,
/// XI-XV, XVI-XX, XXI-XXV, each with its sprite and the little animations placed on it (TownBuildingFx; points in
/// the imported sprite's pixels, x right, y down). Resources/TownBuildingArt, made by Tools > Gods > Town Building Art.
/// </summary>
public class TownBuildingArt : ScriptableObject
{
    [Serializable]
    public class Tier
    {
        public Sprite sprite;
        public List<TownBuildingFx.Effect> effects = new List<TownBuildingFx.Effect>();
        public List<TownBuildingFx.Cloth> cloth = new List<TownBuildingFx.Cloth>();
    }

    [Serializable]
    public class Building
    {
        public string id;
        public Tier[] tiers = new Tier[5];
    }

    public List<Building> buildings = new List<Building>();

    static TownBuildingArt instance;
    public static TownBuildingArt Instance => instance != null ? instance : instance = Resources.Load<TownBuildingArt>("TownBuildingArt");

    /// <summary>The look tier (0-4) for a building level: 5 levels a tier.</summary>
    public static int TierOf(int level) => Mathf.Clamp((level - 1) / 5, 0, 4);

    public Tier For(string id, int level)
    {
        foreach (var b in buildings)
            if (b.id == id) return b.tiers[TierOf(level)];
        return null;
    }
}
